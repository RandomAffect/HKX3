# SPDX-License-Identifier: GPL-3.0-only

"""Build viewport surfaces from the ragdoll's authored collider occurrences."""

import math
from functools import cache

import bmesh
import bpy
from mathutils import Quaternion, Vector

from .ragdoll_ground import box_vertices


_COLOR = (0.05, 0.57, 0.78, 0.15)
_RADIAL_STEPS = 64
_HEMISPHERE_STEPS = 16
_Z = Vector((0, 0, 1))
_BOX_FACES = ((0, 1, 3, 2), (4, 6, 7, 5), (0, 4, 5, 1), (2, 3, 7, 6), (0, 2, 6, 4), (1, 5, 7, 3))


def create_colliders(collection, collider_records, metres_per_unit, rollback):
    """! Project enabled occurrences and return objects with their rigid bone UUIDs.

    Meshes contain body-local geometry with wrapper placements baked in. No
    object carries a second authored body placement or participates in physics.
    """
    objects = []
    warnings = []
    material = None
    for record in collider_records:
        body = record["bodyObjectId"]
        shape = record["shapeObjectId"]
        name = record["name"] or body
        try:
            coordinates, faces, smooth = _collider_surface(record, metres_per_unit)
        except ValueError as error:
            warnings.append(f"Collider {name!r} ({body}, shape {shape}) skipped. {error}")
            continue

        if material is None:
            material = _new_material(rollback)
        mesh = bpy.data.meshes.new(f"HKX Collider {name}")
        rollback.callback(bpy.data.meshes.remove, mesh)
        mesh.from_pydata(coordinates, [], faces, shade_flat=not smooth)
        mesh.materials.append(material)
        obj = bpy.data.objects.new(f"HKX Collider {name}", mesh)
        rollback.callback(bpy.data.objects.remove, obj, do_unlink=True)
        obj.hide_render = True
        obj.hide_select = True
        obj.show_in_front = True
        obj.color = _COLOR
        obj["hkx_ragdoll_collider"] = True
        obj["hkx_body_object_id"] = body
        obj["hkx_shape_object_id"] = shape
        obj["hkx_bone_object_id"] = record["boneObjectId"]
        collection.objects.link(obj)
        objects.append((obj, record["boneObjectId"]))
    return objects, warnings


def _new_material(rollback):
    material = bpy.data.materials.new("HKX Collider Display")
    rollback.callback(bpy.data.materials.remove, material)
    material.diffuse_color = _COLOR
    material.use_nodes = True
    material.surface_render_method = "DITHERED"
    shader = next(node for node in material.node_tree.nodes if node.type == "BSDF_PRINCIPLED")
    shader.inputs["Base Color"].default_value = (*_COLOR[:3], 1.0)
    shader.inputs["Alpha"].default_value = _COLOR[3]
    return material


def _vector(values):
    vector = Vector(values)
    if len(vector) != 3 or not all(math.isfinite(value) for value in vector):
        raise ValueError("Expected finite XYZ coordinates.")
    return vector


def _radius(value, *, allow_zero=False):
    if not math.isfinite(value) or value < 0 or (value == 0 and not allow_zero):
        raise ValueError("The collider radius is outside its supported range.")
    return value


def _collider_surface(record, metres_per_unit):
    shape = record["shape"]
    kind = shape["kind"]
    if kind == "sphere":
        vertices, faces = _lathe_surface(_radius(shape["radiusMetres"]), 0.0)
        smooth = True
    elif kind == "capsule":
        a, b = (_vector(shape[key]) for key in ("pointAMetres", "pointBMetres"))
        direction = b - a
        vertices, faces = _lathe_surface(_radius(shape["radiusMetres"]), direction.length * 0.5)
        axis_rotation = _Z.rotation_difference(direction.normalized()) if direction.length > 0 else Quaternion()
        center = (a + b) * 0.5
        vertices = [axis_rotation @ Vector(vertex) + center for vertex in vertices]
        smooth = True
    elif kind in {"box", "hull"}:
        padding = _radius(shape["convexRadiusMetres"], allow_zero=True)
        if kind == "box":
            half_extents = _vector(shape["halfExtentsMetres"])
            if min(half_extents) <= 0:
                raise ValueError("The collider box needs positive half extents.")
            points = box_vertices(half_extents)
        else:
            points = [_vector(point) for point in shape["verticesMetres"]]
        if kind == "box" and padding == 0:
            vertices, faces = points, _BOX_FACES
        else:
            vertices, faces = _convex_surface(points, padding)
        smooth = padding > 0
    else:
        raise ValueError(f"The viewport does not support {kind!r} collider surfaces.")

    frame = record["frame"]
    offset = _vector(frame["translationMetres"])
    x, y, z, w = frame["rotationXyzw"]
    rotation = Quaternion((w, x, y, z))
    if not all(math.isfinite(value) for value in rotation) or rotation.magnitude == 0:
        raise ValueError("The collider has an invalid occurrence rotation.")
    rotation.normalize()
    projected = [(rotation @ Vector(vertex) + offset) / metres_per_unit for vertex in vertices]
    if not all(math.isfinite(value) for vertex in projected for value in vertex):
        raise ValueError("The collider dimensions exceed Blender's coordinate range.")
    if len({tuple(vertex) for vertex in projected}) != len(projected):
        raise ValueError("The collider vertices cannot be distinguished at Blender's coordinate precision.")
    return projected, faces, smooth


def _lathe_surface(radius, half_length):
    """! Tessellate exact points on a capsule aligned with local Z, or on a sphere."""
    count = _RADIAL_STEPS
    vertices = [(0.0, 0.0, -half_length - radius)]
    for ring in range(1, 2 * _HEMISPHERE_STEPS):
        latitude = (ring - _HEMISPHERE_STEPS) * math.pi / (2 * _HEMISPHERE_STEPS)
        ring_radius = radius * math.cos(latitude)
        offset = radius * math.sin(latitude)
        if ring == _HEMISPHERE_STEPS:
            heights = (-half_length, half_length) if half_length > 0 else (0.0,)
        else:
            heights = (offset + (half_length if latitude > 0 else -half_length),)
        for height in heights:
            for index in range(count):
                azimuth = 2 * math.pi * index / count
                vertices.append((ring_radius * math.cos(azimuth), ring_radius * math.sin(azimuth), height))

    top = len(vertices)
    vertices.append((0.0, 0.0, half_length + radius))
    faces = []
    for index in range(count):
        next_index = (index + 1) % count
        faces.append((0, 1 + next_index, 1 + index))
        for start in range(1, top - count, count):
            faces.append((start + index, start + next_index, start + count + next_index, start + count + index))
        faces.append((top - count + index, top - count + next_index, top))
    return vertices, faces


@cache
def _padding_directions():
    return tuple(_lathe_surface(1.0, 0.0)[0])


def _convex_surface(points, padding):
    """! Tessellate the convex core or its Minkowski sum with a sampled radius sphere."""
    core = tuple(dict.fromkeys(tuple(point) for point in points))
    if not core:
        raise ValueError("The collider hull has no authored vertices.")
    bm = bmesh.new()
    try:
        if padding > 0:
            shell = (tuple(value + padding * normal for value, normal in zip(point, direction, strict=True))
                     for point in core for direction in _padding_directions())
            for point in shell:
                bm.verts.new(point)
        else:
            for point in core:
                bm.verts.new(point)
        try:
            bmesh.ops.convex_hull(bm, input=list(bm.verts))
        except RuntimeError as error:
            raise ValueError("The authored collider hull cannot form a closed surface.") from error
        if not bm.faces or any(not edge.is_manifold for edge in bm.edges) or bm.calc_volume() <= 0:
            raise ValueError("The authored collider hull cannot form a closed surface.")
        bmesh.ops.recalc_face_normals(bm, faces=list(bm.faces))
        indices = {}
        vertices = []
        faces = []
        for face in bm.faces:
            loop = []
            for vertex in face.verts:
                if vertex not in indices:
                    indices[vertex] = len(vertices)
                    vertices.append(vertex.co.copy())
                loop.append(indices[vertex])
            faces.append(tuple(loop))
        return vertices, faces
    finally:
        bm.free()
