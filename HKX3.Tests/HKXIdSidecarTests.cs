using HKX3.Tests.Support;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Buffers.Binary;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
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
        [DataRow("direct")]
        [DataRow("linked parent")]
        [DataRow("symbolic link")]
        [DataRow("hard link")]
        public void SidecarPathApisRejectAliasesAndPreserveTheSource(string aliasKind)
        {
            WithBinaryFile((hkx, sidecar) =>
            {
                byte[] original = PackFileFixture.WriteHKX(CreateRoot("child"), HKXHeader.SkyrimSE());
                File.WriteAllBytes(hkx, original);
                string alias = CreateAlias(hkx, sidecar, aliasKind);

                AssertSidecarPathsRejected(hkx, alias, original);
            });
        }

        [TestMethod]
        public void SidecarPathApisRespectNativeCaseSensitivity()
        {
            WithBinaryFile((hkx, _) =>
            {
                byte[] original = PackFileFixture.WriteHKX(CreateRoot("child"), HKXHeader.SkyrimSE());
                File.WriteAllBytes(hkx, original);
                string alias = Path.Combine(Path.GetDirectoryName(hkx)!, Path.GetFileName(hkx).ToUpperInvariant());

                if (File.Exists(alias))
                {
                    AssertSidecarPathsRejected(hkx, alias, original);
                }
                else
                {
                    Util.WriteHKXIdSidecar(hkx, alias);
                    byte[] sidecar = File.ReadAllBytes(alias);
                    Util.UpdateHKXIdSidecar(hkx, alias);
                    Assert.AreEqual(3, ReadEntries(alias).Length);
                    CollectionAssert.AreEqual(sidecar, File.ReadAllBytes(alias));
                    CollectionAssert.AreEqual(original, File.ReadAllBytes(hkx));
                }
            });
        }

        [TestMethod]
        [DataRow(nameof(Util.WriteHKX), "direct")]
        [DataRow(nameof(Util.WriteStagedHKX), "hard link")]
        [DataRow(nameof(Util.NormalizeXMLObjectIds), "hard link")]
        public void StreamApisRejectSeparateHandlesForOneFile(string api, string aliasKind)
        {
            WithBinaryFile((path, aliasPath) =>
            {
                var pack = PackFileFixture.Create(CreateRoot("child"), HKXHeader.SkyrimSE());
                (byte[] Original, string Parameter, Action<Stream, Stream> Invoke) scenario = api switch
                {
                    nameof(Util.WriteHKX) => (PackFileFixture.WriteHKX(pack.Root, pack.Header),
                        "sidecar", (first, second) => Util.WriteHKX(pack, first, second)),
                    nameof(Util.WriteStagedHKX) => ([],
                        "sidecarStage", (first, second) => Util.WriteStagedHKX(pack, first, second)),
                    nameof(Util.NormalizeXMLObjectIds) => (Encoding.UTF8.GetBytes(WriteXML(pack).ToString()),
                        "output", Util.NormalizeXMLObjectIds),
                    _ => throw new ArgumentOutOfRangeException(nameof(api))
                };
                File.WriteAllBytes(path, scenario.Original);
                string alias = CreateAlias(path, aliasPath, aliasKind);

                const FileShare share = FileShare.ReadWrite;
                using (var first = new FileStream(path, FileMode.Open, FileAccess.ReadWrite, share))
                using (var secondHandle = File.OpenHandle(alias, FileMode.Open, FileAccess.ReadWrite, share))
                using (var second = new FileStream(secondHandle, FileAccess.ReadWrite))
                {
                    var error = Assert.ThrowsExactly<ArgumentException>(() => scenario.Invoke(first, second));
                    Assert.AreEqual(scenario.Parameter, error.ParamName);
                    Assert.AreEqual(0L, first.Position);
                    Assert.AreEqual(0L, second.Position);
                }

                CollectionAssert.AreEqual(scenario.Original, File.ReadAllBytes(path));
            });
        }

        [TestMethod]
        public void ChangedParentTargetsMakeIdenticalFrameRecordsStale()
        {
            WithBinaryFile((hkx, sidecar) =>
            {
                var firstParent = new hkSimpleLocalFrame { m_name = "first parent" };
                var secondParent = new hkSimpleLocalFrame { m_name = "second parent" };
                var first = new hkSimpleLocalFrame { m_name = "identical", m_parentFrame = firstParent };
                var second = new hkSimpleLocalFrame { m_name = "identical", m_parentFrame = secondParent };
                var root = new hkSimpleLocalFrame { m_children = new[] { first, second, firstParent, secondParent } };
                byte[] original = PackFileFixture.WriteHKX(root, HKXHeader.SkyrimSE());
                File.WriteAllBytes(hkx, original);
                Util.WriteHKXIdSidecar(hkx, sidecar);

                var oldEntries = ReadEntries(sidecar);
                var activeIds = Definitions(WriteXML(Util.ReadHKX(hkx))).Select(ObjectId).ToArray();
                Assert.AreEqual(5, activeIds.Distinct().Count());
                byte[] savedSidecar = File.ReadAllBytes(sidecar);
                var firstEntry = oldEntries[1];
                var secondEntry = oldEntries[3];
                int dataStart = DataStart(original);
                CollectionAssert.AreEqual(original.AsSpan(dataStart + firstEntry.Offset, 128).ToArray(),
                    original.AsSpan(dataStart + secondEntry.Offset, 128).ToArray(),
                    "The two fixed records must be identical.");
                Assert.AreNotEqual(firstEntry.Fingerprint, secondEntry.Fingerprint,
                    "Each digest must identify the parent target outside the fixed record.");

                byte[] changed = (byte[])original.Clone();
                int firstFixup = GlobalFixup(changed, firstEntry.Offset + 96);
                int secondFixup = GlobalFixup(changed, secondEntry.Offset + 96);
                WriteWord(changed, firstFixup + 8, ReadWord(original, secondFixup + 8));
                WriteWord(changed, secondFixup + 8, ReadWord(original, firstFixup + 8));
                File.WriteAllBytes(hkx, changed);
                var error = Assert.ThrowsExactly<InvalidDataException>(() => Util.ReadHKX(hkx));
                StringAssert.Contains(error.Message, "SHA-256");
                AssertStaleDiagnostic(error, hkx, sidecar);
                Assert.ThrowsExactly<InvalidDataException>(() => Util.UpdateHKXIdSidecar(hkx));
                CollectionAssert.AreEqual(savedSidecar, File.ReadAllBytes(sidecar));

                var parents = ((hkSimpleLocalFrame)Util.ReadHKX(changed).Root).m_children
                    .Take(2).Cast<hkSimpleLocalFrame>().Select(frame => ((hkSimpleLocalFrame)frame.m_parentFrame!).m_name).ToArray();
                CollectionAssert.AreEqual(new[] { "second parent", "first parent" }, parents);

                Util.WriteHKXIdSidecar(hkx, sidecar);

                var currentEntries = ReadEntries(sidecar);
                Assert.AreEqual(firstEntry.Fingerprint, currentEntries[3].Fingerprint);
                Assert.AreEqual(secondEntry.Fingerprint, currentEntries[1].Fingerprint);
                foreach (int index in new[] { 0, 2, 4 })
                    Assert.AreEqual(oldEntries[index].Fingerprint, currentEntries[index].Fingerprint);
                Assert.AreEqual(5, currentEntries.Select(entry => entry.Id).Distinct().Count());
                Assert.IsFalse(activeIds.Intersect(currentEntries.Select(entry => entry.Id)).Any());
                Assert.IsTrue(currentEntries.All(entry => IsUuid(entry.Id)));
                CollectionAssert.AreEqual(currentEntries.Select(entry => entry.Id).ToArray(),
                    Definitions(WriteXML(Util.ReadHKX(hkx))).Select(ObjectId).ToArray());
            });
        }

        [TestMethod]
        [DataRow("missing version")]
        [DataRow("old version")]
        [DataRow("missing entry")]
        [DataRow("extra entry")]
        [DataRow("offset")]
        [DataRow("inline path")]
        [DataRow("missing locator field")]
        [DataRow("duplicate locator")]
        [DataRow("digest")]
        [DataRow("duplicate ID")]
        public void OrdinaryReadRejectsInvalidSidecarForTheSameBinary(string failure)
        {
            WithBinaryFile((hkx, sidecar) =>
            {
                File.WriteAllBytes(hkx, PackFileFixture.WriteHKX(CreateRoot("child"), HKXHeader.SkyrimSE()));
                Util.UpdateHKXIdSidecar(hkx);
                var valid = ReadEntries(sidecar);
                Util.UpdateHKXIdSidecar(hkx);
                CollectionAssert.AreEqual(valid, ReadEntries(sidecar), "The same snapshot must retain its IDs.");
                var document = JsonNode.Parse(File.ReadAllText(sidecar))!.AsObject();
                var objects = document["objects"]!.AsArray();
                var inline = objects.Select(entry => entry!.AsObject())
                    .Single(entry => entry["inlinePath"]!.GetValue<string>() == "m_namedVariants[0]");
                string detail;
                switch (failure)
                {
                    case "missing version":
                        Assert.IsTrue(document.Remove("version"));
                        detail = "version";
                        break;
                    case "old version":
                        document["version"] = 2;
                        objects.Remove(inline);
                        foreach (var entry in objects)
                        {
                            entry!.AsObject().Remove("definitionOffset");
                            entry.AsObject().Remove("inlinePath");
                        }
                        detail = "version";
                        break;
                    case "missing entry":
                        objects.Remove(inline);
                        detail = "No object entry";
                        break;
                    case "extra entry":
                        var extra = inline.DeepClone();
                        extra["id"] = $"urn:uuid:{Guid.NewGuid():D}";
                        extra["inlinePath"] = "m_namedVariants[1]";
                        objects.Add(extra);
                        detail = "object entries";
                        break;
                    case "offset":
                        inline["offset"] = 1;
                        detail = "offset";
                        break;
                    case "inline path":
                        inline["inlinePath"] = "m_namedVariants[1]";
                        detail = "m_namedVariants[0]";
                        break;
                    case "missing locator field":
                        inline.Remove("definitionOffset");
                        detail = "definitionOffset";
                        break;
                    case "duplicate locator":
                        inline["offset"] = valid[0].Offset;
                        inline["definitionOffset"] = valid[0].DefinitionOffset;
                        inline["inlinePath"] = valid[0].InlinePath;
                        detail = "appears more than once";
                        break;
                    case "digest":
                        inline["fingerprint"] = new string('0', 64);
                        detail = "SHA-256";
                        break;
                    default:
                        inline["id"] = "urn:uuid:" + valid[0].Id[9..].ToUpperInvariant();
                        detail = "duplicate UUID";
                        break;
                }
                string supplied = document.ToJsonString();
                File.WriteAllText(sidecar, supplied);

                var error = Assert.ThrowsExactly<InvalidDataException>(() => Util.ReadHKX(hkx));

                AssertStaleDiagnostic(error, hkx, sidecar);
                StringAssert.Contains(error.Message, detail, StringComparison.OrdinalIgnoreCase);
                if (failure is "missing version" or "old version")
                    StringAssert.Contains(error.Message, "Required version is 3");
                if (failure == "old version")
                    StringAssert.Contains(error.Message, "Stored fingerprint-rule version is 2");
                Assert.AreEqual(supplied, File.ReadAllText(sidecar));
            });
        }

        [TestMethod]
        public void SidecarPreservesInlineIdsAlongsideDisconnectedDefinitions()
        {
            WithBinaryFile((hkx, sidecar) =>
            {
                byte[] bytes = PackFileFixture.WriteHKX(CreateRoot("disconnected"), HKXHeader.SkyrimSE());
                int dataStart = DataStart(bytes);
                int global = ReadWord(bytes, DataSectionHeader + 0x1C);
                int virtualFixups = ReadWord(bytes, DataSectionHeader + 0x20);
                // Leave both definitions in place and remove the sole reference to the frame.
                bytes.AsSpan(dataStart + global, virtualFixups - global).Fill(0xFF);
                File.WriteAllBytes(hkx, bytes);

                var first = WriteXML(Util.ReadHKX(bytes));
                var second = WriteXML(Util.ReadHKX(bytes));
                Util.WriteHKXIdSidecar(hkx, sidecar);
                var third = WriteXML(Util.ReadHKX(hkx));

                var allIds = new List<string>();
                foreach (var document in new[] { first, second, third })
                {
                    CollectionAssert.AreEqual(new[] { nameof(hkRootLevelContainer), nameof(hkSimpleLocalFrame) },
                        Definitions(document).Select(definition => (string?)definition.Attribute("class")).ToArray());
                    var ids = document.Descendants("hkobject").Select(ObjectId).ToArray();
                    Assert.AreEqual(3, ids.Length);
                    Assert.IsTrue(ids.All(IsUuid));
                    Assert.AreEqual(ids[0], (string?)document.Root!.Attribute("toplevelobject"));
                    allIds.AddRange(ids);
                }
                Assert.AreEqual(allIds.Count, allIds.Distinct().Count());
                CollectionAssert.AreEquivalent(third.Descendants("hkobject").Select(ObjectId).ToArray(),
                    ReadEntries(sidecar).Select(entry => entry.Id).ToArray());
            });
        }

        [TestMethod]
        public void InlineArrayDigestTracksOrderedIdsAndKeepsChildPayloadsIndependent()
        {
            const string firstId = "urn:uuid:fe80abda-9651-4ea8-aeeb-f03066302d1c";
            const string firstPath = "m_annotationTracks[0]/m_annotations[0]";
            const string secondPath = "m_annotationTracks[0]/m_annotations[1]";
            const string trackPath = "m_annotationTracks[0]";
            var first = new hkaAnnotationTrackAnnotation { m_text = "event" };
            var second = new hkaAnnotationTrackAnnotation { m_text = "event" };
            var track = new hkaAnnotationTrack { m_annotations = [first, second] };
            var pack = PackFileFixture.Create(new hkaAnimation { m_annotationTracks = [track] }, HKXHeader.SkyrimSE());
            pack.SetObjectId(first, firstId);

            var before = CapturePair(pack);
            var initial = before.Entries.ToDictionary(entry => entry.InlinePath);
            Assert.AreEqual(4, initial.Count);
            Assert.AreEqual(firstId, initial[firstPath].Id);
            Assert.AreNotEqual(initial[firstPath].Id, initial[secondPath].Id);
            Assert.AreEqual(initial[firstPath].Fingerprint, initial[secondPath].Fingerprint);

            first.m_text = "a longer event payload";
            var resized = CapturePair(pack).Entries.ToDictionary(entry => entry.InlinePath);
            Assert.AreNotEqual(initial[firstPath].Fingerprint, resized[firstPath].Fingerprint);
            foreach (var path in new[] { string.Empty, trackPath, secondPath })
                Assert.AreEqual(initial[path].Fingerprint, resized[path].Fingerprint, path);

            first.m_text = "event";
            track.m_annotations = [second, first];
            var reordered = CapturePair(pack);
            var moved = reordered.Entries.ToDictionary(entry => entry.InlinePath);
            CollectionAssert.AreEqual(before.Binary, reordered.Binary);
            Assert.AreEqual(initial[secondPath].Id, moved[firstPath].Id);
            Assert.AreEqual(firstId, moved[secondPath].Id);
            Assert.AreEqual(initial[firstPath].Fingerprint, moved[secondPath].Fingerprint);
            Assert.AreNotEqual(initial[trackPath].Fingerprint, moved[trackPath].Fingerprint);
            Assert.AreEqual(initial[string.Empty].Fingerprint, moved[string.Empty].Fingerprint);

            track.m_annotations[1] = new hkaAnnotationTrackAnnotation { m_text = "event" };
            var replaced = CapturePair(pack);
            var replacement = replaced.Entries.ToDictionary(entry => entry.InlinePath);
            CollectionAssert.AreEqual(reordered.Binary, replaced.Binary);
            Assert.AreNotEqual(firstId, replacement[secondPath].Id);
            Assert.AreEqual(initial[firstPath].Fingerprint, replacement[secondPath].Fingerprint);
            Assert.AreNotEqual(moved[trackPath].Fingerprint, replacement[trackPath].Fingerprint);
            Assert.AreEqual(initial[string.Empty].Fingerprint, replacement[string.Empty].Fingerprint);

            var sidecar = JsonNode.Parse(before.Sidecar)!;
            var inline = sidecar["objects"]!.AsArray().Single(entry => entry!["id"]!.GetValue<string>() == firstId)!;
            string uppercase = "urn:uuid:" + firstId[9..].ToUpperInvariant();
            inline["id"] = uppercase;
            var restored = ReadEditedSidecar();
            CollectionAssert.Contains(WriteXML(restored).Descendants("hkobject").Select(ObjectId).ToArray(), uppercase);

            inline["id"] = "urn:uuid:496ffd95-6957-4530-8b02-7b1046adaace";
            var error = Assert.ThrowsExactly<InvalidDataException>(() => ReadEditedSidecar());
            StringAssert.Contains(error.Message, "SHA-256");

            PackFile ReadEditedSidecar()
            {
                using var hkx = new MemoryStream(before.Binary);
                using var editedSidecar = new MemoryStream(Encoding.UTF8.GetBytes(sidecar.ToJsonString()));
                return Util.ReadHKX(hkx, editedSidecar);
            }
        }

        [TestMethod]
        [DataRow("m_syncPoints[0]", 0)]
        [DataRow("m_event", 8)]
        public void InlineRecordAndOwnerBytesAffectOnlyTheirOwnDigests(string childPath, int childOffset)
        {
            var syncInfo = new hkbGeneratorSyncInfo();
            var trigger = new hkbClipTrigger();
            IHavokObject root = childOffset == 0 ? syncInfo : trigger;
            var pack = PackFileFixture.Create(root, HKXHeader.SkyrimSE());
            var before = CapturePair(pack).Entries;
            var owner = before.Single(entry => entry.InlinePath.Length == 0);
            var child = before.Single(entry => entry.InlinePath == childPath);
            Assert.AreEqual(owner.Offset + childOffset, child.Offset);
            Assert.AreEqual(owner.Offset, child.DefinitionOffset);
            if (childOffset == 0)
                CollectionAssert.AreEqual(new[] { owner, child }, before.Where(entry => entry.Offset == owner.Offset).ToArray());

            syncInfo.m_syncPoints[0].m_id = 19;
            trigger.m_event.m_id = 19;
            var after = CapturePair(pack).Entries.ToDictionary(entry => entry.InlinePath);
            Assert.AreNotEqual(child.Fingerprint, after[childPath].Fingerprint);
            foreach (var entry in before.Where(entry => entry.InlinePath != childPath))
                Assert.AreEqual(entry, after[entry.InlinePath]);

            syncInfo.m_baseFrequency = 2;
            trigger.m_localTime = 2;
            var changedOwner = CapturePair(pack).Entries.ToDictionary(entry => entry.InlinePath);
            Assert.AreNotEqual(after[string.Empty].Fingerprint, changedOwner[string.Empty].Fingerprint);
            Assert.AreEqual(after[childPath], changedOwner[childPath]);
        }

        [TestMethod]
        public void DigestTracksArrayOrderAndKeepsTargetsIndependent()
        {
            WithBinaryFile((hkx, sidecar) =>
            {
                var first = new hkSimpleLocalFrame { m_name = "first" };
                var second = new hkSimpleLocalFrame { m_name = "second" };
                var root = new hkSimpleLocalFrame { m_children = new[] { first, second } };
                byte[] original = PackFileFixture.WriteHKX(root, HKXHeader.SkyrimSE());
                File.WriteAllBytes(hkx, original);
                Util.WriteHKXIdSidecar(hkx, sidecar);
                var originalEntries = ReadEntries(sidecar);

                int start = DataStart(original) + ReadWord(original, DataSectionHeader + 0x1C);
                byte[] reordered = (byte[])original.Clone();
                byte[] firstFixup = original.AsSpan(start, 12).ToArray();
                original.AsSpan(start + 12, 12).CopyTo(reordered.AsSpan(start));
                firstFixup.CopyTo(reordered.AsSpan(start + 12));
                File.WriteAllBytes(hkx, reordered);
                Assert.ThrowsExactly<InvalidDataException>(() => Util.ReadHKX(hkx));
                Util.WriteHKXIdSidecar(hkx, sidecar);
                CollectionAssert.AreEqual(originalEntries.Select(entry => entry.Fingerprint).ToArray(),
                    ReadEntries(sidecar).Select(entry => entry.Fingerprint).ToArray());

                byte[] reversedChildren = (byte[])original.Clone();
                WriteWord(reversedChildren, start + 8, ReadWord(original, start + 20));
                WriteWord(reversedChildren, start + 20, ReadWord(original, start + 8));
                File.WriteAllBytes(hkx, reversedChildren);
                Util.WriteHKXIdSidecar(hkx, sidecar);
                var reversedEntries = ReadEntries(sidecar);
                Assert.AreNotEqual(originalEntries[0].Fingerprint, reversedEntries[0].Fingerprint);
                Assert.AreEqual(originalEntries[1].Fingerprint, reversedEntries[1].Fingerprint);
                Assert.AreEqual(originalEntries[2].Fingerprint, reversedEntries[2].Fingerprint);

                first.m_name = "FIRST";
                File.WriteAllBytes(hkx, PackFileFixture.WriteHKX(root, HKXHeader.SkyrimSE()));
                Util.WriteHKXIdSidecar(hkx, sidecar);
                var changedString = ReadEntries(sidecar);
                Assert.AreEqual(originalEntries[1].Offset, changedString[1].Offset);
                Assert.AreNotEqual(originalEntries[1].Fingerprint, changedString[1].Fingerprint);
                Assert.AreEqual(originalEntries[0].Fingerprint, changedString[0].Fingerprint);
            });
        }

        [TestMethod]
        public void DigestDistinguishesNullAndPresentEmptyPayloads()
        {
            WithBinaryFile((hkx, sidecar) =>
            {
                var root = new hkSimpleLocalFrame { m_name = null };
                var header = HKXHeader.SkyrimSE();
                byte[] absent = PackFileFixture.WriteHKX(root, header);
                root.m_name = string.Empty;
                byte[] emptyString = PackFileFixture.WriteHKX(root, header);
                byte[] emptyArray = (byte[])emptyString.Clone();
                int localStart = DataStart(emptyArray) + ReadWord(emptyArray, DataSectionHeader + 0x18);
                int globalStart = DataStart(emptyArray) + ReadWord(emptyArray, DataSectionHeader + 0x1C);
                Assert.AreEqual(16, globalStart - localStart);
                Assert.AreEqual(-1, ReadWord(emptyArray, localStart + 8));
                // An empty array can have a local fixup, without needing any bytes at its destination.
                WriteWord(emptyArray, localStart + 8, 80);
                WriteWord(emptyArray, localStart + 12, ReadWord(emptyArray, localStart + 4));

                Assert.AreEqual(3, new[] { absent, emptyString, emptyArray }.Select(Digest).Distinct().Count());

                string Digest(byte[] binary)
                {
                    AssertPairedSidecarMatchesSnapshot(binary, hkx, sidecar);
                    return ReadEntries(sidecar).Single().Fingerprint;
                }
            });
        }

        [TestMethod]
        public void PairedOutputFingerprintsPreservedBooleanAndAsciiBytes()
        {
            WithBinaryFile((hkx, sidecar) =>
            {
                var root = new hkaSkeleton { m_bones = [new hkaBone { m_name = "bone name", m_lockTranslation = true }] };
                var pack = PackFileFixture.Create(root, HKXHeader.SkyrimSE());
                using var binary = new MemoryStream();
                var locations = new PackFileSerializer().SerializeWithObjectIds(pack, new BinaryWriterEx(binary));
                int boneOffset = checked((int)locations.Keys.Single(location => location.InlinePath == "m_bones[0]").Offset);
                byte[] bytes = binary.ToArray();
                int nameStart = bytes.AsSpan().IndexOf("bone name\0"u8);
                Assert.IsGreaterThanOrEqualTo(0, nameStart);
                bytes[nameStart] = 0xE9;
                bytes[DataStart(bytes) + boneOffset + sizeof(ulong)] = 0xFE;

                AssertPairedSidecarMatchesSnapshot(bytes, hkx, sidecar);
            });
        }

        [TestMethod]
        public void WriteHKXWithSidecarPreservesIdsOfReorderedIdenticalXMLObjects()
        {
            const string rootId = "urn:uuid:1feca9d4-abde-4d2b-ae38-a2e52cb17bdd";
            const string firstId = "urn:uuid:7957877d-de0e-4d59-b319-cef0afb07415";
            const string secondId = "urn:uuid:45A5AF90-FDF4-46E6-8E78-1F740D555A5F";
            const string disconnectedId = "urn:uuid:1d795d05-2fae-45b1-b826-50db3a162df2";
            string secondReference = secondId.ToLowerInvariant();
            string input = $$"""
                <hkx3packfile classversion="8" contentsversion="hk_2010.2.0-r1" usertag="0" flags="0" maxpredicate="-1" toplevelobject="{{rootId}}">
                  <hksection name="__data__">
                    <hkobject name="{{rootId}}" class="hkSimpleLocalFrame">
                      <hkparam name="children" numelements="3">{{firstId}} {{secondReference}} {{secondReference}}</hkparam>
                    </hkobject>
                    <hkobject name="{{firstId}}" class="hkSimpleLocalFrame">
                      <hkparam name="name">identical</hkparam>
                      <hkparam name="parentFrame">{{rootId}}</hkparam>
                    </hkobject>
                    <hkobject name="{{secondId}}" class="hkSimpleLocalFrame">
                      <hkparam name="name">identical</hkparam>
                      <hkparam name="parentFrame">{{rootId}}</hkparam>
                    </hkobject>
                    <hkobject name="{{disconnectedId}}" class="hkSimpleLocalFrame">
                      <hkparam name="name">disconnected</hkparam>
                    </hkobject>
                  </hksection>
                </hkx3packfile>
                """;
            var header = HKXHeader.SkyrimSE();
            using var originalXml = new MemoryStream(Encoding.UTF8.GetBytes(input));
            using var originalHkx = new MemoryStream();
            using var originalSidecar = new MemoryStream();
            Util.WriteHKX(Util.ReadXML(originalXml, header), originalHkx, originalSidecar);
            originalSidecar.Position = 0;
            var originalEntries = ReadEntries(originalSidecar).ToDictionary(entry => entry.Id);

            var reordered = XDocument.Parse(input);
            var definitionsInXml = Definitions(reordered).ToArray();
            definitionsInXml[2].Remove();
            definitionsInXml[1].AddBeforeSelf(definitionsInXml[2]);
            using var xml = new MemoryStream();
            reordered.Save(xml);
            xml.Position = 0;
            var packFile = Util.ReadXML(xml, header);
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
            var moved = ReadEntries(sidecar).ToDictionary(entry => entry.Id);
            Assert.AreEqual(originalEntries[firstId].Offset, moved[secondId].Offset);
            Assert.AreEqual(originalEntries[secondId].Offset, moved[firstId].Offset);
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
            CollectionAssert.AreEquivalent(new[] { rootId, firstId, secondId, disconnectedId }, definitions.Select(ObjectId).ToArray());
            var rootDefinition = definitions.Single(definition => ObjectId(definition) == rootId);
            Assert.AreEqual($"{secondId} {firstId} {secondId}", rootDefinition.Elements("hkparam")
                .Single(param => (string?)param.Attribute("name") == "children").Value);
        }

        private static void AssertPairedSidecarMatchesSnapshot(byte[] binary, string hkxPath, string sidecarPath)
        {
            File.WriteAllBytes(hkxPath, binary);
            Util.WriteHKXIdSidecar(hkxPath, sidecarPath);
            var pack = Util.ReadHKX(hkxPath);

            using var hkx = new MemoryStream();
            using var sidecar = new MemoryStream();
            Util.WriteStagedHKX(pack, hkx, sidecar);

            CollectionAssert.AreEqual(binary, hkx.ToArray());
            CollectionAssert.AreEqual(File.ReadAllBytes(sidecarPath), sidecar.ToArray());
            sidecar.Position = 0;
            using var json = JsonDocument.Parse(sidecar);
            Assert.AreEqual(3, json.RootElement.GetProperty("version").GetInt32());
            Assert.AreEqual(Convert.ToHexStringLower(SHA256.HashData(binary)),
                json.RootElement.GetProperty("hkxSha256").GetString());
            hkx.Position = 0;
            sidecar.Position = 0;
            Util.ReadHKX(hkx, sidecar);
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

        private const int DataSectionHeader = 0x40 + 2 * 0x30;

        private static int ReadWord(byte[] bytes, int offset) => BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(offset));

        private static void WriteWord(byte[] bytes, int offset, int value) =>
            BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(offset), value);

        private static int DataStart(byte[] bytes) => ReadWord(bytes, DataSectionHeader + 0x14);

        private static int GlobalFixup(byte[] bytes, int source)
        {
            int dataStart = DataStart(bytes);
            int start = dataStart + ReadWord(bytes, DataSectionHeader + 0x1C);
            int end = dataStart + ReadWord(bytes, DataSectionHeader + 0x20);
            for (int record = start; record + 12 <= end; record += 12)
                if (ReadWord(bytes, record) == source)
                    return record;
            throw new AssertFailedException($"No global fixup at data offset 0x{source:X}.");
        }

        private static bool IsUuid(string id) => id.StartsWith("urn:uuid:", StringComparison.Ordinal)
            && Guid.TryParseExact(id.AsSpan("urn:uuid:".Length), "D", out _);

        private static void AssertSidecarPathsRejected(string hkx, string alias, byte[] original)
        {
            var write = Assert.ThrowsExactly<ArgumentException>(() => Util.WriteHKXIdSidecar(hkx, alias));
            Assert.AreEqual("sidecarPath", write.ParamName);
            CollectionAssert.AreEqual(original, File.ReadAllBytes(hkx));
            CollectionAssert.AreEqual(original, File.ReadAllBytes(alias));

            var update = Assert.ThrowsExactly<ArgumentException>(() => Util.UpdateHKXIdSidecar(hkx, alias));
            Assert.AreEqual("sidecarPath", update.ParamName);
            CollectionAssert.AreEqual(original, File.ReadAllBytes(hkx));
            CollectionAssert.AreEqual(original, File.ReadAllBytes(alias));
        }

        internal static string CreateAlias(string path, string alias, string kind)
        {
            switch (kind)
            {
                case "direct":
                    return path;
                case "linked parent":
                case "symbolic link":
                    try
                    {
                        if (kind == "symbolic link")
                            return File.CreateSymbolicLink(alias, path).FullName;

                        Directory.CreateSymbolicLink(alias, Path.GetDirectoryName(path)!);
                        return Path.Combine(alias, Path.GetFileName(path));
                    }
                    catch (IOException error) when (OperatingSystem.IsWindows() && (error.HResult & 0xFFFF) == 1314)
                    {
                        Assert.Inconclusive("Creating symbolic links requires privileges on this Windows setup.");
                        throw;
                    }
                case "hard link":
                    bool created;
                    if (OperatingSystem.IsWindows())
                        created = CreateWindowsHardLink(alias, path, IntPtr.Zero);
                    else if (OperatingSystem.IsMacOS())
                        created = CreateMacHardLink(path, alias) == 0;
                    else
                        created = CreateUnixHardLink(path, alias) == 0;
                    if (!created)
                        Assert.Fail($"Could not create a hard link: {new Win32Exception(Marshal.GetLastPInvokeError()).Message}");
                    return alias;
                default:
                    throw new ArgumentOutOfRangeException(nameof(kind));
            }
        }

        [DllImport("kernel32.dll", EntryPoint = "CreateHardLinkW", CharSet = CharSet.Unicode, ExactSpelling = true, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool CreateWindowsHardLink(string link, string target, IntPtr reserved);

        [DllImport("/usr/lib/libSystem.B.dylib", EntryPoint = "link", SetLastError = true)]
        private static extern int CreateMacHardLink([MarshalAs(UnmanagedType.LPUTF8Str)] string target,
            [MarshalAs(UnmanagedType.LPUTF8Str)] string link);

        [DllImport("libc", EntryPoint = "link", SetLastError = true)]
        private static extern int CreateUnixHardLink([MarshalAs(UnmanagedType.LPUTF8Str)] string target,
            [MarshalAs(UnmanagedType.LPUTF8Str)] string link);

        private static void AssertStaleDiagnostic(Exception error, string hkx, string sidecar)
        {
            StringAssert.Contains(error.Message, "stale", StringComparison.OrdinalIgnoreCase);
            StringAssert.Contains(error.Message, hkx);
            StringAssert.Contains(error.Message, sidecar);
            StringAssert.Contains(error.Message, "request a new sidecar", StringComparison.OrdinalIgnoreCase);
        }

        private static void WithBinaryFile(Action<string, string> test)
        {
            string directory = Path.Combine(AppContext.BaseDirectory, Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            try
            {
                string hkx = Path.Combine(directory, "snapshot.hkx");
                test(hkx, hkx + ".ids.json");
            }
            finally
            {
                Directory.Delete(directory, true);
            }
        }

        private sealed record Entry(int Offset, int DefinitionOffset, string InlinePath, string Fingerprint, string Id);

        private static (byte[] Binary, byte[] Sidecar, Entry[] Entries) CapturePair(PackFile pack)
        {
            using var binary = new MemoryStream();
            using var sidecar = new MemoryStream();
            Util.WriteHKX(pack, binary, sidecar);
            sidecar.Position = 0;
            return (binary.ToArray(), sidecar.ToArray(), ReadEntries(sidecar));
        }

        private static Entry[] ReadEntries(string sidecar)
        {
            using var stream = File.OpenRead(sidecar);
            return ReadEntries(stream);
        }

        private static Entry[] ReadEntries(Stream stream)
        {
            using var json = JsonDocument.Parse(stream);
            return json.RootElement.GetProperty("objects").EnumerateArray().Select(
                entry => new Entry(entry.GetProperty("offset").GetInt32(), entry.GetProperty("definitionOffset").GetInt32(),
                    entry.GetProperty("inlinePath").GetString()!, entry.GetProperty("fingerprint").GetString()!,
                    entry.GetProperty("id").GetString()!)).ToArray();
        }
    }
}
