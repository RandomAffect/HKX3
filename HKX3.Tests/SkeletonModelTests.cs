using HKX3.Tests.Support;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Numerics;
using System.Security.Cryptography;
using System.Text.Json;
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
            File.AppendAllText(input, "\n<!-- Source-only comment. -->\r\n");
        }
        byte[] original = File.ReadAllBytes(input);
        string originalHash = Convert.ToHexStringLower(SHA256.HashData(original));

        var model = SkeletonModel.ReadSkeleton(input);
        Assert.AreEqual(originalHash, model.PersistedSnapshotSha256);
        Assert.IsFalse(File.Exists(input + ".ids.json"));
        model.Reset();
        model.Commit();
        CollectionAssert.AreEqual(original, File.ReadAllBytes(input));
        File.Delete(input);
        model.Reset();
        model.Commit();
        Assert.AreEqual(originalHash, model.PersistedSnapshotSha256);

        string xml = Path.Combine(directory, "written.xMl");
        string hkx = Path.Combine(directory, "written.HkX");
        File.WriteAllText(hkx, "previous destination");
        SkeletonModel.WriteSkeleton(hkx, model);
        Assert.AreEqual(HashFile(hkx), model.PersistedSnapshotSha256);
        SkeletonModel.WriteSkeleton(xml, model);
        Assert.AreEqual(HashFile(xml), model.PersistedSnapshotSha256);
        Assert.AreNotEqual(originalHash, model.PersistedSnapshotSha256);
        var actualXml = Util.ReadXML(xml);
        PackFileAssert.AreEqual(expected, actualXml, "skeleton XML output");
        PackFileAssert.AreEqual(expected, Util.ReadHKX(hkx), "skeleton binary output");
        if (binaryInput)
            CollectionAssert.AreEqual(original, File.ReadAllBytes(hkx));
        else
            Assert.AreEqual(expected.GetObjectId(expected.Root), actualXml.GetObjectId(actualXml.Root));
    });

    [TestMethod]
    public void BinaryReadCreatesSidecarForExactSourceAndReusesItWithoutRewriting() => WithScratchDirectory(directory =>
    {
        string input = Path.Combine(directory, "source.HKX");
        var fixture = WithResourceData(Util.ReadXML(FixturePath));
        byte[] original = PackFileFixture.WriteHKX(fixture.Root, fixture.Header);
        File.WriteAllBytes(input, original);
        DateTime lastWrite = File.GetLastWriteTimeUtc(input);
        string sidecar = input + ".ids.json";

        var imported = SkeletonModel.ReadSkeletonForImport(input);
        Assert.AreEqual(HashFile(input), imported.PersistedSnapshotSha256);
        using (var document = JsonDocument.Parse(File.ReadAllBytes(sidecar)))
        {
            Assert.AreEqual(3, document.RootElement.GetProperty("version").GetInt32());
            Assert.AreEqual(imported.PersistedSnapshotSha256, document.RootElement.GetProperty("hkxSha256").GetString());
        }

        File.AppendAllText(sidecar, "\n");
        byte[] savedSidecar = File.ReadAllBytes(sidecar);
        var reopened = SkeletonModel.ReadSkeleton(input);
        var reimported = SkeletonModel.ReadBinarySkeletonWithSidecar(input);
        Assert.AreEqual(imported.RootObjectId, reopened.RootObjectId);
        Assert.AreEqual(imported.RootObjectId, reimported.RootObjectId);
        CollectionAssert.AreEquivalent(imported.GetObjectIdentities().ToArray(), reopened.GetObjectIdentities().ToArray());
        CollectionAssert.AreEquivalent(imported.GetObjectIdentities().ToArray(), reimported.GetObjectIdentities().ToArray());
        CollectionAssert.AreEqual(original, File.ReadAllBytes(input));
        Assert.AreEqual(lastWrite, File.GetLastWriteTimeUtc(input));
        CollectionAssert.AreEqual(savedSidecar, File.ReadAllBytes(sidecar));
        CollectionAssert.AreEquivalent(new[] { input, sidecar }, Directory.GetFileSystemEntries(directory));
    });

    [TestMethod]
    public void BinaryImportReportsRequiredSidecarWhenSourceDirectoryIsReadOnly() => WithScratchDirectory(directory =>
    {
        if (OperatingSystem.IsWindows())
        {
            Assert.Inconclusive("This test uses Unix directory permissions.");
            return;
        }

        string input = Path.Combine(directory, "source.hkx");
        var fixture = Util.ReadXML(FixturePath);
        byte[] original = PackFileFixture.WriteHKX(fixture.Root, fixture.Header);
        File.WriteAllBytes(input, original);
        UnixFileMode originalMode = File.GetUnixFileMode(directory);
        const UnixFileMode writePermissions = UnixFileMode.UserWrite | UnixFileMode.GroupWrite | UnixFileMode.OtherWrite;
        File.SetUnixFileMode(directory, originalMode & ~writePermissions);
        try
        {
            if (CanCreateFileInDirectory(directory))
                Assert.Inconclusive("The current account can write even with the directory's write permissions removed.");

            var error = Assert.ThrowsExactly<UnauthorizedAccessException>(() => SkeletonModel.ReadSkeletonForImport(input));

            Assert.IsInstanceOfType<UnauthorizedAccessException>(error.InnerException);
            StringAssert.Contains(error.Message, "UUID sidecar");
            StringAssert.Contains(error.Message, input + ".ids.json");
            StringAssert.Contains(error.Message, "writable");
            CollectionAssert.AreEqual(original, File.ReadAllBytes(input));
            CollectionAssert.AreEqual(new[] { input }, Directory.GetFileSystemEntries(directory));
        }
        finally
        {
            File.SetUnixFileMode(directory, originalMode);
        }

        static bool CanCreateFileInDirectory(string path)
        {
            try
            {
                using var probe = new FileStream(Path.Combine(path, "permission-probe"), FileMode.CreateNew,
                    FileAccess.Write, FileShare.None, bufferSize: 1, FileOptions.DeleteOnClose);
                return true;
            }
            catch (UnauthorizedAccessException)
            {
                return false;
            }
        }
    });

    [TestMethod]
    public void ImportReadsXmlByContentAndPreservesExactDigestAndUuidSpelling() => WithScratchDirectory(directory =>
    {
        string input = Path.Combine(directory, "source.hkx");
        var document = XDocument.Load(FixturePath);
        var root = document.Root!.Descendants("hkobject").First();
        string rootId = root.Attribute("name")!.Value.ToUpperInvariant();
        root.SetAttributeValue("name", rootId);
        var firstBone = root.Descendants("hkobject").First();
        string firstBoneId = firstBone.Attribute("name")!.Value.ToUpperInvariant();
        firstBone.SetAttributeValue("name", firstBoneId);
        document.Save(input);
        byte[] source = File.ReadAllBytes(input);

        var imported = SkeletonModel.ReadSkeletonForImport(input);

        Assert.AreEqual(Convert.ToHexStringLower(SHA256.HashData(source)), imported.PersistedSnapshotSha256);
        Assert.AreEqual(rootId, imported.RootObjectId);
        Assert.AreEqual(rootId, imported.Armature.ObjectId);
        Assert.AreEqual(firstBoneId, imported.Armature.Bones[0].ObjectId);
        CollectionAssert.AreEqual(source, File.ReadAllBytes(input));
        CollectionAssert.AreEqual(new[] { input }, Directory.GetFileSystemEntries(directory));
    });

    [TestMethod]
    public void ImportRejectsXmlWithoutInlineIdsAndReportsSource() => WithScratchDirectory(directory =>
    {
        string input = Path.Combine(directory, "source.xml");
        var document = XDocument.Load(FixturePath);
        document.Descendants("hkobject").Skip(1).First().Attribute("name")!.Remove();
        document.Save(input);

        var error = Assert.ThrowsExactly<FormatException>(() => SkeletonModel.ReadSkeletonForImport(input));

        StringAssert.Contains(error.Message, input);
        StringAssert.Contains(error.Message, "Missing required object UUID");
        StringAssert.Contains(error.Message, "inline field 'bones' at index 0");
        StringAssert.Contains(error.Message, "hkx-to-xml");
        CollectionAssert.AreEqual(new[] { input }, Directory.GetFileSystemEntries(directory));
    });

    [TestMethod]
    public void ConcurrentBinaryReadsUseOnePersistedSidecar() => WithScratchDirectory(directory =>
    {
        string input = Path.Combine(directory, "source.hkx");
        var fixture = WithResourceData(Util.ReadXML(FixturePath));
        File.WriteAllBytes(input, PackFileFixture.WriteHKX(fixture.Root, fixture.Header));

        var readers = new SkeletonModel[8];
        Parallel.For(0, readers.Length, index => readers[index] = SkeletonModel.ReadBinarySkeletonWithSidecar(input));

        var reopened = SkeletonModel.ReadSkeleton(input);
        foreach (var reader in readers)
        {
            Assert.AreEqual(reopened.RootObjectId, reader.RootObjectId);
            CollectionAssert.AreEquivalent(reopened.GetObjectIdentities().ToArray(), reader.GetObjectIdentities().ToArray());
        }
        CollectionAssert.AreEquivalent(new[] { input, input + ".ids.json" }, Directory.GetFileSystemEntries(directory));
    });

    [TestMethod]
    public void BinaryReadRejectsAndPreservesStaleSidecar() => WithScratchDirectory(directory =>
    {
        string input = Path.Combine(directory, "source.hkx");
        var fixture = Util.ReadXML(FixturePath);
        File.WriteAllBytes(input, PackFileFixture.WriteHKX(fixture.Root, fixture.Header));
        string sidecar = input + ".ids.json";
        const string stale = """{"version":3,"hkxSha256":"0000000000000000000000000000000000000000000000000000000000000000","objects":[]}""";
        File.WriteAllText(sidecar, stale);

        var error = Assert.ThrowsExactly<InvalidDataException>(() => SkeletonModel.ReadBinarySkeletonWithSidecar(input));
        StringAssert.Contains(error.Message, "is stale");
        StringAssert.Contains(error.Message, "SHA-256 does not match");
        Assert.AreEqual(stale, File.ReadAllText(sidecar));
    });

    [TestMethod]
    public void BinaryReadDoesNotPublishSidecarBeforeValidatingReferencePose() => WithScratchDirectory(directory =>
    {
        string input = Path.Combine(directory, "invalid.hkx");
        var fixture = Util.ReadXML(FixturePath);
        var skeleton = (hkaSkeleton)fixture.Root;
        var pose = skeleton.m_referencePose[0];
        pose.M21 = pose.M22 = pose.M23 = pose.M24 = 0;
        skeleton.m_referencePose[0] = pose;
        File.WriteAllBytes(input, PackFileFixture.WriteHKX(fixture.Root, fixture.Header));

        var error = Assert.ThrowsExactly<InvalidDataException>(() => SkeletonModel.ReadBinarySkeletonWithSidecar(input));
        StringAssert.Contains(error.Message, "invalid reference pose");
        CollectionAssert.AreEqual(new[] { input }, Directory.GetFileSystemEntries(directory));
    });

    [TestMethod]
    public void BinaryReadRejectsDisguisedXmlWithoutCreatingSidecar() => WithScratchDirectory(directory =>
    {
        string input = Path.Combine(directory, "source.hkx");
        File.Copy(FixturePath, input);

        var error = Assert.ThrowsExactly<InvalidDataException>(() => SkeletonModel.ReadBinarySkeletonWithSidecar(input));
        StringAssert.Contains(error.Message, "not a binary Skyrim SE HKX packfile");
        CollectionAssert.AreEqual(new[] { input }, Directory.GetFileSystemEntries(directory));
    });

    [TestMethod]
    public void BinaryReadPreservesUnsupportedLegacyTagfileDiagnostic() => WithScratchDirectory(directory =>
    {
        string input = Path.Combine(directory, "source.hkx");
        File.WriteAllBytes(input, [0x1E, 0x0D, 0xB0, 0xCA, 0xCE, 0xFA, 0x11, 0xD0]);

        var error = Assert.ThrowsExactly<HKXUnsupportedFormatException>(() => SkeletonModel.ReadBinarySkeletonWithSidecar(input));
        StringAssert.Contains(error.Message, "Unsupported legacy Havok binary tagfile");
        CollectionAssert.AreEqual(new[] { input }, Directory.GetFileSystemEntries(directory));
    });

    [TestMethod]
    [DataRow(".xml", false)]
    [DataRow(".hkx", false)]
    [DataRow(".hkx", true)]
    public void ReadsAllObjectIdentitiesIncludingInlineAndDisconnectedRecords(string extension, bool withSidecar) =>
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
        bones[1].ReplaceNodes(bones[0].Elements().Select(element => new XElement(element)));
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
        Assert.AreEqual(HashFile(input), model.PersistedSnapshotSha256);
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
        string originalHash = HashFile(FixturePath);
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
        Assert.AreEqual(originalHash, model.PersistedSnapshotSha256);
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
        Assert.AreEqual(originalHash, model.PersistedSnapshotSha256);
        Assert.AreEqual(secondId, second.ObjectId);
        CollectionAssert.AreEquivalent(pending, model.GetObjectIdentities().ToArray());

        Directory.Delete(destination);
        SkeletonModel.WriteSkeleton(destination, model);
        string savedHash = HashFile(destination);
        Assert.AreEqual(savedHash, model.PersistedSnapshotSha256);
        Assert.AreNotEqual(originalHash, savedHash);
        var saved = SkeletonModel.ReadSkeleton(destination);
        Assert.AreEqual(savedHash, saved.PersistedSnapshotSha256);
        Assert.AreEqual(secondId, saved.Armature.Bones[^1].ObjectId);
        CollectionAssert.AreEquivalent(pending, saved.GetObjectIdentities().ToArray());

        var discarded = armature.AppendBone(helperDefinition).Bone;
        string discardedId = discarded.ObjectId;
        model.Restore();
        Assert.AreEqual(savedHash, model.PersistedSnapshotSha256);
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
    [DataRow("absent", false)]
    [DataRow("absent", true)]
    [DataRow("malformed", false)]
    [DataRow("malformed", true)]
    [DataRow("stale", false)]
    [DataRow("stale", true)]
    [DataRow("valid", false)]
    [DataRow("valid", true)]
    public void BinarySaveHandlesExistingSidecarAccordingToRequestedMode(string previous, bool writeSidecar) =>
        WithScratchDirectory(directory =>
    {
        var source = Util.ReadXML(FixturePath);
        string hkx = Path.Combine(directory, "input.HkX");
        string sidecar = hkx + ".ids.json";
        using (var output = File.Create(hkx))
            Util.WriteHKX(source, output);
        if (previous is "valid" or "stale")
            Util.WriteHKXIdSidecar(hkx, sidecar);
        if (previous == "stale")
        {
            ((hkaSkeleton)source.Root).m_name = "Previous rig";
            using var output = File.Create(hkx);
            Util.WriteHKX(source, output);
        }
        if (previous == "malformed")
            File.WriteAllText(sidecar, "{broken JSON");
        byte[]? previousSidecar = previous == "absent" ? null : File.ReadAllBytes(sidecar);

        var model = SkeletonModel.ReadSkeleton(previous is "valid" or "absent" ? hkx : FixturePath);
        var helper = AppendHelper(model);
        string helperId = helper.ObjectId;
        var expected = model.GetObjectIdentities().ToArray();

        if (writeSidecar)
            SkeletonModel.WriteSkeleton(hkx, model, writeSidecar: true);
        else
            SkeletonModel.WriteSkeleton(hkx, model);

        var binary = (hkaSkeleton)Util.ReadHKX(File.ReadAllBytes(hkx)).Root;
        Assert.HasCount(3, binary.m_bones);
        Assert.AreEqual("Helper", binary.m_bones[^1].m_name);
        if (writeSidecar)
        {
            var reopened = SkeletonModel.ReadSkeleton(hkx);
            CollectionAssert.AreEquivalent(expected, reopened.GetObjectIdentities().ToArray());
            Assert.AreEqual(helperId, reopened.Armature.Bones[^1].ObjectId);
        }
        else if (previousSidecar is not null)
        {
            CollectionAssert.AreEqual(previousSidecar, File.ReadAllBytes(sidecar));
            Assert.ThrowsExactly<InvalidDataException>(() => SkeletonModel.ReadSkeleton(hkx));
        }
        else
        {
            Assert.IsFalse(File.Exists(sidecar));
            var reopened = SkeletonModel.ReadSkeleton(hkx).GetObjectIdentities();
            CollectionAssert.AreEquivalent(expected.Select(item => item.TypeName).ToArray(),
                reopened.Select(item => item.TypeName).ToArray());
            Assert.HasCount(expected.Length, reopened.Select(item => item.ObjectId).Distinct().ToArray());
            Assert.IsFalse(expected.Select(item => item.ObjectId).Intersect(reopened.Select(item => item.ObjectId)).Any());
        }

        model.Restore();
        Assert.AreSame(helper, model.Armature.Bones[^1]);
        Assert.AreEqual(helperId, helper.ObjectId);
        CollectionAssert.AreEquivalent(expected, model.GetObjectIdentities().ToArray());
        CollectionAssert.AreEquivalent(writeSidecar || previousSidecar is not null ? new[] { hkx, sidecar } : new[] { hkx },
            Directory.GetFileSystemEntries(directory));
    });

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void BinarySaveHonorsSidecarChoiceWhenTheHkxBytesAreUnchanged(bool writeSidecar) => WithScratchDirectory(directory =>
    {
        var source = WithResourceData(Util.ReadXML(FixturePath));
        string hkx = Path.Combine(directory, "rig.hkx");
        string sidecar = hkx + ".ids.json";
        using (var output = File.Create(hkx))
            Util.WriteHKX(source, output);
        byte[] original = File.ReadAllBytes(hkx);
        var model = SkeletonModel.ReadSkeleton(hkx);
        var modelIds = model.GetObjectIdentities().ToArray();

        Util.WriteHKXIdSidecar(hkx, sidecar);
        byte[] oldSidecar = File.ReadAllBytes(sidecar);
        var oldIds = SkeletonModel.ReadSkeleton(hkx).GetObjectIdentities().ToArray();
        Assert.IsFalse(modelIds.Intersect(oldIds).Any());

        SkeletonModel.WriteSkeleton(hkx, model, writeSidecar);

        CollectionAssert.AreEqual(original, File.ReadAllBytes(hkx));
        if (!writeSidecar)
            CollectionAssert.AreEqual(oldSidecar, File.ReadAllBytes(sidecar));
        var saved = SkeletonModel.ReadSkeleton(hkx);
        CollectionAssert.AreEquivalent(writeSidecar ? modelIds : oldIds, saved.GetObjectIdentities().ToArray());
        Assert.AreEqual(writeSidecar ? model.RootObjectId : oldIds.Single(item => item.TypeName == nameof(hkRootLevelContainer)).ObjectId,
            saved.RootObjectId);
        CollectionAssert.AreEquivalent(modelIds, model.GetObjectIdentities().ToArray());
        CollectionAssert.AreEquivalent(new[] { hkx, sidecar }, Directory.GetFileSystemEntries(directory));
    });

    [TestMethod]
    public void XmlSaveRejectsASidecarRequestBeforeChangingOutput() => WithScratchDirectory(directory =>
    {
        var model = SkeletonModel.ReadSkeleton(FixturePath);
        string destination = Path.Combine(directory, "existing.xml");
        File.WriteAllText(destination, "previous destination");

        var error = Assert.ThrowsExactly<ArgumentException>(
            () => SkeletonModel.WriteSkeleton(destination, model, writeSidecar: true));

        Assert.AreEqual("writeSidecar", error.ParamName);
        Assert.AreEqual("previous destination", File.ReadAllText(destination));
        CollectionAssert.AreEqual(new[] { destination }, Directory.GetFileSystemEntries(directory));
    });

    [TestMethod]
    [DataRow("hard link", false)]
    [DataRow("symbolic link", false)]
    [DataRow("symbolic link", true)]
    public void PairedSaveRejectsAliasedDestinations(string aliasKind, bool sidecarIsAlias) => WithScratchDirectory(directory =>
    {
        var model = SkeletonModel.ReadSkeleton(FixturePath);
        string hkx = Path.Combine(directory, "rig.hkx");
        string sidecar = hkx + ".ids.json";
        string alias = sidecarIsAlias ? sidecar : hkx;
        string original = sidecarIsAlias ? hkx : sidecar;
        File.WriteAllText(original, "previous contents");
        HKXIdSidecarTests.CreateAlias(original, alias, aliasKind);

        Assert.ThrowsExactly<ArgumentException>(() => SkeletonModel.WriteSkeleton(hkx, model, writeSidecar: true));

        Assert.AreEqual("previous contents", File.ReadAllText(hkx));
        Assert.AreEqual("previous contents", File.ReadAllText(sidecar));
        CollectionAssert.AreEquivalent(new[] { hkx, sidecar }, Directory.GetFileSystemEntries(directory));
    });

    [TestMethod]
    [DataRow(false, false)]
    [DataRow(false, true)]
    [DataRow(true, true)]
    public void PairedPublicationFailurePreservesPreviousOutputAndPendingIds(bool sidecarIsBlocked, bool hasPreviousFile) =>
        WithScratchDirectory(directory =>
    {
        var model = SkeletonModel.ReadSkeleton(FixturePath);
        string originalHash = HashFile(FixturePath);
        var originalIds = model.GetObjectIdentities().ToArray();
        var helper = AppendHelper(model);
        string helperId = helper.ObjectId;
        var pendingIds = model.GetObjectIdentities().ToArray();
        string hkx = Path.Combine(directory, "rig.hkx");
        string sidecar = hkx + ".ids.json";
        string blocked = sidecarIsBlocked ? sidecar : hkx;
        string previous = sidecarIsBlocked ? hkx : sidecar;
        Directory.CreateDirectory(blocked);
        string marker = Path.Combine(blocked, "keep.txt");
        File.WriteAllText(marker, "existing directory");
        if (hasPreviousFile)
            File.WriteAllText(previous, "previous contents");

        var error = Assert.Throws<Exception>(() => SkeletonModel.WriteSkeleton(hkx, model, writeSidecar: true));
        Assert.IsTrue(error is IOException or UnauthorizedAccessException, error.ToString());
        Assert.AreEqual(originalHash, model.PersistedSnapshotSha256);
        Assert.AreEqual("existing directory", File.ReadAllText(marker));
        if (hasPreviousFile)
            Assert.AreEqual("previous contents", File.ReadAllText(previous));
        CollectionAssert.AreEquivalent(hasPreviousFile ? new[] { hkx, sidecar } : new[] { blocked },
            Directory.GetFileSystemEntries(directory));
        CollectionAssert.AreEquivalent(pendingIds, model.GetObjectIdentities().ToArray());
        Assert.AreEqual(helperId, helper.ObjectId);

        if (sidecarIsBlocked)
        {
            model.Restore();
            CollectionAssert.AreEquivalent(originalIds, model.GetObjectIdentities().ToArray());
            Assert.ThrowsExactly<InvalidOperationException>(() => _ = helper.ObjectId);
            return;
        }

        Directory.Delete(blocked, recursive: true);
        SkeletonModel.WriteSkeleton(hkx, model, writeSidecar: true);
        string savedHash = HashFile(hkx);
        Assert.AreEqual(savedHash, model.PersistedSnapshotSha256);
        Assert.AreNotEqual(originalHash, savedHash);
        using var publishedSidecar = JsonDocument.Parse(File.ReadAllBytes(sidecar));
        Assert.AreEqual(savedHash, publishedSidecar.RootElement.GetProperty("hkxSha256").GetString());
        var reopened = SkeletonModel.ReadSkeleton(hkx);
        Assert.AreEqual(savedHash, reopened.PersistedSnapshotSha256);
        CollectionAssert.AreEquivalent(pendingIds, reopened.GetObjectIdentities().ToArray());
        Assert.AreEqual(helperId, reopened.Armature.Bones[^1].ObjectId);
        CollectionAssert.AreEquivalent(new[] { hkx, sidecar }, Directory.GetFileSystemEntries(directory));
    });

    [TestMethod]
    public void PublicationFailureCleansTemporaryOutputAndAllowsRetry() => WithScratchDirectory(directory =>
    {
        var model = SkeletonModel.ReadSkeleton(FixturePath);
        string originalHash = HashFile(FixturePath);
        string destination = Directory.CreateDirectory(Path.Combine(directory, "existing.hkx")).FullName;
        string marker = Path.Combine(destination, "keep.txt");
        File.WriteAllText(marker, "existing directory");

        var error = Assert.Throws<Exception>(() => SkeletonModel.WriteSkeleton(destination, model));
        Assert.IsTrue(error is IOException or UnauthorizedAccessException, error.ToString());
        Assert.AreEqual(originalHash, model.PersistedSnapshotSha256);

        Assert.AreEqual("existing directory", File.ReadAllText(marker));
        CollectionAssert.AreEqual(new[] { destination }, Directory.GetFileSystemEntries(directory));
        model.Reset();
        string retry = Path.Combine(directory, "retry.hkx");
        SkeletonModel.WriteSkeleton(retry, model);
        Assert.AreEqual(HashFile(retry), model.PersistedSnapshotSha256);
        PackFileAssert.AreEqual(Util.ReadXML(FixturePath), Util.ReadHKX(retry), "skeleton retry");
    });

    private static Bone AppendHelper(SkeletonModel model) => model.Armature.AppendBone(new BoneDefinition(
        "Helper", model.Armature.Bones[0], new BoneTransform(Vector3.UnitY, Quaternion.Identity, Vector3.One), false)).Bone;

    private static string HashFile(string path) => Convert.ToHexStringLower(SHA256.HashData(File.ReadAllBytes(path)));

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
