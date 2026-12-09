using System;
using System.Collections.Generic;

namespace HKX3;

/// \brief A weak handle to a shared collision shape definition.
public sealed class Shape
{
    private readonly WeakReference<SkeletonModel> _owner;

    internal Shape(WeakReference<SkeletonModel> owner) => _owner = owner;

    /// \brief The model-local UUID of the serialized shape definition.
    public string ObjectId
    {
        get
        {
            var data = GetData();
            return data.GetObjectId(data.GetNative(this));
        }
    }

    /// \brief The concrete authored Havok shape type.
    public string TypeName => GetData().GetNative(this).GetType().Name;

    /// \brief The linked child definitions in their authored order.
    public IReadOnlyList<Shape> Children => GetData().GetChildren(this);

    /// \brief Inspects the stored geometry in API units, with unresolved packed data in native form.
    public ShapeGeometry GetGeometry()
    {
        var data = GetData();
        return SkeletonShapeGeometry.Read(data.GetNative(this), data);
    }

    private PhysicsDataState GetData() => _owner.TryGetTarget(out var model)
        ? model.GetPhysicsData() : throw new InvalidOperationException("The shape is no longer available.");
}
