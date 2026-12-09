using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;

namespace HKX3;

/// \brief Projects authored collision geometry without changing the packfile or its shared handles.
internal static class SkeletonShapeGeometry
{
    internal static ShapeGeometry Read(hkpShape shape, PhysicsDataState data) => shape switch
    {
        hkpConvexTranslateShape translation => Transform(data, translation.m_childShape,
            Matrix4x4.CreateTranslation(Xyz(translation.m_translation)), nameof(hkpConvexTranslateShape)),
        hkpConvexTransformShape transform => Transform(data, transform.m_childShape, transform.m_transform,
            nameof(hkpConvexTransformShape)),
        hkpTransformShape transform => Transform(data, transform.m_childShape, transform.m_transform,
            nameof(hkpTransformShape)),
        hkpConvexVerticesShape hull => ReadHull(hull),
        hkpListShape list => ReadList(list, data),
        hkpMoppBvTreeShape tree => new MoppTreeGeometry(data.GetShape(tree.m_child.m_childShape), ReadMoppCode(tree.m_code)),
        hkMoppBvTreeShapeBase tree => new MoppTreeGeometry(null, ReadMoppCode(tree.m_code)),
        hkpCylinderShape cylinder => new CylinderGeometry(ToMetres(cylinder.m_vertexA), ToMetres(cylinder.m_vertexB),
            ToMetres(cylinder.m_cylRadius), ToMetres(cylinder.m_radius), cylinder.m_cylBaseRadiusFactorForHeightFieldCollisions),
        hkpTriangleShape triangle => new TriangleGeometry(ToMetres(triangle.m_vertexA), ToMetres(triangle.m_vertexB),
            ToMetres(triangle.m_vertexC), ToMetres(triangle.m_extrusion), ToMetres(triangle.m_radius),
            triangle.m_isExtruded != 0, triangle.m_weldingInfo, triangle.m_weldingType),
        hkpMultiSphereShape spheres => ReadMultiSphere(spheres),
        hkpMultiRayShape rays => new MultiRayGeometry(Snapshot(rays.m_rays.Select(ray =>
            new ShapeRay(ToMetres(ray.m_start), ToMetres(ray.m_end)))), ToMetres(rays.m_rayPenetrationDistance)),
        hkpPlaneShape plane => new PlaneGeometry(ReadPlane(plane.m_plane), ReadBounds(plane.m_aabbCenter, plane.m_aabbHalfExtents)),
        hkpPhantomCallbackShape => new PhantomCallbackGeometry(),
        hkpBvShape proxy => new BoundingVolumeGeometry(data.GetShape(proxy.m_boundingVolumeShape),
            data.GetShape(proxy.m_childShape.m_childShape)),
        hkpConvexListShape list => new ConvexListGeometry(Snapshot(list.m_childShapes.Select(data.GetShape)),
            ReadBounds(list.m_aabbCenter, list.m_aabbHalfExtents), list.m_useCachedAabb, ToMetres(list.m_radius),
            ToMetres(list.m_minDistanceToUseConvexHullForGetClosestPoints)),
        hkpTriSampledHeightFieldBvTreeShape tree => new HeightFieldTreeGeometry(
            data.GetShape(tree.m_childContainer.m_childShape), tree.m_wantAabbRejectionTest),
        hkpTriSampledHeightFieldCollection collection => new HeightFieldCollectionGeometry(data.GetShape(collection.m_heightfield),
            ToMetres(collection.m_radius), ToMetres(collection.m_triangleExtrusion), Snapshot(collection.m_weldingInfo)),
        hkpStorageSampledHeightFieldShape field => new StoredHeightFieldGeometry(ReadGrid(field), field.m_triangleFlip,
            Snapshot(field.m_storage)),
        hkpCompressedSampledHeightFieldShape field => new CompressedHeightFieldGeometry(ReadGrid(field), field.m_triangleFlip,
            field.m_offset, field.m_scale, Snapshot(field.m_storage)),
        hkpMeshShape mesh => ReadMesh(mesh),
        hkpCompressedMeshShape mesh => ReadCompressedMesh(mesh),
        _ => ReadEditablePrimitive(shape)
    };

    /// \brief Reads the primitive geometry shared by public inspection and mass refitting.
    internal static ShapeGeometry ReadEditablePrimitive(hkpShape shape) => shape switch
    {
        hkpCapsuleShape capsule => new CapsuleGeometry(ToMetres(capsule.m_vertexA), ToMetres(capsule.m_vertexB),
            ToMetres(capsule.m_radius)),
        hkpSphereShape sphere => new SphereGeometry(ToMetres(sphere.m_radius)),
        hkpBoxShape box => new BoxGeometry(ToMetres(box.m_halfExtents), ToMetres(box.m_radius)),
        _ => throw new NotSupportedException($"Geometry inspection does not support {shape.GetType().Name}.")
    };

    private static TransformedShapeGeometry Transform(PhysicsDataState data, hkpSingleShapeContainer child,
        Matrix4x4 stored, string type) => new(data.GetShape(child.m_childShape), RagdollData.DecodeRigidTransform(stored, type));

    private static ConvexHullGeometry ReadHull(hkpConvexVerticesShape hull)
    {
        int count = hull.m_numVertices;
        if (count < 0 || count > (long)hull.m_rotatedVertices.Count * 4)
            throw new InvalidDataException($"Convex hull vertex count {count} exceeds its authored vertex storage.");

        var vertices = new Vector3[count];
        for (int index = 0; index < vertices.Length; index++)
        {
            var batch = hull.m_rotatedVertices[index / 4];
            int lane = index % 4;
            vertices[index] = SkyrimActorUnits.ToMetres(new Vector3(batch.m_x[lane], batch.m_y[lane], batch.m_z[lane]));
        }

        var connectivity = hull.m_connectivity is { } stored
            ? new ConvexHullConnectivity(Snapshot(stored.m_vertexIndices), Snapshot(stored.m_numVerticesPerFace)) : null;
        return new ConvexHullGeometry(Array.AsReadOnly(vertices), Snapshot(hull.m_planeEquations.Select(ReadPlane)),
            ReadBounds(hull.m_aabbCenter, hull.m_aabbHalfExtents), ToMetres(hull.m_radius), connectivity);
    }

    private static ListShapeGeometry ReadList(hkpListShape list, PhysicsDataState data)
    {
        var slots = Snapshot(list.m_childInfo.Select((slot, index) => new ShapeChildSlot(index,
            data.GetShape(slot.m_shape), list.IsColliderChildEnabled(index), slot.m_collisionFilterInfo)));
        return new ListShapeGeometry(slots, ReadBounds(list.m_aabbCenter, list.m_aabbHalfExtents),
            list.m_flags, list.m_numDisabledChildren, Snapshot(list.m_enabledChildren));
    }

    private static MoppCodeData? ReadMoppCode(hkpMoppCode? code) => code is null ? null
        : new MoppCodeData(code.m_info.m_offset, code.m_buildType, Snapshot(code.m_data));

    private static MultiSphereGeometry ReadMultiSphere(hkpMultiSphereShape spheres)
    {
        if ((uint)spheres.m_numSpheres > (uint)spheres.m_spheres.Count)
            throw new InvalidDataException($"Multi-sphere count {spheres.m_numSpheres} exceeds its authored sphere storage.");
        return new MultiSphereGeometry(Snapshot(spheres.m_spheres.Take(spheres.m_numSpheres)
            .Select(entry => new MultiSphereEntry(ToMetres(entry), entry.W))));
    }

    private static HeightFieldGrid ReadGrid(hkpSampledHeightFieldShape field) => new(field.m_xRes, field.m_zRes,
        field.m_heightCenter, field.m_useProjectionBasedHeight, field.m_heightfieldType, field.m_intToFloatScale,
        field.m_floatToIntScale, field.m_floatToIntOffsetFloorCorrected, field.m_extents);

    private static MeshGeometry ReadMesh(hkpMeshShape mesh)
    {
        var subparts = Snapshot(mesh.m_subparts.Select(part => new MeshSubpartLayout(part.m_numVertices,
            part.m_numTriangles, part.m_vertexStriding, part.m_indexStriding, part.m_stridingType,
            part.m_flipAlternateTriangles, part.m_triangleOffset)));
        var storage = mesh is hkpStorageMeshShape stored ? Snapshot(stored.m_storage.Select(part => part is null ? null
            : new MeshSubpartStorage(Snapshot(part.m_vertices), Snapshot(part.m_indices16), Snapshot(part.m_indices32),
                Snapshot(part.m_materialIndices), Snapshot(part.m_materialIndices16), Snapshot(part.m_materials)))) : [];
        return new MeshGeometry(subparts, storage, mesh.m_scaling, mesh.m_numBitsForSubpartIndex, ToMetres(mesh.m_radius),
            mesh.m_weldingType, Snapshot(mesh.m_weldingInfo));
    }

    private static CompressedMeshGeometry ReadCompressedMesh(hkpCompressedMeshShape mesh)
    {
        var vertices = Snapshot(mesh.m_bigVertices.Select(ToMetres));
        var triangles = Snapshot(mesh.m_bigTriangles.Select(triangle => new CompressedMeshTriangle(triangle.m_a,
            triangle.m_b, triangle.m_c, triangle.m_material, triangle.m_weldingInfo, triangle.m_transformIndex)));
        var chunks = Snapshot(mesh.m_chunks.Select(chunk => new CompressedMeshChunk(chunk.m_offset,
            Snapshot(chunk.m_vertices), Snapshot(chunk.m_indices), Snapshot(chunk.m_stripLengths),
            Snapshot(chunk.m_weldingInfo), chunk.m_materialInfo, chunk.m_reference, chunk.m_transformIndex)));
        var convexPieces = Snapshot(mesh.m_convexPieces.Select(piece => new CompressedMeshConvexPiece(piece.m_offset,
            Snapshot(piece.m_vertices), Snapshot(piece.m_faceVertices), Snapshot(piece.m_faceOffsets),
            piece.m_reference, piece.m_transformIndex)));
        var halfMinimum = ToMetres(mesh.m_bounds.m_min) / 2;
        var halfMaximum = ToMetres(mesh.m_bounds.m_max) / 2;
        var bounds = new ShapeBounds(halfMaximum + halfMinimum, halfMaximum - halfMinimum);
        return new CompressedMeshGeometry(vertices, triangles, chunks, convexPieces, Snapshot(mesh.m_transforms),
            bounds, ToMetres(mesh.m_radius), mesh.m_error, mesh.m_scaling, mesh.m_bitsPerIndex, mesh.m_bitsPerWIndex,
            mesh.m_indexMask, mesh.m_wIndexMask);
    }

    private static ShapePlane ReadPlane(Vector4 plane) => new(Xyz(plane), ToMetres(plane.W));

    private static ShapeBounds ReadBounds(Vector4 center, Vector4 halfExtents) => new(ToMetres(center), ToMetres(halfExtents));

    private static IReadOnlyList<T> Snapshot<T>(IEnumerable<T> items) => Array.AsReadOnly(items.ToArray());

    private static float ToMetres(float units) => (float)(units / SkyrimActorUnits.GameUnitsPerMetre);

    private static Vector3 ToMetres(Vector4 units) => SkyrimActorUnits.ToMetres(Xyz(units));

    private static Vector3 Xyz(Vector4 value) => new(value.X, value.Y, value.Z);
}
