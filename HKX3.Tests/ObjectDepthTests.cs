using HKX3.Tests.Support;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Runtime.ExceptionServices;

namespace HKX3.Tests;

[TestClass]
public class ObjectDepthTests
{
    private const int MaximumDepth = 10_000;

    [TestMethod]
    public void PackTraversalAcceptsTheLimitAndIdentifiesTheFirstExcessObject()
    {
        var header = HKXHeader.SkyrimSE();
        var root = PackFileFixture.CreateParentChain(MaximumDepth + 1);
        var allowed = PackFileFixture.Create(root.m_parentFrame!, header);
        var excessive = PackFileFixture.Create(root, header);

        OnLargeStack(() =>
        {
            Assert.HasCount(MaximumDepth, allowed.SortedObjects);
            using var output = new MemoryStream();
            var binaryError = Assert.ThrowsExactly<HKXObjectDepthException>(() => Util.WriteHKX(excessive, output));
            var xmlError = Assert.ThrowsExactly<HKXObjectDepthException>(() => Util.WriteXML(excessive, output));
            Assert.AreEqual(MaximumDepth + 1, binaryError.Depth);
            Assert.AreEqual(binaryError.Message, xmlError.Message);
            StringAssert.Contains(binaryError.ObjectDescription, $"'{nameof(hkSimpleLocalFrame)}' (depth-first visit #{MaximumDepth + 1})");
            Assert.AreEqual(0L, output.Length);
        });
    }

    [TestMethod]
    public void BinaryReadNamesTheObjectBeyondTheLimit()
    {
        using var input = new MemoryStream();
        PackFileFixture.WriteParentChainHKX(input, MaximumDepth + 1);
        input.Position = 0;

        OnLargeStack(() =>
        {
            var reader = new PackFileDeserializer();
            var error = Assert.ThrowsExactly<HKXObjectDepthException>(() => reader.Deserialize(new BinaryReaderEx(input)));
            Assert.AreEqual(MaximumDepth + 1, error.Depth);
            StringAssert.Contains(error.ObjectDescription, $"'{nameof(hkSimpleLocalFrame)}' at __data__+");
            StringAssert.Contains(error.ObjectDescription, "file offset");
            Assert.AreEqual(MaximumDepth, reader.DeepestObject?.Level);
        });
    }

    [TestMethod]
    public void XmlReadNamesTheUuidAndLineBeyondTheLimit()
    {
        using var input = new MemoryStream();
        PackFileFixture.WriteParentChainXML(input, MaximumDepth + 1);
        input.Position = 0;

        OnLargeStack(() =>
        {
            var error = Assert.ThrowsExactly<HKXObjectDepthException>(() => Util.ReadXML(input, HKXHeader.SkyrimSE()));
            Assert.AreEqual(MaximumDepth + 1, error.Depth);
            StringAssert.Contains(error.ObjectDescription, PackFileFixture.ParentChainId(MaximumDepth + 1));
            StringAssert.Contains(error.ObjectDescription, $"line {MaximumDepth + 3}");
            StringAssert.Contains(error.ObjectDescription, nameof(hkSimpleLocalFrame));
        });
    }

    /// \brief Exercises the numeric guard independently of a test host's default thread stack size.
    private static void OnLargeStack(Action test)
    {
        ExceptionDispatchInfo? failure = null;
        var thread = new Thread(() =>
        {
            try
            {
                test();
            }
            catch (Exception error)
            {
                failure = ExceptionDispatchInfo.Capture(error);
            }
        }, maxStackSize: 64 * 1024 * 1024) { IsBackground = true };
        thread.Start();
        Assert.IsTrue(thread.Join(TimeSpan.FromSeconds(30)), "The deep graph test did not finish within 30 seconds.");
        failure?.Throw();
    }
}
