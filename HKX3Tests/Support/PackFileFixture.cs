using System.Numerics;

namespace HKX3.Tests.Support;

internal static class PackFileFixture
{
    internal static PackFile Create(IHavokObject root, HKXHeader header) => new(header, root, new());

    internal static byte[] WriteHKX(IHavokObject root, HKXHeader header)
    {
        using var stream = new MemoryStream();
        Util.WriteHKX(Create(root, header), stream);
        return stream.ToArray();
    }

    internal static hkSimpleLocalFrame CreateParentChain(int length)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(length);
        hkSimpleLocalFrame? frame = null;
        for (int level = 0; level < length; level++)
            frame = new hkSimpleLocalFrame { m_parentFrame = frame, m_name = null, m_transform = Matrix4x4.Identity };
        return frame!;
    }

    internal static void WriteParentChainHKX(Stream output, int length)
    {
        // The legacy root-only writer discovers standalone definitions with queues.
        new PackFileSerializer().Serialize(CreateParentChain(length), new BinaryWriterEx(output), HKXHeader.SkyrimSE());
    }

    internal static string ParentChainId(int level) => $"urn:uuid:00000000-0000-0000-0000-{level:x12}";

    internal static void WriteParentChainXML(Stream output, int length)
    {
        using var writer = new StreamWriter(output, leaveOpen: true);
        writer.WriteLine($"""<hkx3packfile toplevelobject="{ParentChainId(1)}">""");
        writer.WriteLine("""<hksection name="__data__">""");
        for (int level = 1; level <= length; level++)
        {
            writer.Write($"""<hkobject name="{ParentChainId(level)}" class="hkSimpleLocalFrame">""");
            if (level < length)
                writer.Write($"""<hkparam name="parentFrame">{ParentChainId(level + 1)}</hkparam>""");
            writer.WriteLine("</hkobject>");
        }
        writer.WriteLine("</hksection></hkx3packfile>");
    }
}
