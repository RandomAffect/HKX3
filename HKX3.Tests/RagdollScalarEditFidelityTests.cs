using System.Buffers.Binary;
using System.Globalization;
using System.Text.Json;
using System.Xml.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace HKX3.Tests;

public partial class RagdollTests
{
    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void IsolatedConstraintScalarEditMatchesPatchedXmlAndBinary(bool editMotor) => WithScratchDirectory(directory =>
    {
        var fixture = CreateRig();
        var system = ((hkpPhysicsData)fixture.Root.m_namedVariants[4].m_variant!).m_systems.Single()!;
        var companion = CreateConstraint("Companion fork", fixture.Rig.m_rigidBodies[2]!, fixture.Rig.m_rigidBodies[0]!);
        system.m_constraints = [companion];
        var jointData = (hkpRagdollConstraintData)fixture.Rig.m_constraints[0]!.m_data!;
        var companionData = (hkpRagdollConstraintData)companion.m_data!;
        jointData.m_atoms.m_angFriction.m_maxFrictionTorque = 13.25f;
        companionData.m_atoms.m_angFriction.m_maxFrictionTorque = 91.5f;
        var motor = new hkpPositionConstraintMotor
        {
            m_type = (sbyte)MotorType.TYPE_POSITION, m_minForce = -120f, m_maxForce = 240f,
            m_tau = 0.25f, m_damping = 0.5f, m_proportionalRecoveryVelocity = 1.25f, m_constantRecoveryVelocity = 2f
        };
        jointData.m_atoms.m_ragdollMotors.m_motors[0] = motor;
        companionData.m_atoms.m_ragdollMotors.m_motors[1] = motor;

        var pack = new PackFile(HKXHeader.SkyrimSE(), fixture.Root, []);
        string source = Path.Combine(directory, "source.hkx");
        using (var binary = File.Create(source))
        using (var sidecar = File.Create(source + ".ids.json"))
            Util.WriteHKX(pack, binary, sidecar);
        string targetId = pack.GetObjectId(editMotor ? (IHavokObject)motor : jointData.m_atoms.m_angFriction);
        var originalEntries = ReadScalarFixtureSidecar(source + ".ids.json");
        var model = SkeletonModel.ReadSkeleton(source);
        var originalIds = model.GetObjectIdentities().ToArray();
        var ragdoll = model.Armature.Ragdoll!;
        var physics = ragdoll.PhysicsData;
        var pair = physics.JointConstraints.Single(joint => ReferenceEquals(joint.RagdollInstance, ragdoll.Constraints[0]));
        var ragdollJoint = pair.RagdollDefinition!;
        var companionJoint = pair.PhysicsSystemDefinition!;
        Assert.AreSame(ragdollJoint.Motors[0], companionJoint.Motors[1]);

        string xml = Path.Combine(directory, "rig.xml");
        SkeletonModel.WriteSkeleton(xml, model);
        var expectedXml = XDocument.Load(xml);
        const float metricFriction = 0.125f;
        const double unitsPerMetre = 69.99125;
        float oldScalar = editMotor ? 0.25f : 13.25f;
        float newScalar = editMotor ? 0.75f : (float)(metricFriction * unitsPerMetre * unitsPerMetre);
        string field = editMotor ? "tau" : "maxFrictionTorque";
        var xmlField = FindXmlField(FindXmlObject(expectedXml, targetId), field);
        Assert.AreEqual(oldScalar, float.Parse(xmlField.Value, CultureInfo.InvariantCulture));
        xmlField.Value = newScalar.ToString(CultureInfo.InvariantCulture);

        byte[] expectedBinary = File.ReadAllBytes(source);
        const int dataSectionStartField = 0x40 + 2 * 0x30 + 0x14;
        int dataStart = BinaryPrimitives.ReadInt32LittleEndian(expectedBinary.AsSpan(dataSectionStartField));
        int fieldOffset = editMotor ? 32 : 8;
        int scalarOffset = dataStart + originalEntries[targetId].Offset + fieldOffset;
        Assert.AreEqual(oldScalar, BinaryPrimitives.ReadSingleLittleEndian(expectedBinary.AsSpan(scalarOffset)));
        BinaryPrimitives.WriteSingleLittleEndian(expectedBinary.AsSpan(scalarOffset), newScalar);

        if (editMotor)
        {
            var result = physics.EditMotor(ragdollJoint.Motors[0]!, new PositionConstraintMotorPatch(Tau: newScalar));
            CollectionAssert.AreEquivalent(new[] { pair.RagdollInstance!, pair.PhysicsSystemInstance! },
                result.AffectedConstraints.ToArray());
        }
        else
        {
            var result = physics.EditJointPhysics(new JointPhysicsEdit(ragdollJoint, MaxFrictionTorqueNewtonMetres: metricFriction));
            Assert.AreSame(pair.RagdollInstance, result.AffectedConstraints.Single());
        }

        CollectionAssert.AreEquivalent(originalIds, model.GetObjectIdentities().ToArray());
        SkeletonModel.WriteSkeleton(xml, model);
        Assert.IsTrue(XNode.DeepEquals(expectedXml.Root, XDocument.Load(xml).Root));
        string binaryOutput = Path.Combine(directory, "edited.hkx");
        SkeletonModel.WriteSkeleton(binaryOutput, model, writeSidecar: true);
        CollectionAssert.AreEqual(expectedBinary, File.ReadAllBytes(binaryOutput));

        var savedEntries = ReadScalarFixtureSidecar(binaryOutput + ".ids.json");
        CollectionAssert.AreEquivalent(originalEntries.Keys.ToArray(), savedEntries.Keys.ToArray());
        foreach (var (id, entry) in originalEntries)
        {
            var saved = savedEntries[id];
            if (id == targetId)
            {
                Assert.AreNotEqual(entry.Fingerprint, saved.Fingerprint);
                saved = saved with { Fingerprint = entry.Fingerprint };
            }
            Assert.AreEqual(entry, saved, id);
        }

        var reopened = SkeletonModel.ReadSkeleton(binaryOutput);
        CollectionAssert.AreEquivalent(originalIds, reopened.GetObjectIdentities().ToArray());
    });

    private static XElement FindXmlObject(XDocument document, string id) => document.Descendants("hkobject")
        .Single(item => (string?)item.Attribute("name") == id);

    private static XElement FindXmlField(XElement element, string name) => element.Elements("hkparam")
        .Single(item => (string?)item.Attribute("name") == name);

    private sealed record ScalarFixtureEntry(int Offset, int DefinitionOffset, string Path, string Fingerprint);

    private static Dictionary<string, ScalarFixtureEntry> ReadScalarFixtureSidecar(string path)
    {
        using var stream = File.OpenRead(path);
        using var document = JsonDocument.Parse(stream);
        return document.RootElement.GetProperty("objects").EnumerateArray().ToDictionary(
            item => item.GetProperty("id").GetString()!,
            item => new ScalarFixtureEntry(item.GetProperty("offset").GetInt32(),
                item.GetProperty("definitionOffset").GetInt32(), item.GetProperty("inlinePath").GetString()!,
                item.GetProperty("fingerprint").GetString()!));
    }
}
