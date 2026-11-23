namespace HKX2.Tests.Support;

internal static class PackFileFixture
{
    internal static PackFile Create(IHavokObject root, HKXHeader header) => new(header, root, new());

    internal static byte[] WriteHKX(IHavokObject root, HKXHeader header)
    {
        using var stream = new MemoryStream();
        Util.WriteHKX(Create(root, header), stream);
        return stream.ToArray();
    }
}
