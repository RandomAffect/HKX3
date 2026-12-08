using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace HKX3.Tests
{
    [TestClass]
    public class PackFileTests
    {
        [TestMethod]
        public void ConstructorRetainsHeaderAndRootAndSortsObjectsByOffset()
        {
            var header = HKXHeader.SkyrimSE();
            var middle = new hkSimpleLocalFrame();
            var last = new hkSimpleLocalFrame();
            var root = new hkSimpleLocalFrame { m_children = new[] { last, middle } };
            var objectsByOffset = new Dictionary<uint, IHavokObject>
            {
                [uint.MaxValue] = last,
                [0] = root,
                [0x80000000u] = middle
            };

            var packFile = new PackFile(header, root, objectsByOffset);

            Assert.AreSame(header, packFile.Header);
            Assert.AreSame(root, packFile.Root);
            var sorted = packFile.SortedObjects;
            Assert.AreEqual(3, sorted.Count);
            Assert.AreSame(root, sorted[0]);
            Assert.AreSame(middle, sorted[1]);
            Assert.AreSame(last, sorted[2]);
        }

        [TestMethod]
        public void SortedObjectsAddsRootWhenObjectIndexIsEmpty()
        {
            var root = new hkRootLevelContainer();
            var packFile = new PackFile(HKXHeader.SkyrimSE(), root, new Dictionary<uint, IHavokObject>());

            Assert.AreSame(root, packFile.Root);
            var sorted = packFile.SortedObjects;
            Assert.AreEqual(1, sorted.Count);
            Assert.AreSame(root, sorted[0]);
        }

        [TestMethod]
        public void SortedObjectsIsReadOnlyAndIndependentOfInputDictionaryChanges()
        {
            var first = new hkSimpleLocalFrame();
            var second = new hkSimpleLocalFrame();
            var root = new hkSimpleLocalFrame { m_children = new[] { first, second } };
            var objectsByOffset = new Dictionary<uint, IHavokObject> { [0] = root, [16] = first, [32] = second };
            var packFile = new PackFile(HKXHeader.SkyrimSE(), root, objectsByOffset);

            objectsByOffset[16] = second;
            objectsByOffset[32] = first;
            var sorted = packFile.SortedObjects;
            if (sorted is IList<IHavokObject> list)
                Assert.ThrowsExactly<NotSupportedException>(() => list[0] = second);

            Assert.AreEqual(3, sorted.Count);
            Assert.AreSame(root, sorted[0]);
            Assert.AreSame(first, sorted[1]);
            Assert.AreSame(second, sorted[2]);
        }

        [TestMethod]
        public void SortedObjectsRefreshesAfterRootReferencesChange()
        {
            var removed = new hkSimpleLocalFrame();
            var retained = new hkSimpleLocalFrame { m_name = "retained" };
            var root = new hkSimpleLocalFrame { m_children = new[] { removed, retained } };
            var objectsByOffset = new Dictionary<uint, IHavokObject> { [0] = root, [16] = removed, [32] = retained };
            var packFile = new PackFile(HKXHeader.SkyrimSE(), root, objectsByOffset);
            Assert.AreSame(removed, packFile.SortedObjects[1]);

            var descendant = new hkSimpleLocalFrame { m_name = "descendant" };
            var branch = new hkSimpleLocalFrame { m_children = new[] { descendant } };
            var sibling = new hkSimpleLocalFrame();
            Assert.AreEqual(removed, sibling);
            root.m_children = new[] { branch, sibling, retained };

            var sorted = packFile.SortedObjects;
            Assert.AreEqual(5, sorted.Count);
            Assert.AreSame(root, sorted[0]);
            Assert.AreSame(retained, sorted[1]);
            Assert.AreSame(branch, sorted[2]);
            Assert.AreSame(descendant, sorted[3]);
            Assert.AreSame(sibling, sorted[4]);
        }

        [TestMethod]
        public void ObservingDetachedObjectsDoesNotChangeTheirOrderOrIdsAfterReattachment()
        {
            var first = new hkSimpleLocalFrame { m_name = "first" };
            var second = new hkSimpleLocalFrame { m_name = "second" };
            var children = new[] { first, second };
            var root = new hkSimpleLocalFrame { m_children = children };
            var objectsByOffset = new Dictionary<uint, IHavokObject> { [0] = root, [128] = first, [256] = second };
            var packFile = new PackFile(HKXHeader.SkyrimSE(), root, objectsByOffset);
            using var originalHKX = new MemoryStream();
            Util.WriteHKX(packFile, originalHKX);
            using var originalXML = new MemoryStream();
            Util.WriteXML(packFile, originalXML);
            var originalOrder = packFile.SortedObjects;

            root.m_children = new[] { second };
            var detachedOrder = packFile.SortedObjects;
            CollectionAssert.AreEqual(new[] { root, second }, detachedOrder.ToArray());
            CollectionAssert.AreEqual(new[] { root, first, second }, originalOrder.ToArray());
            root.m_children = children;

            using var reattachedHKX = new MemoryStream();
            Util.WriteHKX(packFile, reattachedHKX);
            CollectionAssert.AreEqual(originalHKX.ToArray(), reattachedHKX.ToArray());
            using var reattachedXML = new MemoryStream();
            Util.WriteXML(packFile, reattachedXML);
            CollectionAssert.AreEqual(originalXML.ToArray(), reattachedXML.ToArray());
        }
    }
}
