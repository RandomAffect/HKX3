using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace HKX3.Tests.Support
{
    internal static class BinaryWriterOracle
    {
        /// \brief Reads physical object order from the Skyrim SE virtual fixup table.
        internal static (uint Offset, uint ClassOffset, string ClassName)[] ReadDefinitionsByOffset(
            Stream hkx, bool bigEndian = false)
        {
            const int classSectionHeader = 0x40;
            const int dataSectionHeader = classSectionHeader + 2 * 0x30;
            const int sectionDataStart = 0x14;
            const int virtualFixupSize = 3 * sizeof(uint);
            var reader = new BinaryReaderEx(hkx) { BigEndian = bigEndian, Position = classSectionHeader + sectionDataStart };
            var classStart = reader.ReadUInt32();
            reader.Position = dataSectionHeader + sectionDataStart;
            var dataStart = reader.ReadUInt32();
            reader.Position += 2 * sizeof(uint);
            var virtualFixupsStart = dataStart + reader.ReadUInt32();
            var exportsStart = dataStart + reader.ReadUInt32();

            var classesByOffset = new SortedDictionary<uint, (uint ClassOffset, string ClassName)>();
            for (reader.Position = virtualFixupsStart; reader.Position + virtualFixupSize <= exportsStart;)
            {
                var objectOffset = reader.ReadUInt32();
                var classSection = reader.ReadUInt32();
                var classOffset = reader.ReadUInt32();
                if (objectOffset == uint.MaxValue)
                    continue;

                Assert.AreEqual(0u, classSection);
                reader.StepIn(classStart + classOffset);
                classesByOffset.Add(objectOffset, (classOffset, reader.ReadASCII()));
                reader.StepOut();
            }
            return classesByOffset.Select(entry => (entry.Key, entry.Value.ClassOffset, entry.Value.ClassName)).ToArray();
        }
    }
}
