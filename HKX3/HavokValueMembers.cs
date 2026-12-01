using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Reflection;

namespace HKX3;

internal enum HavokValueProjection
{
    Full,
    Matrix3,
}

/// \brief Identifies an instance field written by an HKX or XML model serializer.
[AttributeUsage(AttributeTargets.Field, Inherited = false)]
internal sealed class HavokValueMemberAttribute(HavokValueProjection projection = HavokValueProjection.Full) : Attribute
{
    public HavokValueProjection Projection { get; } = projection;
}

internal readonly record struct HavokValueMember(FieldInfo Field, bool IsPointer, HavokValueProjection Projection);

internal static class HavokValueMembers
{
    private static readonly ConcurrentDictionary<System.Type, HavokValueMember[]> MemberCache = new();

    internal static HavokValueMember[] GetMembers(System.Type type) => MemberCache.GetOrAdd(type, DiscoverMembers);

    private static HavokValueMember[] DiscoverMembers(System.Type type)
    {
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
        var members = new List<HavokValueMember>();
        for (System.Type? current = type; current is not null; current = current.BaseType)
        {
            foreach (FieldInfo field in current.GetFields(flags))
            {
                var valueMember = field.GetCustomAttribute<HavokValueMemberAttribute>();
                if (valueMember is null)
                    continue;

                var binaryRole = field.GetCustomAttribute<HKXBinaryMemberAttribute>();
                members.Add(new HavokValueMember(field, binaryRole?.Kind == HKXBinaryMemberKind.Pointer,
                    valueMember.Projection));
            }
        }
        return members.ToArray();
    }
}
