# SPDX-License-Identifier: GPL-3.0-only

"""Build metric primitive contacts and filter pairs for the detached ragdoll preview."""

from dataclasses import dataclass
from itertools import combinations
from math import sqrt

from mathutils import Matrix, Quaternion, Vector

from .ragdoll_contact_policy import allows_group_contact
from .ragdoll_dynamics import Contact, UnsupportedDynamics


_AXIS_EPSILON = 1e-6
_POINT_EPSILON = 1e-9


@dataclass
class _Capsule:
    a: Vector
    b: Vector
    radius: float

    def placed(self, frame):
        return _Capsule(frame @ self.a, frame @ self.b, self.radius)


@dataclass
class _Box:
    half: Vector
    frame: Matrix

    def placed(self, frame):
        return _Box(self.half, frame @ self.frame)

    @property
    def axes(self):
        return tuple(column.to_3d() for column in self.frame.col[:3])


def _primitive(shape, frame, warnings):
    kind = shape["kind"]
    if kind == "transform":
        x, y, z, w = shape["frame"]["rotationXyzw"]
        wrapper = Matrix.Translation(shape["frame"]["translationMetres"]) @ Quaternion((w, x, y, z)).to_matrix().to_4x4()
        return _primitive(shape["child"], frame @ wrapper, warnings)
    if kind == "sphere":
        return _Capsule(Vector((0, 0, 0)), Vector((0, 0, 0)), shape["radiusMetres"]).placed(frame)
    if kind == "capsule":
        return _Capsule(Vector(shape["pointAMetres"]), Vector(shape["pointBMetres"]), shape["radiusMetres"]).placed(frame)
    if kind == "box":
        convex_radius = shape["convexRadiusMetres"]
        if convex_radius:
            warnings.add("Rounded Havok boxes use their outer box extents for preview contact.")
        return _Box(Vector(shape["halfExtentsMetres"]) + Vector((convex_radius,) * 3), frame)
    raise UnsupportedDynamics(f"Detached preview cannot collide shapes of kind {kind!r}.")


def make_contact_callback(physics, ground):
    """! Prepare collidable pairs and return their contact callback and preview diagnostics."""
    world_filter = physics.get("collisionFilter", {"kind": "default"})
    kind = world_filter["kind"]
    if kind not in {"default", "group", "null"}:
        raise UnsupportedDynamics(f"Unsupported stored collision filter {world_filter.get('nativeType', kind)!r}.")
    masks = world_filter["layerMasks"] if kind == "group" else None
    if masks is not None and (len(masks) != 32 or any(
            bool(masks[a] & (1 << b)) != bool(masks[b] & (1 << a))
            for a in range(32) for b in range(a + 1, 32))):
        raise UnsupportedDynamics("The stored collision layer table must have 32 symmetric masks.")

    linked = {frozenset((joint["bodyAObjectId"], joint["bodyBObjectId"])) for joint in physics["joints"]}
    warnings = set()
    collidable = {}
    for record in physics["bodies"]:
        response = record["responseType"]
        if response in {"none", "reporting"}:
            if response == "reporting":
                warnings.add("Reporting-only bodies do not apply contact impulses or dispatch contact callbacks in preview.")
            continue
        if response != "simpleContact":
            raise UnsupportedDynamics(f"Unsupported contact response on rigid body {record['objectId']!r}.")
        collidable[record["objectId"]] = (_primitive(record["shape"], Matrix.Identity(4), warnings), record)
    if kind == "default" and len(collidable) > 1:
        warnings.add("No stored world filter. The preview uses subsystem exclusions and skips other directly joined pairs.")

    pairs = []
    for a, b in combinations(collidable, 2):
        _, record_a = collidable[a]
        _, record_b = collidable[b]
        if record_a["motionType"] != "dynamic" and record_b["motionType"] != "dynamic":
            continue
        filter_a, filter_b = record_a["filter"], record_b["filter"]
        if kind != "null" and not allows_group_contact(filter_a, filter_b, masks):
            continue
        shared_group = filter_a["systemGroup"] and filter_a["systemGroup"] == filter_b["systemGroup"]
        if kind == "default" and not shared_group and frozenset((a, b)) in linked:
            continue
        pairs.append((a, b, sqrt(record_a["friction"] * record_b["friction"]),
                      sqrt(record_a["restitution"] * record_b["restitution"])))
    slab = _Box(Vector(ground.half_extents), Matrix(ground.world_from_box)) if ground is not None else None
    if slab is not None:
        for body_id, (_, record) in collidable.items():
            if record["motionType"] == "dynamic":
                pairs.append((body_id, None, sqrt(record["friction"] * 0.5), 0.0))

    def contacts(poses):
        shapes = {key: shape.placed(poses[key]) for key, (shape, _) in collidable.items()}
        shapes[None] = slab
        bounds = {key: _bounds(shape) for key, shape in shapes.items() if shape is not None}
        for a, b, friction, restitution in pairs:
            lower_a, upper_a = bounds[a]
            lower_b, upper_b = bounds[b]
            if any(upper_a[i] <= lower_b[i] or upper_b[i] <= lower_a[i] for i in range(3)):
                continue
            contact = _intersect(shapes[a], shapes[b])
            if contact is not None:
                point, normal, depth = contact
                yield Contact(a, b, point, normal, depth, friction, restitution)

    return contacts, tuple(sorted(warnings))


def _bounds(shape):
    if isinstance(shape, _Capsule):
        return (tuple(min(a, b) - shape.radius for a, b in zip(shape.a, shape.b)),
                tuple(max(a, b) + shape.radius for a, b in zip(shape.a, shape.b)))
    extent = Vector(tuple(sum(abs(lane) * size for lane, size in zip(row, shape.half))
                          for row in shape.frame.to_3x3()))
    return shape.frame.translation - extent, shape.frame.translation + extent


def _intersect(a, b):
    if isinstance(a, _Capsule):
        if isinstance(b, _Capsule):
            return _capsules(a, b)
        return _capsule_box(a, b)
    if isinstance(b, _Capsule):
        result = _capsule_box(b, a)
        return (result[0], -result[1], result[2]) if result else None
    return _boxes(a, b)


def _clamp(value, lower, upper):
    return min(max(value, lower), upper)


def _segment_pair(a, b, c, d):
    u, v, delta = b - a, d - c, a - c
    uu, vv = u.length_squared, v.length_squared
    if not uu:
        t = 0.0
    elif not vv:
        t = _clamp(-u.dot(delta) / uu, 0, 1)
    else:
        uv = u.dot(v)
        denominator = u.cross(v).length_squared
        if denominator <= _AXIS_EPSILON * _AXIS_EPSILON * uu * vv:
            # Choose the middle of the projected overlap when the segments share a direction.
            start, end = sorted((-u.dot(delta) / uu, u.dot(d - a) / uu))
            t = (_clamp(start, 0, 1) + _clamp(end, 0, 1)) * 0.5
        else:
            t = _clamp((uv * v.dot(delta) - vv * u.dot(delta)) / denominator, 0, 1)
    s = _clamp(v.dot(delta + u * t) / vv, 0, 1) if vv else 0.0
    if uu and s in (0, 1):
        t = _clamp(u.dot(v * s - delta) / uu, 0, 1)
    return a + t * u, c + s * v


def _capsules(a, b):
    closest_a, closest_b = _segment_pair(a.a, a.b, b.a, b.b)
    delta = closest_a - closest_b
    if delta.length >= a.radius + b.radius:
        return None
    distance = delta.length
    if distance <= _POINT_EPSILON:
        along_a, along_b = a.b - a.a, b.b - b.a
        delta = along_a.cross(along_b)
        if delta.length <= _POINT_EPSILON:
            along = along_a if along_a.length_squared >= along_b.length_squared else along_b
            delta = along.orthogonal() if along.length_squared else Vector((1.0, 0.0, 0.0))
    normal = delta.normalized()
    return (closest_a + closest_b + normal * (b.radius - a.radius)) * 0.5, normal, a.radius + b.radius - distance


def _closest_box_segment(start, end, half):
    # Squared distance to an AABB is quadratic between each of these slab crossings.
    direction = end - start
    breaks = {0.0, 1.0}
    for pos, step, size in zip(start, direction, half):
        if step:
            breaks.update(_clamp(t, 0, 1) for t in ((-size - pos) / step, (size - pos) / step))
    times = sorted(breaks)
    best_distance = float("inf")
    best = None
    for low, high in zip(times, times[1:]):
        midpoint = (low + high) * 0.5
        numerator, denominator = 0.0, 0.0
        for pos, step, size in zip(start, direction, half):
            middle = pos + step * midpoint
            if abs(middle) > size:
                numerator += step * (_clamp(middle, -size, size) - pos)
                denominator += step * step
        t = _clamp(numerator / denominator, low, high) if denominator else midpoint
        on_segment = start + direction * t
        on_box = Vector(tuple(_clamp(pos, -size, size) for pos, size in zip(on_segment, half)))
        distance = (on_segment - on_box).length_squared
        if distance < best_distance or (distance == best_distance and not denominator):
            best_distance, best = distance, (on_segment, on_box)
    return best


def _capsule_box(capsule, box):
    inverse = box.frame.inverted()
    start, end = inverse @ capsule.a, inverse @ capsule.b
    on_segment, on_box = _closest_box_segment(start, end, box.half)
    delta = on_segment - on_box
    distance = delta.length
    if distance >= capsule.radius:
        return None
    if distance > _POINT_EPSILON:
        normal = delta / distance
    else:
        # With the core segment inside the box, separate it using the faces of
        # the box extruded along the segment. The skin adds the capsule radius.
        midpoint, half_segment = (start + end) * 0.5, (end - start) * 0.5
        axes = tuple(Vector(axis) for axis in ((1, 0, 0), (0, 1, 0), (0, 0, 1)))
        candidate_axes = (*axes, *(half_segment.cross(axis) for axis in axes))
        core_depth, normal = float("inf"), None
        for axis in candidate_axes:
            if axis.length <= _AXIS_EPSILON:
                continue
            unit = axis.normalized()
            signed = midpoint.dot(unit)
            depth = sum(size * abs(lane) for size, lane in zip(box.half, unit)) + abs(unit.dot(half_segment)) - abs(signed)
            if depth < core_depth:
                core_depth, normal = max(0.0, depth), unit if signed >= 0 else -unit
        offset = core_depth * normal
        on_segment, on_box = _closest_box_segment(start + offset, end + offset, box.half)
        on_segment -= offset
        distance = -core_depth
    point = (on_box + on_segment - normal * capsule.radius) * 0.5
    return box.frame @ point, box.frame.to_3x3() @ normal, capsule.radius - distance


def _boxes(a, b):
    axes_a, axes_b = a.axes, b.axes
    center_a, center_b = a.frame.translation, b.frame.translation
    relative_center = center_a - center_b
    candidates = list(axes_a) + list(axes_b)
    candidates.extend(i.cross(j) for i in axes_a for j in axes_b)

    def radius(box, axes, axis):
        return sum(size * abs(direction.dot(axis)) for size, direction in zip(box.half, axes))

    depth, normal, feature = float("inf"), None, None
    for index, axis in enumerate(candidates):
        if axis.length <= _AXIS_EPSILON:
            continue
        unit = axis.normalized()
        signed = relative_center.dot(unit)
        overlap = radius(a, axes_a, unit) + radius(b, axes_b, unit) - abs(signed)
        if overlap <= 0:
            return None
        if overlap < depth - _POINT_EPSILON:
            depth, normal, feature = overlap, unit if signed >= 0 else -unit, index

    if feature < 3:
        point = _box_face_contact(a, axes_a, b, axes_b, -normal)
    elif feature < 6:
        point = _box_face_contact(b, axes_b, a, axes_a, normal)
    else:
        edge_a, edge_b = divmod(feature - 6, 3)
        support_a = _box_edge(a, axes_a, edge_a, -normal)
        support_b = _box_edge(b, axes_b, edge_b, normal)
        left, right = _segment_pair(*support_a, *support_b)
        point = (left + right) * 0.5
    return point, normal, depth


def _box_edge(box, axes, edge, outward):
    center = box.frame.translation
    for index, (axis, half) in enumerate(zip(axes, box.half)):
        if index != edge:
            center += axis * (half if axis.dot(outward) >= 0 else -half)
    extent = axes[edge] * box.half[edge]
    return center - extent, center + extent


def _box_face(box, axes, outward):
    face = max(range(3), key=lambda i: abs(axes[i].dot(outward)))
    sign = 1.0 if axes[face].dot(outward) >= 0 else -1.0
    center = box.frame.translation + sign * box.half[face] * axes[face]
    return center, [(axis, box.half[i]) for i, axis in enumerate(axes) if i != face]


def _box_face_contact(reference, reference_axes, incident, incident_axes, outward):
    ref_center, edges = _box_face(reference, reference_axes, outward)
    center, ((u, u_half), (v, v_half)) = _box_face(incident, incident_axes, -outward)
    u, v = u * u_half, v * v_half
    points = [center + u + v, center - u + v, center - u - v, center + u - v]
    for axis, half in edges:
        for tangent in (axis, -axis):
            points = _clip_face(points, tangent, tangent.dot(ref_center) + half)
    plane = outward.dot(ref_center)
    points = _clip_face(points, outward, plane)
    if points:
        center = sum(points, Vector((0, 0, 0))) / len(points)
    return center + outward * ((plane - outward.dot(center)) * 0.5)


def _clip_face(points, normal, upper):
    clipped = []
    if not points:
        return clipped
    previous = points[-1]
    distance = previous.dot(normal) - upper
    for point in points:
        next_distance = point.dot(normal) - upper
        if (distance > 0) != (next_distance > 0):
            clipped.append(previous.lerp(point, distance / (distance - next_distance)))
        if next_distance <= 0:
            clipped.append(point)
        previous, distance = point, next_distance
    return clipped
