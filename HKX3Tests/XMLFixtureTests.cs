using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Numerics;
using System.Xml.Linq;

namespace HKX3.Tests;

[TestClass]
public class XMLFixtureTests
{
    [TestMethod]
    public void AuthoredSkeletonPreservesPoseAndIdThroughBinary()
    {
        var imported = ReadFixture("skeleton.xml");
        AssertSkeleton(imported);

        using var hkx = new MemoryStream();
        using var sidecar = new MemoryStream();
        Util.WriteHKX(imported, hkx, sidecar);
        hkx.Position = sidecar.Position = 0;
        var decoded = Util.ReadHKX(hkx, sidecar);
        AssertSkeleton(decoded);

        using var xml = new MemoryStream();
        Util.WriteXML(decoded, xml);
        xml.Position = 0;
        var root = XDocument.Load(xml).Root!;
        Assert.AreEqual(XName.Get("hkx3packfile"), root.Name);
        var definition = root.Element("hksection")!.Elements("hkobject").Single();
        Assert.AreEqual("urn:uuid:6e053d85-e71b-4efb-95b9-1ad48720b9af", (string?)root.Attribute("toplevelobject"));
        Assert.AreEqual("urn:uuid:6e053d85-e71b-4efb-95b9-1ad48720b9af", (string?)definition.Attribute("name"));
        var pose = definition.Elements("hkparam").Single(field => (string?)field.Attribute("name") == "referencePose");
        Assert.IsFalse(root.Descendants("hkparam").Attributes("numelements").Any());
        StringAssert.Contains(pose.Value, "(1.25 -2 3)(0 0 0 1)(1 1 1)");
    }

    [TestMethod]
    public void AuthoredBehaviorProjectPreservesSharedReferencesAndStrings()
    {
        var imported = ReadFixture("behavior-project.xml");
        AssertBehaviorProject(imported);

        using var hkx = new MemoryStream();
        Util.WriteHKX(imported, hkx);
        hkx.Position = 0;
        AssertBehaviorProject(Util.ReadHKX(hkx));
    }

    private static PackFile ReadFixture(string name) =>
        Util.ReadXML(Path.Combine(AppContext.BaseDirectory, "Fixtures", name), HKXHeader.SkyrimSE());

    private static void AssertSkeleton(PackFile pack)
    {
        Assert.AreEqual(23, pack.Header.UserTag);
        Assert.IsInstanceOfType(pack.Root, typeof(hkaSkeleton));
        var skeleton = (hkaSkeleton)pack.Root;
        Assert.AreEqual("Test rig", skeleton.m_name);
        CollectionAssert.AreEqual(new short[] { -1, 0 }, skeleton.m_parentIndices.ToArray());
        CollectionAssert.AreEqual(new[] { "Base", "Joint" }, skeleton.m_bones.Select(bone => bone.m_name).ToArray());
        CollectionAssert.AreEqual(new[] { false, true }, skeleton.m_bones.Select(bone => bone.m_lockTranslation).ToArray());
        CollectionAssert.AreEqual(new[]
        {
            new Matrix4x4(0, 0, 0, 0, 0, 0, 0, 1, 1, 1, 1, 0, 0, 0, 0, 0),
            new Matrix4x4(1.25f, -2, 3, 0, 0, 0, 0, 1, 1, 1, 1, 0, 0, 0, 0, 0)
        }, skeleton.m_referencePose.ToArray());
        CollectionAssert.AreEqual(new[] { 0.25f, -0.5f }, skeleton.m_referenceFloats.ToArray());
        CollectionAssert.AreEqual(new string?[] { "Weight", null }, skeleton.m_floatSlots.ToArray());
    }

    private static void AssertBehaviorProject(PackFile pack)
    {
        Assert.IsInstanceOfType(pack.Root, typeof(hkRootLevelContainer));
        var root = (hkRootLevelContainer)pack.Root;
        CollectionAssert.AreEqual(new[] { "Project strings", "Shared strings" },
            root.m_namedVariants.Select(variant => variant.m_name).ToArray());
        var shared = root.m_namedVariants[0].m_variant;
        Assert.IsInstanceOfType(shared, typeof(hkbProjectStringData));
        Assert.AreSame(shared, root.m_namedVariants[1].m_variant);
        var project = (hkbProjectStringData)shared;
        CollectionAssert.AreEqual(new[] { "sample.hkx" }, project.m_animationFilenames.ToArray());
        CollectionAssert.AreEqual(new[] { "Activate", "" }, project.m_eventNames.ToArray());
        Assert.AreEqual("Animations", project.m_animationPath);
        Assert.IsNull(project.m_behaviorPath);
    }
}
