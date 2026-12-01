using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace HKX3;

/// \brief Compares and hashes the same ordered values of an HKX object graph.
/// \details Objects must remain unchanged while they are keys in a hash-based collection.
internal static class HavokValueEquality
{
    internal static bool AreEqual(IHavokObject? left, IHavokObject? right)
    {
        if (ReferenceEquals(left, right)) return true;
        if (left is null || right is null) return false;

        using var leftParts = EnumerateParts(left).GetEnumerator();
        using var rightParts = EnumerateParts(right).GetEnumerator();
        while (leftParts.MoveNext())
        {
            if (!rightParts.MoveNext() || !leftParts.Current.HasSameValue(rightParts.Current))
                return false;
        }
        return !rightParts.MoveNext();
    }

    internal static int GetHashCode(IHavokObject root)
    {
        var hash = new HashCode();
        foreach (var part in EnumerateParts(root))
        {
            hash.Add(part.Kind);
            if (part.Value is IList<byte> bytes)
            {
                hash.Add(bytes.Count);
                foreach (byte value in bytes)
                    hash.Add(value);
            }
            else if (part.Value is not null)
                hash.Add(part.Value);
        }
        return hash.ToHashCode();
    }

    private enum PartKind
    {
        Null,
        Scalar,
        Sequence,
        Bytes,
        InlineObject,
        Definition,
        Reference,
        Signature,
        End,
    }

    // Boxed leaf values use .NET value equality and matching hashes, including ordinal strings
    // and the numeric equivalence of signed zeros and of NaN payloads.
    private readonly record struct Part(PartKind Kind, object? Value = null)
    {
        internal bool HasSameValue(Part other)
        {
            if (Kind != other.Kind) return false;
            if (Value is IList<byte> bytes && other.Value is IList<byte> otherBytes)
                return bytes.SequenceEqual(otherBytes);
            return object.Equals(Value, other.Value);
        }
    }

    private readonly record struct MemberValue(object? Value, bool IsPointer,
        HavokValueProjection Projection = HavokValueProjection.Full);

    /// \brief Walks members in order and tracks standalone definitions by first encounter.
    /// \details Inline objects are embedded values and are expanded at each occurrence.
    private static IEnumerable<Part> EnumerateParts(IHavokObject root)
    {
        var definitions = new Dictionary<IHavokObject, int>(ReferenceEqualityComparer.Instance);
        var pending = new Stack<IEnumerator<MemberValue>>();
        var current = new MemberValue(root, IsPointer: true);
        try
        {
            while (true)
            {
                switch (current.Value)
                {
                    case null:
                        yield return new Part(PartKind.Null);
                        break;
                    case IHavokObject obj:
                        if (current.IsPointer && definitions.TryGetValue(obj, out var id))
                        {
                            yield return new Part(PartKind.Reference, id);
                            break;
                        }
                        if (current.IsPointer)
                            definitions.Add(obj, definitions.Count);

                        yield return new Part(current.IsPointer ? PartKind.Definition : PartKind.InlineObject,
                            obj.GetType());
                        yield return new Part(PartKind.Signature, obj.Signature);
                        pending.Push(ObjectMembers(obj).GetEnumerator());
                        break;
                    case FixedArray<byte> fixedBytes:
                        yield return new Part(PartKind.Bytes, fixedBytes.Storage);
                        break;
                    case IList<byte> bytes:
                        // Keep large compressed and opaque buffers in their typed representation.
                        yield return new Part(PartKind.Bytes, bytes);
                        break;
                    case IEnumerable elements when current.Value is not string:
                        yield return new Part(PartKind.Sequence);
                        pending.Push(CollectionMembers(elements, current.IsPointer, current.Projection).GetEnumerator());
                        break;
                    case Half half:
                        // Havok stores the upper bits of a single in the Half container.
                        var value = BitConverter.UInt32BitsToSingle((uint)BitConverter.HalfToUInt16Bits(half) << 16);
                        yield return new Part(PartKind.Scalar, value);
                        break;
                    case Matrix4x4 matrix when current.Projection == HavokValueProjection.Matrix3:
                        matrix.M41 = matrix.M42 = matrix.M43 = matrix.M44 = 0;
                        yield return new Part(PartKind.Scalar, matrix);
                        break;
                    default:
                        yield return new Part(PartKind.Scalar, current.Value);
                        break;
                }

                while (pending.TryPeek(out var completed) && !completed.MoveNext())
                {
                    pending.Pop().Dispose();
                    yield return new Part(PartKind.End);
                }
                if (!pending.TryPeek(out var next)) yield break;
                current = next.Current;
            }
        }
        finally
        {
            while (pending.TryPop(out var members))
                members.Dispose();
        }
    }

    private static IEnumerable<MemberValue> ObjectMembers(IHavokObject obj)
    {
        foreach (var member in HavokValueMembers.GetMembers(obj.GetType()))
            yield return new MemberValue(member.Field.GetValue(obj), member.IsPointer, member.Projection);
    }

    private static IEnumerable<MemberValue> CollectionMembers(IEnumerable elements, bool isPointer,
        HavokValueProjection projection)
    {
        foreach (var element in elements)
            yield return new MemberValue(element, isPointer, projection);
    }
}
