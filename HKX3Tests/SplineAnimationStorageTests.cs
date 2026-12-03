using System.Reflection;
using System.Text;
using System.Xml.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace HKX3.Tests;

[TestClass]
public class SplineAnimationStorageTests
{
    [TestMethod]
    public void SplineStorageSurvivesBinaryAndXmlRoundTripsAndRejectsBufferEdits()
    {
        var header = HKXHeader.SkyrimSE();
        using var xml = new MemoryStream(Encoding.UTF8.GetBytes("""
            <hkx3packfile classversion="8" contentsversion="hk_2010.2.0-r1" usertag="0" flags="0" maxpredicate="-1" toplevelobject="urn:uuid:00000000-0000-0000-0000-000000000001">
              <hksection name="__data__">
                <hkobject name="urn:uuid:00000000-0000-0000-0000-000000000001" class="hkaSplineCompressedAnimation" signature="0x792ee0bb">
                  <hkparam name="type">HK_SPLINE_COMPRESSED_ANIMATION</hkparam>
                  <hkparam name="duration">0.25</hkparam>
                  <hkparam name="numberOfTransformTracks">1</hkparam>
                  <hkparam name="numberOfFloatTracks">1</hkparam>
                  <hkparam name="numFrames">2</hkparam>
                  <hkparam name="numBlocks">1</hkparam>
                  <hkparam name="maxFramesPerBlock">3</hkparam>
                  <hkparam name="maskAndQuantizationSize">8</hkparam>
                  <hkparam name="blockDuration">0.5</hkparam>
                  <hkparam name="blockInverseDuration">2</hkparam>
                  <hkparam name="frameDuration">0.25</hkparam>
                  <hkparam name="blockOffsets" numelements="0">&#x2003;0&#x2003;</hkparam>
                  <hkparam name="floatBlockOffsets">12</hkparam>
                  <hkparam name="transformOffsets">8</hkparam>
                  <hkparam name="floatOffsets">4</hkparam>
                  <hkparam name="data" numelements="invalid">69&#x9;1 0 0 3&#xA;0 0 0 0 0 0 63 0 0 128 63</hkparam>
                  <hkparam name="endian">0</hkparam>
                </hkobject>
              </hksection>
            </hkx3packfile>
            """));
        var fromXml = Util.ReadXML(xml, header);
        var xmlAnimation = (hkaSplineCompressedAnimation)fromXml.Root;
        AssertStorage(xmlAnimation);

        byte[] binary = WriteBinary(fromXml);
        var fromBinary = Util.ReadHKX(binary);
        var binaryAnimation = (hkaSplineCompressedAnimation)fromBinary.Root;
        AssertStorage(binaryAnimation);
        Assert.AreEqual(xmlAnimation, binaryAnimation);
        Assert.AreEqual(xmlAnimation.GetHashCode(), binaryAnimation.GetHashCode());
        CollectionAssert.AreEqual(binary, WriteBinary(fromBinary));

        using var exportedXml = new MemoryStream();
        Util.WriteXML(fromBinary, exportedXml);
        exportedXml.Position = 0;
        CollectionAssert.AreEqual(binary, WriteBinary(Util.ReadXML(exportedXml, header)));
    }

    [TestMethod]
    [DataRow("blockOffsets", "4294967296")]
    [DataRow("data", "256")]
    [DataRow("data", "1\u20032")]
    public void PackedSplineXmlReportsInvalidArrayTokens(string name, string value)
    {
        var spline = new hkaSplineCompressedAnimation();
        var element = XElement.Parse($"<hkobject><hkparam name=\"{name}\">0 {value}</hkparam></hkobject>");

        var error = Assert.ThrowsExactly<FormatException>(() => spline.ReadXML(new XMLDeserializer(), element));

        StringAssert.Contains(error.Message, name);
        StringAssert.Contains(error.Message, $"Invalid element value '{value}'.");
    }

    [TestMethod]
    public void SplineStoragePropertiesHaveNoPublicSetters()
    {
        var splineType = typeof(hkaSplineCompressedAnimation);
        var splineProperties = splineType.GetProperties(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
            .Where(property => property.Name.StartsWith("m_", StringComparison.Ordinal));
        foreach (var property in splineProperties)
            Assert.IsNull(property.GetSetMethod(), property.Name);

        foreach (string name in new[] { nameof(hkaAnimation.m_type), nameof(hkaAnimation.m_duration),
                     nameof(hkaAnimation.m_numberOfTransformTracks), nameof(hkaAnimation.m_numberOfFloatTracks) })
            Assert.IsNull(splineType.GetProperty(name)!.GetSetMethod(), name);
    }

    private static void AssertStorage(hkaSplineCompressedAnimation animation)
    {
        Assert.AreEqual((int)AnimationType.HK_SPLINE_COMPRESSED_ANIMATION, animation.m_type);
        Assert.AreEqual(0.25f, animation.m_duration);
        Assert.AreEqual(1, animation.m_numberOfTransformTracks);
        Assert.AreEqual(1, animation.m_numberOfFloatTracks);
        Assert.AreEqual(2, animation.m_numFrames);
        Assert.AreEqual(1, animation.m_numBlocks);
        Assert.AreEqual(3, animation.m_maxFramesPerBlock);
        Assert.AreEqual(8, animation.m_maskAndQuantizationSize);
        Assert.AreEqual(0.5f, animation.m_blockDuration);
        Assert.AreEqual(2f, animation.m_blockInverseDuration);
        Assert.AreEqual(0.25f, animation.m_frameDuration);
        Assert.AreEqual(0, animation.m_endian);
        AssertReadOnlyValues(animation.m_blockOffsets, new uint[] { 0 }, 9u);
        AssertReadOnlyValues(animation.m_floatBlockOffsets, new uint[] { 12 }, 9u);
        AssertReadOnlyValues(animation.m_transformOffsets, new uint[] { 8 }, 9u);
        AssertReadOnlyValues(animation.m_floatOffsets, new uint[] { 4 }, 9u);
        AssertReadOnlyValues(animation.m_data,
            new byte[] { 69, 1, 0, 0, 3, 0, 0, 0, 0, 0, 0, 63, 0, 0, 128, 63 }, (byte)9);
    }

    private static void AssertReadOnlyValues<T>(IList<T> values, T[] expected, T replacement)
    {
        Assert.ThrowsExactly<NotSupportedException>(() => values[0] = replacement);
        CollectionAssert.AreEqual(expected, values.ToArray());
    }

    private static byte[] WriteBinary(PackFile pack)
    {
        using var output = new MemoryStream();
        Util.WriteHKX(pack, output);
        return output.ToArray();
    }
}
