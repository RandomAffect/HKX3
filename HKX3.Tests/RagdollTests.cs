using System.Numerics;
using System.Runtime.CompilerServices;
using HKX3.Tests.Support;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace HKX3.Tests;

[TestClass]
public partial class RagdollTests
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
        var originalIds = model.GetObjectIdentities().ToArray();
        var originalAnimationBoneIds = animationBones.Select(bone => bone.ObjectId).ToArray();
        var originalRagdollBoneIds = ragdollBones.Select(bone => bone.ObjectId).ToArray();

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
        var expectedIds = originalIds.Concat(new[]
        {
            new HkxObjectIdentity(helper.ObjectId, nameof(hkaBone)),
            new HkxObjectIdentity(tip.ObjectId, nameof(hkaBone))
        }).ToArray();
        CollectionAssert.AreEquivalent(expectedIds, model.GetObjectIdentities().ToArray());
        var destination = Path.Combine(directory, "edited" + extension);
        SkeletonModel.WriteSkeleton(destination, model, writeSidecar: extension == ".hkx");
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
        var originalAnimation = fixture.Forward.m_mapping.m_skeletonA!;
        CollectionAssert.AreEqual(originalAnimation.m_bones.ToArray(), savedAnimation.m_bones.Take(animationBones.Count).ToArray());
        CollectionAssert.AreEqual(originalAnimation.m_referencePose.ToArray(),
            savedAnimation.m_referencePose.Take(animationBones.Count).ToArray());
        CollectionAssert.AreEqual(originalAnimationBoneIds.Concat([helper.ObjectId, tip.ObjectId]).ToArray(),
            savedAnimation.m_bones.Select(native.GetAssignedObjectId).ToArray());
        CollectionAssert.AreEqual(originalRagdollBoneIds, savedRig.m_skeleton!.m_bones.Select(native.GetAssignedObjectId).ToArray());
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
        Assert.AreEqual(model.RootObjectId, native.GetAssignedObjectId(written));
        Assert.AreEqual(armature.ObjectId, native.GetAssignedObjectId(savedAnimation));
        Assert.AreEqual(ragdoll.ObjectId, native.GetAssignedObjectId(savedRig));
        Assert.AreEqual(ragdoll.SkeletonObjectId, native.GetAssignedObjectId(savedRig.m_skeleton!));
        Assert.AreEqual(reverse.ObjectId, native.GetAssignedObjectId(written.m_namedVariants[2].m_variant!));
        Assert.AreEqual(forward.ObjectId, native.GetAssignedObjectId(written.m_namedVariants[3].m_variant!));
        Assert.AreEqual(constraints[0].ObjectId, native.GetAssignedObjectId(savedRig.m_constraints[0]!));

        var reopened = SkeletonModel.ReadSkeleton(destination);
        CollectionAssert.AreEquivalent(expectedIds, reopened.GetObjectIdentities().ToArray());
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
        Assert.ThrowsExactly<InvalidOperationException>(() => _ = ragdoll.ObjectId);
        Assert.ThrowsExactly<InvalidOperationException>(() => _ = bone.Body);
        Assert.ThrowsExactly<InvalidOperationException>(() => body.GetReferenceModelTransform());
        Assert.ThrowsExactly<InvalidOperationException>(() => _ = constraint.Endpoints);
        Assert.ThrowsExactly<InvalidOperationException>(() => _ = mappedBone.Name);
    });

    [TestMethod]
    [DataRow(".hkx")]
    [DataRow(".xml")]
    public void PhysicsViewsPreserveSharedShapesAndIndependentJointDefinitions(string extension) => WithScratchDirectory(directory =>
    {
        var fixture = CreateRig();
        var system = ((hkpPhysicsData)fixture.Root.m_namedVariants[4].m_variant!).m_systems[0]!;
        var root = fixture.Rig.m_rigidBodies[2]!;
        var shape = new hkpSphereShape { m_radius = 0.5f * GameUnitsPerMetre };
        root.m_collidable.m_shape = shape;
        var bumper = CreateBody("CharacterBumper", Matrix4x4.Identity);
        bumper.m_collidable.m_shape = shape;
        system.m_rigidBodies = [.. system.m_rigidBodies, bumper];
        system.m_constraints = [CreateConstraint("Companion fork", root, fixture.Rig.m_rigidBodies[0]!)];

        var model = OpenRig(directory, fixture);
        var ragdoll = model.Armature.Ragdoll!;
        var physics = ragdoll.PhysicsData;
        Assert.IsTrue(physics.HasCompanion);
        var named = physics.NamedColliders.Single();
        var collider = named.AsCollider();
        var ragdollCollider = physics.RagdollColliders[2];
        CollectionAssert.AreEqual(new[] { ragdoll.Bones[0], ragdoll.Bones[3] }, ragdollCollider.Bones.ToArray());
        Assert.AreSame(collider.Shape, ragdollCollider.AsCollider().Shape);
        var shared = collider.Shape!;
        string sharedShapeId = shared.ObjectId;
        var joint = physics.JointConstraints[0];
        Assert.AreSame(ragdoll.Constraints[0], joint.RagdollInstance);
        Assert.AreSame(ragdollCollider.AsCollider(), joint.Endpoints.A);
        Assert.IsNotNull(joint.PhysicsSystemInstance);
        var ragdollDefinition = joint.RagdollDefinition!;
        var companionDefinition = joint.PhysicsSystemDefinition!;
        Assert.AreNotSame(ragdollDefinition, companionDefinition);
        Assert.AreNotEqual(ragdollDefinition.ObjectId, companionDefinition.ObjectId);

        model.Commit();
        physics.RenameNamedCollider(named, "Renamed");
        Assert.ThrowsExactly<ArgumentException>(() => physics.AddNamedCollider("Renamed",
            new RigidTransform(Vector3.Zero, Quaternion.Identity), new SphereGeometry(0.5f)));
        Assert.AreEqual("Renamed", named.Name);
        Assert.AreSame(named, physics.NamedColliders.Single());
        var report = physics.SetCollisionShape(new ShapeLocation(collider, []), new SphereGeometry(0.75f),
            new ShapeEditOptions(ShapeEditScope.EditSharedDefinition));
        CollectionAssert.AreEquivalent(new[] { collider, ragdollCollider.AsCollider() }, report.AffectedColliders.ToArray());
        Assert.AreSame(shared, collider.Shape);
        Assert.AreEqual(sharedShapeId, ragdollCollider.AsCollider().Shape!.ObjectId);
        Assert.AreEqual(0.75f, ((SphereGeometry)shared.GetGeometry()).RadiusMetres, 1e-6f);

        model.Restore();
        Assert.AreSame(physics, ragdoll.PhysicsData);
        Assert.AreEqual("CharacterBumper", named.Name);
        Assert.AreEqual(0.5f, ((SphereGeometry)shared.GetGeometry()).RadiusMetres, 1e-6f);
        physics.SetCollisionShape(new ShapeLocation(collider, []), new SphereGeometry(0.25f),
            new ShapeEditOptions(ShapeEditScope.ReplaceOccurrence));
        Assert.AreNotSame(shared, collider.Shape);
        Assert.AreSame(shared, ragdollCollider.AsCollider().Shape);
        physics.EditJointPhysics(new JointPhysicsEdit(companionDefinition, Limits: new RagdollLimits(45f, -10f, 20f, -25f, 30f)));
        Assert.AreEqual(45f, ((RagdollLimits)companionDefinition.GetLimits()).ConeMaxDegrees, 1e-5f);
        Assert.AreEqual(0f, ((RagdollLimits)ragdollDefinition.GetLimits()).ConeMaxDegrees);

        var helper = model.Armature.AppendBone(new BoneDefinition("PhysicsHelper", model.Armature.Bones[0], Identity, false)).Bone;
        var destination = Path.Combine(directory, "physics" + extension);
        SkeletonModel.WriteSkeleton(destination, model);
        Assert.AreSame(helper, model.Armature.RagdollToAnimation!.UnmappedBones[^1].AnimationBone);
        Assert.AreSame(named, physics.NamedColliders.Single());
        var reopened = SkeletonModel.ReadSkeleton(destination);
        var saved = reopened.Armature.Ragdoll!.PhysicsData;
        Assert.AreEqual("PhysicsHelper", reopened.Armature.RagdollToAnimation!.UnmappedBones[^1].AnimationBone!.Name);
        Assert.AreEqual(0.25f, ((SphereGeometry)saved.NamedColliders.Single().AsCollider().Shape!.GetGeometry()).RadiusMetres, 1e-6f);
        Assert.AreEqual(0.5f, ((SphereGeometry)saved.RagdollColliders[2].AsCollider().Shape!.GetGeometry()).RadiusMetres, 1e-6f);
        Assert.AreEqual(45f, ((RagdollLimits)saved.JointConstraints[0].PhysicsSystemDefinition!.GetLimits()).ConeMaxDegrees, 1e-5f);
        GC.KeepAlive(reopened);
        GC.KeepAlive(model);
    });

    [TestMethod]
    public void CreatesCompanionAndRestoresRetiredNamedColliderWithFreshHandles() => WithScratchDirectory(directory =>
    {
        var fixture = CreateRig();
        fixture.Root.m_namedVariants.RemoveAt(4);
        var model = OpenRig(directory, fixture);
        var ragdoll = model.Armature.Ragdoll!;
        var physics = ragdoll.PhysicsData;
        Assert.IsFalse(physics.HasCompanion);
        var original = physics.JointConstraints[0].RagdollDefinition!;
        var originalInventory = model.GetObjectIdentities();
        var bone = model.Armature.AppendBone(new BoneDefinition("Helper", model.Armature.Bones[0],
            new BoneTransform(Vector3.Zero, Quaternion.Identity, Vector3.One), false)).Bone;
        string boneId = bone.ObjectId;
        var (motor, _) = physics.CreateMotorAndSetLink(
            new PositionConstraintMotorDefinition(-1f, 2f, 0.5f, 0.5f, 1f, 30f), new MotorSlot(original, 0));
        var (named, _) = physics.AddNamedCollider("Extra", new RigidTransform(Vector3.UnitY, Quaternion.Identity), new SphereGeometry(0.5f));
        var newIdentities = model.GetObjectIdentities().Except(originalInventory).ToArray();
        var companion = physics.GetCompanionState()!;
        CollectionAssert.Contains(newIdentities, companion.System);
        CollectionAssert.Contains(newIdentities, companion.PhysicsData);
        CollectionAssert.Contains(newIdentities, new HkxObjectIdentity(boneId, nameof(hkaBone)));
        Assert.AreEqual(boneId, bone.ObjectId);
        CollectionAssert.Contains(newIdentities, new HkxObjectIdentity(motor.ObjectId, nameof(hkpPositionConstraintMotor)));
        string bodyId = named.AsCollider().Body.ObjectId;
        Assert.AreEqual(bodyId, named.ObjectId);
        string shapeId = named.AsCollider().Shape!.ObjectId;
        CollectionAssert.Contains(newIdentities, new HkxObjectIdentity(bodyId, nameof(hkpRigidBody)));
        CollectionAssert.Contains(newIdentities, new HkxObjectIdentity(shapeId, nameof(hkpSphereShape)));
        Assert.IsTrue(newIdentities.Any(item => item.TypeName == nameof(hkMemoryResourceHandle)));

        Assert.IsTrue(physics.HasCompanion);
        Assert.AreSame(named, physics.NamedColliders.Single());
        var pair = physics.JointConstraints[0];
        Assert.AreNotSame(original, pair.PhysicsSystemDefinition);
        Assert.IsNotNull(original.Motors[0]);
        Assert.IsTrue(pair.PhysicsSystemDefinition!.Motors.All(motor => motor is null));
        Assert.AreSame(pair.RagdollInstance!.Endpoints.A, pair.PhysicsSystemInstance!.Endpoints.A);
        Assert.AreSame(pair.RagdollInstance.Endpoints.B, pair.PhysicsSystemInstance.Endpoints.B);
        Assert.AreEqual(pair.RagdollInstance.Endpoints.A.ObjectId, pair.PhysicsSystemInstance.Endpoints.A.ObjectId);
        Assert.AreEqual(Vector3.UnitY, named.AsCollider().ModelFromBody.TranslationMetres);
        physics.SetNamedColliderPlacement(named, new RigidTransform(Vector3.UnitZ, Quaternion.Identity));
        var beforeSave = model.GetObjectIdentities().ToArray();
        var destination = Path.Combine(directory, "companion.xml");
        SkeletonModel.WriteSkeleton(destination, model);
        var reopened = SkeletonModel.ReadSkeleton(destination);
        CollectionAssert.AreEquivalent(beforeSave, reopened.GetObjectIdentities().ToArray());
        Assert.AreEqual(boneId, reopened.Armature.Bones[^1].ObjectId);
        var native = (hkRootLevelContainer)Util.ReadXML(destination).Root;
        var resources = native.m_namedVariants.Select(variant => variant.m_variant).OfType<hkMemoryResourceContainer>().Single();
        var namedResource = resources.m_children.Single()!;
        Assert.AreEqual("Extra", namedResource.m_name);
        CollectionAssert.AreEqual(new[] { "hkRigidBody", "hkpShapeInfo" }, namedResource.m_resourceHandles.Select(handle => handle?.m_name).ToArray());

        var retiredShape = named.AsCollider().Shape!;
        var removal = physics.RemoveNamedCollider(named);
        Assert.IsEmpty(physics.NamedColliders);
        Assert.IsNotEmpty(removal.RetiredIdentities);
        Assert.ThrowsExactly<InvalidOperationException>(() => _ = named.Name);
        Assert.ThrowsExactly<InvalidOperationException>(() => retiredShape.GetGeometry());
        Assert.ThrowsExactly<InvalidOperationException>(() => _ = retiredShape.ObjectId);
        Assert.IsFalse(model.GetObjectIdentities().Any(item => item.ObjectId == shapeId || item.ObjectId == bodyId));

        model.Restore();
        var restored = physics.NamedColliders.Single();
        Assert.AreNotSame(named, restored);
        Assert.AreNotSame(retiredShape, restored.AsCollider().Shape);
        Assert.AreEqual(bodyId, restored.AsCollider().Body.ObjectId);
        Assert.AreEqual(shapeId, restored.AsCollider().Shape!.ObjectId);
        Assert.AreEqual(Vector3.UnitZ, restored.AsCollider().ModelFromBody.TranslationMetres);
        Assert.ThrowsExactly<InvalidOperationException>(() => _ = named.Name);
        GC.KeepAlive(model);
    });

    [TestMethod]
    public void ReportsSharedMotorEditsAndRetiresOnlyAfterTheLastLink() => WithScratchDirectory(directory =>
    {
        var model = OpenRig(directory, CreateRig());
        var physics = model.Armature.Ragdoll!.PhysicsData;
        var first = physics.JointConstraints[0].RagdollDefinition!;
        var second = physics.JointConstraints[1].RagdollDefinition!;
        var (motor, _) = physics.CreateMotorAndSetLink(new PositionConstraintMotorDefinition(-2f, 3f, 0.5f, 0.5f, 1f, 30f),
            new MotorSlot(first, 0));
        physics.SetMotorLink(new MotorLinkEdit(new MotorSlot(second, 1), motor));
        Assert.AreSame(first.Motors[0], second.Motors[1]);

        var report = physics.EditMotor(motor, new PositionConstraintMotorPatch(MaxTorqueNewtonMetres: 4f));
        Assert.HasCount(2, report.AffectedConstraints);
        Assert.AreEqual(4f, ((PositionConstraintMotorDefinition)motor.GetDefinition()).MaxTorqueNewtonMetres, 1e-6f);
        model.Commit();
        Assert.IsEmpty(physics.SetMotorLink(new MotorLinkEdit(new MotorSlot(first, 0), null)).RetiredIdentities);
        Assert.AreSame(motor, second.Motors[1]);
        Assert.HasCount(1, physics.SetMotorLink(new MotorLinkEdit(new MotorSlot(second, 1), null)).RetiredIdentities);
        Assert.ThrowsExactly<InvalidOperationException>(() => motor.GetDefinition());
        model.Restore();
        Assert.AreSame(first.Motors[0], second.Motors[1]);
        Assert.AreNotSame(motor, first.Motors[0]);
        GC.KeepAlive(model);
    });

    [TestMethod]
    public void CopiesAndRelinksAConstraintWithoutReorderingItsBodies() => WithScratchDirectory(directory =>
    {
        var model = OpenRig(directory, CreateRig());
        var physics = model.Armature.Ragdoll!.PhysicsData;
        var first = physics.JointConstraints[0].RagdollDefinition!;
        var target = physics.JointConstraints[1].RagdollInstance!;
        var original = target.Definition;
        var endpoints = target.Endpoints;
        physics.CreateMotorAndSetLink(new PositionConstraintMotorDefinition(-1f, 2f, 0.5f, 0.5f, 1f, 30f), new MotorSlot(first, 0));
        var (copy, report) = physics.CopyConstraintAndSetLink(first, target);
        Assert.AreSame(copy, target.Definition);
        Assert.AreNotSame(first, copy);
        Assert.AreNotEqual(first.ObjectId, copy.ObjectId);
        string copyId = copy.ObjectId;
        CollectionAssert.Contains(model.GetObjectIdentities().ToArray(), new HkxObjectIdentity(copyId, copy.TypeName));
        Assert.IsTrue(copy.Motors.All(motor => motor is null));
        Assert.AreEqual(endpoints, target.Endpoints);
        Assert.HasCount(1, report.RetiredIdentities);
        Assert.ThrowsExactly<InvalidOperationException>(() => original.GetLimits());

        physics.SetConstraintDefinitionLink(new ConstraintDefinitionLinkEdit(target, first));
        Assert.AreSame(first, target.Definition);
        Assert.AreEqual(endpoints, target.Endpoints);
        Assert.ThrowsExactly<InvalidOperationException>(() => copy.GetLimits());
        Assert.ThrowsExactly<InvalidOperationException>(() => _ = copy.ObjectId);
        Assert.IsFalse(model.GetObjectIdentities().Any(item => item.ObjectId == copyId));
        GC.KeepAlive(model);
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

    internal static RigFixture CreateRig()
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

    internal sealed record RigFixture(hkRootLevelContainer Root, hkaRagdollInstance Rig,
        hkaSkeletonMapper Forward, hkaSkeletonMapper Reverse);
}
