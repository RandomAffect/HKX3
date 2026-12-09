using System.Numerics;
using HKX3.Tests.Support;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace HKX3.Tests;

public partial class RagdollTests
{
    [TestMethod]
    [DataRow(".hkx")]
    [DataRow(".xml")]
    public void RagdollConsistencyMeasuresCentersOfMassInModelSpace(string extension) =>
        WithScratchDirectory(directory =>
        {
            var fixture = CreateCenterOfMassCheckRig();
            string path = Path.Combine(directory, "consistency" + extension);
            using (var output = File.Create(path))
            {
                var pack = new PackFile(HKXHeader.SkyrimSE(), fixture.Root, []);
                if (extension == ".hkx")
                    Util.WriteHKX(pack, output);
                else
                    Util.WriteXML(pack, output);
            }
            byte[] source = File.ReadAllBytes(path);
            var model = SkeletonModel.ReadSkeleton(path);
            var report = model.CheckRagdollConsistency();

            // Root body is referenced twice by the bone map and once by the companion system.
            // Root body (2 kg) contributes (0, 1, 3) stored and (0, 0.5, 3) from the collider.
            // Fork body (3 kg) contributes (4, 0, 0) in both calculations. Spare body is fixed.
            Assert.IsTrue(report.HasRagdoll);
            Assert.IsTrue(report.StoredCenterOfMass.HasValue);
            Assert.IsTrue(report.ColliderCenterOfMass.HasValue);
            var stored = report.StoredCenterOfMass.Value;
            var collider = report.ColliderCenterOfMass.Value;
            Assert.AreEqual(2, stored.BodyCount);
            Assert.AreEqual(2, collider.BodyCount);
            Assert.AreEqual(5.0, (double)stored.TotalMassKilograms, 1e-6);
            Assert.AreEqual(5.0, (double)collider.TotalMassKilograms, 1e-6);
            Assert.IsLessThan(1e-6f, Vector3.Distance(new Vector3(2.4f, 0.4f, 1.2f), stored.ModelPositionMetres));
            Assert.IsLessThan(1e-6f, Vector3.Distance(new Vector3(2.4f, 0.2f, 1.2f), collider.ModelPositionMetres));

            Assert.IsTrue(report.Findings.Any(finding => finding.Code == "body-com"));
            Assert.IsTrue(report.Findings.Any(finding => finding.Code == "model-com"));
            Assert.IsFalse(report.Findings.Any(finding => finding.Code == "body-inertia"));

            var ragdoll = model.Armature.Ragdoll!;
            ragdoll.PhysicsData.EditBodyPhysics(new BodyPhysicsEdit(ragdoll.Bodies[0],
                CenterOfMassMetres: new Vector3(0, 2, 0)));
            var staged = model.CheckRagdollConsistency();
            Assert.IsTrue(staged.StoredCenterOfMass.HasValue);
            Assert.AreEqual(1.6f, staged.StoredCenterOfMass.Value.ModelPositionMetres.Y, 1e-6f);
            Assert.AreEqual(report.ColliderCenterOfMass, staged.ColliderCenterOfMass);
            model.Restore();
            Assert.AreEqual(report.StoredCenterOfMass, model.CheckRagdollConsistency().StoredCenterOfMass);
            CollectionAssert.AreEqual(source, File.ReadAllBytes(path));
        });

    [TestMethod]
    public void RagdollConsistencyDistinguishesAlignmentFromBrokenMappingsAndJoints() => WithScratchDirectory(directory =>
    {
        var fixture = CreateCenterOfMassCheckRig();
        fixture.Rig.m_skeleton!.m_referencePose = fixture.Rig.m_skeleton.m_referencePose.ToArray();
        fixture.Rig.m_skeleton.m_referencePose[0] = RawPose(0.1f);
        fixture.Forward.m_mapping.m_simpleMappings =
        [
            .. fixture.Forward.m_mapping.m_simpleMappings,
            new() { m_boneA = 0, m_boneB = 0, m_aFromBTransform = RawPose(0.1f) }
        ];
        fixture.Reverse.m_mapping.m_simpleMappings =
        [
            .. fixture.Reverse.m_mapping.m_simpleMappings,
            new() { m_boneA = 0, m_boneB = 0, m_aFromBTransform = RawPose(-0.1f) }
        ];

        var report = OpenRig(directory, fixture).CheckRagdollConsistency();

        Assert.IsTrue(report.Findings.Any(finding => finding.Code == "root-offset"
            && finding.Kind == RagdollConsistencyKind.AlignmentDifference));
        Assert.IsTrue(report.Findings.Any(finding => finding.Code == "mapper-residual"
            && finding.Kind == RagdollConsistencyKind.AlignmentDifference));
        Assert.IsTrue(report.Findings.Any(finding => finding.Code == "mapper-reciprocity"
            && finding.Kind == RagdollConsistencyKind.Inconsistency));
        Assert.IsTrue(report.Findings.Any(finding => finding.Code == "joint-pivot"
            && finding.Kind == RagdollConsistencyKind.Inconsistency));
    });

    [TestMethod]
    [DataRow(0.05f, 0.05f, false)]
    [DataRow(0.2f, 0f, true)]
    [DataRow(0f, 0.2f, true)]
    public void RagdollConsistencyChecksBodyPlacementAgainstTheComposedBone(float offsetMillimetres,
        float offsetDegrees, bool expectMismatch)
    {
        var fixture = CreateSingleBodyCheckRig(offsetCenter: false);
        var ragdoll = fixture.Rig.m_skeleton!;
        var parentPose = RawPose(1f);
        var parentRotation = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, MathF.PI / 2f);
        parentPose.M23 = parentRotation.Z;
        parentPose.M24 = parentRotation.W;
        ragdoll.m_bones = [ragdoll.m_bones[0], new() { m_name = "Attached bone" }];
        ragdoll.m_parentIndices = [-1, 0];
        ragdoll.m_referencePose = [parentPose, RawPose(2f)];
        fixture.Rig.m_boneToRigidBodyMap = [-1, 0];

        // The parent's 90-degree turn sends the child's two-metre local X offset onto model Y.
        var placement = Matrix4x4.CreateRotationZ((90f + offsetDegrees) * MathF.PI / 180f);
        placement.Translation = new Vector3(1f + offsetMillimetres / 1000f, 2f, 0f) * GameUnitsPerMetre;
        fixture.Rig.m_rigidBodies[0]!.m_motion.m_motionState.m_transform = placement;

        using var input = new MemoryStream(PackFileFixture.WriteHKX(fixture.Root, HKXHeader.SkyrimSE()));
        Assert.IsTrue(Util.CheckHKX(input, static (_, _) => { }, out var report));
        var findings = report.Findings.Where(finding => finding.Code == "body-placement").ToArray();

        Assert.HasCount(expectMismatch ? 1 : 0, findings);
        if (expectMismatch)
        {
            Assert.AreEqual(RagdollConsistencyKind.Inconsistency, findings[0].Kind);
            StringAssert.Contains(findings[0].Subject, "Attached bone");
            StringAssert.Contains(findings[0].Detail, "Root body");
        }
    }

    [TestMethod]
    public void RagdollConsistencyReportsUnsupportedColliderWithoutClaimingAnAggregateMatch() =>
        WithScratchDirectory(directory =>
        {
            var fixture = CreateCenterOfMassCheckRig();
            fixture.Rig.m_rigidBodies[0]!.m_collidable.m_shape = new hkpListShape
            {
                m_childInfo = [new() { m_shape = new hkpSphereShape { m_radius = GameUnitsPerMetre } }]
            };
            var report = OpenRig(directory, fixture).CheckRagdollConsistency();

            Assert.IsTrue(report.StoredCenterOfMass.HasValue);
            Assert.IsNull(report.ColliderCenterOfMass);
            Assert.IsTrue(report.Findings.Any(finding => finding.Code == "unsupported-shape"
                && finding.Kind == RagdollConsistencyKind.UnsupportedComparison));
        });

    [TestMethod]
    public void RagdollConsistencyReportsActualColliderInertiaDisagreement() => WithScratchDirectory(directory =>
    {
        var fixture = CreateCenterOfMassCheckRig();
        var body = fixture.Rig.m_rigidBodies[0]!;
        body.m_motion.m_inertiaAndMassInv = new Vector4(InverseMoment(1.2f), InverseMoment(1.2f),
            InverseMoment(0.8f), 1f / 3);

        var report = OpenRig(directory, fixture).CheckRagdollConsistency();

        Assert.IsTrue(report.Findings.Any(finding => finding.Code == "body-inertia"
            && finding.Kind == RagdollConsistencyKind.AlignmentDifference));
    });

    [TestMethod]
    public void RagdollConsistencyDetectsInertiaCrossTermsWithMatchingDiagonals() => WithScratchDirectory(directory =>
    {
        var fixture = CreateCenterOfMassCheckRig();
        var body = fixture.Rig.m_rigidBodies[2]!;
        var wrapper = (hkpTransformShape)body.m_collidable.m_shape!;
        var boxToBody = Matrix4x4.CreateRotationZ(MathF.PI / 4);
        boxToBody.Translation = wrapper.m_transform.Translation;
        wrapper.m_transform = boxToBody;
        wrapper.m_rotation = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, MathF.PI / 4);
        // A 45-degree rotation averages the original X and Y moments and produces an XY term of 1 kg m².
        body.m_motion.m_inertiaAndMassInv = new Vector4(InverseMoment(23f / 3), InverseMoment(23f / 3),
            InverseMoment(10f / 3), 0.5f);

        var report = OpenRig(directory, fixture).CheckRagdollConsistency();

        Assert.IsFalse(report.Findings.Any(finding => finding.Code == "body-inertia"));
        Assert.IsTrue(report.Findings.Any(finding => finding.Code == "body-inertia-cross-terms"
            && finding.Kind == RagdollConsistencyKind.AlignmentDifference));
    });

    [TestMethod]
    public void RagdollConsistencyUsesLargestShapeMomentForSphereInertia() => WithScratchDirectory(directory =>
    {
        var fixture = CreateCenterOfMassCheckRig();
        var motion = fixture.Rig.m_rigidBodies[2]!.m_motion;
        motion.m_type = (byte)MotionType.MOTION_SPHERE_INERTIA;
        float inverse = InverseMoment(26f / 3);
        motion.m_inertiaAndMassInv = new Vector4(inverse, inverse, inverse, 0.5f);

        var report = OpenRig(directory, fixture).CheckRagdollConsistency();

        Assert.IsFalse(report.Findings.Any(finding => finding.Code == "body-inertia"));
    });

    [TestMethod]
    public void RagdollConsistencyRejectsZeroInverseMassForDynamicMotion() => WithScratchDirectory(directory =>
    {
        var fixture = CreateCenterOfMassCheckRig();
        var motion = fixture.Rig.m_rigidBodies[0]!.m_motion;
        var inverse = motion.m_inertiaAndMassInv;
        inverse.W = 0;
        motion.m_inertiaAndMassInv = inverse;

        var report = OpenRig(directory, fixture).CheckRagdollConsistency();

        Assert.IsNull(report.StoredCenterOfMass);
        Assert.IsNull(report.ColliderCenterOfMass);
        Assert.IsTrue(report.Findings.Any(finding => finding.Code == "invalid-mass"
            && finding.Kind == RagdollConsistencyKind.Inconsistency));
    });

    [TestMethod]
    public void RagdollConsistencyChecksSavedMassWithoutAddingItToModelCenter() => WithScratchDirectory(directory =>
    {
        var fixture = CreateCenterOfMassCheckRig();
        var live = fixture.Rig.m_rigidBodies[1]!.m_motion;
        live.m_type = (byte)MotionType.MOTION_KEYFRAMED;
        live.m_savedMotion = new hkpMaxSizeMotion
        {
            m_type = (byte)MotionType.MOTION_BOX_INERTIA,
            m_inertiaAndMassInv = new Vector4(1f, 1f, 1f, -1f)
        };

        var report = OpenRig(directory, fixture).CheckRagdollConsistency();

        Assert.IsTrue(report.Findings.Any(item => item.Code == "invalid-mass"
            && item.Kind == RagdollConsistencyKind.Inconsistency && item.Subject.EndsWith("saved motion", StringComparison.Ordinal)));
        Assert.IsFalse(report.Findings.Any(item => item.Code == "invalid-motion-sentinel"));
        Assert.IsTrue(report.StoredCenterOfMass.HasValue);
        Assert.AreEqual(2, report.StoredCenterOfMass.Value.BodyCount);
        Assert.AreEqual(5d, report.StoredCenterOfMass.Value.TotalMassKilograms, 1e-6);
    });

    internal static RigFixture CreateCenterOfMassCheckRig()
    {
        var fixture = CreateRig();
        foreach (var mapper in new[] { fixture.Forward, fixture.Reverse })
        {
            var offset = mapper.m_mapping.m_extractedMotionMapping;
            offset.M34 = 1;
            mapper.m_mapping.m_extractedMotionMapping = offset;
        }

        var fork = fixture.Rig.m_rigidBodies[0]!;
        fork.m_motion.m_type = (byte)MotionType.MOTION_BOX_INERTIA;
        fork.m_motion.m_motionState.m_transform = Matrix4x4.CreateTranslation(4f * GameUnitsPerMetre, 0, 0);
        fork.m_motion.m_inertiaAndMassInv = new Vector4(InverseMoment(1.2f), InverseMoment(1.2f),
            InverseMoment(1.2f), 1f / 3);
        fork.m_collidable.m_shape = new hkpSphereShape { m_radius = GameUnitsPerMetre };

        fixture.Rig.m_rigidBodies[1]!.m_motion.m_type = (byte)MotionType.MOTION_FIXED;

        var root = fixture.Rig.m_rigidBodies[2]!;
        root.m_motion.m_type = (byte)MotionType.MOTION_BOX_INERTIA;
        var boxToBody = Matrix4x4.CreateRotationZ(MathF.PI / 2);
        boxToBody.Translation = Vector3.UnitX * (0.5f * GameUnitsPerMetre);
        root.m_collidable.m_shape = new hkpTransformShape
        {
            m_transform = boxToBody,
            m_rotation = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, MathF.PI / 2),
            m_childShape = new()
            {
                m_childShape = new hkpBoxShape { m_halfExtents = new Vector4(1f, 2f, 3f, 0) * GameUnitsPerMetre }
            }
        };
        // For a 2 kg box with half-lengths 1, 2, 3 m, a 90-degree rotation swaps the X and Y moments.
        root.m_motion.m_inertiaAndMassInv = new Vector4(InverseMoment(20f / 3), InverseMoment(26f / 3),
            InverseMoment(10f / 3), 0.5f);
        root.m_motion.m_motionState.m_sweptTransform.m_centerOfMassLocal = new Vector4(GameUnitsPerMetre, 0, 0, 0);
        return fixture;
    }

    internal static RigFixture CreateSingleBodyCheckRig(bool offsetCenter)
    {
        var fixture = CreateCenterOfMassCheckRig();
        var body = fixture.Rig.m_rigidBodies[2]!;
        body.m_motion.m_motionState.m_transform = Matrix4x4.Identity;
        if (!offsetCenter)
            body.m_motion.m_motionState.m_sweptTransform.m_centerOfMassLocal = new Vector4(0.5f * GameUnitsPerMetre, 0, 0, 0);
        fixture.Rig.m_rigidBodies = [body];
        fixture.Rig.m_boneToRigidBodyMap = [0];
        fixture.Rig.m_constraints = [];
        var physics = fixture.Root.m_namedVariants.Select(variant => variant.m_variant).OfType<hkpPhysicsData>().Single();
        physics.m_systems[0]!.m_rigidBodies = [body];

        foreach (var skeleton in new[] { fixture.Forward.m_mapping.m_skeletonA!, fixture.Rig.m_skeleton! })
        {
            skeleton.m_bones = [skeleton.m_bones[0]];
            skeleton.m_referencePose = [RawPose(0)];
            skeleton.m_parentIndices = [-1];
        }
        foreach (var mapper in new[] { fixture.Forward.m_mapping, fixture.Reverse.m_mapping })
        {
            mapper.m_simpleMappings = [new() { m_boneA = 0, m_boneB = 0, m_aFromBTransform = RawPose(0) }];
            mapper.m_chainMappings = [];
            mapper.m_unmappedBones = [];
        }
        return fixture;
    }

    private static float InverseMoment(float moment) =>
        1f / (moment * GameUnitsPerMetre * GameUnitsPerMetre);
}
