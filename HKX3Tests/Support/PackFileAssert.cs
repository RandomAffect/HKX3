using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Collections;
using System.Collections.Concurrent;
using System.Reflection;
using System.Runtime.CompilerServices;

namespace HKX3.Tests
{
    internal static class PackFileAssert
    {
        private const BindingFlags InstanceFields = BindingFlags.Instance | BindingFlags.Public
            | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;

        // The binary writer recomputes these offsets when it rebuilds the file layout.
        private static readonly PropertyInfo[] HeaderProperties = typeof(HKXHeader)
            .GetProperties(BindingFlags.Instance | BindingFlags.Public | BindingFlags.DeclaredOnly)
            .Where(property => property.Name is not (nameof(HKXHeader.ContentsSectionOffset)
                or nameof(HKXHeader.ContentsClassNameSectionOffset))).ToArray();
        private static readonly FieldInfo[] HeaderFields = typeof(HKXHeader).GetFields(InstanceFields)
            .Where(field => !field.IsDefined(typeof(CompilerGeneratedAttribute))).ToArray();

        private static readonly ConcurrentDictionary<System.Type, FieldInfo[]> ObjectFields = new();

        /// \brief Compares decoded values and standalone definition order independently of either writer.
        public static void AreEqual(PackFile expected, PackFile actual, string context)
        {
            var references = new Dictionary<IHavokObject, IHavokObject>(ReferenceEqualityComparer.Instance);
            var targets = new HashSet<IHavokObject>(ReferenceEqualityComparer.Instance);

            foreach (var property in HeaderProperties)
                Compare(property.GetValue(expected.Header), property.GetValue(actual.Header), $"Header.{property.Name}");
            foreach (var field in HeaderFields)
                Compare(field.GetValue(expected.Header), field.GetValue(actual.Header), $"Header.{field.Name}");
            Compare(expected.Root, actual.Root, "Root");
            Compare(expected.SortedObjects, actual.SortedObjects, "SortedObjects");

            void Compare(object? left, object? right, string location)
            {
                if (left is null || right is null)
                {
                    if (left is not null || right is not null)
                        Fail(location, "changed between null and a value");
                    return;
                }

                if (left is IList<byte> leftBytes && right is IList<byte> rightBytes)
                {
                    if (!leftBytes.SequenceEqual(rightBytes))
                        Fail(location, "changed byte contents");
                    return;
                }

                if (left is IList leftList && right is IList rightList)
                {
                    if (leftList.Count != rightList.Count)
                        Fail(location, $"changed element count from {leftList.Count} to {rightList.Count}");
                    for (int index = 0; index < leftList.Count; index++)
                        Compare(leftList[index], rightList[index], $"{location}[{index}]");
                    return;
                }

                var type = left.GetType();
                if (type != right.GetType())
                    Fail(location, $"changed type from {type.Name} to {right.GetType().Name}");

                if (type.IsGenericType && type.GetGenericTypeDefinition() == typeof(FixedArray<>))
                {
                    Compare(((IEnumerable)left).Cast<object?>().ToArray(),
                        ((IEnumerable)right).Cast<object?>().ToArray(), location);
                    return;
                }

                if (left is IHavokObject leftObject && right is IHavokObject rightObject)
                {
                    // Track both directions to detect split and merged references and to terminate cycles.
                    if (references.TryGetValue(leftObject, out var target))
                    {
                        if (!ReferenceEquals(target, rightObject))
                            Fail(location, "changed a shared reference or standalone definition order");
                        return;
                    }
                    if (!targets.Add(rightObject))
                        Fail(location, "merged distinct objects");

                    references.Add(leftObject, rightObject);
                    CompareFields(left, right, location);
                    return;
                }

                switch (left)
                {
                    case float value:
                        CompareBits(BitConverter.SingleToInt32Bits(value), BitConverter.SingleToInt32Bits((float)right), location);
                        return;
                    case double value:
                        CompareBits(BitConverter.DoubleToInt64Bits(value), BitConverter.DoubleToInt64Bits((double)right), location);
                        return;
                    case Half value:
                        CompareBits(BitConverter.HalfToInt16Bits(value), BitConverter.HalfToInt16Bits((Half)right), location);
                        return;
                    case string:
                        break;
                    default:
                        if (type.IsValueType && !type.IsPrimitive && !type.IsEnum)
                        {
                            CompareFields(left, right, location);
                            return;
                        }
                        if (!type.IsPrimitive && !type.IsEnum)
                            Fail(location, $"has unsupported comparison type {type.Name}");
                        break;
                }

                if (!left.Equals(right))
                    Fail(location, $"changed from {left} to {right}");
            }

            void CompareFields(object left, object right, string location)
            {
                foreach (var field in ObjectFields.GetOrAdd(left.GetType(), GetFields))
                    Compare(field.GetValue(left), field.GetValue(right), $"{location}.{field.Name}");
            }

            void CompareBits(long left, long right, string location)
            {
                if (left != right)
                    Fail(location, $"changed floating-point bits from 0x{left:X} to 0x{right:X}");
            }

            void Fail(string location, string difference) => Assert.Fail($"{context}: {location} {difference}.");
        }

        private static FieldInfo[] GetFields(System.Type type)
        {
            var fields = new List<FieldInfo>();
            for (System.Type? current = type; current is not null; current = current.BaseType)
                fields.AddRange(current.GetFields(InstanceFields));
            return fields.ToArray();
        }
    }
}
