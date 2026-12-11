# SPDX-License-Identifier: GPL-3.0-only

"""Create and read the Blender ground owned by an imported ragdoll."""

import math
from dataclasses import dataclass

import bpy
from mathutils import Matrix, Vector


_GROUND_ROLE = "hkx_preview_ground"
_GROUND_NAME = "HKX Ground"
_GROUND_HALF_THICKNESS = 0.1
_GROUND_CLEARANCE = 0.001
_GROUND_PADDING = 2.0
_GROUND_MIN_EXTENT = 10.0


@dataclass(frozen=True)
class Ground:
    """! Detached box geometry and rigid pose in metres for the preview solver."""

    half_extents: tuple
    world_from_box: tuple


def box_vertices(half_extents):
    """! Return the local vertices of a box centered at its origin."""
    x, y, z = half_extents
    return [(a, b, c) for a in (-x, x) for b in (-y, y) for c in (-z, z)]


def create_ground(collection, bounds, metres_per_unit, rollback):
    """! Create the movable ground mesh and register it for import rollback."""
    minimum = bounds["minimumMetres"]
    maximum = bounds["maximumMetres"]
    if (not math.isfinite(metres_per_unit) or metres_per_unit <= 0
            or len(minimum) != 3 or len(maximum) != 3
            or not all(math.isfinite(low) and math.isfinite(high) and low <= high
                       for low, high in zip(minimum, maximum, strict=True))):
        raise ValueError("Ground placement requires finite collider bounds and positive scene units.")

    half_width, half_depth = (max(maximum[axis] - minimum[axis] + 2 * _GROUND_PADDING, _GROUND_MIN_EXTENT) * 0.5
                              for axis in range(2))
    center_x, center_y = ((minimum[axis] + maximum[axis]) * 0.5 for axis in range(2))
    top = min(0.0, minimum[2] - _GROUND_CLEARANCE)
    center = Vector((center_x, center_y, top - _GROUND_HALF_THICKNESS)) / metres_per_unit
    half_extents = Vector((half_width, half_depth, _GROUND_HALF_THICKNESS)) / metres_per_unit
    if not all(math.isfinite(value) for value in (*center, *half_extents)) or min(half_extents) <= 0:
        raise ValueError("The ground dimensions exceed Blender's coordinate range.")

    mesh = bpy.data.meshes.new(_GROUND_NAME)
    rollback.callback(bpy.data.meshes.remove, mesh)
    faces = ((0, 1, 3, 2), (4, 6, 7, 5), (0, 4, 5, 1), (2, 3, 7, 6), (0, 2, 6, 4), (1, 5, 7, 3))
    mesh.from_pydata(box_vertices(half_extents), [], faces)
    obj = bpy.data.objects.new(_GROUND_NAME, mesh)
    rollback.callback(bpy.data.objects.remove, obj, do_unlink=True)
    obj.location = center
    obj[_GROUND_ROLE] = True
    collection.objects.link(obj)
    return obj


def capture_ground(collection, depsgraph, metres_per_unit):
    """! Read the selected ragdoll's ground as a metric solver box, if present."""
    grounds = [obj for obj in collection.objects if obj.get(_GROUND_ROLE) is True]
    if not grounds:
        return None
    if len(grounds) != 1:
        raise ValueError("The selected ragdoll has more than one ground object.")
    obj = grounds[0].evaluated_get(depsgraph)
    if obj.type != "MESH":
        raise ValueError(f"Ground object {obj.name!r} requires a mesh.")

    matrix = obj.matrix_world
    if not all(math.isfinite(value) for row in matrix for value in row):
        raise ValueError(f"Ground object {obj.name!r} has a nonfinite transform.")
    axes = [matrix.col[index].to_3d() for index in range(3)]
    scale = [axis.length for axis in axes]
    if not all(math.isfinite(value) and value > 0 for value in scale):
        raise ValueError(f"Ground object {obj.name!r} has a singular transform.")
    axes = [axis / factor for axis, factor in zip(axes, scale, strict=True)]
    if any(abs(axes[a].dot(axes[b])) > 1e-5 for a, b in ((0, 1), (0, 2), (1, 2))):
        raise ValueError(f"Ground object {obj.name!r} has a sheared transform.")

    bounds = tuple(tuple(point) for point in obj.bound_box)
    if not all(math.isfinite(value) for point in bounds for value in point):
        raise ValueError(f"Ground object {obj.name!r} has nonfinite mesh bounds.")
    minimum = Vector(min(point[axis] for point in bounds) for axis in range(3))
    maximum = Vector(max(point[axis] for point in bounds) for axis in range(3))
    half_extents = ((maximum - minimum) * 0.5) * Vector(scale) * metres_per_unit
    center = (matrix @ ((minimum + maximum) * 0.5)) * metres_per_unit
    if not all(math.isfinite(value) for value in (*center, *half_extents)) or min(half_extents) <= 0:
        raise ValueError(f"Ground object {obj.name!r} requires finite mesh bounds with positive dimensions.")

    world_from_box = Matrix.LocRotScale(center, matrix.to_quaternion(), None)
    return Ground(tuple(half_extents), tuple(tuple(row) for row in world_from_box))
