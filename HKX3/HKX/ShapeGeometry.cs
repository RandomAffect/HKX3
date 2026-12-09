using System.Collections.Generic;
using System.Numerics;

namespace HKX3;

/// \brief A local axis-aligned bounding box in metres.
public readonly record struct ShapeBounds(Vector3 CenterMetres, Vector3 HalfExtentsMetres);

/// \brief A local plane equation with the convention Normal dot position + OffsetMetres = 0.
public readonly record struct ShapePlane(Vector3 Normal, float OffsetMetres);

/// \brief A wrapper's child and its rigid placement in the wrapper's local coordinates.
/// \details The child can be absent in an imported record.
public sealed record TransformedShapeGeometry(Shape? Child, RigidTransform ShapeFromChild) : ShapeGeometry;

/// \brief A hull's authored face loops. VertexIndices contains the concatenated loops in face order.
public sealed record ConvexHullConnectivity(IReadOnlyList<ushort> VertexIndices, IReadOnlyList<byte> VerticesPerFace);

/// \brief The authored geometry of a convex vertices shape.
public sealed record ConvexHullGeometry(IReadOnlyList<Vector3> VerticesMetres, IReadOnlyList<ShapePlane> Planes,
    ShapeBounds LocalBounds, float ConvexRadiusMetres, ConvexHullConnectivity? Connectivity) : ShapeGeometry;

/// \brief An authored list position, including positions without a linked shape.
public readonly record struct ShapeChildSlot(int Index, Shape? Shape, bool IsEnabled, uint CollisionFilterInfo);

/// \brief A list's authored slots, cached bounds, and native flags and enable words.
public sealed record ListShapeGeometry(IReadOnlyList<ShapeChildSlot> Slots, ShapeBounds LocalBounds, ushort NativeFlags,
    ushort StoredDisabledChildCount, IReadOnlyList<uint> EnabledChildWords) : ShapeGeometry;

/// \brief The stored MOPP acceleration code and its native build parameters.
public sealed record MoppCodeData(Vector4 NativeOffset, sbyte NativeBuildType, IReadOnlyList<byte> Bytes);

/// \brief A MOPP tree's collection and code. The code is retained in its native representation.
public sealed record MoppTreeGeometry(Shape? Collection, MoppCodeData? Code) : ShapeGeometry;

/// \brief A cylinder with separate core and convex padding radii in metres.
public sealed record CylinderGeometry(Vector3 EndpointAMetres, Vector3 EndpointBMetres, float RadiusMetres,
    float ConvexRadiusMetres, float HeightFieldRadiusFactor) : ShapeGeometry;

/// \brief One triangle with its extrusion, convex radius, and authored welding fields.
public sealed record TriangleGeometry(Vector3 VertexAMetres, Vector3 VertexBMetres, Vector3 VertexCMetres,
    Vector3 ExtrusionMetres, float ConvexRadiusMetres, bool IsExtruded, ushort WeldingInfo, byte WeldingType) : ShapeGeometry;

/// \brief One authored multi-sphere entry, with the fourth lane retained in its native representation.
public readonly record struct MultiSphereEntry(Vector3 CenterMetres, float NativeW);

/// \brief A multi-sphere shape's occupied entries in storage order.
public sealed record MultiSphereGeometry(IReadOnlyList<MultiSphereEntry> Spheres) : ShapeGeometry;

/// \brief A line segment expressed in the local coordinates of a multi-ray shape.
public readonly record struct ShapeRay(Vector3 StartMetres, Vector3 EndMetres);

/// \brief Authored query rays and their penetration distance in metres.
public sealed record MultiRayGeometry(IReadOnlyList<ShapeRay> Rays, float PenetrationDistanceMetres) : ShapeGeometry;

/// \brief An authored plane and its finite collision bounds.
public sealed record PlaneGeometry(ShapePlane Plane, ShapeBounds LocalBounds) : ShapeGeometry;

/// \brief A phantom callback shape whose behavior is dispatched by the target runtime.
public sealed record PhantomCallbackGeometry : ShapeGeometry;

/// \brief A bounding proxy and the distinct collision child it encloses.
public sealed record BoundingVolumeGeometry(Shape? Proxy, Shape? Child) : ShapeGeometry;

/// \brief Convex children in authored slot order with native cache state and authored distances.
public sealed record ConvexListGeometry(IReadOnlyList<Shape?> Slots, ShapeBounds LocalBounds, bool UsesCachedBounds,
    float ConvexRadiusMetres, float ClosestPointMinDistanceMetres) : ShapeGeometry;

/// \brief A sampled heightfield's triangle collection child and the tree's AABB rejection setting.
public sealed record HeightFieldTreeGeometry(Shape? Collection, bool UsesAabbRejection) : ShapeGeometry;

/// \brief A triangle collection over a sampled heightfield and its authored triangle settings.
public sealed record HeightFieldCollectionGeometry(Shape? HeightField, float TriangleRadiusMetres,
    Vector3 TriangleExtrusionMetres, IReadOnlyList<ushort> WeldingInfo) : ShapeGeometry;

/// \brief A heightfield's dimensions and native scale, origin, and bounds fields.
public sealed record HeightFieldGrid(int XResolution, int ZResolution, float NativeHeightCenter, bool UsesProjectedHeight,
    byte NativeType, Vector4 NativeIntToFloatScale, Vector4 NativeFloatToIntScale, Vector4 NativeFloorOffset,
    Vector4 NativeExtents);

/// \brief A sampled heightfield's stored floats, in their native order and representation.
public sealed record StoredHeightFieldGeometry(HeightFieldGrid Grid, bool TriangleFlip,
    IReadOnlyList<float> NativeSamples) : ShapeGeometry;

/// \brief A sampled heightfield's packed samples and quantization fields.
public sealed record CompressedHeightFieldGeometry(HeightFieldGrid Grid, bool TriangleFlip, float NativeSampleOffset,
    float NativeSampleScale, IReadOnlyList<ushort> NativeSamples) : ShapeGeometry;

/// \brief The serialized layout of one mesh subpart. All strides are native byte strides.
public sealed record MeshSubpartLayout(int VertexCount, int TriangleCount, int VertexStride, int IndexStride,
    sbyte NativeIndexType, int NativeAlternateTriangleFlip, int TriangleOffset);

/// \brief Authored buffers of one legacy storage mesh subpart in native packing.
public sealed record MeshSubpartStorage(IReadOnlyList<float> NativeVertexBuffer, IReadOnlyList<ushort> Indices16,
    IReadOnlyList<uint> Indices32, IReadOnlyList<byte> MaterialIndices8, IReadOnlyList<ushort> MaterialIndices16,
    IReadOnlyList<uint> NativeMaterials);

/// \brief A legacy mesh's layout, optional stored subparts, and authored collision settings.
public sealed record MeshGeometry(IReadOnlyList<MeshSubpartLayout> Subparts, IReadOnlyList<MeshSubpartStorage?> Storage,
    Vector4 NativeScaling, int SubpartIndexBits, float TriangleRadiusMetres, byte WeldingType,
    IReadOnlyList<ushort> WeldingInfo) : ShapeGeometry;

/// \brief A triangle indexed into a compressed mesh's explicit vertex array.
public readonly record struct CompressedMeshTriangle(ushort A, ushort B, ushort C, uint Material, ushort WeldingInfo,
    ushort TransformIndex);

/// \brief A compressed mesh chunk. Offsets, packed vertices, and index interpretation remain native.
public sealed record CompressedMeshChunk(Vector4 NativeOffset, IReadOnlyList<ushort> NativeVertices,
    IReadOnlyList<ushort> NativeIndices, IReadOnlyList<ushort> StripLengths, IReadOnlyList<ushort> WeldingInfo,
    uint MaterialInfo, ushort Reference, ushort TransformIndex);

/// \brief A compressed mesh convex piece, including packed vertices and face connectivity.
public sealed record CompressedMeshConvexPiece(Vector4 NativeOffset, IReadOnlyList<ushort> NativeVertices,
    IReadOnlyList<byte> FaceVertices, IReadOnlyList<ushort> FaceOffsets, ushort Reference, ushort TransformIndex);

/// \brief A compressed mesh's explicit vertices and other authored geometry in native packing.
public sealed record CompressedMeshGeometry(IReadOnlyList<Vector3> ExplicitVerticesMetres,
    IReadOnlyList<CompressedMeshTriangle> ExplicitTriangles, IReadOnlyList<CompressedMeshChunk> Chunks,
    IReadOnlyList<CompressedMeshConvexPiece> ConvexPieces, IReadOnlyList<Matrix4x4> NativeTransforms,
    ShapeBounds LocalBounds, float TriangleRadiusMetres, float NativeError, Vector4 NativeScaling,
    int IndexBits, int WIndexBits, int IndexMask, int WIndexMask) : ShapeGeometry;
