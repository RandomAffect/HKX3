using System.Numerics;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace HKX3.Tests;

public partial class RagdollTests
{
    [TestMethod]
    public void ShapeOccurrenceCopiesSharedCompoundPathAndRefreshesBounds() => WithScratchDirectory(directory =>
    {
        var fixture = CreateRig();
        var system = ((hkpPhysicsData)fixture.Root.m_namedVariants[4].m_variant!).m_systems.Single()!;
        var child = new hkpSphereShape { m_radius = 0.5f * GameUnitsPerMetre };
        var list = new hkpListShape
        {
            m_childInfo = [new() { m_shape = child }, new() { m_shape = child, m_collisionFilterInfo = 27 }],
            m_aabbHalfExtents = new Vector4(0.5f * GameUnitsPerMetre)
        };
        fixture.Rig.m_rigidBodies[2]!.m_collidable.m_shape = list;
        var namedBody = CreateBody("Compound", Matrix4x4.Identity);
        namedBody.m_collidable.m_shape = list;
        system.m_rigidBodies = [.. system.m_rigidBodies, namedBody];

        var model = OpenRig(directory, fixture);
        var physics = model.Armature.Ragdoll!.PhysicsData;
        var named = physics.NamedColliders.Single().AsCollider();
        var ragdoll = physics.RagdollColliders[2].AsCollider();
        var original = ragdoll.Shape!;
        Assert.AreSame(original, named.Shape);
        Assert.AreSame(original.Children[0], original.Children[1]);

        var report = physics.SetCollisionShape(new ShapeLocation(named, [1]), new SphereGeometry(0.75f),
            new ShapeEditOptions(ShapeEditScope.ReplaceOccurrence));
        Assert.AreSame(named, report.AffectedColliders.Single());
        Assert.AreSame(original, ragdoll.Shape);
        var replacement = named.Shape!;
        Assert.AreNotSame(original, replacement);
        Assert.AreSame(original.Children[0], replacement.Children[0]);
        Assert.AreNotSame(original.Children[1], replacement.Children[1]);
        Assert.AreEqual(0.5f, ((SphereGeometry)original.Children[1].GetGeometry()).RadiusMetres, 1e-6f);
        Assert.AreEqual(0.75f, ((SphereGeometry)replacement.Children[1].GetGeometry()).RadiusMetres, 1e-6f);

        string destination = Path.Combine(directory, "compound.hkx");
        SkeletonModel.WriteSkeleton(destination, model);
        var native = (hkRootLevelContainer)Util.ReadHKX(destination).Root;
        var writtenSystem = ((hkpPhysicsData)native.m_namedVariants[4].m_variant!).m_systems.Single()!;
        var writtenNamed = writtenSystem.m_rigidBodies.Single(body => body?.m_name == "Compound")!;
        var writtenList = (hkpListShape)writtenNamed.m_collidable.m_shape!;
        Assert.AreEqual(27u, writtenList.m_childInfo[1].m_collisionFilterInfo);
        Assert.AreEqual(0.75f * GameUnitsPerMetre, writtenList.m_aabbHalfExtents.X, 1e-5f);
        Assert.AreEqual(MathF.Sqrt(3f) * 0.75f * GameUnitsPerMetre, writtenNamed.m_motion.m_motionState.m_objectRadius, 1e-4f);
    });

    [TestMethod]
    public void ShapeDensityRefitUpdatesStoredSphereMassAndInertia() => WithScratchDirectory(directory =>
    {
        var fixture = CreateRig();
        var source = fixture.Rig.m_rigidBodies[2]!;
        source.m_collidable.m_shape = new hkpSphereShape { m_radius = GameUnitsPerMetre };
        source.m_motion.m_type = (byte)MotionType.MOTION_SPHERE_INERTIA;
        source.m_motion.m_inertiaAndMassInv = Vector4.One;
        var model = OpenRig(directory, fixture);
        var physics = model.Armature.Ragdoll!.PhysicsData;
        var collider = physics.RagdollColliders[2].AsCollider();
        const float radius = 0.25f;
        const float density = 120f;
        physics.SetCollisionShape(new ShapeLocation(collider, []), new SphereGeometry(radius),
            new ShapeEditOptions(ShapeEditScope.EditSharedDefinition, MassPropertyPolicy.RefitAtDensity, density));

        string destination = Path.Combine(directory, "density.xml");
        SkeletonModel.WriteSkeleton(destination, model);
        var native = (hkRootLevelContainer)Util.ReadXML(destination).Root;
        var writtenBody = ((hkaRagdollInstance)native.m_namedVariants[1].m_variant!).m_rigidBodies[2]!;
        var writtenMotion = writtenBody.m_motion;
        double mass = 4.0 / 3.0 * Math.PI * radius * radius * radius * density;
        double inertia = 0.4 * mass * radius * radius * GameUnitsPerMetre * GameUnitsPerMetre;
        var inverse = writtenMotion.m_inertiaAndMassInv;
        Assert.AreEqual(1 / mass, inverse.W, 1e-7);
        Assert.AreEqual(1 / inertia, inverse.X, 1e-8);
        Assert.AreEqual(inverse.X, inverse.Y);
        Assert.AreEqual(inverse.X, inverse.Z);
        Assert.AreEqual(writtenMotion.m_motionState.m_transform.Translation,
            new Vector3(writtenMotion.m_motionState.m_sweptTransform.m_centerOfMass0.X,
                writtenMotion.m_motionState.m_sweptTransform.m_centerOfMass0.Y,
                writtenMotion.m_motionState.m_sweptTransform.m_centerOfMass0.Z));
    });
}
