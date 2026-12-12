# SPDX-License-Identifier: GPL-3.0-only

"""Evaluate the authored ragdoll maps without changing either armature."""

import json
import math
from dataclasses import dataclass

from mathutils import Matrix, Quaternion, Vector


def _rotation_vector(rotation):
    """! Convert a unit quaternion to the shortest rotation vector in radians."""
    if rotation.w < 0.0:
        rotation = -rotation
    imaginary = Vector((rotation.x, rotation.y, rotation.z))
    length = imaginary.length
    return imaginary * (2.0 * math.atan2(length, rotation.w) / length) if length else imaginary


@dataclass(frozen=True)
class _Frame:
    translation: Vector
    rotation: Quaternion
    scale: Vector

    def compose(self, child):
        # HKX composes scale separately from rigid placement, including the child offset.
        return _Frame(self.translation + self.rotation @ child.translation,
                      self.rotation @ child.rotation, self.scale * child.scale)

    def local_frame(self, child):
        inverse_rotation = self.rotation.conjugated()
        return _Frame(inverse_rotation @ (child.translation - self.translation),
                      inverse_rotation @ child.rotation,
                      Vector(c / p for c, p in zip(child.scale, self.scale, strict=True)))

    def matrix(self, *, rigid=False):
        return Matrix.LocRotScale(self.translation, self.rotation, None if rigid else self.scale)


@dataclass(frozen=True)
class _Direction:
    mappings: dict
    chain_paths: tuple
    keep_unmapped_local: bool


@dataclass(frozen=True)
class _Capture:
    animation: dict
    animation_world: Matrix
    ragdoll_world: Matrix


class RagdollPose:
    """! A validated map pair and the rig and body correspondence for an import."""

    def __init__(self, animation, ragdoll, body_ids, maps):
        self.animation = animation
        self.ragdoll = ragdoll
        self.body_ids = tuple(dict.fromkeys(body_ids))
        animation_bones = _ordered_bones(animation)
        ragdoll_bones = _ordered_bones(ragdoll)
        self.animation_names = {key: bone.name for key, bone in animation_bones.items()}
        self.ragdoll_names = {key: bone.name for key, bone in ragdoll_bones.items()}
        self._animation_parents = _parents(animation_bones)
        self._ragdoll_parents = _parents(ragdoll_bones)
        self._ragdoll_rest = _read_ragdoll_rest(ragdoll_bones)
        self._body_bones = {body_id: [] for body_id in self.body_ids}
        for bone_id, bone in ragdoll_bones.items():
            body_id = bone.get("hkx_body_object_id")
            if body_id is not None:
                if body_id not in self._body_bones:
                    raise ValueError(f"Ragdoll bone {bone.name!r} refers to unknown body {body_id!r}.")
                self._body_bones[body_id].append(bone_id)

        directions = {}
        for record in maps.values():
            forward = record["fromAnimation"]
            label = "animation-to-ragdoll" if forward else "ragdoll-to-animation"
            if forward in directions:
                raise ValueError(f"The HKX collection contains multiple {label} maps.")
            source, destination = (animation_bones, ragdoll_bones) if forward else (ragdoll_bones, animation_bones)
            directions[forward] = _read_direction(record, label, source, destination)
        if set(directions) != {True, False}:
            raise ValueError("Ragdoll posing and simulation require both directional HKX maps.")
        self._forward = directions[True]
        self._reverse = directions[False]
        driven = set(self._reverse.mappings)
        driven.update(key for path in self._reverse.chain_paths for key in path[1:-1])
        self.animation_driven_ids = tuple(key for key in self.animation_names if key in driven)
        self.keep_unmapped_local = self._reverse.keep_unmapped_local

    @classmethod
    def from_collection(cls, collection):
        """! Bind one imported collection by its metadata and stable bone identities."""
        animation = _single_armature(collection)
        children = [child for child in collection.children if "hkx_ragdoll_metadata" in child]
        if len(children) != 1:
            raise ValueError("Select an HKX collection containing one imported ragdoll.")
        ragdoll_collection, = children
        maps = ragdoll_collection.get("hkx_skeleton_maps")
        if maps is None:
            raise ValueError("The HKX collection has no stored ragdoll maps.")
        try:
            return cls(animation, _single_armature(ragdoll_collection),
                       json.loads(ragdoll_collection["hkx_ragdoll_metadata"])["bodyObjectIds"],
                       json.loads(maps.as_string()))
        except (AttributeError, KeyError, TypeError) as error:
            raise ValueError("The imported HKX ragdoll mapping records are invalid.") from error

    def capture(self, depsgraph):
        """! Sample the animation armature with simulation overrides disconnected."""
        animation = self.animation.evaluated_get(depsgraph)
        ragdoll = self.ragdoll.evaluated_get(depsgraph)
        animation_frames = {}
        for key, name in self.animation_names.items():
            pose = animation.pose.bones.get(name)
            if pose is None or pose.bone.get("hkx_object_id") != key:
                raise ValueError(f"Animation bone {name!r} changed during the ragdoll preview.")
            animation_frames[key] = _matrix_frame(pose.matrix, f"Animation bone {name!r}")
        return _Capture(animation_frames, _rigid_object_frame(animation), _rigid_object_frame(ragdoll))

    def ragdoll_pose(self, capture, metres_per_unit):
        """! Return the animation-driven ragdoll pose in ragdoll armature space."""
        return self._ragdoll_matrices(capture, self._forward_pose(capture, metres_per_unit))

    def targets(self, capture, metres_per_unit, *, unbound_frames=None):
        """! Return world-metre body targets, using supplied reference frames for unbound bodies."""
        if not self._body_bones:
            raise ValueError("The HKX ragdoll has no physical bodies to simulate.")
        forward_frames = self._forward_pose(capture, metres_per_unit)
        targets = {}
        for body_id, bones in self._body_bones.items():
            for bone_id in bones:
                world = capture.animation_world @ forward_frames[bone_id].matrix(rigid=True)
                world.translation *= metres_per_unit
                if body_id not in targets:
                    targets[body_id] = world
                elif not _same_body_target(targets[body_id], world):
                    raise ValueError(f"Ragdoll body {body_id!r} has competing bone targets.")
            if body_id not in targets:
                if unbound_frames is None or body_id not in unbound_frames:
                    raise ValueError(f"Ragdoll body {body_id!r} has no bound bone target.")
                model_frame = unbound_frames[body_id].copy()
                model_frame.translation /= metres_per_unit
                world = capture.animation_world @ model_frame
                world.translation *= metres_per_unit
                targets[body_id] = world
        return targets

    def simulated_pose(self, capture, body_poses, metres_per_unit):
        """! Read world-metre body poses into ragdoll and animation armature-space matrices."""
        forward_frames = self._forward_pose(capture, metres_per_unit)
        to_animation = capture.animation_world.inverted()
        bound_frames = {}
        for body_id, bones in self._body_bones.items():
            if body_id not in body_poses:
                raise ValueError(f"The simulation has no pose for ragdoll body {body_id!r}.")
            if not bones:
                continue
            world = body_poses[body_id].copy()
            world.translation /= metres_per_unit
            rigid = _matrix_frame(to_animation @ world, f"Simulated ragdoll body {body_id!r}")
            for bone_id in bones:
                bound_frames[bone_id] = _Frame(rigid.translation, rigid.rotation, forward_frames[bone_id].scale)

        ragdoll = _place_frames(forward_frames, self._ragdoll_parents, bound_frames, keep_local=True)
        animation = _map_pose(self._reverse, ragdoll, capture.animation, self._animation_parents, metres_per_unit)
        return self._ragdoll_matrices(capture, ragdoll), {key: frame.matrix() for key, frame in animation.items()}

    def _forward_pose(self, capture, metres_per_unit):
        if not math.isfinite(metres_per_unit) or metres_per_unit <= 0:
            raise ValueError("The scene unit scale must be positive and finite.")
        return _map_pose(self._forward, capture.animation, self._ragdoll_rest,
                         self._ragdoll_parents, metres_per_unit)

    def _ragdoll_matrices(self, capture, model_pose):
        from_animation = capture.ragdoll_world.inverted() @ capture.animation_world
        return {key: from_animation @ frame.matrix(rigid=True) for key, frame in model_pose.items()}


def _single_armature(collection):
    armatures = [obj for obj in collection.objects if obj.type == "ARMATURE" and "hkx_object_id" in obj]
    if len(armatures) != 1:
        raise ValueError(f"HKX collection {collection.name!r} must contain one imported armature.")
    return armatures[0]


def _ordered_bones(rig):
    bones = {bone.get("hkx_object_id"): bone for bone in rig.data.bones}
    if not bones or None in bones or len(bones) != len(rig.data.bones):
        raise ValueError(f"Armature {rig.name!r} must have unique HKX bone UUIDs.")
    ordered = {}
    for bone in bones.values():
        pending = []
        while bone is not None and bone["hkx_object_id"] not in ordered:
            pending.append(bone)
            bone = bone.parent
        for bone in reversed(pending):
            ordered[bone["hkx_object_id"]] = bone
    return ordered


def _parents(bones):
    return {key: bone.parent["hkx_object_id"] if bone.parent else None for key, bone in bones.items()}


def _read_ragdoll_rest(bones):
    rest = {}
    for key, bone in bones.items():
        frame = _matrix_frame(bone.matrix_local, f"Ragdoll bone {bone.name!r}")
        local_scale = Vector(bone["hkx_reference_transform"][7:10])
        model_scale = rest[bone.parent["hkx_object_id"]].scale * local_scale if bone.parent else local_scale
        _require_positive_scale(model_scale, f"Ragdoll bone {bone.name!r}")
        rest[key] = _Frame(frame.translation, frame.rotation, model_scale)
    return rest


def _read_direction(record, label, source, destination):
    if record["mappingType"] != 0:
        raise ValueError(f"The {label} map uses unsupported HKX mapping type {record['mappingType']}.")
    mappings = {}
    for row in record["simpleMappings"]:
        start = row["sourceBoneObjectId"]
        end = row["destinationBoneObjectId"]
        if start not in source or end not in destination:
            raise ValueError(f"The {label} map refers to an unresolved bone UUID.")
        offset = row["offset"]
        if end in mappings and mappings[end] != (start, offset):
            raise ValueError(f"The {label} map has competing rows for destination {destination[end].name!r}.")
        mappings[end] = start, offset
    anchors = {end: (start, _read_offset(offset, label, "simple")) for end, (start, offset) in mappings.items()}
    chain_paths = _read_chains(record["chainMappings"], label, source, destination, anchors)
    if not anchors:
        raise ValueError(f"The {label} map contains no bone mappings.")
    return _Direction(anchors, chain_paths, bool(record["keepUnmappedLocal"]))


def _read_chains(rows, label, source, destination, anchors):
    paths = []
    interiors = set()
    for index, row in enumerate(rows):
        subject = f"The {label} map chain {index + 1}"
        try:
            source_start, source_end = row["sourceStartBoneObjectId"], row["sourceEndBoneObjectId"]
            target_start, target_end = row["destinationStartBoneObjectId"], row["destinationEndBoneObjectId"]
            offsets = (_read_offset(row["startOffset"], label, "chain"),
                       _read_offset(row["endOffset"], label, "chain"))
        except (KeyError, TypeError) as error:
            raise ValueError(f"The {label} map contains an invalid chain mapping row {index + 1}.") from error
        _chain_path(source, source_start, source_end, f"{subject} source")
        path = _chain_path(destination, target_start, target_end, f"{subject} destination")
        for key, source_key, offset in zip((target_start, target_end), (source_start, source_end), offsets, strict=True):
            existing_source, existing_offset = anchors.setdefault(key, (source_key, offset))
            if key in interiors or existing_source != source_key or not _same_offset(existing_offset, offset):
                raise ValueError(f"{subject} has competing rows for destination {destination[key].name!r}.")
        if path in paths:
            continue
        for key in path[1:-1]:
            if key in anchors or key in interiors:
                raise ValueError(f"{subject} has competing rows for destination interior {destination[key].name!r}.")
            interiors.add(key)
        paths.append(path)
    return tuple(paths)


def _chain_path(bones, start, end, subject):
    if start not in bones or end not in bones:
        raise ValueError(f"{subject} refers to an unresolved bone UUID.")
    bone = bones[end]
    path = [end]
    while path[-1] != start and bone.parent is not None:
        bone = bone.parent
        path.append(bone["hkx_object_id"])
    if path[-1] != start or len(path) < 2:
        raise ValueError(f"{subject} end must be a descendant of its start.")
    return tuple(reversed(path))


def _read_offset(offset, label, kind):
    translation = Vector(offset["translationMetres"])
    x, y, z, w = offset["rotationXyzw"]
    rotation = Quaternion((w, x, y, z))
    scale = Vector(offset["scale"])
    if len(translation) != 3 or not all(math.isfinite(value) for value in (*translation, *rotation)) or rotation.magnitude == 0:
        raise ValueError(f"The {label} map contains an invalid {kind} mapping transform.")
    _require_positive_scale(scale, f"The {label} map")
    return _Frame(translation, rotation.normalized(), scale)


def _require_positive_scale(scale, subject):
    if len(scale) != 3 or not all(math.isfinite(value) and value > 0 for value in scale):
        raise ValueError(f"{subject} has unsupported scale for ragdoll posing.")


def _matrix_frame(matrix, subject):
    translation, rotation, scale = matrix.decompose()
    _require_positive_scale(scale, subject)
    if not all(math.isfinite(value) for value in (*translation, *rotation)):
        raise ValueError(f"{subject} has a nonfinite pose transform.")
    frame = _Frame(translation, rotation, scale)
    reconstructed = frame.matrix()
    for row in range(3):
        for column in range(3):
            if not math.isclose(matrix[row][column], reconstructed[row][column], rel_tol=1e-4, abs_tol=1e-5):
                raise ValueError(f"{subject} has unsupported shear for ragdoll posing.")
    return frame


def _rigid_object_frame(rig):
    subject = f"Armature object {rig.name!r}"
    frame = _matrix_frame(rig.matrix_world, subject)
    if any(abs(value - 1) > 1e-5 for value in frame.scale):
        raise ValueError(f"{subject} requires unit world scale for ragdoll posing.")
    return frame.matrix(rigid=True)


def _map_pose(direction, source, baseline, parents, metres_per_unit):
    targets = {}
    for target, (start, offset) in direction.mappings.items():
        targets[target] = source[start].compose(_Frame(offset.translation / metres_per_unit, offset.rotation, offset.scale))
    for path in direction.chain_paths:
        _map_chain_interiors(path, baseline, targets)
    return _place_frames(baseline, parents, targets, direction.keep_unmapped_local)


def _map_chain_interiors(path, baseline, targets):
    """! Blend destination baseline frames transported from their exact mapped endpoints."""
    if len(path) == 2:
        return
    start, end = path[0], path[-1]
    distances = [0.0]
    for parent, child in zip(path, path[1:]):
        length = (baseline[child].translation - baseline[parent].translation).length
        distances.append(distances[-1] + length)
    total_length = distances[-1]
    for index, key in enumerate(path[1:-1], start=1):
        # A fully coincident span has no geometric weights. Use equal weights per link.
        weight = distances[index] / total_length if total_length else index / (len(path) - 1)
        from_start = targets[start].compose(baseline[start].local_frame(baseline[key]))
        from_end = targets[end].compose(baseline[end].local_frame(baseline[key]))
        targets[key] = _Frame(from_start.translation.lerp(from_end.translation, weight),
                              from_start.rotation.slerp(from_end.rotation, weight),
                              from_start.scale.lerp(from_end.scale, weight))


def _place_frames(baseline, parents, overrides, keep_local):
    pose = {}
    for key, parent in parents.items():
        frame = baseline[key]
        if key in overrides:
            frame = overrides[key]
        elif keep_local and parent is not None:
            frame = pose[parent].compose(baseline[parent].local_frame(frame))
        pose[key] = frame
    return pose


def _same_body_target(first, second):
    dot = abs(first.to_quaternion().dot(second.to_quaternion()))
    return ((first.translation - second.translation).length <= 0.0001 and dot >= math.cos(math.radians(0.05)))


def _same_offset(first, second):
    # Coincident chain boundaries can store opposite signs for equivalent quaternions.
    rotation_sign = -1 if first.rotation.dot(second.rotation) < 0 else 1
    chord = math.dist(first.rotation, (rotation_sign * value for value in second.rotation))
    return ((first.translation - second.translation).length <= 0.0001
            and chord <= 2 * math.sin(math.radians(0.025))
            and all(math.isclose(a, b, rel_tol=0.001) for a, b in zip(first.scale, second.scale, strict=True)))
