using System.Reflection;

namespace HKX2.Tests.Support
{
    internal static class BinaryWriterOracle
    {
        internal static IReadOnlyDictionary<IHavokObject, uint> GetStandaloneDefinitions(
            IHavokObject root, HKXHeader header)
        {
            using var stream = new MemoryStream();
            var serializer = new PackFileSerializer();
            serializer.Serialize(root, new BinaryWriterEx(stream), header);

            var lookup = typeof(PackFileSerializer).GetField(
                "_globalLookup", BindingFlags.Instance | BindingFlags.NonPublic);
            return lookup?.GetValue(serializer) as IReadOnlyDictionary<IHavokObject, uint>
                ?? throw new InvalidOperationException("The binary writer's standalone definition lookup was unavailable.");
        }
    }
}
