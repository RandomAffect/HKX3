using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Collections;
using System.Collections.Concurrent;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text;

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
        private static readonly ConcurrentDictionary<System.Type, CompareFixedArray> FixedArrayComparers = new();

        private readonly record struct PathSegment(string? Member, int Index = 0);

        private delegate void CompareFixedArray(object left, object right, Action<int, int> compareCounts,
            Action<object?, object?, int> compareSlot);

        /// \brief Compares decoded values and standalone definition order independently of either writer.
        public static void AreEqual(PackFile expected, PackFile actual, string context)
        {
            var references = new Dictionary<IHavokObject, IHavokObject>(ReferenceEqualityComparer.Instance);
            var targets = new HashSet<IHavokObject>(ReferenceEqualityComparer.Instance);
            var path = new List<PathSegment> { new("Header") };
            Action<int, int>? compareCounts = null;
            Action<object?, object?, int>? compareSlot = null;

            foreach (var property in HeaderProperties)
                CompareMember(property.GetValue(expected.Header), property.GetValue(actual.Header), property.Name);
            foreach (var field in HeaderFields)
                CompareMember(field.GetValue(expected.Header), field.GetValue(actual.Header), field.Name);
            path.Clear();
            CompareMember(expected.Root, actual.Root, "Root");
            CompareMember(expected.SortedObjects, actual.SortedObjects, "SortedObjects");

            void Compare(object? left, object? right)
            {
                if (left is null || right is null)
                {
                    if (left is not null || right is not null)
                        Fail("changed between null and a value");
                    return;
                }

                if (left is IList<byte> leftBytes && right is IList<byte> rightBytes)
                {
                    if (!leftBytes.SequenceEqual(rightBytes))
                        Fail("changed byte contents");
                    return;
                }

                if (left is IList leftList && right is IList rightList)
                {
                    CompareCounts(leftList.Count, rightList.Count);
                    for (int index = 0; index < leftList.Count; index++)
                        CompareSlot(leftList[index], rightList[index], index);
                    return;
                }

                var type = left.GetType();
                if (type != right.GetType())
                    Fail($"changed type from {type.Name} to {right.GetType().Name}");

                if (left is FixedArray<byte> leftFixedBytes && right is FixedArray<byte> rightFixedBytes)
                {
                    CompareCounts(leftFixedBytes.Count, rightFixedBytes.Count);
                    for (int index = 0; index < leftFixedBytes.Count; index++)
                    {
                        byte expectedByte = leftFixedBytes[index];
                        byte actualByte = rightFixedBytes[index];
                        if (expectedByte != actualByte)
                            CompareSlot(expectedByte, actualByte, index);
                    }
                    return;
                }

                if (type.IsGenericType && type.GetGenericTypeDefinition() == typeof(FixedArray<>))
                {
                    FixedArrayComparers.GetOrAdd(type, GetFixedArrayComparer)(left, right,
                        compareCounts ??= CompareCounts, compareSlot ??= CompareSlot);
                    return;
                }

                if (left is IHavokObject leftObject && right is IHavokObject rightObject)
                {
                    // Track both directions to detect split and merged references and to terminate cycles.
                    if (references.TryGetValue(leftObject, out var target))
                    {
                        if (!ReferenceEquals(target, rightObject))
                            Fail("changed a shared reference or standalone definition order");
                        return;
                    }
                    if (!targets.Add(rightObject))
                        Fail("merged distinct objects");

                    references.Add(leftObject, rightObject);
                    CompareFields(left, right);
                    return;
                }

                switch (left)
                {
                    case float value:
                        CompareBits(BitConverter.SingleToInt32Bits(value), BitConverter.SingleToInt32Bits((float)right));
                        return;
                    case double value:
                        CompareBits(BitConverter.DoubleToInt64Bits(value), BitConverter.DoubleToInt64Bits((double)right));
                        return;
                    case Half value:
                        CompareBits(BitConverter.HalfToInt16Bits(value), BitConverter.HalfToInt16Bits((Half)right));
                        return;
                    case string:
                        break;
                    default:
                        if (type.IsValueType && !type.IsPrimitive && !type.IsEnum)
                        {
                            CompareFields(left, right);
                            return;
                        }
                        if (!type.IsPrimitive && !type.IsEnum)
                            Fail($"has unsupported comparison type {type.Name}");
                        break;
                }

                if (!left.Equals(right))
                    Fail($"changed from {left} to {right}");
            }

            void CompareFields(object left, object right)
            {
                foreach (var field in ObjectFields.GetOrAdd(left.GetType(), GetFields))
                    CompareMember(field.GetValue(left), field.GetValue(right), field.Name);
            }

            void CompareMember(object? left, object? right, string member)
            {
                path.Add(new(member));
                Compare(left, right);
                path.RemoveAt(path.Count - 1);
            }

            void CompareSlot(object? left, object? right, int index)
            {
                path.Add(new(null, index));
                Compare(left, right);
                path.RemoveAt(path.Count - 1);
            }

            void CompareCounts(int left, int right)
            {
                if (left != right)
                    Fail($"changed element count from {left} to {right}");
            }

            void CompareBits(long left, long right)
            {
                if (left != right)
                    Fail($"changed floating-point bits from 0x{left:X} to 0x{right:X}");
            }

            void Fail(string difference)
            {
                var message = new StringBuilder(context).Append(": ").Append(path[0].Member);
                for (int index = 1; index < path.Count; index++)
                {
                    var segment = path[index];
                    if (segment.Member is { } member)
                        message.Append('.').Append(member);
                    else
                        message.Append('[').Append(segment.Index).Append(']');
                }
                Assert.Fail(message.Append(' ').Append(difference).Append('.').ToString());
            }
        }

        private static CompareFixedArray GetFixedArrayComparer(System.Type type) => typeof(PackFileAssert)
            .GetMethod(nameof(CompareFixedArraySlots), BindingFlags.NonPublic | BindingFlags.Static)!
            .MakeGenericMethod(type.GenericTypeArguments[0])
            .CreateDelegate<CompareFixedArray>();

        /// \brief Compares the existing slots of a fixed array using its typed count and indexer.
        private static void CompareFixedArraySlots<T>(object left, object right, Action<int, int> compareCounts,
            Action<object?, object?, int> compareSlot)
        {
            var leftArray = (FixedArray<T>)left;
            var rightArray = (FixedArray<T>)right;
            compareCounts(leftArray.Count, rightArray.Count);
            for (int index = 0; index < leftArray.Count; index++)
                compareSlot(leftArray[index], rightArray[index], index);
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
