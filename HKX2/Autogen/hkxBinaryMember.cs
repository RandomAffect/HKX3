using System;

namespace HKX2;

/// \brief Describes how an object-valued member or its collection elements are written in binary HKX.
public enum HKXBinaryMemberKind
{
    /// \brief The value is a reference to a standalone definition.
    Pointer,

    /// \brief The value is embedded in the containing record.
    Inline,

    /// \brief The binary writer skips this member's object references.
    Ignored
}

/// \brief Marks an instance field's role in the binary HKX object graph.
[AttributeUsage(AttributeTargets.Field, Inherited = false)]
public sealed class HKXBinaryMemberAttribute : Attribute
{
    /// \brief The field or collection element's serialization role.
    public HKXBinaryMemberKind Kind { get; }

    /// \brief Marks a proxy value that is written in place of the object's inherited fields.
    public bool ReplacesBaseFields { get; set; }

    public HKXBinaryMemberAttribute(HKXBinaryMemberKind kind)
    {
        Kind = kind;
    }
}
