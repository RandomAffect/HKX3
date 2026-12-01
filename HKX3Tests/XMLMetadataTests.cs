using System.Text;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace HKX3.Tests;

[TestClass]
public class XMLMetadataTests
{
    [TestMethod]
    [DataRow("<hkobject class=\"hkbProjectStringData\" />", "name", "hkobject", 3)]
    [DataRow("<hkobject name=\"#0050\" />", "class", "hkobject", 3)]
    [DataRow("<hkobject name=\"#0050\" class=\"hkbProjectStringData\">\n<hkparam />\n</hkobject>", "name", "hkparam", 4)]
    public void ReadXMLReportsMissingRequiredMetadata(string definition, string attribute, string element, int line)
    {
        var source = $"""
            <hkx3packfile toplevelobject="#0050">
              <hksection name="__data__">
                {definition}
              </hksection>
            </hkx3packfile>
            """;
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(source));

        var error = Assert.ThrowsExactly<FormatException>(() => Util.ReadXML(stream, HKXHeader.SkyrimSE()));

        StringAssert.Contains(error.Message, $"'{attribute}' on <{element}>");
        StringAssert.Contains(error.Message, $"line {line}");
    }
}
