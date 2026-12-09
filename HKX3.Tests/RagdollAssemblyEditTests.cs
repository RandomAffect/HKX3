using System.Numerics;
using System.Text;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace HKX3.Tests;

public partial class RagdollTests
{
    [TestMethod]
    [DataRow(false, true)]
    [DataRow(true, true)]
    [DataRow(false, false)]
    [DataRow(true, false)]
    public void ShorterColliderNameKeepsBinaryAllocations(bool writeSidecar, bool crossesAlignment) => WithScratchDirectory(directory =>
    {
        string originalName = new('L', 49);
        string shorterName = crossesAlignment ? "Collider" : new string('S', 48);
        var initial = OpenRig(directory, CreateRig());
        initial.Armature.Ragdoll!.PhysicsData.AddNamedCollider(originalName,
            new RigidTransform(Vector3.Zero, Quaternion.Identity), new SphereGeometry(0.5f));
        string source = Path.Combine(directory, "named.hkx");
        SkeletonModel.WriteSkeleton(source, initial, writeSidecar);

        var model = SkeletonModel.ReadSkeleton(source);
        var physics = model.Armature.Ragdoll!.PhysicsData;
        var named = physics.NamedColliders.Single();
        var identities = model.GetObjectIdentities().ToArray();
        physics.RenameNamedCollider(named, shorterName);
        Assert.AreSame(named, physics.NamedColliders.Single());

        string destination = Path.Combine(directory, "renamed.hkx");
        SkeletonModel.WriteSkeleton(destination, model, writeSidecar);
        CollectionAssert.AreEquivalent(identities, model.GetObjectIdentities().ToArray());
        var sourceBytes = File.ReadAllBytes(source);
        var editedBytes = File.ReadAllBytes(destination);
        var comparedBytes = (byte[])editedBytes.Clone();
        var previousText = Encoding.ASCII.GetBytes(originalName + '\0');
        var newText = Encoding.ASCII.GetBytes(shorterName + '\0');
        int next = 0;
        int occurrences = 0;
        int relative;
        while ((relative = sourceBytes.AsSpan(next).IndexOf(previousText)) >= 0)
        {
            int offset = next + relative;
            CollectionAssert.AreEqual(newText, comparedBytes.AsSpan(offset, newText.Length).ToArray());
            sourceBytes.AsSpan(offset, previousText.Length).Clear();
            comparedBytes.AsSpan(offset, previousText.Length).Clear();
            next = offset + previousText.Length;
            occurrences++;
        }
        // The body, resource container, and shape-info child label each keep their own string allocation.
        Assert.AreEqual(3, occurrences);
        CollectionAssert.AreEqual(sourceBytes, comparedBytes);

        var reopened = SkeletonModel.ReadSkeleton(destination);
        var reopenedNamed = reopened.Armature.Ragdoll!.PhysicsData.NamedColliders.Single();
        Assert.AreEqual(shorterName, reopenedNamed.Name);
        if (writeSidecar)
            CollectionAssert.AreEquivalent(identities, reopened.GetObjectIdentities().ToArray());
        byte[]? sidecar = writeSidecar ? File.ReadAllBytes(destination + ".ids.json") : null;
        SkeletonModel.WriteSkeleton(destination, reopened, writeSidecar);
        CollectionAssert.AreEqual(editedBytes, File.ReadAllBytes(destination));
        if (sidecar is not null)
            CollectionAssert.AreEqual(sidecar, File.ReadAllBytes(destination + ".ids.json"));
        GC.KeepAlive(model);
        GC.KeepAlive(reopened);
    });

    [TestMethod]
    [DataRow(".hkx")]
    [DataRow(".xml")]
    public void CreatesCompanionExplicitlyWithSharedBodiesAndIndependentJoints(string extension) => WithScratchDirectory(directory =>
    {
        var fixture = CreateRig();
        fixture.Root.m_namedVariants.RemoveAt(4);
        var definition = (hkpRagdollConstraintData)fixture.Rig.m_constraints[0]!.m_data!;
        definition.m_atoms.m_coneLimit.m_maxAngle = MathF.PI / 4f;
        definition.m_atoms.m_ragdollMotors.m_isEnabled = true;
        definition.m_atoms.m_ragdollMotors.m_motors[0] = new hkpPositionConstraintMotor();

        var model = OpenRig(directory, fixture);
        var ragdoll = model.Armature.Ragdoll!;
        var physics = ragdoll.PhysicsData;
        var originalIds = model.GetObjectIdentities().ToArray();
        Assert.IsNull(physics.GetCompanionState());

        var edit = physics.CreateCompanionFromRagdoll();
        var companion = physics.GetCompanionState()!;
        Assert.AreEqual("Default Physics System", companion.Name);
        Assert.IsTrue(companion.IsActive);
        Assert.AreEqual(0UL, companion.UserData);
        Assert.IsNull(companion.WorldSettings);
        Assert.IsEmpty(companion.Actions);
        Assert.IsEmpty(companion.Phantoms);
        Assert.IsEmpty(physics.NamedColliders);
        Assert.IsEmpty(edit.RetiredIdentities);
        CollectionAssert.AreEqual(physics.JointConstraints.Select(joint => joint.PhysicsSystemInstance!).ToArray(),
            edit.AffectedConstraints.ToArray());

        var joint = physics.JointConstraints[0];
        var original = joint.RagdollInstance!;
        var copy = joint.PhysicsSystemInstance!;
        Assert.AreNotEqual(original.ObjectId, copy.ObjectId);
        Assert.AreNotEqual(original.Definition.ObjectId, copy.Definition.ObjectId);
        Assert.AreEqual(original.Endpoints, copy.Endpoints);
        Assert.AreEqual(original.GetEndpointFrames(), copy.GetEndpointFrames());
        Assert.AreEqual(45f, ((RagdollLimits)copy.Definition.GetLimits()).ConeMaxDegrees, 1e-5f);
        Assert.IsNotNull(original.Definition.MotorSlots[0].Motor);
        Assert.AreEqual(true, original.Definition.MotorSlots[0].Enabled);
        Assert.IsTrue(copy.Definition.MotorSlots.All(slot => slot.Motor is null && slot.Enabled == false));

        var stagedIds = model.GetObjectIdentities().ToArray();
        Assert.IsEmpty(physics.CreateCompanionFromRagdoll().AffectedConstraints);
        CollectionAssert.AreEquivalent(stagedIds, model.GetObjectIdentities().ToArray());
        model.Restore();
        Assert.IsNull(physics.GetCompanionState());
        Assert.ThrowsExactly<InvalidOperationException>(() => _ = copy.ObjectId);
        CollectionAssert.AreEquivalent(originalIds, model.GetObjectIdentities().ToArray());

        physics.CreateCompanionFromRagdoll();
        string path = Path.Combine(directory, "explicit-companion" + extension);
        SkeletonModel.WriteSkeleton(path, model, writeSidecar: extension == ".hkx");
        var reopened = SkeletonModel.ReadSkeleton(path);
        CollectionAssert.AreEquivalent(model.GetObjectIdentities().ToArray(), reopened.GetObjectIdentities().ToArray());
        Assert.AreNotEqual(companion.System.ObjectId, reopened.Armature.Ragdoll!.PhysicsData.GetCompanionState()!.System.ObjectId);
        var pack = extension == ".hkx" ? Util.ReadHKX(path) : Util.ReadXML(path);
        var root = (hkRootLevelContainer)pack.Root;
        var savedRig = root.m_namedVariants.Select(variant => variant.m_variant).OfType<hkaRagdollInstance>().Single();
        var savedSystem = root.m_namedVariants.Select(variant => variant.m_variant).OfType<hkpPhysicsData>().Single().m_systems.Single()!;
        Assert.HasCount(savedRig.m_rigidBodies.Count, savedSystem.m_rigidBodies);
        for (int index = 0; index < savedRig.m_rigidBodies.Count; index++)
            Assert.AreSame(savedRig.m_rigidBodies[index], savedSystem.m_rigidBodies[index]);
        Assert.HasCount(savedRig.m_constraints.Count, savedSystem.m_constraints);
        for (int index = 0; index < savedRig.m_constraints.Count; index++)
        {
            var source = savedRig.m_constraints[index]!;
            var companionJoint = savedSystem.m_constraints[index]!;
            Assert.AreSame(source[0], companionJoint[0]);
            Assert.AreSame(source[1], companionJoint[1]);
            Assert.AreNotSame(source.m_data, companionJoint.m_data);
        }
        GC.KeepAlive(reopened);
    });

    [TestMethod]
    [DataRow(".hkx")]
    [DataRow(".xml")]
    public void RelinksOnlyTargetShapeMetadataAndRetiresTheOldShapeAfterItsLastLink(string extension) => WithScratchDirectory(directory =>
    {
        var fixture = CreateRig();
        fixture.Rig.m_rigidBodies[2]!.m_collidable.m_shape = new hkpBoxShape { m_halfExtents = new Vector4(2f, 3f, 6f, 0f) };
        var compound = new hkpListShape { m_childInfo = [new() { m_shape = new hkpSphereShape { m_radius = 1f } }] };
        compound.m_enabledChildren.Storage[0] = 1;
        fixture.Rig.m_rigidBodies[1]!.m_collidable.m_shape = compound;

        var model = OpenRig(directory, fixture);
        var physics = model.Armature.Ragdoll!.PhysicsData;
        var fork = physics.RagdollColliders[0].AsCollider();
        var spare = physics.RagdollColliders[1].AsCollider();
        var root = physics.RagdollColliders[2].AsCollider();
        var (named, _) = physics.AddNamedCollider("Edited", new RigidTransform(Vector3.UnitY, Quaternion.Identity), new SphereGeometry(0.5f));
        var (unedited, _) = physics.AddNamedCollider("Unedited", new RigidTransform(Vector3.UnitZ, Quaternion.Identity), new SphereGeometry(0.75f));
        var target = named.AsCollider();
        var uneditedShape = unedited.AsCollider().Shape!;
        var replacement = root.Shape!;
        var oldShape = target.Shape!;
        string retiredId = oldShape.ObjectId;
        var originalIds = model.GetObjectIdentities().ToArray();

        physics.SetCollisionShapeLink(fork, oldShape);
        var firstRelink = physics.SetCollisionShapeLink(target, replacement);
        Assert.IsEmpty(firstRelink.RetiredIdentities);
        CollectionAssert.AreEquivalent(new[] { target, root }, firstRelink.AffectedColliders.ToArray());
        Assert.AreSame(replacement, target.Shape);
        Assert.AreSame(oldShape, fork.Shape);

        Assert.ThrowsExactly<NotSupportedException>(() => physics.SetCollisionShapeLink(target, spare.Shape!));
        Assert.AreSame(replacement, target.Shape);
        Assert.AreSame(oldShape, fork.Shape);
        CollectionAssert.AreEquivalent(originalIds, model.GetObjectIdentities().ToArray());

        var finalRelink = physics.SetCollisionShapeLink(fork, replacement);
        CollectionAssert.AreEqual(new[] { retiredId }, finalRelink.RetiredIdentities.ToArray());
        CollectionAssert.AreEquivalent(new[] { fork, target, root }, finalRelink.AffectedColliders.ToArray());
        Assert.AreSame(replacement, fork.Shape);
        Assert.AreSame(uneditedShape, unedited.AsCollider().Shape);
        Assert.ThrowsExactly<InvalidOperationException>(() => _ = oldShape.ObjectId);
        Assert.ThrowsExactly<InvalidOperationException>(() => physics.SetCollisionShapeLink(fork, oldShape));
        var expectedIds = originalIds.Where(identity => identity.ObjectId != retiredId).ToArray();
        CollectionAssert.AreEquivalent(expectedIds, model.GetObjectIdentities().ToArray());

        string path = Path.Combine(directory, "relinked" + extension);
        SkeletonModel.WriteSkeleton(path, model, writeSidecar: extension == ".hkx");
        var reopened = SkeletonModel.ReadSkeleton(path);
        var reopenedPhysics = reopened.Armature.Ragdoll!.PhysicsData;
        var foreignShape = reopenedPhysics.RagdollColliders[2].AsCollider().Shape!;
        var foreignCollider = reopenedPhysics.NamedColliders.Single(collider => collider.Name == "Edited").AsCollider();
        Assert.AreEqual(replacement.ObjectId, foreignShape.ObjectId);
        Assert.AreEqual(target.ObjectId, foreignCollider.ObjectId);
        Assert.ThrowsExactly<InvalidOperationException>(() => physics.SetCollisionShapeLink(fork, foreignShape));
        Assert.ThrowsExactly<InvalidOperationException>(() => physics.SetCollisionShapeLink(foreignCollider, replacement));
        Assert.AreSame(replacement, fork.Shape);
        CollectionAssert.AreEquivalent(expectedIds, model.GetObjectIdentities().ToArray());
        CollectionAssert.AreEquivalent(expectedIds, reopened.GetObjectIdentities().ToArray());

        var pack = extension == ".hkx" ? Util.ReadHKX(path) : Util.ReadXML(path);
        var body = pack.SortedObjects.OfType<hkpRigidBody>().Single(rigidBody => rigidBody.m_name == "Edited");
        var resources = pack.SortedObjects.OfType<hkMemoryResourceContainer>().Where(resource => resource.m_name is "Edited" or "Unedited");
        var metadata = resources.ToDictionary(resource => resource.m_name!, resource =>
            resource.m_resourceHandles.Select(handle => handle!.m_variant).OfType<hkpShapeInfo>().Single());
        var editedInfo = metadata["Edited"];
        Assert.AreSame(body.m_collidable.m_shape, editedInfo.m_shape);
        Assert.AreEqual(replacement.ObjectId, pack.GetAssignedObjectId(editedInfo.m_shape!));
        Assert.AreEqual(body.m_motion.m_motionState.m_transform, editedInfo.m_transform);
        Assert.AreEqual(GameUnitsPerMetre, editedInfo.m_transform.M42, 1e-5f);
        Assert.AreEqual(7f, body.m_motion.m_motionState.m_objectRadius, 1e-6f);
        CollectionAssert.AreEqual(new[] { "Edited" }, editedInfo.m_childShapeNames.ToArray());
        CollectionAssert.AreEqual(new[] { Matrix4x4.Identity }, editedInfo.m_childTransforms.ToArray());
        var uneditedInfo = metadata["Unedited"];
        Assert.AreEqual(uneditedShape.ObjectId, pack.GetAssignedObjectId(uneditedInfo.m_shape!));
        Assert.AreEqual(GameUnitsPerMetre, uneditedInfo.m_transform.M43, 1e-5f);
        CollectionAssert.AreEqual(new[] { "Unedited" }, uneditedInfo.m_childShapeNames.ToArray());
        GC.KeepAlive(reopened);
        GC.KeepAlive(model);
    });
}
