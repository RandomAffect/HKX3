using HKX3.Tests.Support;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Buffers.Binary;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Xml.Linq;

namespace HKX3.Tests
{
    [TestClass]
    public class HKXIdSidecarTests
    {
        [TestMethod]
        public void UpdateHKXIdSidecarKeepsUnchangedObjectsAfterTheirOffsetsMove()
        {
            string directory = Path.Combine(AppContext.BaseDirectory, Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            try
            {
                string hkxPath = Path.Combine(directory, "revision.hkx");
                string sidecarPath = hkxPath + ".ids.json";
                var header = HKXHeader.SkyrimSE();
                File.WriteAllBytes(hkxPath, PackFileFixture.WriteHKX(CreateRoot("removed", "keep first", "keep second", "old data"), header));
                Util.UpdateHKXIdSidecar(hkxPath);

                var before = WriteXML(Util.ReadHKX(hkxPath));
                var oldIds = FrameIds(before);
                var oldOffsets = SidecarOffsets(sidecarPath);

                File.WriteAllBytes(hkxPath, PackFileFixture.WriteHKX(CreateRoot("keep second", "keep first", "added", "new data"), header));
                Util.UpdateHKXIdSidecar(hkxPath);

                var after = ReadRevision(hkxPath, sidecarPath);
                var currentIds = FrameIds(after);
                var currentOffsets = SidecarOffsets(sidecarPath);
                Assert.AreEqual(oldIds["keep first"], currentIds["keep first"]);
                Assert.AreEqual(oldIds["keep second"], currentIds["keep second"]);
                Assert.AreNotEqual(oldOffsets[oldIds["keep second"]], currentOffsets[currentIds["keep second"]]);
                Assert.IsFalse(oldOffsets.ContainsKey(currentIds["added"]));
                Assert.IsFalse(oldOffsets.ContainsKey(currentIds["new data"]));
                Assert.IsFalse(currentOffsets.ContainsKey(oldIds["removed"]));
                Assert.IsFalse(currentOffsets.ContainsKey(oldIds["old data"]));
                Assert.AreEqual(5, currentOffsets.Count);
                var inlineVariants = after.Descendants("hkobject").Where(definition => definition.Parent?.Name == "hkparam").ToArray();
                Assert.AreEqual(4, inlineVariants.Length);
                Assert.IsTrue(inlineVariants.All(definition => definition.Attribute("name") is null));
            }
            finally
            {
                Directory.Delete(directory, true);
            }
        }

        [TestMethod]
        public void UpdateHKXIdSidecarKeepsAStandaloneObjectThatIsStillInTheBinary()
        {
            string directory = Path.Combine(AppContext.BaseDirectory, Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            try
            {
                string hkxPath = Path.Combine(directory, "orphan.hkx");
                string sidecarPath = hkxPath + ".ids.json";
                byte[] bytes = PackFileFixture.WriteHKX(CreateRoot("detached"), HKXHeader.SkyrimSE());
                File.WriteAllBytes(hkxPath, bytes);
                Util.UpdateHKXIdSidecar(hkxPath);
                string detachedId = FrameIds(ReadRevision(hkxPath, sidecarPath))["detached"];
                uint detachedOffset = SidecarOffsets(sidecarPath)[detachedId];

                const int dataSectionHeader = 0x40 + 2 * 0x30;
                int dataStart = BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(dataSectionHeader + 0x14));
                int globalFixups = BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(dataSectionHeader + 0x1C));
                int virtualFixups = BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(dataSectionHeader + 0x20));
                Assert.AreEqual(16, virtualFixups - globalFixups);

                // Remove the reference by padding the global fixup table. The two definitions stay in place.
                bytes.AsSpan(dataStart + globalFixups, virtualFixups - globalFixups).Fill(0xFF);
                File.WriteAllBytes(hkxPath, bytes);
                Util.UpdateHKXIdSidecar(hkxPath);

                var offsets = SidecarOffsets(sidecarPath);
                Assert.AreEqual(2, offsets.Count);
                Assert.AreEqual(detachedOffset, offsets[detachedId]);
                var revision = ReadRevision(hkxPath, sidecarPath);
                CollectionAssert.AreEqual(new[] { nameof(hkRootLevelContainer), nameof(hkSimpleLocalFrame) },
                    Definitions(revision).Select(definition => (string?)definition.Attribute("class")).ToArray());
                Assert.AreEqual(detachedId, FrameIds(revision)["detached"]);
            }
            finally
            {
                Directory.Delete(directory, true);
            }
        }

        [TestMethod]
        public void UpdateHKXIdSidecarKeepsExactDuplicatesAndLeavesSidecarIntactOnAmbiguity()
        {
            string directory = Path.Combine(AppContext.BaseDirectory, Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            try
            {
                string hkxPath = Path.Combine(directory, "duplicates.hkx");
                string sidecarPath = Path.Combine(directory, "objects.json");
                var header = HKXHeader.SkyrimSE();
                File.WriteAllBytes(hkxPath, PackFileFixture.WriteHKX(CreateRoot("identical", "identical"), header));
                Util.UpdateHKXIdSidecar(hkxPath, sidecarPath);

                var ids = Definitions(ReadRevision(hkxPath, sidecarPath)).Select(ObjectId).ToArray();
                Assert.AreEqual(3, ids.Length);
                Assert.AreEqual(3, ids.Distinct().Count());
                Util.UpdateHKXIdSidecar(hkxPath, sidecarPath);
                CollectionAssert.AreEqual(ids, Definitions(ReadRevision(hkxPath, sidecarPath)).Select(ObjectId).ToArray());
                byte[] savedSidecar = File.ReadAllBytes(sidecarPath);

                File.WriteAllBytes(hkxPath, PackFileFixture.WriteHKX(CreateRoot("identical"), header));

                Assert.ThrowsExactly<InvalidDataException>(() => Util.UpdateHKXIdSidecar(hkxPath, sidecarPath));
                CollectionAssert.AreEqual(savedSidecar, File.ReadAllBytes(sidecarPath));
            }
            finally
            {
                Directory.Delete(directory, true);
            }
        }

        [TestMethod]
        public void UpdateHKXIdSidecarKeepsAnExistingIdWhenASecondOffsetGainsIdenticalData()
        {
            string directory = Path.Combine(AppContext.BaseDirectory, Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            try
            {
                string hkxPath = Path.Combine(directory, "new-duplicate.hkx");
                string sidecarPath = hkxPath + ".ids.json";
                var header = HKXHeader.SkyrimSE();
                var root = CreateRoot("identical", "different");
                File.WriteAllBytes(hkxPath, PackFileFixture.WriteHKX(root, header));
                Util.UpdateHKXIdSidecar(hkxPath);

                var oldIds = FrameIds(ReadRevision(hkxPath, sidecarPath));
                var oldOffsets = SidecarOffsets(sidecarPath);
                ((hkSimpleLocalFrame)root.m_namedVariants[1]!.m_variant!).m_name = "identical";
                File.WriteAllBytes(hkxPath, PackFileFixture.WriteHKX(root, header));
                Util.UpdateHKXIdSidecar(hkxPath);

                var currentOffsets = SidecarOffsets(sidecarPath);
                CollectionAssert.AreEquivalent(oldOffsets.Values.ToArray(), currentOffsets.Values.ToArray());
                Assert.AreEqual(oldOffsets[oldIds["identical"]], currentOffsets[oldIds["identical"]]);
                string newId = currentOffsets.Single(entry => entry.Value == oldOffsets[oldIds["different"]]).Key;
                Assert.IsFalse(oldOffsets.ContainsKey(newId));
            }
            finally
            {
                Directory.Delete(directory, true);
            }
        }

        [TestMethod]
        public void UpdateHKXIdSidecarRejectsDuplicateUrisWithoutReplacingTheFile()
        {
            string directory = Path.Combine(AppContext.BaseDirectory, Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            try
            {
                string hkxPath = Path.Combine(directory, "repeated-id.hkx");
                string sidecarPath = hkxPath + ".ids.json";
                File.WriteAllBytes(hkxPath, PackFileFixture.WriteHKX(CreateRoot("child"), HKXHeader.SkyrimSE()));
                Util.UpdateHKXIdSidecar(hkxPath);
                var sidecar = JsonNode.Parse(File.ReadAllText(sidecarPath))!;
                var objects = sidecar["objects"]!.AsArray();
                objects[1]!["id"] = objects[0]!["id"]!.GetValue<string>();
                string duplicatedSidecar = sidecar.ToJsonString();
                File.WriteAllText(sidecarPath, duplicatedSidecar);

                Assert.ThrowsExactly<InvalidDataException>(() => Util.UpdateHKXIdSidecar(hkxPath));
                Assert.AreEqual(duplicatedSidecar, File.ReadAllText(sidecarPath));
            }
            finally
            {
                Directory.Delete(directory, true);
            }
        }

        [TestMethod]
        public void WriteHKXWithSidecarPreservesIdsOfReorderedIdenticalXMLObjects()
        {
            const string rootId = "urn:uuid:1feca9d4-abde-4d2b-ae38-a2e52cb17bdd";
            const string firstId = "urn:uuid:7957877d-de0e-4d59-b319-cef0afb07415";
            const string secondId = "urn:uuid:45a5af90-fdf4-46e6-8e78-1f740d555a5f";
            string input = $$"""
                <hkx3packfile toplevelobject="{{rootId}}">
                  <hksection name="__data__">
                    <hkobject name="{{rootId}}" class="hkSimpleLocalFrame">
                      <hkparam name="children" numelements="2">{{firstId}} {{secondId}}</hkparam>
                    </hkobject>
                    <hkobject name="{{firstId}}" class="hkSimpleLocalFrame">
                      <hkparam name="name">identical</hkparam>
                      <hkparam name="parentFrame">{{rootId}}</hkparam>
                    </hkobject>
                    <hkobject name="{{secondId}}" class="hkSimpleLocalFrame">
                      <hkparam name="name">identical</hkparam>
                      <hkparam name="parentFrame">{{rootId}}</hkparam>
                    </hkobject>
                  </hksection>
                </hkx3packfile>
                """;
            using var xml = new MemoryStream(Encoding.UTF8.GetBytes(input));
            var packFile = Util.ReadXML(xml, HKXHeader.SkyrimSE());
            var root = (hkSimpleLocalFrame)packFile.Root;
            var first = root.m_children[0];
            var second = root.m_children[1];
            Assert.AreNotSame(first, second);
            root.m_children = new[] { second, first, second };
            using var hkx = new MemoryStream();
            using var sidecar = new MemoryStream();

            Util.WriteHKX(packFile, hkx, sidecar);

            hkx.Position = 0;
            sidecar.Position = 0;
            var reloaded = Util.ReadHKX(hkx, sidecar);
            var reloadedRoot = (hkSimpleLocalFrame)reloaded.Root;
            Assert.AreNotSame(reloadedRoot.m_children[0], reloadedRoot.m_children[1]);
            Assert.AreSame(reloadedRoot.m_children[0], reloadedRoot.m_children[2]);
            Assert.AreSame(reloadedRoot, (reloadedRoot.m_children[0] as hkSimpleLocalFrame)?.m_parentFrame);
            Assert.AreSame(reloadedRoot, (reloadedRoot.m_children[1] as hkSimpleLocalFrame)?.m_parentFrame);

            var document = WriteXML(reloaded);
            var definitions = Definitions(document);
            Assert.AreEqual(rootId, (string?)document.Root!.Attribute("toplevelobject"));
            CollectionAssert.AreEquivalent(new[] { rootId, firstId, secondId }, definitions.Select(ObjectId).ToArray());
            var rootDefinition = definitions.Single(definition => ObjectId(definition) == rootId);
            Assert.AreEqual($"{secondId} {firstId} {secondId}", rootDefinition.Elements("hkparam")
                .Single(param => (string?)param.Attribute("name") == "children").Value);
        }

        private static hkRootLevelContainer CreateRoot(params string[] names) => new()
        {
            m_namedVariants = names.Select(name => new hkRootLevelContainerNamedVariant
            {
                m_name = name,
                m_className = nameof(hkSimpleLocalFrame),
                m_variant = new hkSimpleLocalFrame { m_name = name }
            }).ToArray()
        };

        private static XDocument ReadRevision(string hkxPath, string sidecarPath)
        {
            using var hkx = File.OpenRead(hkxPath);
            using var sidecar = File.OpenRead(sidecarPath);
            return WriteXML(Util.ReadHKX(hkx, sidecar));
        }

        private static XDocument WriteXML(PackFile packFile)
        {
            using var xml = new MemoryStream();
            Util.WriteXML(packFile, xml);
            xml.Position = 0;
            return XDocument.Load(xml);
        }

        private static IEnumerable<XElement> Definitions(XDocument document) => document.Root!
            .Element("hksection")!.Elements("hkobject");

        private static string ObjectId(XElement definition) => definition.Attribute("name")!.Value;

        private static Dictionary<string, string> FrameIds(XDocument document) => Definitions(document)
            .Where(definition => (string?)definition.Attribute("class") == nameof(hkSimpleLocalFrame))
            .ToDictionary(definition => definition.Elements("hkparam")
                .Single(param => (string?)param.Attribute("name") == "name").Value, ObjectId);

        private static Dictionary<string, uint> SidecarOffsets(string sidecarPath)
        {
            using var stream = File.OpenRead(sidecarPath);
            using var json = JsonDocument.Parse(stream);
            return json.RootElement.GetProperty("objects").EnumerateArray().ToDictionary(
                entry => entry.GetProperty("id").GetString()!, entry => entry.GetProperty("offset").GetUInt32());
        }
    }
}
