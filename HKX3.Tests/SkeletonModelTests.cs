using HKX3.Tests.Support;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Xml.Linq;

namespace HKX3.Tests;

[TestClass]
public class SkeletonModelTests
{
    private static string FixturePath => Path.Combine(AppContext.BaseDirectory, "Fixtures", "skeleton.xml");

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void ReadsByContentAndWritesBothEncodings(bool binaryInput) => WithScratchDirectory(directory =>
    {
        var expected = Util.ReadXML(FixturePath);
        string input = Path.Combine(directory, binaryInput ? "source.xml" : "source.hkx");
        if (binaryInput)
        {
            expected = WithResourceData(expected);
            using var stream = File.Create(input);
            Util.WriteHKX(expected, stream);
        }
        else
        {
            File.Copy(FixturePath, input);
        }
        byte[] original = File.ReadAllBytes(input);

        var model = SkeletonModel.ReadSkeleton(input);
        model.Reset();
        model.Commit();
        CollectionAssert.AreEqual(original, File.ReadAllBytes(input));
        File.Delete(input);
        model.Reset();
        model.Commit();

        string xml = Path.Combine(directory, "written.xMl");
        string hkx = Path.Combine(directory, "written.HkX");
        File.WriteAllText(hkx, "previous destination");
        SkeletonModel.WriteSkeleton(hkx, model);
        SkeletonModel.WriteSkeleton(xml, model);
        var actualXml = Util.ReadXML(xml);
        PackFileAssert.AreEqual(expected, actualXml, "skeleton XML output");
        PackFileAssert.AreEqual(expected, Util.ReadHKX(hkx), "skeleton binary output");
        if (binaryInput)
            CollectionAssert.AreEqual(original, File.ReadAllBytes(hkx));
        else
            Assert.AreEqual(expected.GetObjectId(expected.Root), actualXml.GetObjectId(actualXml.Root));
    });

    [TestMethod]
    [DataRow("-1")]
    [DataRow("-1 2")]
    [DataRow("1 0")]
    public void RejectsInvalidBoneParentArrays(string parents) => WithScratchDirectory(directory =>
    {
        var document = XDocument.Load(FixturePath);
        document.Descendants("hkparam").Single(field => (string?)field.Attribute("name") == "parentIndices").Value = parents;
        string input = Path.Combine(directory, "invalid.xml");
        document.Save(input);

        Assert.ThrowsExactly<InvalidDataException>(() => SkeletonModel.ReadSkeleton(input));
    });

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void RejectsAmbiguousSkeletonOrEmbeddedAnimation(bool embeddedAnimation) => WithScratchDirectory(directory =>
    {
        var skeleton = (hkaSkeleton)Util.ReadXML(FixturePath).Root;
        var container = new hkaAnimationContainer { m_skeletons = [skeleton] };
        if (embeddedAnimation)
            container.m_animations = [new hkaInterleavedUncompressedAnimation()];
        else
            container.m_skeletons = [skeleton, new hkaSkeleton { m_name = "Second rig" }];
        var root = new hkRootLevelContainer
        {
            m_namedVariants =
            [
                new() { m_name = "Merged Animation Container", m_className = nameof(hkaAnimationContainer), m_variant = container }
            ]
        };
        string input = Path.Combine(directory, "invalid.hkx");
        File.WriteAllBytes(input, PackFileFixture.WriteHKX(root, HKXHeader.SkyrimSE()));

        Assert.ThrowsExactly<InvalidDataException>(() => SkeletonModel.ReadSkeleton(input));
    });

    [TestMethod]
    public void InvalidExtensionLeavesDestinationIntact() => WithScratchDirectory(directory =>
    {
        var model = SkeletonModel.ReadSkeleton(FixturePath);
        string destination = Path.Combine(directory, "existing.txt");
        File.WriteAllText(destination, "previous destination");

        Assert.ThrowsExactly<ArgumentException>(() => SkeletonModel.WriteSkeleton(destination, model));

        Assert.AreEqual("previous destination", File.ReadAllText(destination));
        CollectionAssert.AreEqual(new[] { destination }, Directory.GetFileSystemEntries(directory));
    });

    [TestMethod]
    public void BinaryWriteRejectsChangesThatWouldInvalidateExistingSidecar() => WithScratchDirectory(directory =>
    {
        var source = Util.ReadXML(FixturePath);
        string hkx = Path.Combine(directory, "input.hkx");
        string sidecar = hkx + ".ids.json";
        using (var output = File.Create(hkx))
        using (var ids = File.Create(sidecar))
            Util.WriteHKX(source, output, ids);
        byte[] original = File.ReadAllBytes(hkx);
        byte[] originalIds = File.ReadAllBytes(sidecar);

        var model = SkeletonModel.ReadSkeleton(hkx);
        SkeletonModel.WriteSkeleton(hkx, model);
        CollectionAssert.AreEqual(original, File.ReadAllBytes(hkx));
        CollectionAssert.AreEqual(originalIds, File.ReadAllBytes(sidecar));

        string xml = Path.Combine(directory, "export.xml");
        SkeletonModel.WriteSkeleton(xml, model);
        var exported = Util.ReadXML(xml);
        Assert.AreEqual(source.GetObjectId(source.Root), exported.GetObjectId(exported.Root));

        ((hkaSkeleton)source.Root).m_name = "Different rig";
        Util.WriteXML(source, xml);
        var different = SkeletonModel.ReadSkeleton(xml);
        Assert.ThrowsExactly<InvalidDataException>(() => SkeletonModel.WriteSkeleton(hkx, different));
        CollectionAssert.AreEqual(original, File.ReadAllBytes(hkx));
        CollectionAssert.AreEqual(originalIds, File.ReadAllBytes(sidecar));
        CollectionAssert.AreEquivalent(new[] { hkx, sidecar, xml }, Directory.GetFileSystemEntries(directory));
    });

    [TestMethod]
    public void PublicationFailureCleansTemporaryOutputAndAllowsRetry() => WithScratchDirectory(directory =>
    {
        var model = SkeletonModel.ReadSkeleton(FixturePath);
        string destination = Directory.CreateDirectory(Path.Combine(directory, "existing.hkx")).FullName;
        string marker = Path.Combine(destination, "keep.txt");
        File.WriteAllText(marker, "existing directory");

        var error = Assert.Throws<Exception>(() => SkeletonModel.WriteSkeleton(destination, model));
        Assert.IsTrue(error is IOException or UnauthorizedAccessException, error.ToString());

        Assert.AreEqual("existing directory", File.ReadAllText(marker));
        CollectionAssert.AreEqual(new[] { destination }, Directory.GetFileSystemEntries(directory));
        model.Reset();
        string retry = Path.Combine(directory, "retry.hkx");
        SkeletonModel.WriteSkeleton(retry, model);
        PackFileAssert.AreEqual(Util.ReadXML(FixturePath), Util.ReadHKX(retry), "skeleton retry");
    });

    private static PackFile WithResourceData(PackFile standalone)
    {
        var skeleton = (hkaSkeleton)standalone.Root;
        var animation = new hkaAnimationContainer { m_skeletons = [skeleton] };
        var resources = new hkMemoryResourceContainer
        {
            m_resourceHandles = [new hkMemoryResourceHandle { m_name = "Rig", m_variant = skeleton }]
        };
        var root = new hkRootLevelContainer
        {
            m_namedVariants =
            [
                new() { m_name = "Merged Animation Container", m_className = nameof(hkaAnimationContainer), m_variant = animation },
                new() { m_name = "Resource Data", m_className = nameof(hkMemoryResourceContainer), m_variant = resources }
            ]
        };
        return PackFileFixture.Create(root, standalone.Header);
    }

    private static void WithScratchDirectory(Action<string> test)
    {
        string directory = Directory.CreateDirectory(Path.Combine(AppContext.BaseDirectory, Guid.NewGuid().ToString("N"))).FullName;
        try
        {
            test(directory);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }
}
