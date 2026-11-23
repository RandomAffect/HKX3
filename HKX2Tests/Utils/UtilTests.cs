using Microsoft.VisualStudio.TestTools.UnitTesting;
using HKX2;

namespace HKX2Tests.Utils
{
    [TestClass]
    public class UtilTests
    {
        [TestMethod]
        public void WriteXmlPathCreatesAndReplacesOnlyOnSuccess()
        {
            var directory = Directory.CreateDirectory(Path.Combine(AppContext.BaseDirectory, Guid.NewGuid().ToString("N")));
            try
            {
                string path = Path.Combine(directory.FullName, "frame.xml");
                var root = new hkSimpleLocalFrame { m_name = "original" };
                var header = HKXHeader.SkyrimSE();
                var pack = new PackFile(header, root, new Dictionary<uint, IHavokObject>());

                Util.WriteXml(pack, path);
                Assert.AreEqual("original", ((hkSimpleLocalFrame)Util.ReadXmlPackFile(path, header).Root).m_name);

                root.m_name = "updated";
                Util.WriteXml(pack, path);
                Assert.AreEqual("updated", ((hkSimpleLocalFrame)Util.ReadXmlPackFile(path, header).Root).m_name);
                byte[] published = File.ReadAllBytes(path);

                root.m_name = "\0";
                Assert.ThrowsException<ArgumentException>(() => Util.WriteXml(pack, path));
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
            var exception = Assert.ThrowsException<ArgumentNullException>(() =>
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
                m_namedVariants = new hkRootLevelContainerNamedVariant?[] { animationVariant, null, emptyVariant }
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
