# SPDX-License-Identifier: GPL-3.0-only

"""Project an HKX3 animation skeleton snapshot into the current Blender scene."""

import json
import math
from os.path import basename

import bpy
from mathutils import Matrix, Quaternion, Vector

from .bone_names import blender_bone_names
from .source_link import store_source_path


_DISPLAY_BONE_LENGTH_METRES = 0.1
_MIN_DISPLAY_BONE_LENGTH = 1e-4
_REFERENCE_TRANSFORM = "hkx_reference_transform"


def project_animation_skeleton(context, snapshot, *, relative_to=None):
    """! Create a collection and an armature from the reader's detached result.

    Call in Object Mode. The projection preserves the active object and selection.
    @param relative_to Directory for a relative HKX source link, or None for an absolute link.
    """
    if context.mode != "OBJECT":
        raise RuntimeError("Project the HKX animation skeleton in Object Mode.")
    if snapshot.get("schemaVersion") != 1:
        raise ValueError("Unsupported HKX3 animation skeleton snapshot version.")

    metres_per_unit = context.scene.unit_settings.scale_length
    if not math.isfinite(metres_per_unit) or metres_per_unit <= 0:
        raise ValueError("The scene's unit scale must be finite and positive.")

    source = snapshot["armature"]
    bones = source["bones"]
    rest_frames = _rest_frames(bones, metres_per_unit)
    bone_names = blender_bone_names([bone["name"] for bone in bones])

    source_path = snapshot["sourcePath"]
    collection = bpy.data.collections.new(f"HKX {basename(source_path)}")
    armature = rig = None
    complete = False
    try:
        store_source_path(collection, source_path, relative_to)
        collection["hkx_snapshot_sha256"] = snapshot["persistedSnapshotSha256"]
        collection["hkx_root_object_id"] = snapshot["rootObjectId"]
        armature = bpy.data.armatures.new(source["name"] or "skeleton")
        armature.display_type = "OCTAHEDRAL"
        armature.show_names = True
        armature.show_bone_custom_shapes = True
        armature.show_bone_colors = True
        armature.show_axes = True
        armature.relation_line_position = "HEAD"
        rig = bpy.data.objects.new("HKX animation skeleton", armature)
        rig.show_in_front = True
        rig["hkx_object_id"] = source["objectId"]
        rig["hkx_armature_metadata"] = json.dumps({
            "name": source["name"],
            "floatSlots": source["floatSlots"],
            "referenceFloats": source["referenceFloats"],
        })
        collection.objects.link(rig)
        context.scene.collection.children.link(collection)
        context.view_layer.update()

        if bones:
            display_length = max(_DISPLAY_BONE_LENGTH_METRES / metres_per_unit, _MIN_DISPLAY_BONE_LENGTH)
            created_names = _create_edit_bones(context.view_layer, rig, bones, bone_names, rest_frames, display_length)
            for name in created_names:
                pose = rig.pose.bones.get(name)
                if pose is None:
                    raise RuntimeError(f"Blender did not retain the projected bone {name!r}.")
                # The rest pose already supplies translation and rotation.
                pose.scale = pose.bone[_REFERENCE_TRANSFORM][7:10]
                pose.lock_scale = (True, True, True)
            context.view_layer.update()

        complete = True
        return collection
    finally:
        if not complete:
            if rig is not None:
                bpy.data.objects.remove(rig, do_unlink=True)
            if armature is not None:
                bpy.data.armatures.remove(armature)
            bpy.data.collections.remove(collection)


def _rest_frames(bones, metres_per_unit):
    """Compose parent-local translations and rotations into unscaled rest frames."""
    by_id = {bone["objectId"]: bone for bone in bones}
    if len(by_id) != len(bones):
        raise ValueError("The HKX animation skeleton has duplicate bone UUIDs.")

    frames = {None: Matrix.Identity(4)}
    for bone_id in by_id:
        chain = []
        visiting = set()
        current = bone_id
        while current not in frames:
            if current in visiting:
                raise ValueError(f"The HKX animation skeleton has a parent cycle at {current!r}.")
            bone = by_id.get(current)
            if bone is None:
                raise ValueError(f"The HKX animation skeleton is missing parent bone {current!r}.")
            visiting.add(current)
            chain.append(bone)
            current = bone["parentObjectId"]

        frame = frames[current]
        for bone in reversed(chain):
            x, y, z, w = bone["rotationXyzw"]
            local = Quaternion((w, x, y, z)).to_matrix().to_4x4()
            local.translation = Vector(bone["translationMetres"]) / metres_per_unit
            frame = frame @ local
            frames[bone["objectId"]] = frame
    return frames


def _create_edit_bones(view_layer, rig, bones, bone_names, rest_frames, display_length):
    previous_active = view_layer.objects.active
    # Blender enters Edit Mode for selected armatures alongside the active one.
    selected_armatures = [obj for obj in view_layer.objects.selected if obj.type == "ARMATURE"]
    try:
        for obj in selected_armatures:
            obj.select_set(False, view_layer=view_layer)
        rig.select_set(True, view_layer=view_layer)
        view_layer.objects.active = rig
        try:
            _set_mode("EDIT")
            return _write_edit_bones(rig.data.edit_bones, bones, bone_names, rest_frames, display_length)
        finally:
            if rig.mode == "EDIT":
                _set_mode("OBJECT")
    finally:
        rig.select_set(False, view_layer=view_layer)
        for obj in selected_armatures:
            obj.select_set(True, view_layer=view_layer)
        view_layer.objects.active = previous_active


def _write_edit_bones(edit_bones, bones, bone_names, rest_frames, display_length):
    by_id = {}
    tail_offset = Vector((0.0, display_length, 0.0))
    for index, (bone, name) in enumerate(zip(bones, bone_names, strict=True)):
        bone_id = bone["objectId"]
        frame = rest_frames[bone_id]
        head = frame.translation
        tail = frame @ tail_offset
        if head == tail or not all(math.isfinite(value) for point in (head, tail) for value in point):
            raise ValueError(f"Blender cannot represent the projected endpoints of bone {name!r}.")

        edit_bone = edit_bones.new(name)
        edit_bone.head = head
        edit_bone.tail = tail
        edit_bone.align_roll(frame.to_3x3().col[2])
        edit_bone["hkx_object_id"] = bone_id
        edit_bone["hkx_source_index"] = index
        edit_bone["hkx_lock_translation"] = bone["lockTranslation"]
        if bone["name"] is not None:
            edit_bone["hkx_authored_name"] = bone["name"]
        edit_bone["hkx_imported_name"] = edit_bone.name
        edit_bone[_REFERENCE_TRANSFORM] = [
            float(value) for field in ("translationMetres", "rotationXyzw", "scale") for value in bone[field]
        ]
        edit_bone.id_properties_ui(_REFERENCE_TRANSFORM).update(
            description="HKX parent-local translation in metres (XYZ), rotation (XYZW), and scale (XYZ)"
        )
        by_id[bone_id] = edit_bone

    for bone in bones:
        parent_id = bone["parentObjectId"]
        if parent_id is not None:
            by_id[bone["objectId"]].parent = by_id[parent_id]
    return [edit_bone.name for edit_bone in by_id.values()]


def _set_mode(mode):
    if "FINISHED" not in bpy.ops.object.mode_set(mode=mode):
        raise RuntimeError(f"Blender could not switch to {mode.title()} Mode while projecting the HKX skeleton.")
