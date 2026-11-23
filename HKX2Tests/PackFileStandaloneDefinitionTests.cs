using HKX2.Tests.Support;
using HKX2.Utils;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Reflection;

namespace HKX2.Tests
{
    [TestClass]
    public class PackFileStandaloneDefinitionTests
    {
        [TestMethod]
        public void SortedObjectsAddsAnInlineInstanceWhenAPointerLaterTargetsIt()
        {
            var frame = new hkSimpleLocalFrame();
            var handle = new hkbHandle { m_frame = frame };
            var inlineOwner = new hkbEvaluateHandleModifier { m_oldHandle = handle };
            var pointerOwner = new hkbEvaluateHandleModifier { m_handle = handle };
            var root = new hkRootLevelContainer
            {
                m_namedVariants = new[]
                {
                    new hkRootLevelContainerNamedVariant { m_variant = inlineOwner },
                    new hkRootLevelContainerNamedVariant { m_variant = pointerOwner }
                }
            };
            var packFile = new PackFile(HKXHeader.SkyrimSE(), root, new Dictionary<uint, IHavokObject>());

            AssertDefinitions(packFile, root, inlineOwner, frame, pointerOwner, handle);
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
            var root = new hkpConstraintInstance { m_entities = new hkpEntity?[] { body, null } };
            var originalDefinitions = new Dictionary<uint, IHavokObject> { [0] = root, [16] = ignored };
            var packFile = new PackFile(HKXHeader.SkyrimSE(), root, originalDefinitions);

            AssertDefinitions(packFile, root, body, frame);
        }

        [TestMethod]
        public void SortedObjectsFollowsTheWrappedValueInsteadOfRecoveredProxyBaseFields()
        {
            var actualFrame = new hkSimpleLocalFrame();
            var ignoredFrame = new hkSimpleLocalFrame();
            var handle = new hkbHandle { m_frame = actualFrame };
            hkSimpleLocalFrame dummy = hkDummyBuilder.CreateDummy(handle, typeof(hkSimpleLocalFrame));
            dummy.m_children = new[] { ignoredFrame };

            var conflict = dummy.GetType().GetField("m_ConflictValue")?.GetCustomAttribute<HKXBinaryMemberAttribute>();
            Assert.IsNotNull(conflict);
            Assert.AreEqual(HKXBinaryMemberKind.Inline, conflict!.Kind);
            Assert.IsTrue(conflict.ReplacesBaseFields);

            var packFile = new PackFile(HKXHeader.SkyrimSE(), dummy, new Dictionary<uint, IHavokObject>());
            AssertDefinitions(packFile, dummy, actualFrame);
        }

        private static void AssertDefinitions(PackFile packFile, params IHavokObject[] expected)
        {
            var sorted = packFile.SortedObjects;
            Assert.AreEqual(expected.Length, sorted.Count);
            for (var i = 0; i < expected.Length; i++)
                Assert.AreSame(expected[i], sorted[i], $"Definition at index {i}");

            var emitted = BinaryWriterOracle.GetStandaloneDefinitions(packFile.Root, packFile.Header);
            Assert.AreEqual(sorted.Count, emitted.Count);
            foreach (var obj in sorted)
                Assert.IsTrue(emitted.ContainsKey(obj), $"Binary writer omitted {obj.GetType().Name}.");
        }
    }
}
