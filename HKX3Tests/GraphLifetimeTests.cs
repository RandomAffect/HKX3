using System.Buffers.Binary;
using System.Runtime.CompilerServices;
using HKX3.Tests.Support;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace HKX3.Tests;

[TestClass]
public class GraphLifetimeTests
{
    [TestMethod]
    [DataRow("new")]
    [DataRow("XML export")]
    [DataRow("XML import")]
    [DataRow("HKX import")]
    [DataRow("HKX import with sidecar")]
    public void DetachedDefinitionCanBeCollectedWhilePackIsAlive(string source)
    {
        var (pack, detached) = DetachDefinition(source);

        Assert.AreEqual(1, pack.SortedObjects.Count);
        AssertCollected(detached, pack);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void DefinitionDisconnectedOnImportStillBelongsToPack(bool binary)
    {
        var (pack, disconnected) = ImportDisconnectedDefinition(binary);

        GC.Collect();
        Assert.IsTrue(disconnected.TryGetTarget(out var definition));
        Assert.AreEqual(2, pack.SortedObjects.Count);
        Assert.AreSame(definition, pack.SortedObjects[1]);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void XmlWriterReleasesGraphWhenWriteEnds(bool fail)
    {
        var writer = new XMLSerializer();
        AssertCollected(WriteXmlGraph(writer, fail), writer);
        if (fail)
            AssertCollected(WriteXmlGraph(writer, fail: false), writer);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void BinaryWriterReleasesGraphWhenWriteEnds(bool fail)
    {
        var writer = new PackFileSerializer();
        AssertCollected(WriteBinaryGraph(writer, fail), writer);
        if (fail)
            AssertCollected(WriteBinaryGraph(writer, fail: false), writer);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void XmlReaderReleasesGraphAndKeepsLoadedDocument(bool readPack)
    {
        var reader = new XMLDeserializer();
        AssertCollected(ReadXmlGraph(reader, readPack), reader);
        Assert.AreEqual("hkx3packfile", reader._xdoc?.Root?.Name.LocalName);
    }

    [TestMethod]
    public void BinaryReaderReleasesGraphAndKeepsReadDiagnostics()
    {
        var reader = new PackFileDeserializer();
        AssertCollected(ReadBinaryGraph(reader), reader);
        Assert.AreEqual(8, reader._header?.FileVersion);
        Assert.AreEqual(nameof(hkSimpleLocalFrame), reader.DeepestObject?.ClassName);
    }

    [TestMethod]
    public void BinaryReaderKeepsExplicitlyStagedSectionsWhenAnotherReadFailsBeforeLoadingSections()
    {
        const int dataStartField = 0x40 + 2 * 0x30 + 0x14;
        byte[] bytes = PackFileFixture.WriteHKX(CreateCycle(), HKXHeader.SkyrimSE());
        var reader = new PackFileDeserializer();
        reader.DeserializePartially(new BinaryReaderEx(bytes));

        Assert.ThrowsExactly<InvalidDataException>(() => reader.Deserialize(new BinaryReaderEx(Array.Empty<byte>())));

        int dataStart = BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(dataStartField));
        var modelReader = new BinaryReaderEx(false, true, bytes[dataStart..]);
        modelReader.Position = reader._header!.ContentsSectionOffset;
        var model = new hkSimpleLocalFrame();
        model.Read(reader, modelReader);
        var parent = model.m_parentFrame as hkSimpleLocalFrame;
        Assert.IsNotNull(parent);
        Assert.AreSame(parent, parent.m_parentFrame);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static (PackFile Pack, WeakReference<hkSimpleLocalFrame> Detached) DetachDefinition(string source)
    {
        var header = HKXHeader.SkyrimSE();
        var root = new hkSimpleLocalFrame { m_parentFrame = CreateCycle() };
        var pack = PackFileFixture.Create(root, header);
        using var data = new MemoryStream();
        switch (source)
        {
            case "new":
                break;
            case "XML export":
                Util.WriteXML(pack, data);
                break;
            case "XML import":
                Util.WriteXML(pack, data);
                data.Position = 0;
                pack = Util.ReadXML(data, header);
                break;
            case "HKX import":
                Util.WriteHKX(pack, data);
                data.Position = 0;
                pack = Util.ReadHKX(data);
                break;
            case "HKX import with sidecar":
                using (var sidecar = new MemoryStream())
                {
                    Util.WriteHKX(pack, data, sidecar);
                    data.Position = 0;
                    sidecar.Position = 0;
                    pack = Util.ReadHKX(data, sidecar);
                }
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(source), source, null);
        }

        root = (hkSimpleLocalFrame)pack.Root;
        var detached = (hkSimpleLocalFrame)root.m_parentFrame!;
        Assert.AreSame(detached, detached.m_parentFrame);
        root.m_parentFrame = null;
        return (pack, new WeakReference<hkSimpleLocalFrame>(detached));
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static (PackFile Pack, WeakReference<hkSimpleLocalFrame> Disconnected) ImportDisconnectedDefinition(bool binary)
    {
        string rootId = PackFileFixture.ParentChainId(1);
        string disconnectedId = PackFileFixture.ParentChainId(2);
        using var xml = new MemoryStream();
        using (var writer = new StreamWriter(xml, leaveOpen: true))
            writer.Write($"""
                <hkx3packfile classversion="8" contentsversion="hk_2010.2.0-r1" usertag="0" flags="0" maxpredicate="-1" toplevelobject="{rootId}">
                  <hksection name="__data__">
                    <hkobject name="{rootId}" class="hkSimpleLocalFrame" />
                    <hkobject name="{disconnectedId}" class="hkSimpleLocalFrame">
                      <hkparam name="parentFrame">{disconnectedId}</hkparam>
                    </hkobject>
                  </hksection>
                </hkx3packfile>
                """);
        xml.Position = 0;
        var pack = Util.ReadXML(xml, HKXHeader.SkyrimSE());
        if (binary)
        {
            using var hkx = new MemoryStream();
            Util.WriteHKX(pack, hkx);
            hkx.Position = 0;
            pack = Util.ReadHKX(hkx);
        }

        Assert.IsNull(((hkSimpleLocalFrame)pack.Root).m_parentFrame);
        var disconnected = (hkSimpleLocalFrame)pack.SortedObjects[1];
        Assert.AreSame(disconnected, disconnected.m_parentFrame);
        return (pack, new WeakReference<hkSimpleLocalFrame>(disconnected));
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static WeakReference<hkSimpleLocalFrame> WriteXmlGraph(XMLSerializer writer, bool fail)
    {
        var root = CreateCycle();
        var pack = PackFileFixture.Create(root, HKXHeader.SkyrimSE());
        // A fixed-capacity output fails during the write, after the writer has indexed the graph.
        using var output = fail ? new MemoryStream(Array.Empty<byte>()) : new MemoryStream();
        if (fail)
            Assert.ThrowsExactly<NotSupportedException>(() => writer.Serialize(pack, output));
        else
            writer.Serialize(pack, output);
        return new WeakReference<hkSimpleLocalFrame>(root);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static WeakReference<hkSimpleLocalFrame> WriteBinaryGraph(PackFileSerializer writer, bool fail)
    {
        var root = CreateCycle();
        var pack = PackFileFixture.Create(root, HKXHeader.SkyrimSE());
        using var output = fail ? new MemoryStream(Array.Empty<byte>()) : new MemoryStream();
        var binary = new BinaryWriterEx(output);
        if (fail)
            Assert.ThrowsExactly<NotSupportedException>(() => writer.Serialize(pack, binary));
        else
            writer.Serialize(pack, binary);
        return new WeakReference<hkSimpleLocalFrame>(root);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static WeakReference<hkSimpleLocalFrame> ReadXmlGraph(XMLDeserializer reader, bool readPack)
    {
        var header = HKXHeader.SkyrimSE();
        using var xml = new MemoryStream();
        Util.WriteXML(PackFileFixture.Create(CreateCycle(), header), xml);
        xml.Position = 0;
        var root = (hkSimpleLocalFrame)(readPack ? reader.DeserializePackFile(xml, header).Root : reader.Deserialize(xml, header));
        Assert.AreSame(root, root.m_parentFrame);
        return new WeakReference<hkSimpleLocalFrame>(root);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static WeakReference<hkSimpleLocalFrame> ReadBinaryGraph(PackFileDeserializer reader)
    {
        byte[] bytes = PackFileFixture.WriteHKX(CreateCycle(), HKXHeader.SkyrimSE());
        var root = (hkSimpleLocalFrame)reader.Deserialize(new BinaryReaderEx(bytes)).Root;
        Assert.AreSame(root, root.m_parentFrame);
        return new WeakReference<hkSimpleLocalFrame>(root);
    }

    private static hkSimpleLocalFrame CreateCycle()
    {
        var frame = new hkSimpleLocalFrame();
        frame.m_parentFrame = frame;
        return frame;
    }

    private static void AssertCollected(WeakReference<hkSimpleLocalFrame> reference, object owner)
    {
        GC.Collect();
        bool alive = reference.TryGetTarget(out _);
        GC.KeepAlive(owner);
        Assert.IsFalse(alive);
    }
}
