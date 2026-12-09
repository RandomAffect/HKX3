using System.Numerics;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace HKX3.Tests;

public partial class RagdollTests
{
    [TestMethod]
    [DataRow(".hkx")]
    [DataRow(".xml")]
    public void InspectsCompanionRecordsAndPreservesSharedAndInlineIdentities(string extension) => WithScratchDirectory(directory =>
    {
        var fixture = CreateRig();
        var data = (hkpPhysicsData)fixture.Root.m_namedVariants[4].m_variant!;
        var bodyA = fixture.Rig.m_rigidBodies[0]!;
        var bodyB = fixture.Rig.m_rigidBodies[2]!;
        var action = new hkpDashpotAction { m_name = "Suspension", m_userData = 7, m_entityA = bodyA, m_entityB = bodyB };
        var bounds = new hkAabb { m_min = new(-2f, -3f, -4f, 0f), m_max = new(4f, 5f, 6f, 0f) };
        var phantom = new hkpAabbPhantom { m_name = "Sensor", m_aabb = bounds };
        var contact = new hkpSerializedAgentNnEntry
        {
            m_bodyA = bodyA, m_bodyB = bodyB, m_agentType = (sbyte)SerializedAgentType.BOX_BOX_AGENT3,
            m_propertiesStream = [2, 7, 11], m_version = 1,
            m_contactPoints = [CreatePoint(), CreatePoint()]
        };
        data.m_worldCinfo = new hkpWorldCinfo
        {
            m_gravity = new Vector4(0f, -35f, 0f, 0f),
            m_solverIterations = 8, m_collisionTolerance = 0.125f
        };
        data.m_systems = [new hkpPhysicsSystemWithContacts
        {
            m_name = "Companion", m_userData = 91, m_active = true,
            m_rigidBodies = [bodyB, bodyA, fixture.Rig.m_rigidBodies[1]],
            m_actions = [action, null, action], m_phantoms = [null, phantom], m_contacts = [contact, null, contact]
        }];
        var pack = new PackFile(HKXHeader.SkyrimSE(), fixture.Root, []);
        string source = Path.Combine(directory, "companion" + extension);
        if (extension == ".hkx")
        {
            using var binary = File.Create(source);
            using var sidecar = File.Create(source + ".ids.json");
            Util.WriteHKX(pack, binary, sidecar);
        }
        else
        {
            Util.WriteXML(pack, source);
        }

        var model = SkeletonModel.ReadSkeleton(source);
        var companion = model.Armature.Ragdoll!.PhysicsData.GetCompanionState()!;
        Assert.AreEqual("Companion", companion.Name);
        Assert.AreEqual("hkpPhysicsSystemWithContacts", companion.System.TypeName);
        Assert.AreEqual(91ul, companion.UserData);
        Assert.IsTrue(companion.IsActive);
        Assert.IsNotNull(companion.WorldSettings);
        Assert.AreEqual(-35f, companion.WorldSettings.NativeGravity.Y);
        Assert.AreEqual(8, companion.WorldSettings.SolverIterations);
        Assert.AreEqual(0.125f, companion.WorldSettings.NativeCollisionTolerance);
        Assert.AreEqual("Suspension", companion.Actions[0]!.Value.Name);
        Assert.IsNull(companion.Actions[1]);
        Assert.AreEqual(companion.Actions[0], companion.Actions[2]);
        Assert.IsNull(companion.Phantoms[0]);
        Assert.AreEqual(bounds.m_max, companion.Phantoms[1]!.NativeBounds!.Value.Max);
        var contactState = companion.Contacts[0]!;
        Assert.AreEqual(pack.GetObjectId(bodyA), contactState.BodyA!.Value.ObjectId);
        Assert.AreEqual(pack.GetObjectId(bodyB), contactState.BodyB!.Value.ObjectId);
        Assert.AreEqual(contactState.Identity, companion.Contacts[2]!.Identity);
        Assert.IsNull(companion.Contacts[1]);
        CollectionAssert.AreEqual(new byte[] { 2, 7, 11 }, contactState.NativeProperties.ToArray());
        Assert.AreEqual(contactState.ContactPoints[0].Position, contactState.ContactPoints[1].Position);
        Assert.AreNotEqual(contactState.ContactPoints[0].Identity, contactState.ContactPoints[1].Identity);

        string saved = Path.Combine(directory, "saved" + extension);
        if (extension == ".hkx")
            File.Copy(source + ".ids.json", saved + ".ids.json");
        SkeletonModel.WriteSkeleton(saved, model);
        CollectionAssert.AreEqual(File.ReadAllBytes(source), File.ReadAllBytes(saved));
        var reopened = SkeletonModel.ReadSkeleton(saved);
        var reread = reopened.Armature.Ragdoll!.PhysicsData.GetCompanionState()!;
        Assert.AreEqual(companion.System, reread.System);
        CollectionAssert.AreEqual(contactState.ContactPoints.ToArray(), reread.Contacts[0]!.ContactPoints.ToArray());
        GC.KeepAlive(reopened);
        GC.KeepAlive(model);

        static hkContactPoint CreatePoint() => new()
        {
            m_position = new Vector4(2f, 3f, 4f, 5f), m_separatingNormal = new Vector4(1f, 0f, 0f, -1f)
        };
    });
}
