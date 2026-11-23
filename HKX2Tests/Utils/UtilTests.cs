using Microsoft.VisualStudio.TestTools.UnitTesting;
using HKX2;

namespace HKX2Tests.Utils
{
    [TestClass]
    public class UtilTests
    {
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
