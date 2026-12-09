using System.Numerics;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace HKX3.Tests;

public partial class RagdollTests
{
    [TestMethod]
    [DataRow(".hkx")]
    [DataRow(".xml")]
    public void EditsBodyPhysicsInNativeUnitsAndKeepsTheAcceptedStateAfterInvalidEdit(string extension) =>
        WithScratchDirectory(directory =>
        {
            var fixture = CreateRig();
            var source = fixture.Rig.m_rigidBodies[2]!;
            var motion = source.m_motion;
            var swept = motion.m_motionState.m_sweptTransform;
            motion.m_type = (byte)MotionType.MOTION_BOX_INERTIA;
            motion.m_inertiaAndMassInv = new Vector4(1f, 1f, 1f, 1f);
            motion.m_linearVelocity = new Vector4(0f, 0f, 0f, 7f);
            motion.m_angularVelocity = new Vector4(0f, 0f, 0f, 8f);
            motion.m_motionState.m_maxLinearVelocity = 167;
            motion.m_motionState.m_maxAngularVelocity = 211;
            swept.m_rotation0 = swept.m_rotation1 = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, MathF.PI / 2);
            swept.m_centerOfMassLocal = new Vector4(0.25f * GameUnitsPerMetre, 0f, 0f, 9f);
            swept.m_centerOfMass0 = new Vector4(2f * GameUnitsPerMetre, 0.25f * GameUnitsPerMetre, 3f * GameUnitsPerMetre, 10f);
            swept.m_centerOfMass1 = new Vector4(0f, 0.25f * GameUnitsPerMetre, 3f * GameUnitsPerMetre, 11f);
            source.m_collidable.m_shape = new hkpSphereShape { m_radius = 0.5f * GameUnitsPerMetre };
            source.m_collidable.m_broadPhaseHandle.m_collisionFilterInfo = 0x8000;

            var model = OpenRig(directory, fixture);
            var ragdoll = model.Armature.Ragdoll!;
            var physics = ragdoll.PhysicsData;
            var body = ragdoll.Bodies[2];
            var collider = physics.RagdollColliders[2].AsCollider();
            var placement = body.GetReferenceModelTransform();
            var result = physics.EditBodyPhysics(new BodyPhysicsEdit(body, 4f, new InertiaTensor(2f, 3f, 4f, 0f, 0f, 0f),
                new Vector3(0.5f, 0f, 0f), new BodyMaterialEdit(0.4f, 0.25f, 0.375f, BodyResponseType.Reporting),
                new BodyMotionEdit(QualityType: BodyQualityType.Moving, LinearDamping: 0.6f, AngularDamping: 0.125f,
                    GravityMultiplier: -0.5f, LinearVelocityMetresPerSecond: Vector3.UnitY,
                    AngularVelocityDegreesPerSecond: 45f * Vector3.UnitX),
                new CollisionFilterSpec(4, 0x1234, 5, 6)));

            CollectionAssert.AreEqual(new[] { collider }, result.AffectedColliders.ToArray());
            Assert.AreSame(body, ragdoll.Bodies[2]);
            Assert.AreSame(body, ragdoll.Bones[0].Body);
            Assert.AreEqual(placement, body.GetReferenceModelTransform());
            var physicsState = body.GetPhysicsState();
            Assert.AreEqual(new BodyMaterialState(0.4f, 0.25f, 0.375f, BodyResponseType.Reporting), physicsState.Material);
            Assert.AreEqual(new CollisionFilterSpec(4, 0x1234, 5, 6), physicsState.Filter);
            Assert.AreEqual(0x123498a4u, physicsState.NativeCollisionFilterInfo);
            Assert.AreEqual(BodyMotionType.BoxInertia, physicsState.LiveMotion.MotionType);
            Assert.AreEqual(BodyQualityType.Moving, physicsState.LiveMotion.QualityType);
            Assert.AreEqual(4f, physicsState.LiveMotion.MassKilograms);
            Assert.AreEqual(2f, physicsState.LiveMotion.InertiaAtCenterOfMass!.Value.XX, 1e-6f);
            Assert.AreEqual(3f, physicsState.LiveMotion.InertiaAtCenterOfMass.Value.YY, 1e-6f);
            Assert.AreEqual(4f, physicsState.LiveMotion.InertiaAtCenterOfMass.Value.ZZ, 1e-6f);
            Assert.AreEqual(0.5f, physicsState.LiveMotion.CenterOfMassMetres.X, 1e-6f);
            Assert.AreEqual(1f, physicsState.LiveMotion.LinearVelocityMetresPerSecond.Y, 1e-6f);
            Assert.AreEqual(45f, physicsState.LiveMotion.AngularVelocityDegreesPerSecond.X, 1e-5f);
            Assert.AreEqual(0.59765625f, physicsState.LiveMotion.LinearDamping);
            Assert.AreEqual(0.125f, physicsState.LiveMotion.AngularDamping);
            Assert.AreEqual(-0.5f, physicsState.LiveMotion.GravityMultiplier);
            Assert.AreEqual((byte)167, physicsState.LiveMotion.PackedMaxLinearVelocity);
            Assert.AreEqual((byte)211, physicsState.LiveMotion.PackedMaxAngularVelocity);
            Assert.IsNull(physicsState.SavedMotion);
            model.Commit();

            Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => physics.EditBodyPhysics(
                new BodyPhysicsEdit(body, MassKilograms: 8f, Material: new BodyMaterialEdit(Friction: -1f))));
            Assert.ThrowsExactly<NotSupportedException>(() => physics.EditBodyPhysics(
                new BodyPhysicsEdit(body, InertiaAtCenterOfMass: new InertiaTensor(2f, 3f, 4f, 1f, 0f, 0f))));
            Assert.AreSame(collider, physics.RagdollColliders[2].AsCollider());

            string destination = Path.Combine(directory, "body-physics" + extension);
            SkeletonModel.WriteSkeleton(destination, model);
            var pack = extension == ".hkx" ? Util.ReadHKX(destination) : Util.ReadXML(destination);
            var reopened = SkeletonModel.ReadSkeleton(destination);
            Assert.AreEqual(physicsState, reopened.Armature.Ragdoll!.Bodies[2].GetPhysicsState());
            var native = ((hkRootLevelContainer)pack.Root).m_namedVariants;
            var written = ((hkaRagdollInstance)native[1].m_variant!).m_rigidBodies[2]!;
            var companion = ((hkpPhysicsData)native[4].m_variant!).m_systems.Single()!;
            Assert.AreSame(written, companion.m_rigidBodies[0]);
            Assert.AreEqual(motion.m_motionState.m_transform, written.m_motion.m_motionState.m_transform);
            var savedMotion = written.m_motion;
            double squareScale = (double)GameUnitsPerMetre * GameUnitsPerMetre;
            Assert.AreEqual(0.25f, savedMotion.m_inertiaAndMassInv.W);
            Assert.AreEqual(1f / 2f, (float)(savedMotion.m_inertiaAndMassInv.X * squareScale), 1e-6f);
            Assert.AreEqual(1f / 3f, (float)(savedMotion.m_inertiaAndMassInv.Y * squareScale), 1e-6f);
            Assert.AreEqual(1f / 4f, (float)(savedMotion.m_inertiaAndMassInv.Z * squareScale), 1e-6f);
            Assert.AreEqual(new Vector4(0f, GameUnitsPerMetre, 0f, 7f), savedMotion.m_linearVelocity);
            Assert.AreEqual(new Vector4(MathF.PI / 4, 0f, 0f, 8f), savedMotion.m_angularVelocity);

            var savedSweep = savedMotion.m_motionState.m_sweptTransform;
            Assert.AreEqual(new Vector4(0.5f * GameUnitsPerMetre, 0f, 0f, 9f), savedSweep.m_centerOfMassLocal);
            Assert.AreEqual(2f, savedSweep.m_centerOfMass0.X / GameUnitsPerMetre, 1e-6f);
            Assert.AreEqual(0.5f, savedSweep.m_centerOfMass0.Y / GameUnitsPerMetre, 1e-6f);
            Assert.AreEqual(0f, savedSweep.m_centerOfMass1.X / GameUnitsPerMetre, 1e-6f);
            Assert.AreEqual(0.5f, savedSweep.m_centerOfMass1.Y / GameUnitsPerMetre, 1e-6f);
            Assert.AreEqual(3f, savedSweep.m_centerOfMass1.Z / GameUnitsPerMetre, 1e-6f);
            Assert.AreEqual(10f, savedSweep.m_centerOfMass0.W);
            Assert.AreEqual(11f, savedSweep.m_centerOfMass1.W);
            Assert.AreEqual(MathF.Sqrt(1.5f), savedMotion.m_motionState.m_objectRadius / GameUnitsPerMetre, 1e-6f);

            Assert.AreEqual(0.4f, written.m_material.m_friction);
            Assert.AreEqual(0.25f, written.m_material.m_restitution);
            Assert.AreEqual((ushort)0x3ec0, BitConverter.HalfToUInt16Bits(written.m_material.m_rollingFrictionMultiplier));
            Assert.AreEqual((sbyte)2, written.m_material.m_responseType);
            Assert.AreEqual((ushort)0x3f19, BitConverter.HalfToUInt16Bits(savedMotion.m_motionState.m_linearDamping));
            Assert.AreEqual((ushort)0x3e00, BitConverter.HalfToUInt16Bits(savedMotion.m_motionState.m_angularDamping));
            Assert.AreEqual((ushort)0xbf00, BitConverter.HalfToUInt16Bits(savedMotion.m_gravityFactor));
            Assert.AreEqual((sbyte)4, written.m_collidable.m_broadPhaseHandle.m_objectQualityType);
            Assert.AreEqual(0x123498a4u, written.m_collidable.m_broadPhaseHandle.m_collisionFilterInfo);
            GC.KeepAlive(reopened);
            GC.KeepAlive(model);
        });

    [TestMethod]
    public void EditsSavedDynamicMotionWithoutChangingLiveFixedMotion() => WithScratchDirectory(directory =>
    {
        var fixture = CreateRig();
        var live = fixture.Rig.m_rigidBodies[2]!.m_motion;
        live.m_type = (byte)MotionType.MOTION_FIXED;
        live.m_savedMotion = new hkpMaxSizeMotion
        {
            m_type = (byte)MotionType.MOTION_BOX_INERTIA,
            m_inertiaAndMassInv = new Vector4(1f, 2f, 3f, 4f)
        };

        var model = OpenRig(directory, fixture);
        var ragdoll = model.Armature.Ragdoll!;
        var body = ragdoll.Bodies[2];
        Assert.ThrowsExactly<NotSupportedException>(() => ragdoll.PhysicsData.EditBodyPhysics(new BodyPhysicsEdit(body, 2f)));
        ragdoll.PhysicsData.EditBodyPhysics(new BodyPhysicsEdit(body, 2f,
            Motion: new BodyMotionEdit(QualityType: BodyQualityType.Critical, UseSavedDynamicState: true)));
        var state = body.GetPhysicsState();
        Assert.AreEqual(BodyMotionType.Fixed, state.LiveMotion.MotionType);
        Assert.IsNull(state.LiveMotion.MassKilograms);
        Assert.IsNull(state.LiveMotion.InertiaAtCenterOfMass);
        Assert.AreEqual(Vector4.Zero, state.LiveMotion.NativeInverseInertiaAndMass);
        Assert.IsNotNull(state.SavedMotion);
        Assert.AreEqual(BodyMotionType.BoxInertia, state.SavedMotion.MotionType);
        Assert.AreEqual(BodyQualityType.Critical, state.SavedMotion.QualityType);
        Assert.AreEqual(2f, state.SavedMotion.MassKilograms);

        string path = Path.Combine(directory, "saved-motion.hkx");
        SkeletonModel.WriteSkeleton(path, model);
        var root = (hkRootLevelContainer)Util.ReadHKX(path).Root;
        var bodySource = ((hkaRagdollInstance)root.m_namedVariants[1].m_variant!).m_rigidBodies[2]!;
        var saved = bodySource.m_motion.m_savedMotion;
        Assert.IsNotNull(saved);
        Assert.AreEqual((byte)MotionType.MOTION_FIXED, bodySource.m_motion.m_type);
        Assert.AreEqual(Vector4.Zero, bodySource.m_motion.m_inertiaAndMassInv);
        Assert.AreEqual((sbyte)0, bodySource.m_collidable.m_broadPhaseHandle.m_objectQualityType);
        Assert.AreEqual((ushort)5, bodySource.m_motion.m_savedQualityTypeIndex);
        Assert.AreEqual(new Vector4(1f, 2f, 3f, 0.5f), saved.m_inertiaAndMassInv);
        GC.KeepAlive(model);
    });
}
