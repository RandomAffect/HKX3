using System.Collections.Generic;
using System.Numerics;

namespace HKX3;

/// \brief Selects a collider's root shape or a child occurrence by its serialized child path.
public readonly record struct ShapeLocation(Collider Collider, IReadOnlyList<int> ChildPath);

/// \brief Local collision shape geometry. Construction and edit support depend on the concrete type.
public abstract record ShapeGeometry;

/// \brief A uniform capsule with body-local endpoints and radius in metres.
public sealed record CapsuleGeometry(Vector3 EndpointAMetres, Vector3 EndpointBMetres, float RadiusMetres) : ShapeGeometry;

/// \brief A sphere with its radius in metres.
public sealed record SphereGeometry(float RadiusMetres) : ShapeGeometry;

/// \brief A box with its local half extents and convex radius in metres.
public sealed record BoxGeometry(Vector3 HalfExtentsMetres, float ConvexRadiusMetres) : ShapeGeometry;

/// \brief Selects the users of a shape edit.
public enum ShapeEditScope { ReplaceOccurrence, EditSharedDefinition }

/// \brief Determines how a shape edit affects authored mass properties.
public enum MassPropertyPolicy { Preserve, RefitAtCurrentMass, RefitAtDensity }

/// \brief Selects shape sharing behavior and the mass-property policy for an edit.
public sealed record ShapeEditOptions(ShapeEditScope Scope, MassPropertyPolicy MassProperties = MassPropertyPolicy.Preserve,
    float? DensityKilogramsPerCubicMetre = null);
