using System.Numerics;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace HKX3.Tests;

public partial class RagdollTests
{
    [TestMethod]
    [DataRow(".hkx")]
    [DataRow(".xml")]
    public void ProjectsPrismaticFramesForcesAndLimitsOnlyRotations(string extension) => WithScratchDirectory(directory =>
    {
        var fixture = CreateRig();
        var prismatic = new hkpPrismaticConstraintData();
        var slider = prismatic.m_atoms;
        slider.m_transforms.m_transformA = Matrix4x4.CreateTranslation(0, GameUnitsPerMetre, 0);
        slider.m_transforms.m_transformB = Matrix4x4.Identity;
        slider.m_linLimit.m_min = -2 * GameUnitsPerMetre;
        slider.m_linLimit.m_max = 4 * GameUnitsPerMetre;
        slider.m_linLimit.m_axisIndex = 2;
        slider.m_friction.m_frictionAxis = 2;
        slider.m_friction.m_maxFrictionForce = 8 * GameUnitsPerMetre;
        var hinge = new hkpHingeLimitsData();
        hinge.m_atoms.m_rotations.m_rotationA = Matrix4x4.CreateRotationZ(MathF.PI / 2);
        hinge.m_atoms.m_rotations.m_rotationB = Matrix4x4.Identity;
        hinge.m_atoms.m_angLimit.m_minAngle = -MathF.PI / 3;
        hinge.m_atoms.m_angLimit.m_maxAngle = MathF.PI / 2;
        fixture.Rig.m_constraints[0]!.m_data = prismatic;
        fixture.Rig.m_constraints[1]!.m_data = hinge;

        var model = OpenConstraintFixture(directory, fixture, extension);
        var constraints = model.Armature.Ragdoll!.Constraints;
        var travel = (PrismaticConstraintData)constraints[0].Definition.GetAuthoredData();
        Assert.AreEqual(travel.Frames, constraints[0].GetEndpointFrames());
        Assert.AreEqual(1f, travel.Frames.A.TranslationMetres.Y, 1e-6f);
        Assert.AreEqual((byte)2, travel.Limit.Axis);
        Assert.AreEqual(-2f, travel.Limit.MinMetres, 1e-6f);
        Assert.AreEqual(4f, travel.Limit.MaxMetres, 1e-6f);
        Assert.AreEqual(8f, travel.Friction.MaxForceNewtons, 1e-6f);
        var limits = (HingeLimitsConstraintData)constraints[1].Definition.GetAuthoredData();
        var angle = (HingeLimits)constraints[1].Definition.GetLimits();
        Assert.AreEqual(-60f, angle.MinDegrees, 1e-4f);
        Assert.AreEqual(90f, angle.MaxDegrees, 1e-4f);
        Assert.AreEqual(1f, Vector3.Transform(Vector3.UnitX, limits.Rotations.A).Y, 1e-6f);
        Assert.ThrowsExactly<NotSupportedException>(() => constraints[1].GetEndpointFrames());

        string destination = Path.Combine(directory, "saved" + extension);
        SkeletonModel.WriteSkeleton(destination, model);
        var saved = SkeletonModel.ReadSkeleton(destination);
        Assert.AreEqual(travel, saved.Armature.Ragdoll!.Constraints[0].Definition.GetAuthoredData());
        GC.KeepAlive(model);
    });

    [TestMethod]
    [DataRow(".hkx")]
    [DataRow(".xml")]
    public void JointFramePatchUpdatesSharedDefinitionWithoutChangingEndpoints(string extension) => WithScratchDirectory(directory =>
    {
        var fixture = CreateRig();
        var source = fixture.Rig.m_constraints[0]!;
        var shared = new hkpConstraintInstance { m_name = "Companion fork", m_data = source.m_data };
        shared[0] = source[0];
        shared[1] = source[1];
        var data = (hkpPhysicsData)fixture.Root.m_namedVariants[4].m_variant!;
        data.m_systems.Single()!.m_constraints = [shared];

        var model = OpenConstraintFixture(directory, fixture, extension);
        var ragdoll = model.Armature.Ragdoll!;
        var instance = ragdoll.Constraints[0];
        var companion = ragdoll.PhysicsData.JointConstraints[0].PhysicsSystemInstance!;
        var definition = instance.Definition;
        string definitionId = definition.ObjectId;
        var endpoints = instance.Endpoints;
        var otherFrames = ragdoll.Constraints[1].GetEndpointFrames();
        var frames = new JointEndpointFrames(
            new(new Vector3(1, -2, 0), new Quaternion(0, 0, 1, 0)),
            new(new Vector3(0, 0, 0.5f), new Quaternion(1, 0, 0, 0)));

        var result = ragdoll.PhysicsData.EditJointPhysics(new JointPhysicsEdit(definition, Frames: frames));
        CollectionAssert.AreEquivalent(new[] { instance, companion }, result.AffectedConstraints.ToArray());
        Assert.AreSame(definition, companion.Definition);
        Assert.AreEqual(endpoints, instance.Endpoints);
        Assert.AreEqual(frames, companion.GetEndpointFrames());
        Assert.AreEqual(otherFrames, ragdoll.Constraints[1].GetEndpointFrames());
        var invalid = frames with { B = frames.B with { Rotation = default } };
        Assert.ThrowsExactly<ArgumentException>(() =>
            ragdoll.PhysicsData.EditJointPhysics(new JointPhysicsEdit(definition, Frames: invalid)));
        Assert.AreEqual(frames, instance.GetEndpointFrames());

        string destination = Path.Combine(directory, "joint-frames" + extension);
        SkeletonModel.WriteSkeleton(destination, model, writeSidecar: extension == ".hkx");
        var reopened = SkeletonModel.ReadSkeleton(destination);
        var savedJoint = reopened.Armature.Ragdoll!.PhysicsData.JointConstraints[0];
        Assert.AreSame(savedJoint.RagdollDefinition, savedJoint.PhysicsSystemDefinition);
        Assert.AreEqual(definitionId, savedJoint.RagdollDefinition!.ObjectId);
        Assert.AreEqual(endpoints.A.ObjectId, savedJoint.RagdollInstance!.Endpoints.A.ObjectId);
        Assert.AreEqual(endpoints.B.ObjectId, savedJoint.RagdollInstance.Endpoints.B.ObjectId);

        var saved = extension == ".hkx" ? Util.ReadHKX(destination) : Util.ReadXML(destination);
        var nativeRig = (hkaRagdollInstance)((hkRootLevelContainer)saved.Root).m_namedVariants[1].m_variant!;
        var atoms = ((hkpRagdollConstraintData)nativeRig.m_constraints[0]!.m_data!).m_atoms.m_transforms;
        Assert.AreEqual(new Vector3(GameUnitsPerMetre, -2 * GameUnitsPerMetre, 0), atoms.m_transformA.Translation);
        Assert.AreEqual(new Vector3(0, 0, GameUnitsPerMetre / 2), atoms.m_transformB.Translation);
        Assert.AreEqual(-Vector3.UnitX, Vector3.TransformNormal(Vector3.UnitX, atoms.m_transformA));
        Assert.AreEqual(-Vector3.UnitY, Vector3.TransformNormal(Vector3.UnitY, atoms.m_transformB));
        GC.KeepAlive(reopened);
        GC.KeepAlive(model);
    });

    [TestMethod]
    [DataRow(".hkx")]
    [DataRow(".xml")]
    public void PairsChainsByAllOrderedBodiesAndRetainsInheritedEndpointSlots(string extension) => WithScratchDirectory(directory =>
    {
        var fixture = CreateRig();
        var rig = fixture.Rig;
        var system = ((hkpPhysicsData)fixture.Root.m_namedVariants[4].m_variant!).m_systems[0]!;
        var root = rig.m_rigidBodies[2]!;
        var fork = rig.m_rigidBodies[0]!;
        var spare = rig.m_rigidBodies[1]!;
        var definition = new hkpStiffSpringChainData
        {
            m_infos = [new() { m_springLength = GameUnitsPerMetre }, new() { m_springLength = GameUnitsPerMetre },
                new() { m_springLength = 2 * GameUnitsPerMetre }]
        };
        var primary = new hkpConstraintChainInstance { m_name = "Ragdoll chain", m_data = definition,
            m_chainedEntities = [root, fork, spare, root] };
        primary[0] = spare;
        primary[1] = fork;
        primary.m_action = new hkpConstraintChainInstanceAction { m_name = "Chain action", m_userData = 42, m_constraintInstance = primary };
        var different = new hkpConstraintChainInstance { m_name = "Different last body", m_data = definition,
            m_chainedEntities = [root, fork, spare, fork] };
        var matching = new hkpConstraintChainInstance { m_name = "Matching chain", m_data = definition,
            m_chainedEntities = [root, fork, spare, root] };
        rig.m_constraints = [primary];
        system.m_constraints = [different, matching];
        var model = OpenConstraintFixture(directory, fixture, extension);
        var ragdoll = model.Armature.Ragdoll!;
        var physics = ragdoll.PhysicsData;
        var constraint = ragdoll.Constraints.Single();
        var companion = physics.JointConstraints[0].PhysicsSystemInstance!;
        Assert.AreEqual("Matching chain", companion.Name);
        Assert.AreEqual("Different last body", physics.JointConstraints[1].PhysicsSystemInstance!.Name);
        Assert.AreEqual("Spare body", constraint.Endpoints.A.Name);
        Assert.AreEqual("Root body", companion.Endpoints.A.Name);
        CollectionAssert.AreEqual(new[] { "Root body", "Fork body", "Spare body", "Root body" },
            constraint.OrderedBodies.Select(body => body.Name).ToArray());
        Assert.AreSame(constraint.OrderedBodies[0], constraint.OrderedBodies[3]);
        Assert.AreSame(constraint.Definition, companion.Definition);
        var links = ((StiffSpringChainConstraintData)constraint.Definition.GetAuthoredData()).Links;
        Assert.AreEqual(1f, links[0].RestLengthMetres, 1e-6f);
        Assert.AreEqual(2f, links[2].RestLengthMetres, 1e-6f);
        Assert.AreEqual(42UL, constraint.ChainAction!.Value.UserData);
        Assert.ThrowsExactly<NotSupportedException>(() =>
            physics.SetConstraintDefinitionLink(new ConstraintDefinitionLinkEdit(constraint, companion.Definition)));

        string savedPath = Path.Combine(directory, "saved" + extension);
        SkeletonModel.WriteSkeleton(savedPath, model);
        var saved = SkeletonModel.ReadSkeleton(savedPath);
        var savedRagdoll = saved.Armature.Ragdoll!;
        Assert.AreEqual(companion.Name, savedRagdoll.PhysicsData.JointConstraints[0].PhysicsSystemInstance!.Name);
        if (extension == ".xml")
            Assert.AreEqual(constraint.ChainAction.Value.ObjectId, savedRagdoll.Constraints[0].ChainAction!.Value.ObjectId);
        GC.KeepAlive(model);
    });

    [TestMethod]
    [DataRow(".hkx")]
    [DataRow(".xml")]
    public void ExposesSharedWrapperChildrenNativeGenericSlotsAndModifierOrder(string extension) => WithScratchDirectory(directory =>
    {
        var fixture = CreateRig();
        var motor = new hkpPositionConstraintMotor();
        var generic = new hkpGenericConstraintData();
        generic.m_scheme.m_commands = [4, 13];
        generic.m_scheme.m_data = [new Vector4(1, -2, 3, 4)];
        generic.m_scheme.m_motors = [motor, null, motor];
        var settings = new hkpBreakableConstraintData
        {
            m_constraintData = generic, m_solverResultLimit = 37f, m_removeWhenBroken = true
        };
        fixture.Rig.m_constraints[0]!.m_data = new hkpMalleableConstraintData { m_constraintData = settings, m_strength = 0.25f };
        fixture.Rig.m_constraints[1]!.m_data = generic;
        fixture.Rig.m_constraints[0]!.m_constraintModifiers = new hkpMovingSurfaceModifierConstraintAtom
        {
            m_velocity = new Vector4(0, GameUnitsPerMetre, 0, 11),
            m_child = new hkpSoftContactModifierConstraintAtom { m_maxAcceleration = 2 * GameUnitsPerMetre, m_tau = 0.25f }
        };

        var model = OpenConstraintFixture(directory, fixture, extension);
        var constraints = model.Armature.Ragdoll!.Constraints;
        var malleable = (MalleableConstraintData)constraints[0].Definition.GetAuthoredData();
        var breakable = (BreakableConstraintData)malleable.Child!.GetAuthoredData();
        Assert.AreEqual(0.25f, malleable.Strength);
        Assert.AreEqual(37f, breakable.NativeSolverResultLimit);
        Assert.AreSame(constraints[1].Definition, breakable.Child);
        var scheme = (GenericConstraintData)breakable.Child!.GetAuthoredData();
        CollectionAssert.AreEqual(new[] { 4, 13 }, scheme.Opcodes.ToArray());
        Assert.AreEqual(new Vector4(1, -2, 3, 4), scheme.NativeOperands.Single());
        Assert.AreSame(scheme.Motors[0], scheme.Motors[2]);
        Assert.IsNotNull(scheme.Motors[0]);
        Assert.IsNull(scheme.Motors[1]);

        var modifiers = constraints[0].GetModifiers();
        Assert.HasCount(2, modifiers);
        var moving = (MovingSurfaceConstraintModifierData)modifiers[0];
        Assert.AreEqual(1f, moving.VelocityMetresPerSecond.Y, 1e-6f);
        Assert.AreEqual(11f, moving.NativeW);
        Assert.AreEqual(nameof(hkpSoftContactModifierConstraintAtom), moving.Info.ChildAtomTypeName);
        Assert.AreEqual(2f, ((SoftContactConstraintModifierData)modifiers[1]).MaxAccelerationMetresPerSecondSquared, 1e-6f);
        Assert.AreNotEqual(modifiers[0].Info.ObjectId, modifiers[1].Info.ObjectId);
        GC.KeepAlive(model);
    });

    [TestMethod]
    public void RejectsChainBodiesOutsideTheOwningSystem() => WithScratchDirectory(directory =>
    {
        var fixture = CreateRig();
        var system = ((hkpPhysicsData)fixture.Root.m_namedVariants[4].m_variant!).m_systems[0]!;
        var chain = new hkpConstraintChainInstance { m_data = new hkpBallSocketChainData(),
            m_chainedEntities = [system.m_rigidBodies[0], CreateBody("Outside", Matrix4x4.Identity)] };
        system.m_constraints = [chain];
        var error = Assert.ThrowsExactly<InvalidDataException>(() => OpenConstraintFixture(directory, fixture, ".hkx"));
        StringAssert.Contains(error.Message, "Companion constraint 0 chain body 1");
    });

    private static SkeletonModel OpenConstraintFixture(string directory, RigFixture fixture, string extension)
    {
        if (extension == ".hkx")
            return OpenRig(directory, fixture);
        string path = Path.Combine(directory, "source.xml");
        Util.WriteXML(new PackFile(HKXHeader.SkyrimSE(), fixture.Root, []), path);
        return SkeletonModel.ReadSkeleton(path);
    }
}
