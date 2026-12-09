using System.Buffers.Binary;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Xml.Linq;
using HKX3.Tests.Support;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace HKX3.Tests;

[TestClass]
public class ArmatureTests
{
    private const float GameUnitsPerMetre = 69.99125f;
    private static string FixturePath => Path.Combine(AppContext.BaseDirectory, "Fixtures", "skeleton.xml");
    private static BoneTransform Identity => new(Vector3.Zero, Quaternion.Identity, Vector3.One);

    [TestMethod]
    [DataRow(".hkx")]
    [DataRow(".xml")]
    public void AppendPreservesSourceRecordsAndSerializesMetres(string extension) => WithScratchDirectory(directory =>
    {
        var fixture = Util.ReadXML(FixturePath);
        var skeleton = (hkaSkeleton)fixture.Root;
        var pose = skeleton.m_referencePose[1];
        pose.M14 = 5f;
        pose.M34 = BitConverter.Int32BitsToSingle(int.MinValue);
        skeleton.m_referencePose[1] = pose;
        var frame = new hkSimpleLocalFrame { m_name = "Socket", m_transform = Matrix4x4.Identity };
        skeleton.m_localFrames = [new() { m_localFrame = frame, m_boneIndex = 1 }];
        var root = new hkRootLevelContainer
        {
            m_namedVariants =
            [
                Variant("Merged Animation Container", new hkaAnimationContainer { m_skeletons = [skeleton] }),
                Variant("Resource Data", new hkMemoryResourceContainer
                {
                    m_resourceHandles =
                    [
                        new() { m_name = "Rig", m_variant = skeleton },
                        new() { m_name = "Socket", m_variant = frame }
                    ]
                })
            ]
        };
        string source = Path.Combine(directory, "source.hkx");
        byte[] sourceBytes = PackFileFixture.WriteHKX(root, fixture.Header);
        File.WriteAllBytes(source, sourceBytes);

        var model = SkeletonModel.ReadSkeleton(source);
        var armature = model.Armature;
        var originalBones = armature.Bones;
        var originalIdentities = model.GetObjectIdentities();
        Assert.AreEqual("Test rig", armature.Name);
        CollectionAssert.AreEqual(new string?[] { "Weight", null }, armature.FloatSlots.ToArray());
        CollectionAssert.AreEqual(new[] { 0.25f, -0.5f }, armature.ReferenceFloats.ToArray());
        CollectionAssert.AreEqual(new[] { "Base", "Joint" }, originalBones.Select(bone => bone.Name).ToArray());
        Assert.IsNull(originalBones[0].Parent);
        Assert.AreEqual(originalBones[0], originalBones[1].Parent);
        Assert.IsTrue(originalBones[1].LockTranslation);
        Assert.AreEqual(3f / GameUnitsPerMetre, originalBones[1].GetReferenceLocalTransform().TranslationMetres.Z, 1e-6f);

        bool binary = extension == ".hkx";
        byte[] oldClip = WriteBoundClip(armature.Name!, [1, 0], binary);
        AssertClipTargets(oldClip, armature, ["Joint", "Base"], binary);

        var firstPose = BoneTransform.FromAxisAngleDegrees(new Vector3(1f, -2f, 0.5f), Vector3.UnitZ, 90f,
            new Vector3(2f, 3f, 4f));
        var helperResult = armature.AppendBone(new("Helper", originalBones[1], firstPose, false));
        var helper = helperResult.Bone;
        var tip = armature.AppendBone(new("Tip", helper, Identity, true)).Bone;

        Assert.AreEqual(2, originalBones.Count);
        CollectionAssert.AreEqual(originalBones.Append(helper).Append(tip).ToArray(), armature.Bones.ToArray());
        CollectionAssert.AreEqual(new[] { helper }, helperResult.AffectedBones.ToArray());
        Assert.AreSame(originalBones[1], helper.Parent);
        Assert.AreSame(helper, tip.Parent);

        string destination = Path.Combine(directory, "edited" + extension);
        var editedIdentities = model.GetObjectIdentities();
        HkxObjectIdentity[] appendedIdentities =
        [
            new(helper.ObjectId, nameof(hkaBone)),
            new(tip.ObjectId, nameof(hkaBone))
        ];
        CollectionAssert.AreEquivalent(appendedIdentities, editedIdentities.Except(originalIdentities).ToArray());
        Assert.IsTrue(originalIdentities.All(editedIdentities.Contains));
        SkeletonModel.WriteSkeleton(destination, model, writeSidecar: binary);
        CollectionAssert.AreEqual(sourceBytes, File.ReadAllBytes(source));
        if (binary)
        {
            using var originalBinary = new MemoryStream(sourceBytes);
            using var editedBinary = File.OpenRead(destination);
            var originalFrame = BinaryWriterOracle.ReadDefinitionsByOffset(originalBinary)
                .Single(definition => definition.ClassName == nameof(hkSimpleLocalFrame));
            var editedFrame = BinaryWriterOracle.ReadDefinitionsByOffset(editedBinary)
                .Single(definition => definition.ClassName == nameof(hkSimpleLocalFrame));
            Assert.AreNotEqual(originalFrame.Offset, editedFrame.Offset);
        }
        else
        {
            var referencePose = XDocument.Load(destination).Descendants("hkparam")
                .Single(element => (string?)element.Attribute("name") == "referencePose");
            Assert.AreEqual("0 0 5 -0 0 0 0 0", (string?)referencePose.Attribute("wcomponents"));
        }
        var pack = binary ? Util.ReadHKX(destination) : Util.ReadXML(destination);
        var actualRoot = (hkRootLevelContainer)pack.Root;
        var animation = (hkaAnimationContainer)actualRoot.m_namedVariants[0].m_variant!;
        var resources = (hkMemoryResourceContainer)actualRoot.m_namedVariants[1].m_variant!;
        var animationSkeleton = animation.m_skeletons.Single()!;
        var socket = animationSkeleton.m_localFrames.Single();
        Assert.IsNotNull(socket.m_localFrame);
        Assert.AreSame(animationSkeleton, resources.m_resourceHandles[0]?.m_variant);
        Assert.AreSame(expected: socket.m_localFrame, actual: resources.m_resourceHandles[1]?.m_variant);
        Assert.AreEqual(1, socket.m_boneIndex);
        CollectionAssert.AreEqual(new short[] { -1, 0, 1, 2 }, animationSkeleton.m_parentIndices.ToArray());
        CollectionAssert.AreEqual(new[] { "Base", "Joint", "Helper", "Tip" }, animationSkeleton.m_bones.Select(bone => bone.m_name).ToArray());
        CollectionAssert.AreEqual(new[] { false, true, false, true }, animationSkeleton.m_bones.Select(bone => bone.m_lockTranslation).ToArray());
        Assert.AreEqual(4, animationSkeleton.m_referencePose.Count);
        Assert.AreEqual(skeleton.m_referencePose[0], animationSkeleton.m_referencePose[0]);
        Assert.AreEqual(pose, animationSkeleton.m_referencePose[1]);
        Assert.AreEqual(int.MinValue, BitConverter.SingleToInt32Bits(animationSkeleton.m_referencePose[1].M34));
        var serialized = animationSkeleton.m_referencePose[2];
        Assert.AreEqual(GameUnitsPerMetre, serialized.M11, 1e-5f);
        Assert.AreEqual(-2f * GameUnitsPerMetre, serialized.M12, 1e-5f);
        Assert.AreEqual(0.5f * GameUnitsPerMetre, serialized.M13, 1e-5f);
        Assert.AreEqual(0f, serialized.M14);
        Assert.AreEqual(MathF.Sqrt(0.5f), serialized.M23, 1e-6f);
        Assert.AreEqual(MathF.Sqrt(0.5f), serialized.M24, 1e-6f);
        Assert.AreEqual(new Vector4(2f, 3f, 4f, 0f), new Vector4(serialized.M31, serialized.M32, serialized.M33, serialized.M34));
        CollectionAssert.AreEqual(skeleton.m_referenceFloats.ToArray(), animationSkeleton.m_referenceFloats.ToArray());
        CollectionAssert.AreEqual(skeleton.m_floatSlots.ToArray(), animationSkeleton.m_floatSlots.ToArray());

        var reopened = SkeletonModel.ReadSkeleton(destination);
        CollectionAssert.AreEquivalent(editedIdentities.ToArray(), reopened.GetObjectIdentities().ToArray());
        CollectionAssert.AreEqual(originalBones.Append(helper).Append(tip).Select(bone => bone.ObjectId).ToArray(),
            reopened.Armature.Bones.Select(bone => bone.ObjectId).ToArray());
        AssertClipTargets(oldClip, reopened.Armature, ["Joint", "Base"], binary);
        byte[] denseClip = WriteBoundClip(armature.Name!, [0, 1, 2, 3], binary);
        AssertClipTargets(denseClip, reopened.Armature, ["Base", "Joint", "Helper", "Tip"], binary);
        byte[] sparseClip = WriteBoundClip(armature.Name!, [3, 2], binary);
        AssertClipTargets(sparseClip, reopened.Armature, ["Tip", "Helper"], binary);
        GC.KeepAlive(reopened);
        GC.KeepAlive(model);
    });

    [TestMethod]
    public void ImportsBothMapDirectionsAndPreservesUneditedBinary() => WithScratchDirectory(directory =>
    {
        var fixture = Util.ReadXML(FixturePath);
        var animation = (hkaSkeleton)fixture.Root;
        var ragdoll = new hkaSkeleton
        {
            m_name = "Physics rig", m_bones = [new() { m_name = "Physics root" }],
            m_parentIndices = [-1], m_referencePose = [animation.m_referencePose[0]]
        };
        var forward = new hkaSkeletonMapperData { m_skeletonA = animation, m_skeletonB = ragdoll };
        var reverse = new hkaSkeletonMapperData
        {
            m_skeletonA = ragdoll, m_skeletonB = animation, m_unmappedBones = [0], m_keepUnmappedLocal = true
        };
        var forwardOffset = animation.m_referencePose[0];
        forwardOffset.M11 = GameUnitsPerMetre;
        var reverseOffset = animation.m_referencePose[0];
        reverseOffset.M11 = -2f * GameUnitsPerMetre;
        forward.m_extractedMotionMapping = forwardOffset;
        reverse.m_extractedMotionMapping = reverseOffset;
        forward.m_simpleMappings = [new() { m_boneA = 1, m_boneB = 0, m_aFromBTransform = forwardOffset }];
        reverse.m_simpleMappings = [new() { m_boneA = 0, m_boneB = 1, m_aFromBTransform = reverseOffset }];
        var root = new hkRootLevelContainer
        {
            m_namedVariants =
            [
                Variant("Merged Animation Container", new hkaAnimationContainer { m_skeletons = [animation] }),
                Variant("Resource Data", new hkMemoryResourceContainer
                {
                    m_resourceHandles =
                    [
                        new() { m_name = "Ragdoll", m_variant = new hkaRagdollInstance { m_skeleton = ragdoll, m_boneToRigidBodyMap = [-1] } },
                        new() { m_name = "Mapper", m_variant = new hkaSkeletonMapper { m_mapping = reverse } },
                        new() { m_name = "Mapper", m_variant = new hkaSkeletonMapper { m_mapping = forward } }
                    ]
                })
            ]
        };
        byte[] original = PackFileFixture.WriteHKX(root, fixture.Header);
        string path = Path.Combine(directory, "mapped.hkx");
        File.WriteAllBytes(path, original);

        var model = SkeletonModel.ReadSkeleton(path);
        var armature = model.Armature;
        var animationToRagdoll = armature.AnimationToRagdoll;
        var ragdollToAnimation = armature.RagdollToAnimation;
        Assert.IsNotNull(animationToRagdoll);
        Assert.IsNotNull(ragdollToAnimation);
        Assert.AreNotEqual(animationToRagdoll, ragdollToAnimation);
        Assert.AreEqual(1f, animationToRagdoll.SimpleOffsets.Single().TranslationMetres.X, 1e-6f);
        Assert.AreEqual(-2f, ragdollToAnimation.SimpleOffsets.Single().TranslationMetres.X, 1e-6f);
        Assert.AreEqual(-2f, ragdollToAnimation.ExtractedMotionMapping.TranslationMetres.X, 1e-6f);
        Assert.AreEqual(0, animationToRagdoll.UnmappedBoneCount);
        Assert.AreEqual(1, ragdollToAnimation.UnmappedBoneCount);
        Assert.IsTrue(ragdollToAnimation.KeepUnmappedLocal);
        var bones = armature.Bones;
        Assert.ThrowsExactly<NotSupportedException>(() => SetPose(armature, bones[1], Identity));
        CollectionAssert.AreEqual(bones.ToArray(), armature.Bones.ToArray());

        SkeletonModel.WriteSkeleton(path, model);
        CollectionAssert.AreEqual(original, File.ReadAllBytes(path));
    });

    [TestMethod]
    public void LocalPoseEditLeavesAnUnmappedRagdollUntouched() => WithScratchDirectory(directory =>
    {
        var fixture = Util.ReadXML(FixturePath);
        var animation = (hkaSkeleton)fixture.Root;
        var ragdoll = new hkaSkeleton
        {
            m_name = "Physics rig", m_bones = [new() { m_name = "Physics root" }],
            m_parentIndices = [-1], m_referencePose = [animation.m_referencePose[0]]
        };
        var root = new hkRootLevelContainer
        {
            m_namedVariants =
            [
                Variant("Animation", new hkaAnimationContainer { m_skeletons = [animation] }),
                Variant("Ragdoll", new hkaRagdollInstance { m_skeleton = ragdoll, m_boneToRigidBodyMap = [-1] })
            ]
        };
        string input = Path.Combine(directory, "source.hkx");
        File.WriteAllBytes(input, PackFileFixture.WriteHKX(root, fixture.Header));
        var model = SkeletonModel.ReadSkeleton(input);
        var armature = model.Armature;
        var joint = armature.Bones[1];
        SetPose(armature, joint, Identity with { TranslationMetres = Vector3.UnitZ });
        Assert.ThrowsExactly<NotSupportedException>(() => AppendOne(armature, joint, "Helper"));

        string destination = Path.Combine(directory, "edited.hkx");
        SkeletonModel.WriteSkeleton(destination, model);
        var written = (hkRootLevelContainer)Util.ReadHKX(destination).Root;
        var writtenAnimation = (hkaAnimationContainer)written.m_namedVariants[0].m_variant!;
        var writtenRagdoll = (hkaRagdollInstance)written.m_namedVariants[1].m_variant!;
        Assert.AreEqual(GameUnitsPerMetre, writtenAnimation.m_skeletons.Single()!.m_referencePose[1].M13, 1e-5f);
        CollectionAssert.AreEqual(ragdoll.m_referencePose.ToArray(), writtenRagdoll.m_skeleton!.m_referencePose.ToArray());
    });

    [TestMethod]
    public void CommitAndSuccessfulWriteAdvanceRestorePointAndKeepSurvivingHandles() => WithScratchDirectory(directory =>
    {
        var model = SkeletonModel.ReadSkeleton(FixturePath);
        var armature = model.Armature;
        var joint = armature.Bones[1];
        var originalPose = joint.GetReferenceLocalTransform();
        const float editedMetres = 7.41f;
        var firstPose = Identity with { TranslationMetres = new Vector3(editedMetres, 0f, 0f) };
        // The HKX float stores 518.6351318359375 game units, which decodes one float below 7.41f metres.
        var restoredPose = Identity with { TranslationMetres = new Vector3(MathF.BitDecrement(editedMetres), 0f, 0f) };
        SetPose(armature, joint, firstPose);
        model.Reset();
        Assert.AreEqual(originalPose, joint.GetReferenceLocalTransform());

        var committed = AppendOne(armature, joint, "Committed");
        var edit = armature.SetReferencePose(new(joint, firstPose), ReferencePosePropagation.LocalOnly);
        CollectionAssert.AreEqual(new[] { joint }, edit.AffectedBones.ToArray());
        model.Commit();

        var secondPose = Identity with { TranslationMetres = Vector3.UnitY };
        SetPose(armature, joint, secondPose);
        var discarded = AppendOne(armature, committed, "Discarded");
        model.Restore();
        Assert.AreEqual(restoredPose, joint.GetReferenceLocalTransform());
        Assert.AreSame(joint, armature.Bones[1]);
        Assert.AreSame(committed, armature.Bones[2]);
        Assert.ThrowsExactly<InvalidOperationException>(() => discarded.GetReferenceLocalTransform());

        var written = AppendOne(armature, committed, "Written");
        Assert.AreNotEqual(discarded, written);
        SetPose(armature, joint, secondPose);
        string destination = Path.Combine(directory, "written.xml");
        SkeletonModel.WriteSkeleton(destination, model);
        SetPose(armature, joint, Identity);
        model.Restore();
        Assert.AreEqual(secondPose, joint.GetReferenceLocalTransform());
        Assert.AreEqual(written, armature.Bones[3]);
        var reopened = SkeletonModel.ReadSkeleton(destination);
        Assert.AreEqual(secondPose, reopened.Armature.Bones[1].GetReferenceLocalTransform());
        Assert.AreEqual("Written", reopened.Armature.Bones[3].Name);
        GC.KeepAlive(reopened);
        GC.KeepAlive(model);
    });

    [TestMethod]
    public void RestoreDiscardsEarlierChangesAfterAnInvalidOperation()
    {
        var model = SkeletonModel.ReadSkeleton(FixturePath);
        var foreignModel = SkeletonModel.ReadSkeleton(FixturePath);
        var armature = model.Armature;
        var original = armature.Bones;
        var joint = original[1];
        var originalPose = joint.GetReferenceLocalTransform();
        model.Commit();

        var pending = armature.AppendBone(new("Pending", null, Identity, false)).Bone;
        var child = AppendOne(armature, pending, "Child");
        var editedPose = Identity with { TranslationMetres = Vector3.UnitY };
        SetPose(armature, joint, editedPose);
        Assert.ThrowsExactly<ArgumentException>(() => AppendOne(armature, foreignModel.Armature.Bones[1], "Foreign"));
        Assert.Throws<ArgumentException>(() => SetPose(armature, joint, Identity with { Rotation = default }));
        CollectionAssert.AreEqual(original.Append(pending).Append(child).ToArray(), armature.Bones.ToArray());
        Assert.IsNull(pending.Parent);
        Assert.AreSame(pending, child.Parent);
        Assert.AreEqual(editedPose, joint.GetReferenceLocalTransform());

        model.Restore();
        Assert.AreSame(joint, armature.Bones[1]);
        Assert.AreEqual(originalPose, joint.GetReferenceLocalTransform());
        Assert.ThrowsExactly<InvalidOperationException>(() => AppendOne(armature, pending, "After restore"));
        Assert.ThrowsExactly<InvalidOperationException>(() => SetPose(armature, child, Identity));
        CollectionAssert.AreEqual(original.ToArray(), armature.Bones.ToArray());
        GC.KeepAlive(foreignModel);
        GC.KeepAlive(model);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void BinaryGrowthRebasesSubsequentPoseEditsAndPreservesOriginalBoolean(bool writeSidecar) => WithScratchDirectory(directory =>
    {
        var fixture = Util.ReadXML(FixturePath);
        byte[] bytes = PackFileFixture.WriteHKX(fixture.Root, fixture.Header);
        int lockByte = ReadSecondBoneLockOffset(bytes);
        Assert.AreEqual((byte)1, bytes[lockByte]);
        bytes[lockByte] = 0xFE;

        string path = Path.Combine(directory, "original.hkx");
        string sidecar = path + ".ids.json";
        File.WriteAllBytes(path, bytes);
        if (writeSidecar)
            Util.WriteHKXIdSidecar(path, sidecar);
        var model = SkeletonModel.ReadSkeleton(path);
        var armature = model.Armature;
        var parent = armature.Bones[1];
        const int referencePoseSlot = 56;
        const int qsTransformLength = 48;

        // Crossing each eight-index boundary grows the padded parent array before the bone records.
        foreach (int boneCount in new[] { 9, 17 })
        {
            int originalCount = armature.Bones.Count;
            for (int index = originalCount; index < boneCount; index++)
                AppendOne(armature, parent, $"Extra {index}");
            var appended = armature.Bones[^1];
            float parentTranslationY = boneCount == 9 ? 1f : 2f;
            SetPose(armature, parent, Identity with { TranslationMetres = Vector3.UnitY * parentTranslationY });
            model.Commit();
            Assert.AreEqual(PackFileLayoutChange.AddsOrGrowsData, model.ClassifyBinaryLayout());
            SkeletonModel.WriteSkeleton(path, model, writeSidecar);
            Assert.AreEqual(PackFileLayoutChange.FitsExistingStorage, model.ClassifyBinaryLayout());
            Assert.AreSame(parent, armature.Bones[1]);
            Assert.AreSame(appended, armature.Bones[^1]);

            byte[] emitted = File.ReadAllBytes(path);
            int movedLockByte = ReadSecondBoneLockOffset(emitted);
            Assert.AreNotEqual(lockByte, movedLockByte);
            Assert.AreEqual((byte)0xFE, emitted[movedLockByte]);
            lockByte = movedLockByte;
            int referencePose = ReadRootAllocationOffset(emitted, referencePoseSlot);
            int parentTranslationYOffset = referencePose + qsTransformLength + sizeof(float);
            Assert.AreEqual(parentTranslationY * GameUnitsPerMetre,
                BinaryPrimitives.ReadSingleLittleEndian(emitted.AsSpan(parentTranslationYOffset)));

            byte[]? emittedSidecar = writeSidecar ? File.ReadAllBytes(sidecar) : null;
            SkeletonModel.WriteSkeleton(path, model, writeSidecar);
            CollectionAssert.AreEqual(emitted, File.ReadAllBytes(path));
            if (emittedSidecar is not null)
                CollectionAssert.AreEqual(emittedSidecar, File.ReadAllBytes(sidecar));

            // Patch the last bone's X translation in the actual emitted QS transform array.
            int translationX = referencePose + (boneCount - 1) * qsTransformLength;
            Assert.AreEqual(0f, BinaryPrimitives.ReadSingleLittleEndian(emitted.AsSpan(translationX)));
            BinaryPrimitives.WriteSingleLittleEndian(emitted.AsSpan(translationX), GameUnitsPerMetre);
            SetPose(armature, appended, Identity with { TranslationMetres = Vector3.UnitX });
            Assert.AreEqual(PackFileLayoutChange.FitsExistingStorage, model.ClassifyBinaryLayout());
            SkeletonModel.WriteSkeleton(path, model, writeSidecar);
            CollectionAssert.AreEqual(emitted, File.ReadAllBytes(path));
            Assert.AreSame(appended, armature.Bones[^1]);

            var reopened = SkeletonModel.ReadSkeleton(path);
            Assert.AreEqual(PackFileLayoutChange.FitsExistingStorage, reopened.ClassifyBinaryLayout());
            Assert.HasCount(boneCount, reopened.Armature.Bones);
            Assert.IsTrue(reopened.Armature.Bones[1].LockTranslation);
            Assert.AreSame(reopened.Armature.Bones[1], reopened.Armature.Bones[^1].Parent);
            Assert.AreEqual($"Extra {boneCount - 1}", reopened.Armature.Bones[^1].Name);
            Assert.AreEqual(Vector3.UnitX, reopened.Armature.Bones[^1].GetReferenceLocalTransform().TranslationMetres);
            if (writeSidecar)
                CollectionAssert.AreEquivalent(model.GetObjectIdentities().ToArray(), reopened.GetObjectIdentities().ToArray());
            GC.KeepAlive(reopened);
        }

        CollectionAssert.AreEquivalent(writeSidecar ? new[] { path, sidecar } : new[] { path },
            Directory.GetFileSystemEntries(directory));

        static int ReadSecondBoneLockOffset(byte[] snapshot) =>
            ReadRootAllocationOffset(snapshot, source: 40) + 16 + 8;
    });

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void BinaryStagingFailurePreservesPublishedFilesAndPendingPose(bool writeSidecar) => WithScratchDirectory(directory =>
    {
        var fixture = Util.ReadXML(FixturePath);
        string published = Path.Combine(directory, "published.hkx");
        string sidecar = published + ".ids.json";
        byte[] publishedBytes = PackFileFixture.WriteHKX(fixture.Root, fixture.Header);
        File.WriteAllBytes(published, publishedBytes);
        Util.WriteHKXIdSidecar(published, sidecar);
        byte[] publishedSidecar = File.ReadAllBytes(sidecar);

        string xml = Path.Combine(directory, "edited.xml");
        SkeletonModel.WriteSkeleton(xml, SkeletonModel.ReadSkeleton(published));
        var document = XDocument.Load(xml);
        var skeleton = document.Descendants("hkobject")
            .Single(record => (string?)record.Attribute("class") == nameof(hkaSkeleton));
        skeleton.Elements("hkparam").Single(field => (string?)field.Attribute("name") == "name").Value = "Rig \u00E9";
        document.Save(xml);

        var model = SkeletonModel.ReadSkeleton(xml);
        string persistedHash = model.PersistedSnapshotSha256;
        var armature = model.Armature;
        var joint = armature.Bones[1];
        var originalPose = joint.GetReferenceLocalTransform();
        var pendingPose = Identity with { TranslationMetres = Vector3.UnitX };
        SetPose(armature, joint, pendingPose);

        // The ordinary XML reader accepts this name, but binary string encoding rejects it.
        var error = Assert.ThrowsExactly<InvalidDataException>(() => SkeletonModel.WriteSkeleton(published, model, writeSidecar));

        StringAssert.Contains(error.Message, "Cannot write U+00E9");
        Assert.AreEqual(persistedHash, model.PersistedSnapshotSha256);
        CollectionAssert.AreEqual(publishedBytes, File.ReadAllBytes(published));
        CollectionAssert.AreEqual(publishedSidecar, File.ReadAllBytes(sidecar));
        CollectionAssert.AreEquivalent(new[] { published, sidecar, xml }, Directory.GetFileSystemEntries(directory));
        Assert.AreEqual(pendingPose, joint.GetReferenceLocalTransform());

        model.Restore();
        Assert.AreSame(joint, armature.Bones[1]);
        Assert.AreEqual(originalPose, joint.GetReferenceLocalTransform());
        GC.KeepAlive(model);
    });

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void FailedBinaryPublicationKeepsTheLastPublishedLayoutAndPendingGrowth(bool writeSidecar) => WithScratchDirectory(directory =>
    {
        var model = SkeletonModel.ReadSkeleton(FixturePath);
        Assert.AreEqual(PackFileLayoutChange.Unknown, model.ClassifyBinaryLayout());

        string published = Path.Combine(directory, "published.hkx");
        SkeletonModel.WriteSkeleton(published, model, writeSidecar);
        Assert.AreEqual(PackFileLayoutChange.FitsExistingStorage, model.ClassifyBinaryLayout());
        byte[] publishedBytes = File.ReadAllBytes(published);
        byte[]? publishedSidecar = writeSidecar ? File.ReadAllBytes(published + ".ids.json") : null;
        var armature = model.Armature;
        var parent = armature.Bones[1];
        var pending = AppendOne(armature, parent, "Pending");
        var pendingIds = model.GetObjectIdentities().ToArray();

        string blocked = Directory.CreateDirectory(Path.Combine(directory, "blocked.hkx")).FullName;
        string marker = Path.Combine(blocked, "keep.txt");
        File.WriteAllText(marker, "blocked output");
        if (publishedSidecar is not null)
            File.WriteAllBytes(blocked + ".ids.json", publishedSidecar);

        var error = Assert.Throws<Exception>(() => SkeletonModel.WriteSkeleton(blocked, model, writeSidecar));
        Assert.IsTrue(error is IOException or UnauthorizedAccessException, error.ToString());
        Assert.AreEqual("blocked output", File.ReadAllText(marker));
        CollectionAssert.AreEqual(publishedBytes, File.ReadAllBytes(published));
        if (publishedSidecar is not null)
        {
            CollectionAssert.AreEqual(publishedSidecar, File.ReadAllBytes(published + ".ids.json"));
            CollectionAssert.AreEqual(publishedSidecar, File.ReadAllBytes(blocked + ".ids.json"));
        }
        Assert.AreEqual(PackFileLayoutChange.AddsOrGrowsData, model.ClassifyBinaryLayout());
        CollectionAssert.AreEquivalent(pendingIds, model.GetObjectIdentities().ToArray());
        Assert.AreSame(pending, armature.Bones[^1]);

        model.Restore();
        Assert.AreEqual(PackFileLayoutChange.FitsExistingStorage, model.ClassifyBinaryLayout());
        Assert.HasCount(2, armature.Bones);
        Assert.AreSame(parent, armature.Bones[^1]);
        Assert.ThrowsExactly<InvalidOperationException>(() => _ = pending.ObjectId);
    });

    [TestMethod]
    public void RetainedHandlesAndEditResultsDoNotOwnTheModel()
    {
        var (root, armature, bones, append, edit) = GetWeakModelAndHandles();
        GC.Collect();
        Assert.IsFalse(root.TryGetTarget(out _));
        Assert.ThrowsExactly<InvalidOperationException>(() => _ = armature.Bones);
        Assert.ThrowsExactly<InvalidOperationException>(() => bones[1].GetReferenceLocalTransform());
        Assert.ThrowsExactly<InvalidOperationException>(() => append.Bone.GetReferenceLocalTransform());
        Assert.ThrowsExactly<InvalidOperationException>(() => edit.AffectedBones[0].GetReferenceLocalTransform());
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static (WeakReference<SkeletonModel>, Armature, IReadOnlyList<Bone>, BoneAppendResult, SkeletonEditResult)
        GetWeakModelAndHandles()
    {
        var model = SkeletonModel.ReadSkeleton(FixturePath);
        var armature = model.Armature;
        var bones = armature.Bones;
        var append = armature.AppendBone(new("Helper", bones[1], Identity, false));
        var edit = armature.SetReferencePose(new(bones[1], Identity), ReferencePosePropagation.LocalOnly);
        return (new(model), armature, bones, append, edit);
    }

    private static Bone AppendOne(Armature armature, Bone parent, string name) =>
        armature.AppendBone(new(name, parent, Identity, false)).Bone;

    private static void SetPose(Armature armature, Bone bone, BoneTransform pose) =>
        armature.SetReferencePose(new(bone, pose), ReferencePosePropagation.LocalOnly);

    private static int ReadRootAllocationOffset(byte[] snapshot, int source)
    {
        const int dataSectionHeader = 0x40 + 2 * 0x30;
        int dataStart = ReadInt32(dataSectionHeader + 0x14);
        int localStart = dataStart + ReadInt32(dataSectionHeader + 0x18);
        int localEnd = dataStart + ReadInt32(dataSectionHeader + 0x1C);
        int fixup = Enumerable.Range(0, (localEnd - localStart) / 8)
            .Select(index => localStart + index * 8).Single(offset => ReadInt32(offset) == source);
        return dataStart + ReadInt32(fixup + 4);

        int ReadInt32(int offset) => BinaryPrimitives.ReadInt32LittleEndian(snapshot.AsSpan(offset));
    }

    private static hkRootLevelContainerNamedVariant Variant(string name, hkReferencedObject value) =>
        new() { m_name = name, m_className = value.GetType().Name, m_variant = value };

    private static byte[] WriteBoundClip(string skeletonName, short[] trackToBone, bool binary)
    {
        var transforms = new List<Matrix4x4>();
        for (int frame = 0; frame < 2; frame++)
        {
            for (int track = 0; track < trackToBone.Length; track++)
                transforms.Add(new Matrix4x4(frame * (track + 1), 0f, 0f, 0f,
                    0f, 0f, 0f, 1f, 1f, 1f, 1f, 0f, 0f, 0f, 0f, 0f));
        }
        var clip = new hkaInterleavedUncompressedAnimation
        {
            m_type = (int)AnimationType.HK_INTERLEAVED_ANIMATION,
            m_duration = 1f / 30f,
            m_transforms = transforms,
            m_numberOfTransformTracks = trackToBone.Length
        };
        var clips = new hkaAnimationContainer
        {
            m_animations = [clip],
            m_bindings = [new() { m_animation = clip, m_originalSkeletonName = skeletonName,
                m_transformTrackToBoneIndices = trackToBone }]
        };
        var pack = PackFileFixture.Create(clips, HKXHeader.SkyrimSE());
        using var stream = new MemoryStream();
        if (binary)
            Util.WriteHKX(pack, stream);
        else
            Util.WriteXML(pack, stream);
        return stream.ToArray();
    }

    private static void AssertClipTargets(byte[] bytes, Armature armature, string[] expectedNames, bool binary)
    {
        using var stream = new MemoryStream(bytes);
        var pack = binary ? Util.ReadHKX(stream) : Util.ReadXML(stream);
        var clips = (hkaAnimationContainer)pack.Root;
        var binding = clips.m_bindings.Single()!;
        var clip = (hkaInterleavedUncompressedAnimation)clips.m_animations.Single()!;
        Assert.AreSame(clip, binding.m_animation);
        Assert.AreEqual(armature.Name, binding.m_originalSkeletonName);
        Assert.AreEqual(expectedNames.Length, clip.m_numberOfTransformTracks);
        Assert.HasCount(expectedNames.Length * 2, clip.m_transforms);
        var bones = armature.Bones;
        CollectionAssert.AreEqual(expectedNames, binding.m_transformTrackToBoneIndices.Select(index => bones[index].Name).ToArray());
        CollectionAssert.AreEqual(Enumerable.Range(1, expectedNames.Length).Select(track => (float)track).ToArray(),
            clip.m_transforms.Skip(expectedNames.Length).Select(transform => transform.M11).ToArray());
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
