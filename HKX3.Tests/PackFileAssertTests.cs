using HKX3.Tests.Support;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace HKX3.Tests;

[TestClass]
public class PackFileAssertTests
{
    [TestMethod]
    public void EqualParentChainsAllocateLinearly()
    {
        var shortExpected = CreatePack(PackFileFixture.CreateParentChain(500));
        var shortActual = CreatePack(PackFileFixture.CreateParentChain(500));
        var longExpected = CreatePack(PackFileFixture.CreateParentChain(1000));
        var longActual = CreatePack(PackFileFixture.CreateParentChain(1000));
        PackFileAssert.AreEqual(shortExpected, shortActual, "Parent chain warm-up");
        PackFileAssert.AreEqual(longExpected, longActual, "Parent chain warm-up");

        long shortAllocated = MeasureComparison(shortExpected, shortActual);
        long longAllocated = MeasureComparison(longExpected, longActual);

        Console.WriteLine($"Equal chains allocated {shortAllocated:N0} bytes for 500 objects and {longAllocated:N0} bytes for 1,000.");
        Assert.IsLessThan(3 * shortAllocated, longAllocated, "Doubling the chain should increase allocation roughly linearly.");
        Assert.IsLessThan(16L * 1024 * 1024, longAllocated, "A 1,000-object comparison should allocate less than 16 MiB.");
    }

    [TestMethod]
    public void DeepMismatchReportsTheFullMemberAndIndexPath()
    {
        const int length = 1000;
        var expected = new hkSimpleLocalFrame { m_children = [PackFileFixture.CreateParentChain(length)] };
        var actualChain = PackFileFixture.CreateParentChain(length);
        var actual = new hkSimpleLocalFrame { m_children = [actualChain] };
        var tail = actualChain;
        while (tail.m_parentFrame is hkSimpleLocalFrame parent)
            tail = parent;
        tail.m_name = "different";

        var failure = Assert.ThrowsExactly<AssertFailedException>(() =>
            PackFileAssert.AreEqual(CreatePack(expected), CreatePack(actual), "Parent chain"));

        string path = "Root.<m_children>k__BackingField[0]"
            + string.Concat(Enumerable.Repeat(".<m_parentFrame>k__BackingField", length - 1))
            + ".<m_name>k__BackingField";
        StringAssert.EndsWith(failure.Message, $"Parent chain: {path} changed between null and a value.");
    }

    [TestMethod]
    public void FixedByteMismatchReportsItsSlot()
    {
        var expected = new hkpAgent1nSector();
        var actual = new hkpAgent1nSector();
        actual.m_data[495] = 42;

        var failure = Assert.ThrowsExactly<AssertFailedException>(() =>
            PackFileAssert.AreEqual(CreatePack(expected), CreatePack(actual), "Fixed bytes"));

        StringAssert.EndsWith(failure.Message, "Fixed bytes: Root.<m_data>k__BackingField[495] changed from 0 to 42.");
    }

    [TestMethod]
    public void FixedHalfComparisonDistinguishesSignedZero()
    {
        var expected = new hkHalf8();
        var actual = new hkHalf8();
        actual.m_quad[7] = BitConverter.UInt16BitsToHalf(0x8000);

        var failure = Assert.ThrowsExactly<AssertFailedException>(() =>
            PackFileAssert.AreEqual(CreatePack(expected), CreatePack(actual), "Fixed half"));

        StringAssert.Contains(failure.Message, "Fixed half: Root.<m_quad>k__BackingField[7] changed floating-point bits");
    }

    private static PackFile CreatePack(IHavokObject root) => PackFileFixture.Create(root, HKXHeader.SkyrimSE());

    private static long MeasureComparison(PackFile expected, PackFile actual)
    {
        long before = GC.GetAllocatedBytesForCurrentThread();
        PackFileAssert.AreEqual(expected, actual, "Equal parent chains");
        return GC.GetAllocatedBytesForCurrentThread() - before;
    }
}
