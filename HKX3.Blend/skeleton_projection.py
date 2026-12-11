# SPDX-License-Identifier: GPL-3.0-only

"""Project an HKX3 skeleton snapshot into the current Blender scene."""

import json
import math
from contextlib import ExitStack
from os.path import basename

import bpy
from mathutils import Matrix, Quaternion, Vector

from .bone_names import blender_bone_names
from .ragdoll_display import create_ragdoll_display
from .ragdoll_ground import create_ground
from .ragdoll_physics import project_physics
from .source_link import store_source_path


_DISPLAY_BONE_LENGTH_METRES = 0.1
_MIN_DISPLAY_BONE_LENGTH = 1e-4
_REFERENCE_TRANSFORM = "hkx_reference_transform"


def project_skeleton(context, snapshot, *, relative_to=None, report_warning=None):
    """! Create one collection with the animation armature and any ragdoll armature.

    Call in Object Mode. The projection preserves the active object and selection.
    @param relative_to Directory for a relative HKX source link, or None for an absolute link.
    @param report_warning Optional callback for unavailable collider geometry.
    """
    if context.mode != "OBJECT":
        raise RuntimeError("Project the HKX skeleton in Object Mode.")
    if snapshot.get("schemaVersion") != 2:
        raise ValueError("Unsupported HKX3 skeleton snapshot version.")

    metres_per_unit = context.scene.unit_settings.scale_length
    if not math.isfinite(metres_per_unit) or metres_per_unit <= 0:
        raise ValueError("The scene's unit scale must be finite and positive.")

    source_path = snapshot["sourcePath"]
    warnings = list(snapshot.get("colliderWarnings") or ())
    with ExitStack() as rollback:
        collection = bpy.data.collections.new(f"HKX {basename(source_path)}")
        rollback.callback(bpy.data.collections.remove, collection)
        store_source_path(collection, source_path, relative_to)
        collection["hkx_snapshot_sha256"] = snapshot["persistedSnapshotSha256"]
        collection["hkx_root_object_id"] = snapshot["rootObjectId"]
        context.scene.collection.children.link(collection)

        source = snapshot["armature"]
        rig = _project_armature(context.view_layer, collection, source, metres_per_unit, rollback)
        rig["hkx_armature_metadata"] = json.dumps({
            "name": source["name"],
            "floatSlots": source["floatSlots"],
            "referenceFloats": source["referenceFloats"],
        })
        ragdoll = snapshot["ragdoll"]
        if ragdoll is not None:
            ragdoll_collection = bpy.data.collections.new("Ragdoll")
            rollback.callback(bpy.data.collections.remove, ragdoll_collection)
            collection.children.link(ragdoll_collection)
            ragdoll_collection["hkx_object_id"] = ragdoll["objectId"]
            ragdoll_collection["hkx_ragdoll_metadata"] = json.dumps({
                "name": ragdoll["name"],
                "bodyObjectIds": ragdoll["bodyObjectIds"],
            })
            if ragdoll["maps"]:
                maps = bpy.data.texts.new(f"{ragdoll_collection.name} skeleton maps")
                rollback.callback(bpy.data.texts.remove, maps)
                maps.write(json.dumps({mapping["objectId"]: mapping for mapping in ragdoll["maps"]}))
                ragdoll_collection["hkx_skeleton_maps"] = maps
            ragdoll_rig = _project_armature(context.view_layer, ragdoll_collection, ragdoll, metres_per_unit, rollback,
                                           ragdoll=True)
            warnings.extend(create_ragdoll_display(ragdoll_collection, ragdoll_rig, ragdoll.get("colliders") or (),
                                                  metres_per_unit, rollback))
            if warnings:
                ragdoll_collection["hkx_collider_warnings"] = "\n".join(warnings)
            if (physics := ragdoll.get("physics")) is not None:
                warnings.extend(project_physics(ragdoll_collection, ragdoll_rig, physics, metres_per_unit, rollback))
            if (bounds := snapshot.get("groundBounds")) is not None:
                create_ground(ragdoll_collection, bounds, metres_per_unit, rollback)

        rollback.pop_all()
    if warnings and report_warning is not None:
        report_warning("\n".join(warnings))
    return collection


def _project_armature(view_layer, collection, source, metres_per_unit, rollback, *, ragdoll=False):
    """! Build the armature and register its Blender data for import rollback."""
    rig_name = "HKX ragdoll skeleton" if ragdoll else "HKX animation skeleton"
    bones = source["bones"]
    rest_frames = _rest_frames(bones, metres_per_unit, rig_name)
    names = blender_bone_names([bone["name"] for bone in bones])

    armature = bpy.data.armatures.new(source["name"] or ("ragdoll" if ragdoll else "skeleton"))
    rollback.callback(bpy.data.armatures.remove, armature)
    armature.display_type = "OCTAHEDRAL"
    armature.show_names = True
    armature.show_bone_custom_shapes = True
    armature.show_bone_colors = True
    armature.show_axes = True
    armature.relation_line_position = "HEAD"
    rig = bpy.data.objects.new(rig_name, armature)
    rollback.callback(bpy.data.objects.remove, rig, do_unlink=True)
    rig.show_in_front = True
    rig["hkx_object_id"] = source["skeletonObjectId" if ragdoll else "objectId"]
    collection.objects.link(rig)
    view_layer.update()

    if bones:
        display_length = max(_DISPLAY_BONE_LENGTH_METRES / metres_per_unit, _MIN_DISPLAY_BONE_LENGTH)
        created_names = _create_edit_bones(view_layer, rig, bones, names, rest_frames, display_length)
        for name in created_names:
            pose = rig.pose.bones.get(name)
            if pose is None:
                raise RuntimeError(f"Blender did not retain the projected bone {name!r}.")
            if ragdoll:
                # The generated rig evaluates in the validated rigid reference frames.
                pose.lock_location = (True, True, True)
                pose.lock_rotation = (True, True, True)
                pose.lock_rotation_w = True
                pose.lock_rotations_4d = True
            else:
                pose.scale = pose.bone[_REFERENCE_TRANSFORM][7:10]
            pose.lock_scale = (True, True, True)
        view_layer.update()

    if ragdoll:
        rig.hide_select = True
    return rig


def _rest_frames(bones, metres_per_unit, rig_name):
    """! Compose parent-local translations and rotations into unscaled rest frames."""
    by_id = {bone["objectId"]: bone for bone in bones}
    if len(by_id) != len(bones):
        raise ValueError(f"The {rig_name} has duplicate bone UUIDs.")

    frames = {None: Matrix.Identity(4)}
    for bone_id in by_id:
        chain = []
        visiting = set()
        current = bone_id
        while current not in frames:
            if current in visiting:
                raise ValueError(f"The {rig_name} has a parent cycle at {current!r}.")
            bone = by_id.get(current)
            if bone is None:
                raise ValueError(f"The {rig_name} is missing parent bone {current!r}.")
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
        if (body_id := bone.get("bodyObjectId")) is not None:
            edit_bone["hkx_body_object_id"] = body_id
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
