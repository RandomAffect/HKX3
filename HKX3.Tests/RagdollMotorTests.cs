using System.Numerics;
using HKX3.Tests.Support;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace HKX3.Tests;

public partial class RagdollTests
{
    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void InspectsAndEditsSharedMotorParametersAcrossFormats(bool binaryInput) => WithScratchDirectory(directory =>
    {
        var fixture = CreateRig();
        var angular = ((hkpRagdollConstraintData)fixture.Rig.m_constraints[0]!.m_data!).m_atoms.m_ragdollMotors;
        angular.m_isEnabled = true;
        angular.m_target_bRca = Matrix4x4.CreateRotationZ(0.25f);
        var prismatic = new hkpPrismaticConstraintData();
        fixture.Rig.m_constraints[1]!.m_data = prismatic;
        var linear = prismatic.m_atoms.m_motor;
        linear.m_isEnabled = true;
        linear.m_motorAxis = 2;
        linear.m_targetPosition = 2f * GameUnitsPerMetre;

        var spring = new hkpSpringDamperConstraintMotor
        {
            m_type = (sbyte)MotorType.TYPE_SPRING_DAMPER,
            m_minForce = -2f * GameUnitsPerMetre,
            m_maxForce = 4f * GameUnitsPerMetre,
            m_springConstant = 11f,
            m_springDamping = 3f
        };
        angular.m_motors[0] = linear.m_motor = spring;
        angular.m_motors[1] = new hkpVelocityConstraintMotor
        {
            m_type = (sbyte)MotorType.TYPE_VELOCITY, m_minForce = -20f, m_maxForce = 30f, m_tau = 0.4f,
            m_velocityTarget = -MathF.PI, m_useVelocityTargetFromConstraintTargets = true
        };
        angular.m_motors[2] = new hkpCallbackConstraintMotor
        {
            m_type = 127, m_minForce = -float.MaxValue, m_maxForce = float.MaxValue,
            m_callbackType = 42, m_userData0 = ulong.MaxValue, m_userData1 = 6, m_userData2 = 7
        };

        string source = Path.Combine(directory, binaryInput ? "motors.hkx" : "motors.xml");
        if (binaryInput)
            File.WriteAllBytes(source, PackFileFixture.WriteHKX(fixture.Root, HKXHeader.SkyrimSE()));
        else
            Util.WriteXML(new PackFile(HKXHeader.SkyrimSE(), fixture.Root, []), source);
        var model = SkeletonModel.ReadSkeleton(source, out var original, out var binding);
        var physics = model.Armature.Ragdoll!.PhysicsData;
        var angularDefinition = physics.JointConstraints[0].RagdollDefinition!;
        var linearDefinition = physics.JointConstraints[1].RagdollDefinition!;
        var angularSpring = angularDefinition.MotorSlots[0];
        var linearSpring = linearDefinition.MotorSlots.Single();
        Assert.AreSame(angularSpring.Motor, linearSpring.Motor);
        Assert.AreEqual(MotorCoordinate.Angular, angularSpring.Coordinate);
        Assert.AreEqual(angular.m_target_bRca.M12, angularSpring.TargetOrientation!.Value.M12);
        Assert.AreEqual(angular.m_target_bRca.M21, angularSpring.TargetOrientation.Value.M21);
        Assert.IsTrue(angularSpring.Enabled == true);
        Assert.AreEqual(MotorCoordinate.Linear, linearSpring.Coordinate);
        Assert.AreEqual(2, linearSpring.AxisIndex);
        Assert.AreEqual(2f, linearSpring.TargetPositionMetres!.Value, 1e-6f);
        Assert.AreEqual((-2f, 4f), linearSpring.GetEffortLimits());
        Assert.AreEqual((11f, 3f), linearSpring.GetLinearSpringDamperCoefficients());
        Assert.IsNull(angularSpring.GetLinearSpringDamperCoefficients());

        var velocitySlot = angularDefinition.MotorSlots[1];
        Assert.AreEqual(-180f, velocitySlot.GetVelocityTarget()!.Value, 1e-5f);
        var velocity = (VelocityConstraintMotorDefinition)velocitySlot.Motor!.GetDefinition();
        Assert.IsTrue(velocity.UseVelocityTargetFromConstraintTargets);
        var callback = angularDefinition.Motors[2]!;
        var callbackState = (CallbackConstraintMotorDefinition)callback.GetNativeDefinition();
        Assert.AreEqual((sbyte)127, callbackState.TypeDiscriminator);
        Assert.AreEqual(ulong.MaxValue, callbackState.UserData0);

        string noOp = Path.Combine(directory, "unchanged.xml");
        SkeletonModel.WriteSkeleton(noOp, model);
        var originalRig = binding.Ragdoll!;
        var originalAngular = ((hkpRagdollConstraintData)originalRig.m_constraints[0]!.m_data!).m_atoms.m_ragdollMotors;
        var preserved = Util.ReadXML(noOp);
        var preservedBits = ((hkpRagdollConstraintData)SkeletonAssetProfile.Bind(preserved).Ragdoll!.m_constraints[0]!.m_data!)
            .m_atoms.m_ragdollMotors;
        Assert.AreEqual(original.GetObjectId(originalAngular), preserved.GetObjectId(preservedBits));
        Assert.AreEqual(original.GetObjectId(originalAngular.m_motors[0]!), preserved.GetObjectId(preservedBits.m_motors[0]!));

        Assert.ThrowsExactly<InvalidOperationException>(() => physics.SetMotorLink(new MotorLinkEdit(linearSpring.Slot, null)));
        Assert.ThrowsExactly<ArgumentException>(() => physics.EditMotor(linearSpring.Motor!,
            new SpringDamperConstraintMotorPatch(MinEffortNative: 0f, MaxEffortNative: -1f, SpringConstantNative: 99f)));
        Assert.AreEqual((11f, 3f), linearSpring.GetLinearSpringDamperCoefficients());
        var edit = physics.EditMotor(linearSpring.Motor!, new SpringDamperConstraintMotorPatch(SpringDampingNative: 5f));
        Assert.HasCount(2, edit.AffectedConstraints);
        CollectionAssert.AreEquivalent(new[] { angularSpring.Slot, linearSpring.Slot }, edit.AffectedMotorSlots.ToArray());
        physics.EditMotor(velocitySlot.Motor, new VelocityConstraintMotorPatch(UseVelocityTargetFromConstraintTargets: false));
        physics.EditMotor(callback, new CallbackConstraintMotorPatch(UserData1: 100));

        string output = Path.Combine(directory, binaryInput ? "edited.xml" : "edited.hkx");
        SkeletonModel.WriteSkeleton(output, model);
        var reread = SkeletonModel.ReadSkeleton(output);
        var joints = reread.Armature.Ragdoll!.PhysicsData.JointConstraints;
        var slots = joints[0].RagdollDefinition!.MotorSlots;
        var savedLinear = joints[1].RagdollDefinition!.MotorSlots.Single();
        Assert.AreSame(slots[0].Motor, savedLinear.Motor);
        Assert.AreEqual((11f, 5f), savedLinear.GetLinearSpringDamperCoefficients());
        Assert.AreEqual(velocity with { UseVelocityTargetFromConstraintTargets = false }, slots[1].Motor!.GetDefinition());
        Assert.AreEqual(callbackState with { UserData1 = 100 }, slots[2].Motor!.GetDefinition());
        GC.KeepAlive(model);
        GC.KeepAlive(reread);
    });

    [TestMethod]
    public void ReportsWrappedMotorEffectsAndGuardsMixedSlotMetricEdits() => WithScratchDirectory(directory =>
    {
        var fixture = CreateRig();
        var rig = fixture.Rig;
        var prismatic = new hkpPrismaticConstraintData();
        rig.m_constraints[0]!.m_data = prismatic;
        var child = new hkpLimitedHingeConstraintData();
        rig.m_constraints[1]!.m_data = new hkpMalleableConstraintData { m_constraintData = child, m_strength = 0.5f };
        var system = ((hkpPhysicsData)fixture.Root.m_namedVariants[4].m_variant!).m_systems.Single()!;
        var companionJoint = CreateConstraint("Companion fork", rig.m_rigidBodies[2]!, rig.m_rigidBodies[0]!);
        companionJoint.m_data = prismatic;
        system.m_constraints = [companionJoint];
        var position = new hkpPositionConstraintMotor
        {
            m_type = (sbyte)MotorType.TYPE_POSITION, m_minForce = -10, m_maxForce = 20,
            m_constantRecoveryVelocity = GameUnitsPerMetre
        };
        prismatic.m_atoms.m_motor.m_motor = position;
        child.m_atoms.m_angMotor.m_motor = position;
        var privateDefinition = new hkpGenericConstraintData();
        privateDefinition.m_scheme.m_motors = [position];

        string source = Path.Combine(directory, "wrapped-motor.xml");
        var pack = new PackFile(HKXHeader.SkyrimSE(), fixture.Root, [], [privateDefinition]);
        string privateId = pack.GetObjectId(privateDefinition);
        Util.WriteXML(pack, source);
        var model = SkeletonModel.ReadSkeleton(source);
        CollectionAssert.Contains(model.GetObjectIdentities().ToArray(), new HkxObjectIdentity(privateId, nameof(hkpGenericConstraintData)));
        var ragdoll = model.Armature.Ragdoll!;
        var physics = ragdoll.PhysicsData;
        var slot = physics.JointConstraints[0].RagdollDefinition!.MotorSlots.Single();
        var childHandle = ((MalleableConstraintData)ragdoll.Constraints[1].Definition.GetAuthoredData()).Child!;
        var childSlot = childHandle.MotorSlots.Single().Slot;
        var companion = physics.JointConstraints[0].PhysicsSystemInstance!;
        Assert.AreSame(slot.Slot.Constraint, companion.Definition);
        Assert.AreEqual(1f, slot.GetConstantRecoveryVelocity()!.Value, 1e-6f);
        Assert.IsInstanceOfType<NativePositionConstraintMotorDefinition>(slot.Motor!.GetDefinition());
        Assert.ThrowsExactly<NotSupportedException>(() => physics.EditMotor(slot.Motor, new PositionConstraintMotorPatch(MaxTorqueNewtonMetres: 4f)));
        var edit = physics.EditMotor(slot.Motor, new NativePositionConstraintMotorPatch(MaxEffortNative: 30f));
        CollectionAssert.AreEquivalent(new[] { ragdoll.Constraints[0], ragdoll.Constraints[1], companion }, edit.AffectedConstraints.ToArray());
        CollectionAssert.AreEquivalent(new[] { slot.Slot, childSlot }, edit.AffectedMotorSlots.ToArray());
        Assert.AreEqual(30f, ((NativePositionConstraintMotorDefinition)slot.Motor.GetDefinition()).MaxEffortNative);

        var (created, linkEdit) = physics.CreateMotorAndSetLink(new VelocityConstraintMotorDefinition(-10f, 20f, 0.25f,
            -2f * GameUnitsPerMetre, false), slot.Slot);
        var replacement = slot.Slot.Constraint.MotorSlots.Single();
        Assert.AreSame(created, replacement.Motor);
        Assert.AreEqual(-2f, replacement.GetVelocityTarget()!.Value, 1e-6f);
        Assert.IsEmpty(linkEdit.AffectedMotorSlots);
        CollectionAssert.AreEquivalent(new[] { slot.Slot, childSlot }, edit.AffectedMotorSlots.ToArray());
        GC.KeepAlive(model);
    });

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void PoweredChainMotorSlotsKeepLinkIndicesAndUnresolvedUnits(bool binaryInput) => WithScratchDirectory(directory =>
    {
        var fixture = CreateRig();
        var motor = new hkpVelocityConstraintMotor
        {
            m_type = (sbyte)MotorType.TYPE_VELOCITY, m_minForce = -10f, m_maxForce = 10f, m_velocityTarget = 3f
        };
        var first = new hkpPoweredChainDataConstraintInfo { m_aTc = Quaternion.Identity, m_bTc = Quaternion.Identity };
        var second = new hkpPoweredChainDataConstraintInfo
        {
            m_aTc = Quaternion.Identity, m_bTc = Quaternion.Identity, m_switchBodies = true
        };
        first.m_motors[0] = motor;
        second.m_motors[2] = motor;
        fixture.Rig.m_constraints =
        [
            new hkpConstraintChainInstance
            {
                m_chainedEntities = fixture.Rig.m_rigidBodies.Cast<hkpEntity?>().ToArray(),
                m_data = new hkpPoweredChainData { m_infos = [first, second] }
            }
        ];

        string source = Path.Combine(directory, binaryInput ? "powered-chain.hkx" : "powered-chain.xml");
        if (binaryInput)
            File.WriteAllBytes(source, PackFileFixture.WriteHKX(fixture.Root, HKXHeader.SkyrimSE()));
        else
            Util.WriteXML(new PackFile(HKXHeader.SkyrimSE(), fixture.Root, []), source);
        var model = SkeletonModel.ReadSkeleton(source);
        var ragdoll = model.Armature.Ragdoll!;
        var chain = ragdoll.Constraints.Single();
        var slots = chain.Definition.MotorSlots;
        Assert.HasCount(6, slots);
        Assert.AreSame(slots[0].Motor, slots[5].Motor);
        Assert.IsNull(slots[1].Motor);
        Assert.AreEqual(5, slots[5].Slot.Index);
        Assert.AreEqual(1, slots[5].ChainLinkIndex);
        Assert.AreEqual(2, slots[5].AxisIndex);
        Assert.IsTrue(slots[5].SwitchBodies == true);
        Assert.AreEqual(MotorCoordinate.Unspecified, slots[5].Coordinate);
        Assert.IsNull(slots[5].GetVelocityTarget());
        Assert.AreEqual(3f, ((VelocityConstraintMotorDefinition)slots[5].Motor!.GetDefinition()).VelocityTargetNative);

        var edit = ragdoll.PhysicsData.EditMotor(slots[5].Motor!, new VelocityConstraintMotorPatch(VelocityTargetNative: 6f));
        Assert.AreSame(chain, edit.AffectedConstraints.Single());
        CollectionAssert.AreEqual(new[] { slots[0].Slot, slots[5].Slot }, edit.AffectedMotorSlots.ToArray());
        Assert.ThrowsExactly<NotSupportedException>(() => ((IList<MotorSlot>)edit.AffectedMotorSlots)[0] = slots[1].Slot);
        GC.KeepAlive(model);
    });
}
