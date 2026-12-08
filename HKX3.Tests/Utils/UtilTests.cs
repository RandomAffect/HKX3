using Microsoft.VisualStudio.TestTools.UnitTesting;
using HKX3;

namespace HKX3.Tests.Utils
{
    [TestClass]
    public class UtilTests
    {
        [TestMethod]
        public void ScrambledEqualsComparesMultiplicitiesIgnoringOrder()
        {
            string?[] values = ["a", null, "a", "b"];

            Assert.IsTrue(values.ScrambledEquals(["b", "a", null, "a"]));
            Assert.IsFalse(values.ScrambledEquals(["b", "a", null, null]));
            Assert.IsFalse(values.ScrambledEquals(["b", "a", null]));
            Assert.IsFalse(values.ScrambledEquals(["b", "a", null, "a", "a"]));
        }

        [TestMethod]
        public void ScrambledEqualsDistinguishesNullAndEmptySequences()
        {
            IEnumerable<string?>? missing = null;
            var empty = Array.Empty<string?>();

            Assert.IsTrue(missing.ScrambledEquals(null));
            Assert.IsTrue(empty.ScrambledEquals([]));
            Assert.IsFalse(missing.ScrambledEquals(empty));
            Assert.IsFalse(empty.ScrambledEquals(missing));
            Assert.IsFalse(empty.ScrambledEquals([null]));
        }

        [TestMethod]
        public void ScrambledEqualsEnumeratesEachInputOnce()
        {
            Assert.IsTrue(SinglePass([1, 1, 2]).ScrambledEquals(SinglePass([2, 1, 1])));

            static IEnumerable<int> SinglePass(int[] values)
            {
                bool started = false;
                return Enumerate();

                IEnumerable<int> Enumerate()
                {
                    if (started)
                        throw new InvalidOperationException("This sequence can only be enumerated once.");
                    started = true;
                    foreach (int value in values)
                        yield return value;
                }
            }
        }

        [TestMethod]
        public void WriteXMLPathCreatesAndReplacesOnlyOnSuccess()
        {
            var directory = Directory.CreateDirectory(Path.Combine(AppContext.BaseDirectory, Guid.NewGuid().ToString("N")));
            try
            {
                string path = Path.Combine(directory.FullName, "frame.xml");
                var root = new hkSimpleLocalFrame { m_name = "original" };
                var header = HKXHeader.SkyrimSE();
                var pack = new PackFile(header, root, new Dictionary<uint, IHavokObject>());

                Util.WriteXML(pack, path);
                Assert.AreEqual("original", ((hkSimpleLocalFrame)Util.ReadXML(path, header).Root).m_name);

                root.m_name = "updated";
                Util.WriteXML(pack, path);
                Assert.AreEqual("updated", ((hkSimpleLocalFrame)Util.ReadXML(path, header).Root).m_name);
                byte[] published = File.ReadAllBytes(path);

                root.m_name = "\0";
                Assert.ThrowsExactly<ArgumentException>(() => Util.WriteXML(pack, path));
                CollectionAssert.AreEqual(published, File.ReadAllBytes(path));
                CollectionAssert.AreEqual(new[] { path }, Directory.GetFiles(directory.FullName));
            }
            finally
            {
                directory.Delete(recursive: true);
            }
        }

        [TestMethod]
        public void TraverseDepthFirstRejectsNullAction()
        {
            var exception = Assert.ThrowsExactly<ArgumentNullException>(() =>
                Util.TraverseDepthFirst(new hkRootLevelContainer(), null!));

            Assert.AreEqual("action", exception.ParamName);
        }

        [TestMethod]
        public void TraverseDepthFirstSkipsNullRoot()
        {
            Util.TraverseDepthFirst(null, _ => Assert.Fail("A null root should not be visited."));
        }

        [TestMethod]
        public void TraverseDepthFirstSkipsNullCollection()
        {
            var root = new hkRootLevelContainer { m_namedVariants = null! };

            AssertVisitOrder(root, root);
        }

        [TestMethod]
        public void TraverseDepthFirstVisitsInlineAndInheritedReferencesInOrder()
        {
            var motion = new hkaDefaultAnimatedReferenceFrame();
            var animation = new hkaSplineCompressedAnimation { m_extractedMotion = motion };
            var animationVariant = new hkRootLevelContainerNamedVariant { m_variant = animation };
            var emptyVariant = new hkRootLevelContainerNamedVariant();
            var root = new hkRootLevelContainer
            {
                m_namedVariants = new hkRootLevelContainerNamedVariant[] { animationVariant, null!, emptyVariant }
            };

            AssertVisitOrder(root, root, animationVariant, animation, motion, emptyVariant);
        }

        [TestMethod]
        public void TraverseDepthFirstVisitsEachInstanceOnceAcrossSharedReferencesAndCycles()
        {
            var firstLeaf = new hkSimpleLocalFrame();
            var secondLeaf = new hkSimpleLocalFrame();
            Assert.AreEqual(firstLeaf, secondLeaf);

            var branch = new hkSimpleLocalFrame { m_children = new[] { firstLeaf, secondLeaf } };
            var root = new hkSimpleLocalFrame { m_children = new[] { branch, firstLeaf } };
            branch.m_parentFrame = root;

            AssertVisitOrder(root, root, branch, firstLeaf, secondLeaf);
        }

        private static void AssertVisitOrder(IHavokObject root, params IHavokObject[] expected)
        {
            var visited = new List<IHavokObject>();
            Util.TraverseDepthFirst(root, visited.Add);

            Assert.AreEqual(expected.Length, visited.Count);
            for (var i = 0; i < expected.Length; i++)
                Assert.AreSame(expected[i], visited[i], $"Visit {i}");
        }
    }
}
