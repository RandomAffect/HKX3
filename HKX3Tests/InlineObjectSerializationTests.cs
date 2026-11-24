using HKX3.Tests.Support;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace HKX3.Tests;

[TestClass]
public class InlineObjectSerializationTests
{
    [TestMethod]
    public void NullInlineArrayElementReportsFieldAndIndexInBothFormats()
    {
        var root = new hkRootLevelContainer
        {
            m_namedVariants = new hkRootLevelContainerNamedVariant[] { new(), null! }
        };
        var packFile = PackFileFixture.Create(root, HKXHeader.SkyrimSE());
        using var binary = new MemoryStream();
        using var xml = new MemoryStream();

        var binaryError = Assert.ThrowsExactly<InvalidDataException>(() => Util.WriteHKX(packFile, binary));
        var xmlError = Assert.ThrowsExactly<InvalidDataException>(() => Util.WriteXML(packFile, xml));

        foreach (var error in new[] { binaryError, xmlError })
        {
            StringAssert.Contains(error.Message, nameof(hkRootLevelContainer.m_namedVariants));
            StringAssert.Contains(error.Message, "index 1");
        }
        Assert.AreEqual(0L, binary.Length);
        Assert.AreEqual(0L, xml.Length);
    }

    [TestMethod]
    public void NullInlineObjectReportsFieldBeforeWritingXML()
    {
        var root = new hkbVariableInfo { m_role = null! };
        var packFile = PackFileFixture.Create(root, HKXHeader.SkyrimSE());
        using var xml = new MemoryStream();

        var error = Assert.ThrowsExactly<InvalidDataException>(() => Util.WriteXML(packFile, xml));

        StringAssert.Contains(error.Message, nameof(hkbVariableInfo.m_role));
        Assert.AreEqual(0L, xml.Length);
    }

    [TestMethod]
    public void InlineArrayPreservesNullPointersAndEmptyStringsThroughBothFormats()
    {
        var root = new hkRootLevelContainer
        {
            m_namedVariants = new[] { new hkRootLevelContainerNamedVariant { m_name = null } }
        };
        var header = HKXHeader.SkyrimSE();
        byte[] binary = PackFileFixture.WriteHKX(root, header);
        using var xml = new MemoryStream();
        Util.WriteXML(Util.ReadHKX(binary), xml);

        xml.Position = 0;
        var restored = Util.ReadXML(xml, header);
        var variant = ((hkRootLevelContainer)restored.Root).m_namedVariants.Single()!;
        Assert.IsNull(variant.m_name);
        Assert.AreEqual(string.Empty, variant.m_className);
        Assert.IsNull(variant.m_variant);
        using var roundTrip = new MemoryStream();
        Util.WriteHKX(restored, roundTrip);
        CollectionAssert.AreEqual(binary, roundTrip.ToArray());
    }
}
