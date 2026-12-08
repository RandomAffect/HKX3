using System.Numerics;
using System.Runtime.CompilerServices;
using HKX3.Tests.Support;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace HKX3.Tests;

[TestClass]
public class RagdollTests
{
    private const float GameUnitsPerMetre = 69.99125f;
    private static readonly BoneTransform Identity = new(Vector3.Zero, Quaternion.Identity, Vector3.One);

    [TestMethod]
    [DataRow(".hkx")]
    [DataRow(".xml")]
    public void BindsRagdollLinksAndPersistsOnlyTheReverseMapAppend(string extension) => WithScratchDirectory(directory =>
    {
        var fixture = CreateRig();
        var model = OpenRig(directory, fixture);
        var armature = model.Armature;
        var ragdoll = armature.Ragdoll;
        var forward = armature.AnimationToRagdoll;
        var reverse = armature.RagdollToAnimation;
        Assert.IsNotNull(ragdoll);
        Assert.IsNotNull(forward);
        Assert.IsNotNull(reverse);
        var animationBones = armature.Bones;
        var ragdollBones = ragdoll.Bones;
        var bodies = ragdoll.Bodies;
        var constraints = ragdoll.Constraints;

        CollectionAssert.AreEqual(new[] { "Root", "Joint", "Fork", "Fork End", "Spare" }, ragdollBones.Select(bone => bone.Name).ToArray());
        CollectionAssert.AreEqual(new[] { "Fork body", "Spare body", "Root body" }, bodies.Select(body => body.Name).ToArray());
        CollectionAssert.AreEqual(new[] { "Fork constraint", "Spare constraint" }, constraints.Select(joint => joint.Name).ToArray());
        Assert.IsNull(ragdollBones[0].Parent);
        Assert.AreSame(ragdollBones[2], ragdollBones[3].Parent);
        Assert.IsNull(ragdollBones[1].Body);
        Assert.IsNull(ragdollBones[4].Body);
        Assert.AreSame(bodies[2], ragdollBones[0].Body);
        Assert.AreSame(bodies[2], ragdollBones[3].Body);
        Assert.AreSame(bodies[0], ragdollBones[2].Body);
        Assert.AreEqual(0.5f, ragdollBones[3].GetReferenceLocalTransform().TranslationMetres.X, 1e-6f);

        var placement = bodies[2].GetReferenceModelTransform();
        Assert.AreEqual(3f, placement.TranslationMetres.Z, 1e-6f);
        Assert.AreEqual(1f, Vector3.Transform(Vector3.UnitX, placement.Rotation).Y, 1e-6f);
        var endpoints = constraints[0].Endpoints;
        Assert.AreSame(bodies[2], endpoints.A);
        Assert.AreSame(bodies[0], endpoints.B);
        var frames = constraints[0].GetEndpointFrames();
        Assert.AreEqual(1f, frames.A.TranslationMetres.X, 1e-6f);
        Assert.AreEqual(2f, frames.B.TranslationMetres.Y, 1e-6f);

        var forwardPair = forward.SimpleMappings.Single();
        Assert.AreSame(animationBones[1], forwardPair.Source.AnimationBone);
        Assert.AreSame(ragdollBones[1], forwardPair.Destination.RagdollBone);
        Assert.AreEqual(1f, forwardPair.Offset.TranslationMetres.X, 1e-6f);
        var reversePair = reverse.SimpleMappings.Single();
        Assert.AreSame(ragdollBones[1], reversePair.Source.RagdollBone);
        Assert.AreSame(animationBones[1], reversePair.Destination.AnimationBone);
        Assert.AreEqual(-2f, reversePair.Offset.TranslationMetres.X, 1e-6f);
        var chain = forward.ChainMappings.Single();
        Assert.AreSame(animationBones[2], chain.SourceStart.AnimationBone);
        Assert.AreSame(animationBones[3], chain.SourceEnd.AnimationBone);
        Assert.AreSame(ragdollBones[2], chain.DestinationStart.RagdollBone);
        Assert.AreSame(ragdollBones[3], chain.DestinationEnd.RagdollBone);
        Assert.AreEqual(2f, chain.Offsets.End.TranslationMetres.X, 1e-6f);

        var originalReverseUnmapped = reverse.UnmappedBones;
        var helper = armature.AppendBone(new("Helper", animationBones[1], Identity, false)).Bone;
        Assert.AreEqual(2, originalReverseUnmapped.Count);
        Assert.AreEqual(3, reverse.UnmappedBoneCount);
        Assert.AreSame(helper, reverse.UnmappedBones[^1].AnimationBone);
        Assert.AreSame(ragdollBones[4], forward.UnmappedBones[^1].RagdollBone);
        model.Commit();
        var discarded = armature.AppendBone(new("Pending", helper, Identity, false)).Bone;
        Assert.AreSame(discarded, reverse.UnmappedBones[^1].AnimationBone);
        model.Restore();
        Assert.AreSame(helper, reverse.UnmappedBones[^1].AnimationBone);
        Assert.AreSame(ragdoll, armature.Ragdoll);
        Assert.AreSame(ragdollBones[3], ragdoll.Bones[3]);
        Assert.AreSame(bodies[2], ragdoll.Bodies[2]);
        Assert.AreSame(constraints[0], ragdoll.Constraints[0]);
        Assert.AreSame(reverse, armature.RagdollToAnimation);
        Assert.ThrowsExactly<InvalidOperationException>(() => discarded.GetReferenceLocalTransform());

        var tip = armature.AppendBone(new("Tip", helper, Identity, true)).Bone;
        var destination = Path.Combine(directory, "edited" + extension);
        SkeletonModel.WriteSkeleton(destination, model);
        model.Restore();
        Assert.AreSame(tip, reverse.UnmappedBones[^1].AnimationBone);

        var native = extension == ".hkx" ? Util.ReadHKX(destination) : Util.ReadXML(destination);
        var written = (hkRootLevelContainer)native.Root;
        var savedSkeletons = ((hkaAnimationContainer)written.m_namedVariants[0].m_variant!).m_skeletons;
        var savedAnimation = savedSkeletons[1]!;
        var savedRig = (hkaRagdollInstance)written.m_namedVariants[1].m_variant!;
        var savedReverse = ((hkaSkeletonMapper)written.m_namedVariants[2].m_variant!).m_mapping;
        var savedForward = ((hkaSkeletonMapper)written.m_namedVariants[3].m_variant!).m_mapping;
        var savedSystem = ((hkpPhysicsData)written.m_namedVariants[4].m_variant!).m_systems.Single()!;
        Assert.AreSame(savedAnimation, savedForward.m_skeletonA);
        Assert.AreSame(savedAnimation, savedReverse.m_skeletonB);
        Assert.AreSame(savedRig.m_skeleton, savedSkeletons[0]);
        Assert.AreSame(savedRig.m_skeleton, savedForward.m_skeletonB);
        Assert.AreSame(savedRig.m_skeleton, savedReverse.m_skeletonA);
        Assert.AreEqual("Helper", savedAnimation.m_bones[5].m_name);
        Assert.AreEqual("Tip", savedAnimation.m_bones[6].m_name);
        CollectionAssert.AreEqual(new short[] { -1, 0, 0, 2, 0, 1, 5 }, savedAnimation.m_parentIndices.ToArray());
        CollectionAssert.AreEqual(new short[] { 0, 4 }, savedForward.m_unmappedBones.ToArray());
        CollectionAssert.AreEqual(new short[] { 4, 0, 5, 6 }, savedReverse.m_unmappedBones.ToArray());
        CollectionAssert.AreEqual(fixture.Forward.m_mapping.m_simpleMappings.ToArray(), savedForward.m_simpleMappings.ToArray());
        CollectionAssert.AreEqual(fixture.Reverse.m_mapping.m_simpleMappings.ToArray(), savedReverse.m_simpleMappings.ToArray());
        CollectionAssert.AreEqual(fixture.Forward.m_mapping.m_chainMappings.ToArray(), savedForward.m_chainMappings.ToArray());
        CollectionAssert.AreEqual(fixture.Reverse.m_mapping.m_chainMappings.ToArray(), savedReverse.m_chainMappings.ToArray());
        Assert.IsFalse(savedForward.m_keepUnmappedLocal);
        Assert.IsTrue(savedReverse.m_keepUnmappedLocal);
        Assert.AreEqual(fixture.Rig, savedRig);
        Assert.AreSame(savedRig.m_rigidBodies[2], savedSystem.m_rigidBodies[0]);
        Assert.AreSame(savedRig.m_rigidBodies[0], savedSystem.m_rigidBodies[1]);

        var reopened = SkeletonModel.ReadSkeleton(destination);
        var reopenedUnmapped = reopened.Armature.RagdollToAnimation!.UnmappedBones;
        Assert.AreSame(reopened.Armature.Bones[6], reopenedUnmapped[^1].AnimationBone);
        GC.KeepAlive(reopened);
        GC.KeepAlive(model);
    });

    [TestMethod]
    [DataRow("cycle", "parent")]
    [DataRow("body-map-length", "boneToRigidBodyMap")]
    [DataRow("body-map-slot", "boneToRigidBodyMap")]
    [DataRow("constraint-member", "constraint")]
    [DataRow("simple-map-index", "simpleMappings[0].boneA")]
    [DataRow("chain-map-index", "chainMappings[0].endBoneB")]
    [DataRow("unmapped-index", "unmappedBones[0]")]
    [DataRow("ambiguous-mapper", "ragdoll-to-animation")]
    [DataRow("ambiguous-ragdoll", "ragdoll instance")]
    [DataRow("ambiguous-animation", "more than one animation skeleton")]
    public void RejectsMalformedOrAmbiguousRagdollLinks(string fault, string context) => WithScratchDirectory(directory =>
    {
        var fixture = CreateRig();
        switch (fault)
        {
            case "cycle": fixture.Rig.m_skeleton!.m_parentIndices[0] = 3; break;
            case "body-map-length": fixture.Rig.m_boneToRigidBodyMap = [2]; break;
            case "body-map-slot": fixture.Rig.m_boneToRigidBodyMap[0] = 3; break;
            case "constraint-member": fixture.Rig.m_constraints[0]![0] = CreateBody("Unowned", Matrix4x4.Identity); break;
            case "simple-map-index": fixture.Forward.m_mapping.m_simpleMappings[0].m_boneA = 5; break;
            case "chain-map-index": fixture.Forward.m_mapping.m_chainMappings[0].m_endBoneB = -1; break;
            case "unmapped-index": fixture.Reverse.m_mapping.m_unmappedBones[0] = 5; break;
            case "ambiguous-mapper": fixture.Root.m_namedVariants.Add(Variant(new hkaSkeletonMapper { m_mapping = fixture.Reverse.m_mapping })); break;
            case "ambiguous-ragdoll": fixture.Root.m_namedVariants.Add(Variant(new hkaRagdollInstance { m_skeleton = fixture.Rig.m_skeleton })); break;
            case "ambiguous-animation": fixture.Root.m_namedVariants.Add(Variant(new hkaAnimationContainer { m_skeletons = [new hkaSkeleton()] })); break;
            default: throw new ArgumentOutOfRangeException(nameof(fault));
        }

        var exception = Assert.ThrowsExactly<InvalidDataException>(() => OpenRig(directory, fixture));
        StringAssert.Contains(exception.Message.ToLowerInvariant(), context.ToLowerInvariant());
    });

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void AppendRequiresTheReverseMapperWhenOneDirectionIsMissing(bool reverseOnly) => WithScratchDirectory(directory =>
    {
        var fixture = CreateRig();
        fixture.Root.m_namedVariants.RemoveAt(reverseOnly ? 3 : 2);
        var model = OpenRig(directory, fixture);
        var armature = model.Armature;
        if (!reverseOnly)
        {
            Assert.IsNull(armature.RagdollToAnimation);
            Assert.IsNotNull(armature.AnimationToRagdoll);
            Assert.ThrowsExactly<NotSupportedException>(() => armature.AppendBone(new("Helper", armature.Bones[1], Identity, true)));
            Assert.AreEqual(5, armature.Bones.Count);
            GC.KeepAlive(model);
            return;
        }

        Assert.IsNull(armature.AnimationToRagdoll);
        var reverse = armature.RagdollToAnimation;
        Assert.IsNotNull(reverse);
        var helper = armature.AppendBone(new("Helper", armature.Bones[1], Identity, true)).Bone;
        model.Commit();
        model.Restore();
        Assert.AreSame(helper, reverse.UnmappedBones[^1].AnimationBone);
        GC.KeepAlive(model);
    });

    [TestMethod]
    public void RetainedRagdollHandlesAndMapEntriesDoNotOwnTheModel() => WithScratchDirectory(directory =>
    {
        var (owner, ragdoll, bone, body, constraint, mappedBone) = RetainOnlyHandles(directory);
        GC.Collect();
        Assert.IsFalse(owner.TryGetTarget(out _));
        Assert.ThrowsExactly<InvalidOperationException>(() => _ = ragdoll.Bones);
        Assert.ThrowsExactly<InvalidOperationException>(() => _ = bone.Body);
        Assert.ThrowsExactly<InvalidOperationException>(() => body.GetReferenceModelTransform());
        Assert.ThrowsExactly<InvalidOperationException>(() => _ = constraint.Endpoints);
        Assert.ThrowsExactly<InvalidOperationException>(() => _ = mappedBone.Name);
    });

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static (WeakReference<SkeletonModel>, Ragdoll, RagdollBone, RigidBody, ConstraintInstance, RagdollBone)
        RetainOnlyHandles(string directory)
    {
        var model = OpenRig(directory, CreateRig());
        var ragdoll = model.Armature.Ragdoll!;
        var mappedBone = model.Armature.AnimationToRagdoll!.SimpleMappings.Single().Destination.RagdollBone!;
        return (new(model), ragdoll, ragdoll.Bones[0], ragdoll.Bodies[0], ragdoll.Constraints[0], mappedBone);
    }

    private static SkeletonModel OpenRig(string directory, RigFixture fixture)
    {
        string path = Path.Combine(directory, "source.hkx");
        File.WriteAllBytes(path, PackFileFixture.WriteHKX(fixture.Root, HKXHeader.SkyrimSE()));
        return SkeletonModel.ReadSkeleton(path);
    }

    private static RigFixture CreateRig()
    {
        var animation = CreateSkeleton("Animation", "Base", "Joint", "Chain Start", "Chain End", "Aux");
        var ragdoll = CreateSkeleton("Ragdoll", "Root", "Joint", "Fork", "Fork End", "Spare");
        var rootPlacement = Matrix4x4.CreateRotationZ(MathF.PI / 2f);
        rootPlacement.Translation = new(0f, 0f, 3f * GameUnitsPerMetre);
        var forkBody = CreateBody("Fork body", Matrix4x4.Identity);
        var spareBody = CreateBody("Spare body", Matrix4x4.Identity);
        var rootBody = CreateBody("Root body", rootPlacement);
        var rig = new hkaRagdollInstance
        {
            m_skeleton = ragdoll,
            m_rigidBodies = [forkBody, spareBody, rootBody],
            m_boneToRigidBodyMap = [2, -1, 0, 2, -1],
            m_constraints = [CreateConstraint("Fork constraint", rootBody, forkBody), CreateConstraint("Spare constraint", spareBody, rootBody)]
        };
        var forward = CreateMapper(animation, ragdoll, 1f, [0, 4], false);
        var reverse = CreateMapper(ragdoll, animation, -2f, [4, 0], true);
        var physics = new hkpPhysicsData
        {
            m_systems = [new hkpPhysicsSystem { m_rigidBodies = [rootBody, forkBody, spareBody] }]
        };
        var root = new hkRootLevelContainer
        {
            m_namedVariants = new List<hkRootLevelContainerNamedVariant>
            {
                Variant(new hkaAnimationContainer { m_skeletons = [ragdoll, animation] }), Variant(rig), Variant(reverse), Variant(forward), Variant(physics)
            }
        };
        return new RigFixture(root, rig, forward, reverse);
    }

    private static hkaSkeleton CreateSkeleton(string name, params string[] bones) => new()
    {
        m_name = name,
        m_bones = bones.Select(bone => new hkaBone { m_name = bone }).ToArray(),
        m_parentIndices = [-1, 0, 0, 2, 0],
        m_referencePose = [RawPose(0), RawPose(0.25f), RawPose(0), RawPose(0.5f), RawPose(0)]
    };

    private static hkpRigidBody CreateBody(string name, Matrix4x4 placement)
    {
        var body = new hkpRigidBody { m_name = name };
        body.m_motion.m_motionState.m_transform = placement;
        return body;
    }

    private static hkpConstraintInstance CreateConstraint(string name, hkpRigidBody first, hkpRigidBody second)
    {
        var data = new hkpRagdollConstraintData();
        data.m_atoms.m_transforms.m_transformA = Matrix4x4.CreateTranslation(GameUnitsPerMetre, 0f, 0f);
        data.m_atoms.m_transforms.m_transformB = Matrix4x4.CreateTranslation(0f, 2f * GameUnitsPerMetre, 0f);
        var instance = new hkpConstraintInstance { m_name = name, m_data = data };
        instance[0] = first;
        instance[1] = second;
        return instance;
    }

    private static hkaSkeletonMapper CreateMapper(hkaSkeleton source, hkaSkeleton destination, float offsetMetres,
        short[] unmapped, bool keepUnmappedLocal) => new()
    {
        m_mapping = new hkaSkeletonMapperData
        {
            m_skeletonA = source,
            m_skeletonB = destination,
            m_simpleMappings = [new() { m_boneA = 1, m_boneB = 1, m_aFromBTransform = RawPose(offsetMetres) }],
            m_chainMappings =
            [
                new()
                {
                    m_startBoneA = 2, m_endBoneA = 3, m_startBoneB = 2, m_endBoneB = 3,
                    m_startAFromBTransform = RawPose(offsetMetres), m_endAFromBTransform = RawPose(2f * offsetMetres)
                }
            ],
            m_extractedMotionMapping = RawPose(offsetMetres),
            m_unmappedBones = unmapped,
            m_keepUnmappedLocal = keepUnmappedLocal
        }
    };

    private static Matrix4x4 RawPose(float translationMetres) => new(
        translationMetres * GameUnitsPerMetre, 0f, 0f, 0f,
        0f, 0f, 0f, 1f,
        1f, 1f, 1f, 0f,
        0f, 0f, 0f, 0f);

    private static hkRootLevelContainerNamedVariant Variant(hkReferencedObject value) =>
        new() { m_name = value.GetType().Name, m_className = value.GetType().Name, m_variant = value };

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

    private sealed record RigFixture(hkRootLevelContainer Root, hkaRagdollInstance Rig,
        hkaSkeletonMapper Forward, hkaSkeletonMapper Reverse);
}
