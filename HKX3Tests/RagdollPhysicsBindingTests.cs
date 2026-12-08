using System.Numerics;
using System.Runtime.CompilerServices;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace HKX3.Tests;

public partial class RagdollTests
{
    [TestMethod]
    public void CompanionBindingRejectsMultipleSystemsWithSharedBodies() => WithScratchDirectory(directory =>
    {
        var fixture = CreateRig();
        var data = (hkpPhysicsData)fixture.Root.m_namedVariants[4].m_variant!;
        data.m_systems = [.. data.m_systems, new hkpPhysicsSystem
        {
            m_name = "Second candidate",
            m_rigidBodies = [fixture.Rig.m_rigidBodies[0]]
        }];

        var error = Assert.ThrowsExactly<InvalidDataException>(() => OpenRig(directory, fixture));
        StringAssert.Contains(error.Message, "More than one companion physics system");
    });

    [TestMethod]
    public void CompanionBindingPreservesUnrelatedSystemsAndUnmatchedJointOrder() => WithScratchDirectory(directory =>
    {
        var fixture = CreateRig();
        var data = (hkpPhysicsData)fixture.Root.m_namedVariants[4].m_variant!;
        var companion = data.m_systems.Single()!;
        var root = fixture.Rig.m_rigidBodies[2]!;
        var fork = fixture.Rig.m_rigidBodies[0]!;
        var spare = fixture.Rig.m_rigidBodies[1]!;
        var unrelatedBody = CreateBody(root.m_name!, Matrix4x4.Identity);
        data.m_systems = [new hkpPhysicsSystem { m_name = "Unrelated", m_rigidBodies = [unrelatedBody] }, companion];
        companion.m_constraints =
        [
            CreateConstraint("Candidate one", root, fork),
            CreateConstraint("Reversed", fork, root),
            CreateConstraint("Candidate two", root, fork),
            CreateConstraint("Unique", spare, root)
        ];

        var model = OpenRig(directory, fixture);
        var physics = model.Armature.Ragdoll!.PhysicsData;
        Assert.IsTrue(physics.HasCompanion);
        Assert.IsEmpty(physics.NamedColliders);
        Assert.HasCount(1, physics.Diagnostics);
        StringAssert.Contains(physics.Diagnostics[0], "Ambiguous companion match");

        var views = physics.JointConstraints;
        CollectionAssert.AreEqual(new string?[] { null, "Unique", "Candidate one", "Reversed", "Candidate two" },
            views.Select(joint => joint.PhysicsSystemInstance?.Name).ToArray());
        Assert.IsNotNull(views[0].RagdollInstance);
        Assert.IsNull(views[2].RagdollInstance);
        Assert.AreSame(views[0].Endpoints.A, views[3].Endpoints.B);
        Assert.AreSame(views[0].Endpoints.B, views[3].Endpoints.A);

        string destination = Path.Combine(directory, "unchanged.hkx");
        SkeletonModel.WriteSkeleton(destination, model);
        var native = (hkRootLevelContainer)Util.ReadHKX(destination).Root;
        var saved = (hkpPhysicsData)native.m_namedVariants[4].m_variant!;
        Assert.AreEqual("Unrelated", saved.m_systems[0]!.m_name);
        Assert.AreEqual(root.m_name, saved.m_systems[0]!.m_rigidBodies.Single()!.m_name);
        Assert.AreNotSame(saved.m_systems[0]!.m_rigidBodies.Single(), saved.m_systems[1]!.m_rigidBodies[0]);
        GC.KeepAlive(model);
    });

    [TestMethod]
    public void RetainedPhysicsViewsDoNotOwnTheSkeletonModel() => WithScratchDirectory(directory =>
    {
        var (owner, physics, collider, shape, joint, definition) = RetainOnlyPhysicsHandles(directory);
        GC.Collect();
        Assert.IsFalse(owner.TryGetTarget(out _));
        Assert.ThrowsExactly<InvalidOperationException>(() => _ = physics.HasCompanion);
        Assert.ThrowsExactly<InvalidOperationException>(() => _ = collider.Shape);
        Assert.ThrowsExactly<InvalidOperationException>(() => _ = shape.TypeName);
        Assert.ThrowsExactly<InvalidOperationException>(() => _ = joint.Endpoints);
        Assert.ThrowsExactly<InvalidOperationException>(() => _ = definition.Motors);
    });

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static (WeakReference<SkeletonModel>, PhysicsData, Collider, Shape, JointConstraint, Constraint)
        RetainOnlyPhysicsHandles(string directory)
    {
        var fixture = CreateRig();
        fixture.Rig.m_rigidBodies[0]!.m_collidable.m_shape = new hkpSphereShape { m_radius = GameUnitsPerMetre };
        var model = OpenRig(directory, fixture);
        var physics = model.Armature.Ragdoll!.PhysicsData;
        var collider = physics.RagdollColliders[0].AsCollider();
        var joint = physics.JointConstraints[0];
        return (new(model), physics, collider, collider.Shape!, joint, joint.RagdollDefinition!);
    }
}
