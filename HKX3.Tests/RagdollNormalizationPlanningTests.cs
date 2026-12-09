using System.Numerics;
using HKX3.Tests.Support;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace HKX3.Tests;

public partial class RagdollTests
{
    [TestMethod]
    public void NormalizationPlanningResolvesModelSpaceEndpointsWithoutEditingThePack()
    {
        var fixture = CreateNormalizationPlanningRig();
        var animation = fixture.Forward.m_mapping.m_skeletonA!;
        // An animation-only intermediate contributes to the target frame even though it follows its child in storage.
        animation.m_bones = [.. animation.m_bones, new() { m_name = "Twist" }];
        animation.m_parentIndices = [-1, 3, 1, 0];
        animation.m_referencePose = [RawPose(2), RawPose(1), RawPose(2), RawPose(2)];
        var pack = PackFileFixture.Create(fixture.Root, HKXHeader.SkyrimSE());
        byte[] original = WriteNormalizationPlanningSnapshot(pack);

        var plan = RagdollNormalization.Plan(pack);

        Assert.IsTrue(plan.CanApply, string.Join(Environment.NewLine, plan.Findings));
        Assert.HasCount(3, plan.Bones);
        var root = plan.Bones.Single(bone => bone.RagdollBoneIndex == 0);
        Assert.AreEqual(0, root.AnimationBoneIndex);
        AssertPlanningPosition(Vector3.UnitX, root.OriginalModelPose.TranslationMetres);
        AssertPlanningPosition(new Vector3(2, 0, 0), root.AlignedModelPose.TranslationMetres);
        AssertPlanningPosition(Vector3.UnitY, Vector3.Transform(Vector3.UnitX, root.OriginalModelPose.Rotation));
        Assert.AreEqual(Quaternion.Identity, root.AlignedModelPose.Rotation);

        Assert.HasCount(2, plan.Bodies);
        var rootBody = plan.Bodies.Single(body => body.BodySlot == 0);
        Assert.AreEqual(0, rootBody.StartBoneIndex);
        Assert.AreEqual(1, rootBody.EndBoneIndex);
        AssertPlanningPosition(Vector3.UnitX, rootBody.OriginalBodyFrame.TranslationMetres);
        AssertPlanningPosition(Vector3.UnitX, rootBody.OriginalStart);
        AssertPlanningPosition(new Vector3(1, 1, 0), rootBody.OriginalEnd);
        AssertPlanningPosition(new Vector3(2, 0, 0), rootBody.TargetStart);
        AssertPlanningPosition(new Vector3(5, 0, 0), rootBody.TargetEnd);
        Assert.AreEqual(root, rootBody.StartBone);
        Assert.AreEqual(new RigidTransform(new Vector3(2, 0, 0), Quaternion.Identity), rootBody.AlignedModelFrame);
        AssertPlanningPosition(Vector3.UnitY, Vector3.Transform(Vector3.UnitX, rootBody.OriginalBodyFrame.Rotation));
        Assert.AreEqual(3f, rootBody.Scale, 1e-5f);
        Assert.AreEqual(2f, plan.Bodies.Single(body => body.BodySlot == 1).Scale, 1e-5f);

        Assert.HasCount(2, plan.Joints);
        Assert.IsTrue(plan.Joints.Any(joint => joint.InCompanion));
        Assert.IsTrue(plan.Joints.Any(joint => !joint.InCompanion));
        foreach (var joint in plan.Joints)
        {
            Assert.AreEqual(0, joint.Slot);
            Assert.AreEqual((int?)1, joint.PlannedBodySlotA);
            Assert.AreEqual((int?)0, joint.PlannedBodySlotB);
            AssertPlanningPosition(new Vector3(1, 1, 0), joint.ModelFrameA.TranslationMetres);
            AssertPlanningPosition(new Vector3(1, 1, 0), joint.ModelFrameB.TranslationMetres);
            AssertPlanningPosition(Vector3.UnitY, Vector3.Transform(Vector3.UnitX, joint.ModelFrameA.Rotation));
        }
        CollectionAssert.AreEqual(original, WriteNormalizationPlanningSnapshot(pack));
    }

    [TestMethod]
    public void NormalizationPlanningKeepsCrossedRowAndUsesReciprocalAnchors()
    {
        var fixture = CreateNormalizationPlanningRig();
        var forward = fixture.Forward.m_mapping;
        var reverse = fixture.Reverse.m_mapping;
        var animation = forward.m_skeletonA!;
        var ragdoll = forward.m_skeletonB!;
        animation.m_bones = [.. animation.m_bones, new() { m_name = "Leg_R[01]" }];
        animation.m_parentIndices = [.. animation.m_parentIndices, -1];
        animation.m_referencePose = [.. animation.m_referencePose, RawPose(6)];
        ragdoll.m_bones = [.. ragdoll.m_bones, new() { m_name = "Ragdoll_Leg_R[01]" }];
        ragdoll.m_parentIndices = [.. ragdoll.m_parentIndices, -1];
        ragdoll.m_referencePose = [.. ragdoll.m_referencePose, RawPose(6)];
        fixture.Rig.m_boneToRigidBodyMap = [.. fixture.Rig.m_boneToRigidBodyMap, -1];
        forward.m_simpleMappings =
        [
            .. forward.m_simpleMappings,
            new() { m_boneA = 3, m_boneB = 3, m_aFromBTransform = RawPose(0) },
            new() { m_boneA = 3, m_boneB = 1, m_aFromBTransform = RawPose(4) }
        ];
        reverse.m_simpleMappings =
        [
            .. reverse.m_simpleMappings,
            new() { m_boneA = 3, m_boneB = 3, m_aFromBTransform = RawPose(0) }
        ];
        var pack = PackFileFixture.Create(fixture.Root, HKXHeader.SkyrimSE());
        byte[] original = WriteNormalizationPlanningSnapshot(pack);

        var plan = RagdollNormalization.Plan(pack);

        Assert.IsTrue(plan.CanApply, string.Join(Environment.NewLine, plan.Findings));
        Assert.AreEqual(1, plan.Bones.Single(bone => bone.RagdollBoneIndex == 1).AnimationBoneIndex);
        Assert.AreEqual(3, plan.Bones.Single(bone => bone.RagdollBoneIndex == 3).AnimationBoneIndex);
        Assert.AreEqual((short)3, forward.m_simpleMappings.Last().m_boneA);
        Assert.AreEqual((short)1, forward.m_simpleMappings.Last().m_boneB);
        CollectionAssert.AreEqual(original, WriteNormalizationPlanningSnapshot(pack));
    }

    [TestMethod]
    public void NormalizationPlanningBlocksCompetingReciprocalCorrespondences()
    {
        var fixture = CreateNormalizationPlanningRig();
        var forward = fixture.Forward.m_mapping;
        var reverse = fixture.Reverse.m_mapping;
        forward.m_simpleMappings =
        [
            .. forward.m_simpleMappings,
            new() { m_boneA = 2, m_boneB = 1, m_aFromBTransform = RawPose(0) }
        ];
        reverse.m_simpleMappings =
        [
            .. reverse.m_simpleMappings,
            new() { m_boneA = 1, m_boneB = 2, m_aFromBTransform = RawPose(0) }
        ];

        var plan = RagdollNormalization.Plan(PackFileFixture.Create(fixture.Root, HKXHeader.SkyrimSE()));

        Assert.IsFalse(plan.CanApply);
        Assert.IsTrue(plan.Findings.Any(finding => finding.Code == "mapper-correspondence"));
        Assert.IsFalse(plan.Bones.Any(bone => bone.RagdollBoneIndex == 1));
    }

    [TestMethod]
    public void NormalizationPlanningReportsOpenCompanionPivotDespiteClosedRagdollPivot()
    {
        var fixture = CreateNormalizationPlanningRig();
        var system = ((hkpPhysicsData)fixture.Root.m_namedVariants[4].m_variant!).m_systems.Single()!;
        var constraint = (hkpRagdollConstraintData)system.m_constraints.Single()!.m_data!;
        constraint.m_atoms.m_transforms.m_transformB = Matrix4x4.CreateTranslation(0.5f * GameUnitsPerMetre, 0, 0);
        var pack = PackFileFixture.Create(fixture.Root, HKXHeader.SkyrimSE());
        byte[] original = WriteNormalizationPlanningSnapshot(pack);

        var plan = RagdollNormalization.Plan(pack);

        Assert.IsFalse(plan.CanApply);
        var finding = plan.Findings.Single(item => item.Code == "normalization-joint-pivot");
        Assert.AreEqual(RagdollConsistencyKind.Inconsistency, finding.Kind);
        StringAssert.Contains(finding.Subject, "companion");
        Assert.IsFalse(plan.Joints.Single().InCompanion);
        CollectionAssert.AreEqual(original, WriteNormalizationPlanningSnapshot(pack));
    }

    [TestMethod]
    public void NormalizationPlanningBlocksSharedJointDefinitionWithDifferentEndpoints()
    {
        var fixture = CreateNormalizationPlanningRig();
        var system = ((hkpPhysicsData)fixture.Root.m_namedVariants[4].m_variant!).m_systems.Single()!;
        var companion = system.m_constraints.Single()!;
        var fixedEndpoint = CreateBody("Fixed companion endpoint", fixture.Rig.m_rigidBodies[0]!.m_motion.m_motionState.m_transform);
        fixedEndpoint.m_motion.m_type = (byte)MotionType.MOTION_FIXED;
        system.m_rigidBodies = [.. system.m_rigidBodies, fixedEndpoint];
        companion[1] = fixedEndpoint;
        companion.m_data = fixture.Rig.m_constraints.Single()!.m_data;
        var pack = PackFileFixture.Create(fixture.Root, HKXHeader.SkyrimSE());

        var plan = RagdollNormalization.Plan(pack);

        Assert.IsFalse(plan.CanApply);
        Assert.HasCount(2, plan.Joints);
        Assert.IsNull(plan.Joints.Single(joint => joint.InCompanion).PlannedBodySlotB);
        Assert.AreEqual("normalization-joint-sharing", plan.Findings.Single().Code);
    }

    [TestMethod]
    [DataRow("branch", "body-span", 0)]
    [DataRow("terminal", "body-span", 1)]
    [DataRow("zero span", "body-span", 0)]
    [DataRow("aliased body", "body-ownership", 0)]
    public void NormalizationPlanningBlocksUnresolvedBodySegments(string defect, string code, int bodySlot)
    {
        var fixture = CreateNormalizationPlanningRig();
        switch (defect)
        {
            case "branch":
                fixture.Rig.m_skeleton!.m_parentIndices = [-1, 0, 0];
                break;
            case "terminal":
                fixture.Rig.m_boneToRigidBodyMap = [0, -1, 1];
                break;
            case "zero span":
                fixture.Rig.m_skeleton!.m_referencePose[1] = RawPose(0);
                break;
            case "aliased body":
                fixture.Rig.m_boneToRigidBodyMap = [0, 0, 1];
                break;
        }
        var pack = PackFileFixture.Create(fixture.Root, HKXHeader.SkyrimSE());
        byte[] original = WriteNormalizationPlanningSnapshot(pack);

        var plan = RagdollNormalization.Plan(pack);

        Assert.IsFalse(plan.CanApply);
        Assert.IsTrue(plan.Findings.Any(finding => finding.Code == code), string.Join(Environment.NewLine, plan.Findings));
        Assert.IsFalse(plan.Bodies.Any(body => body.BodySlot == bodySlot));
        CollectionAssert.AreEqual(original, WriteNormalizationPlanningSnapshot(pack));
    }

    private static void AssertPlanningPosition(Vector3 expected, Vector3 actual) =>
        Assert.IsLessThan(1e-5f, Vector3.Distance(expected, actual), $"Expected {expected}, found {actual}.");

    private static byte[] WriteNormalizationPlanningSnapshot(PackFile pack)
    {
        using var stream = new MemoryStream();
        Util.WriteHKX(pack, stream);
        return stream.ToArray();
    }

    private static RigFixture CreateNormalizationPlanningRig()
    {
        var fixture = CreateRig();
        var animation = fixture.Forward.m_mapping.m_skeletonA!;
        var ragdoll = fixture.Rig.m_skeleton!;
        var rotation = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, MathF.PI / 2);
        animation.m_bones =
        [
            new() { m_name = "COM" },
            new() { m_name = "Leg_L[01]" },
            new() { m_name = "Leg_L[02]" }
        ];
        ragdoll.m_bones =
        [
            new() { m_name = "Ragdoll_COM" },
            new() { m_name = "Ragdoll_Leg_L[01]" },
            new() { m_name = "Ragdoll_Leg_L[02]" }
        ];
        animation.m_parentIndices = [-1, 0, 1];
        ragdoll.m_parentIndices = [-1, 0, 1];
        animation.m_referencePose = [RawPose(2), RawPose(3), RawPose(2)];
        var rotatedRoot = RawPose(1);
        rotatedRoot.M21 = rotation.X;
        rotatedRoot.M22 = rotation.Y;
        rotatedRoot.M23 = rotation.Z;
        rotatedRoot.M24 = rotation.W;
        ragdoll.m_referencePose = [rotatedRoot, RawPose(1), RawPose(1)];

        foreach (var mapper in new[] { fixture.Forward.m_mapping, fixture.Reverse.m_mapping })
        {
            mapper.m_simpleMappings =
            [
                new() { m_boneA = 0, m_boneB = 0, m_aFromBTransform = RawPose(0) },
                new() { m_boneA = 1, m_boneB = 1, m_aFromBTransform = RawPose(0) },
                new() { m_boneA = 2, m_boneB = 2, m_aFromBTransform = RawPose(0) }
            ];
            mapper.m_chainMappings = [];
            mapper.m_unmappedBones = [];
        }

        var rootBody = ConfigurePlanningBody("Root capsule", Vector3.UnitX, rotation);
        var childBody = ConfigurePlanningBody("Leg capsule", new Vector3(1, 1, 0), rotation);
        fixture.Rig.m_rigidBodies = [rootBody, childBody];
        fixture.Rig.m_boneToRigidBodyMap = [0, 1, -1];
        var joint = CreateConstraint("Leg joint", childBody, rootBody);
        var companionJoint = CreateConstraint("Companion leg joint", childBody, rootBody);
        foreach (var constraint in new[] { joint, companionJoint })
        {
            var frames = ((hkpRagdollConstraintData)constraint.m_data!).m_atoms.m_transforms;
            frames.m_transformA = Matrix4x4.Identity;
            frames.m_transformB = Matrix4x4.CreateTranslation(GameUnitsPerMetre, 0, 0);
        }
        fixture.Rig.m_constraints = [joint];
        var system = ((hkpPhysicsData)fixture.Root.m_namedVariants[4].m_variant!).m_systems.Single()!;
        system.m_rigidBodies = [childBody, rootBody];
        system.m_constraints = [companionJoint];
        return fixture;
    }

    private static hkpRigidBody ConfigurePlanningBody(string name, Vector3 position, Quaternion rotation)
    {
        var placement = Matrix4x4.CreateFromQuaternion(rotation);
        placement.Translation = position * GameUnitsPerMetre;
        var body = CreateBody(name, placement);
        body.m_collidable.m_shape = new hkpCapsuleShape
        {
            m_radius = 0.1f * GameUnitsPerMetre,
            m_vertexA = new Vector4(0.25f * GameUnitsPerMetre, 0, 0, 0),
            m_vertexB = new Vector4(0.75f * GameUnitsPerMetre, 0, 0, 0)
        };
        body.m_motion.m_type = (byte)MotionType.MOTION_BOX_INERTIA;
        body.m_motion.m_inertiaAndMassInv = new Vector4(1, 1, 1, 0.5f);
        return body;
    }
}
