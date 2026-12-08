using System;
using System.Collections.Generic;

namespace HKX3;

/// \brief A weak handle to a shared collision shape definition.
public sealed class Shape
{
    private readonly WeakReference<SkeletonModel> _owner;

    internal Shape(WeakReference<SkeletonModel> owner) => _owner = owner;

    /// \brief The concrete authored Havok shape type.
    public string TypeName => GetData().GetNative(this).GetType().Name;

    /// \brief The linked child definitions in their authored order.
    public IReadOnlyList<Shape> Children => GetData().GetChildren(this);

    /// \brief The shape's local geometry in API units for supported families.
    public ShapeGeometry GetGeometry() => SkeletonColliderEdits.GetGeometry(GetData().GetNative(this));

    private PhysicsDataState GetData() => _owner.TryGetTarget(out var model)
        ? model.GetPhysicsData() : throw new InvalidOperationException("The shape is no longer available.");
}
