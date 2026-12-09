using HKX3.Tests.Support;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Numerics;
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
    [DataRow(".xml", false)]
    [DataRow(".hkx", false)]
    [DataRow(".hkx", true)]
    public void ReadsAllObjectIdentitiesIncludingAnonymousInlineAndDisconnectedRecords(string extension, bool withSidecar) =>
        WithScratchDirectory(directory =>
    {
        const string firstBoneId = "urn:uuid:8c8c6401-0db0-4173-923a-e6f655690b2c";
        const string frameId = "urn:uuid:44fa88e8-bcae-4a0d-b6f6-f7e58a66e442";
        var document = XDocument.Load(FixturePath);
        var section = document.Root!.Element("hksection")!;
        var skeleton = section.Element("hkobject")!;
        string rootId = (string)skeleton.Attribute("name")!;
        var bones = skeleton.Elements("hkparam").Single(field => (string?)field.Attribute("name") == "bones")
            .Elements("hkobject").ToArray();
        bones[1].ReplaceWith(new XElement(bones[0]));
        bones[0].SetAttributeValue("name", firstBoneId);
        section.Add(new XElement("hkobject", new XAttribute("name", frameId),
            new XAttribute("class", nameof(hkSimpleLocalFrame)), new XElement("hkparam", new XAttribute("name", "name"), "Orphan")));
        string source = Path.Combine(directory, "source.xml");
        document.Save(source);

        string input = Path.Combine(directory, "source" + extension);
        if (extension == ".hkx")
        {
            var pack = Util.ReadXML(source);
            using var output = File.Create(input);
            if (withSidecar)
            {
                using var sidecar = File.Create(input + ".ids.json");
                Util.WriteHKX(pack, output, sidecar);
            }
            else
            {
                Util.WriteHKX(pack, output);
            }
        }

        var model = SkeletonModel.ReadSkeleton(input);
        var inventory = model.GetObjectIdentities();
        var armature = model.Armature;
        CollectionAssert.AreEquivalent(new[] { nameof(hkaSkeleton), nameof(hkaBone), nameof(hkaBone), nameof(hkSimpleLocalFrame) },
            inventory.Select(item => item.TypeName).ToArray());
        var ids = inventory.Select(item =>
        {
            StringAssert.StartsWith(item.ObjectId, "urn:uuid:");
            return Guid.ParseExact(item.ObjectId["urn:uuid:".Length..], "D");
        }).ToHashSet();
        Assert.HasCount(4, ids);
        Assert.AreEqual(model.RootObjectId, armature.ObjectId);
        Assert.AreEqual(armature.Bones[0].Name, armature.Bones[1].Name);
        Assert.AreNotEqual(armature.Bones[0].ObjectId, armature.Bones[1].ObjectId);
        foreach (var bone in armature.Bones)
            CollectionAssert.Contains(inventory.ToArray(), new HkxObjectIdentity(bone.ObjectId, nameof(hkaBone)));

        if (extension == ".xml" || withSidecar)
        {
            Assert.AreEqual(rootId, model.RootObjectId);
            Assert.AreEqual(firstBoneId, armature.Bones[0].ObjectId);
            Assert.AreEqual(frameId, inventory.Single(item => item.TypeName == nameof(hkSimpleLocalFrame)).ObjectId);
        }
        else
        {
            var reread = SkeletonModel.ReadSkeleton(input);
            Assert.IsFalse(ids.Overlaps(reread.GetObjectIdentities().Select(item => Guid.Parse(item.ObjectId["urn:uuid:".Length..]))));
        }

        string saved = Path.Combine(directory, "saved.xml");
        SkeletonModel.WriteSkeleton(saved, model);
        CollectionAssert.AreEquivalent(inventory.Select(item => item.ObjectId).ToArray(),
            XDocument.Load(saved).Descendants("hkobject").Select(item => (string?)item.Attribute("name")).ToArray());
        CollectionAssert.AreEquivalent(inventory.ToArray(), SkeletonModel.ReadSkeleton(saved).GetObjectIdentities().ToArray());
    });

    [TestMethod]
    public void PendingBoneIdsSurviveCommitFailedSaveAndRetryAndDiscardedHandlesStayStale() => WithScratchDirectory(directory =>
    {
        var model = SkeletonModel.ReadSkeleton(FixturePath);
        var armature = model.Armature;
        var original = model.GetObjectIdentities();
        var helperDefinition = new BoneDefinition("Helper", armature.Bones[0], new(Vector3.Zero, Quaternion.Identity, Vector3.One), false);
        var helper = armature.AppendBone(helperDefinition).Bone;
        var withHelper = model.GetObjectIdentities();
        var helperIdentity = withHelper.Except(original).Single();
        Assert.AreEqual(new HkxObjectIdentity(helper.ObjectId, nameof(hkaBone)), helperIdentity);
        Assert.HasCount(3, original);
        Assert.HasCount(4, withHelper);

        model.Commit();
        model.Restore();
        Assert.AreSame(helper, armature.Bones[^1]);
        Assert.AreEqual(helperIdentity.ObjectId, helper.ObjectId);
        CollectionAssert.AreEquivalent(withHelper.ToArray(), model.GetObjectIdentities().ToArray());

        var second = armature.AppendBone(helperDefinition).Bone;
        string secondId = second.ObjectId;
        Assert.AreNotEqual(helper.ObjectId, secondId);
        var pending = model.GetObjectIdentities().ToArray();
        string destination = Directory.CreateDirectory(Path.Combine(directory, "save.xml")).FullName;
        var error = Assert.Throws<Exception>(() => SkeletonModel.WriteSkeleton(destination, model));
        Assert.IsTrue(error is IOException or UnauthorizedAccessException, error.ToString());
        Assert.AreEqual(secondId, second.ObjectId);
        CollectionAssert.AreEquivalent(pending, model.GetObjectIdentities().ToArray());

        Directory.Delete(destination);
        SkeletonModel.WriteSkeleton(destination, model);
        var saved = SkeletonModel.ReadSkeleton(destination);
        Assert.AreEqual(secondId, saved.Armature.Bones[^1].ObjectId);
        CollectionAssert.AreEquivalent(pending, saved.GetObjectIdentities().ToArray());

        var discarded = armature.AppendBone(helperDefinition).Bone;
        string discardedId = discarded.ObjectId;
        model.Restore();
        Assert.ThrowsExactly<InvalidOperationException>(() => _ = discarded.ObjectId);
        Assert.AreSame(second, armature.Bones[^1]);
        Assert.AreEqual(secondId, second.ObjectId);
        CollectionAssert.AreEquivalent(pending, model.GetObjectIdentities().ToArray());
        Assert.AreNotEqual(discardedId, armature.AppendBone(helperDefinition).Bone.ObjectId);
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
