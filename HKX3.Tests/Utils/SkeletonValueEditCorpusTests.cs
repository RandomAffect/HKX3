using System.Buffers.Binary;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace HKX3.Tests;

public partial class CompareTests
{
    [TestMethod]
    [TestCategory("Corpus")]
    [DataRow(false)]
    [DataRow(true)]
    public void NativeSkeletonScalarEditsChangeOnlyTheAuthoredBytes(bool writeSidecar)
    {
        int editedPacks = 0;
        CheckFixtures("Native skeleton scalar edits", (path, directory, failures) =>
        {
            byte[] expected = File.ReadAllBytes(path);
            using var source = new MemoryStream(expected, writable: false);
            var snapshot = HKXIdSidecar.ReadSnapshot(source, null, path, null);
            var nativeRagdoll = snapshot.Pack.GetRootDefinitions().OfType<hkaRagdollInstance>().SingleOrDefault();
            if (FindSkeletonScalarTargets(nativeRagdoll) is not { } target)
                return;

            SkeletonModel model;
            try
            {
                model = SkeletonModel.ReadSkeleton(path);
            }
            catch (InvalidDataException error) when (IsKnownXp32HorseMapperDefect(path, error))
            {
                Console.WriteLine($"Excluded '{path}' from skeleton scalar edits. {error.Message}");
                return;
            }

            // The Skyrim SE section table starts at 0x40. Section 2 stores __data__'s file offset at +0x14.
            const int dataSectionStartField = 0x40 + 2 * 0x30 + 0x14;
            int dataStart = BinaryPrimitives.ReadInt32LittleEndian(expected.AsSpan(dataSectionStartField));
            const double unitsPerMetre = 69.99125;
            const double torqueScale = unitsPerMetre * unitsPerMetre;
            float oldTorque = target.Friction.m_maxFrictionTorque;
            float newTorque = oldTorque == (float)(0.125f * torqueScale) ? 0.25f : 0.125f;
            float newTau = target.Motor.m_tau == 0.75f ? 0.25f : 0.75f;
            const int maxFrictionTorqueOffset = 8;
            const int positionMotorTauOffset = 32;
            PatchSkeletonScalar(expected, dataStart, snapshot, target.Friction, maxFrictionTorqueOffset,
                oldTorque, (float)(newTorque * torqueScale));
            PatchSkeletonScalar(expected, dataStart, snapshot, target.Motor, positionMotorTauOffset,
                target.Motor.m_tau, newTau);

            var ragdoll = model.Armature.Ragdoll!;
            var joint = ragdoll.Constraints[target.JointIndex].Definition;
            var motor = joint.Motors[target.MotorIndex]!;
            ragdoll.PhysicsData.EditJointPhysics(new JointPhysicsEdit(joint, MaxFrictionTorqueNewtonMetres: newTorque));
            ragdoll.PhysicsData.EditMotor(motor, new NativePositionConstraintMotorPatch(Tau: newTau));

            string output = Path.Combine(directory, "skeleton-value-edits.hkx");
            SkeletonModel.WriteSkeleton(output, model, writeSidecar);
            using var patchedSource = new MemoryStream(expected, writable: false);
            using var saved = File.OpenRead(output);
            CheckStreams(patchedSource, "original with two scalar patches", saved, Path.GetFileName(output), failures);
            editedPacks++;
        }, include: path => Path.GetFileNameWithoutExtension(path).Contains("skeleton", StringComparison.OrdinalIgnoreCase));

        Console.WriteLine($"Compared scalar edits in {editedPacks} native skeleton packfiles with writeSidecar={writeSidecar}.");
        Assert.IsGreaterThan(0, editedPacks, "The corpus needs a supported skeleton with a ragdoll joint linked to a position motor.");
    }

    /// \brief Identifies the documented fixture with an out-of-range reverse-mapper bone.
    private static bool IsKnownXp32HorseMapperDefect(string path, InvalidDataException error) =>
        path.EndsWith(Path.DirectorySeparatorChar + Path.Combine("actors", "horse", "character assets", "skeleton.hkx"),
            StringComparison.OrdinalIgnoreCase)
        && error.Message == "The ragdoll-to-animation mapper's unmappedBones[49] refers to bone 76 outside its destination skeleton's 76 bones.";

    /// \brief Selects the first ragdoll joint and motor slot whose scalar addresses the test can verify.
    private static (int JointIndex, int MotorIndex, hkpAngFrictionConstraintAtom Friction, hkpPositionConstraintMotor Motor)?
        FindSkeletonScalarTargets(hkaRagdollInstance? ragdoll)
    {
        if (ragdoll is null)
            return null;

        for (int joint = 0; joint < ragdoll.m_constraints.Count; joint++)
        {
            if (ragdoll.m_constraints[joint]?.m_data is not hkpRagdollConstraintData definition)
                continue;

            var motors = definition.m_atoms.m_ragdollMotors.m_motors;
            for (int slot = 0; slot < motors.Count; slot++)
            {
                if (motors[slot] is hkpPositionConstraintMotor motor)
                    return (joint, slot, definition.m_atoms.m_angFriction, motor);
            }
        }

        return null;
    }

    /// \brief Replaces one native scalar at its decoded source address after checking the original bits.
    private static void PatchSkeletonScalar(byte[] bytes, int dataStart, HKXIdSidecar.Snapshot snapshot,
        IHavokObject record, int fieldOffset, float before, float after)
    {
        var location = snapshot.Objects.Single(entry => ReferenceEquals(entry.Value.Object, record)).Key;
        int address = checked(dataStart + (int)location.Offset + fieldOffset);
        var field = bytes.AsSpan(address, sizeof(float));
        int oldBits = BitConverter.SingleToInt32Bits(before);
        int newBits = BitConverter.SingleToInt32Bits(after);
        Assert.AreEqual(oldBits, BinaryPrimitives.ReadInt32LittleEndian(field),
            $"Unexpected original {record.GetType().Name} scalar at file address 0x{address:X}.");
        Assert.AreNotEqual(oldBits, newBits, $"The scalar at file address 0x{address:X} must change.");
        BinaryPrimitives.WriteInt32LittleEndian(field, newBits);
    }
}
