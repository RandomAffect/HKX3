using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;

namespace HKX3;

/// \brief Exposes the individual slots of a fixed-length Havok field.
public sealed class FixedArray<T> : IReadOnlyList<T>
{
    private readonly T[] values;

    internal FixedArray(int length)
    {
        values = new T[length];
    }

    internal FixedArray(int length, Func<T> createElement) : this(length)
    {
        for (int index = 0; index < values.Length; index++)
            values[index] = createElement();
    }

    /// \brief Gets the number of slots required by the field's binary layout.
    public int Count => values.Length;

    /// \brief Gets or sets the value in an existing slot.
    /// \throws IndexOutOfRangeException If the index is outside the fixed array.
    public T this[int index]
    {
        get => values[index];
        set => values[index] = value;
    }

    public IEnumerator<T> GetEnumerator() => ((IEnumerable<T>)values).GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    /// \brief Provides storage to codecs that serialize ordinary arrays.
    internal T[] Storage => values;

    /// \brief Copies decoded values into the existing slots after checking their count.
    internal void CopyFrom(T[] source, string fieldName)
    {
        FixedArray.ValidateLength(source.Length, values.Length, fieldName);
        source.CopyTo(values, 0);
    }
}

internal static class FixedArray
{
    /// \brief Validates the number of slots in a fixed-layout field before serialization.
    /// \throws InvalidDataException If the field is null or does not have the required number of slots.
    internal static void ValidateLength(int? actualLength, int expectedLength, string fieldName)
    {
        if (actualLength != expectedLength)
        {
            string actual = actualLength is int length ? $"{length}" : "null";
            throw new InvalidDataException($"Fixed array '{fieldName}' requires {expectedLength} elements, got {actual}.");
        }
    }
}
