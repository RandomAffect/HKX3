using HKX3.Tests.Support;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Reflection;

namespace HKX3.Tests
{
    [TestClass]
    public class PackFileStandaloneDefinitionTests
    {
        [TestMethod]
        public void SortedObjectsAddsAnInlineInstanceWhenAPointerLaterTargetsIt()
        {
            var frame = new hkSimpleLocalFrame();
            var handle = new hkbHandle { m_frame = frame };
            var inlineOwner = new hkbEvaluateHandleModifier { m_name = "inline owner" };
            var oldHandle = typeof(hkbEvaluateHandleModifier).GetProperty("m_oldHandle",
                BindingFlags.Instance | BindingFlags.NonPublic)!;
            oldHandle.SetValue(inlineOwner, handle);
            var pointerOwner = new hkbEvaluateHandleModifier { m_name = "pointer owner", m_handle = handle };
            var root = new hkRootLevelContainer
            {
                m_namedVariants = new[]
                {
                    new hkRootLevelContainerNamedVariant { m_variant = inlineOwner },
                    new hkRootLevelContainerNamedVariant { m_variant = pointerOwner }
                }
            };
            var packFile = new PackFile(HKXHeader.SkyrimSE(), root, new Dictionary<uint, IHavokObject>());
            using var hkx = new MemoryStream();

            AssertDefinitions(packFile, hkx, root, inlineOwner, frame, pointerOwner, handle);

            hkx.Position = 0;
            var modifiers = Util.ReadHKX(hkx).SortedObjects.OfType<hkbEvaluateHandleModifier>();
            CollectionAssert.AreEqual(new[] { "inline owner", "pointer owner" },
                modifiers.Select(modifier => modifier.m_name).ToArray());
        }

        [TestMethod]
        public void SortedObjectsFollowsFixedAndInheritedPointersAndSkipsIgnoredFields()
        {
            var ignored = new hkpConstraintInstance();
            var frame = new hkSimpleLocalFrame();
            frame.m_parentFrame = frame;
            var body = new hkpRigidBody { m_localFrame = frame };
            var ignoredProperty = typeof(hkpEntity).GetProperty("m_constraintsSlave",
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(ignoredProperty);
            ignoredProperty.SetValue(body, new[] { ignored });
            var root = new hkpConstraintInstance { [0] = body };
            var originalDefinitions = new Dictionary<uint, IHavokObject> { [0] = body, [16] = root, [32] = ignored };
            var packFile = new PackFile(HKXHeader.SkyrimSE(), root, originalDefinitions);
            using var hkx = new MemoryStream();

            AssertDefinitions(packFile, hkx, body, root, frame);

            bool visitedIgnored = false;
            Util.TraverseDepthFirst(root, value => visitedIgnored |= ReferenceEquals(value, ignored));
            Assert.IsTrue(visitedIgnored, "Utility traversal should visit the target of the private inherited field.");
        }

        private static void AssertDefinitions(PackFile packFile, Stream hkx, params IHavokObject[] expected)
        {
            var sorted = packFile.SortedObjects;
            Assert.AreEqual(expected.Length, sorted.Count);
            for (var i = 0; i < expected.Length; i++)
                Assert.AreSame(expected[i], sorted[i], $"Definition at index {i}");

            Util.WriteHKX(packFile, hkx);
            var emitted = BinaryWriterOracle.ReadDefinitionsByOffset(hkx);
            CollectionAssert.AreEqual(expected.Select(value => value.GetType().Name).ToArray(),
                emitted.Select(definition => definition.ClassName).ToArray());
        }
    }
}
