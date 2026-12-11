# SPDX-License-Identifier: GPL-3.0-only

"""Run with blender --background --factory-startup --python-exit-code 1 --python HKX3.Blend/tests/test_skeleton_projection.py."""

from contextlib import contextmanager
from copy import deepcopy
import importlib
import importlib.util
import json
import math
from pathlib import Path
import sys
from tempfile import TemporaryDirectory
from types import SimpleNamespace
from uuid import UUID

import bpy


EXTENSION_DIR = Path(__file__).resolve().parents[1]
ROOT_ID = UUID(int=100).urn
RIG_ROOT_ID = UUID(int=3).urn


def load_extension_modules():
    spec = importlib.util.spec_from_file_location(
        "_hkx3_projection_test", EXTENSION_DIR / "__init__.py",
        submodule_search_locations=[str(EXTENSION_DIR)],
    )
    package = importlib.util.module_from_spec(spec)
    sys.modules[spec.name] = package
    spec.loader.exec_module(package)
    return (
        importlib.import_module(f"{spec.name}.skeleton_projection"),
        importlib.import_module(f"{spec.name}.bone_names"),
    )


def fixture():
    quarter_turn = math.sqrt(0.5)
    identity = (0.0, 0.0, 0.0, 1.0)
    bones = [
        (1, RIG_ROOT_ID, "NPC L Hand [LHnd]", True, (0.25, 0.0, 0.5),
         (quarter_turn, 0.0, 0.0, quarter_turn), (0.5, -1.0, 1.25)),
        (2, None, None, False, (0.0, 0.0, 0.0), identity, (1.0, 1.0, 1.0)),
        (3, None, "Root", False, (0.5, -0.25, 0.75),
         (0.0, 0.0, quarter_turn, quarter_turn), (2.0, 3.0, -4.0)),
        (4, RIG_ROOT_ID, "NPC R Hand [RHnd]", True, (-0.25, 0.0, 0.5), identity, (1.0, 1.0, 1.0)),
        (5, RIG_ROOT_ID, "NPC R Hand [RHnd]", False, (0.0, 0.0, 0.0), identity, (1.0, 1.0, 1.0)),
    ]
    return {
        "schemaVersion": 2,
        "sourcePath": str(EXTENSION_DIR / "bin" / "synthetic.HkX"),
        "persistedSnapshotSha256": "a" * 64,
        "rootObjectId": ROOT_ID,
        "armature": {
            "objectId": ROOT_ID, "name": "Projection probe",
            "floatSlots": ["Weight", None, ""], "referenceFloats": [0.25, -0.5, 0.0],
            "bones": [
                {"objectId": UUID(int=number).urn, "parentObjectId": parent, "name": name,
                 "lockTranslation": lock, "translationMetres": translation,
                 "rotationXyzw": rotation, "scale": scale}
                for number, parent, name, lock, translation, rotation, scale in bones
            ],
        },
        "ragdoll": None,
    }


def near(actual, expected):
    assert all(math.isclose(x, y, abs_tol=1e-5) for x, y in zip(actual, expected, strict=True)), (actual, expected)


def context_state():
    context = bpy.context
    active = context.view_layer.objects.active
    return context.mode, active.name if active else None, {obj.name for obj in context.selected_objects}


def scene_state():
    datablocks = (bpy.data.collections, bpy.data.armatures, bpy.data.objects, bpy.data.texts, bpy.data.meshes)
    return context_state(), tuple(set(data.keys()) for data in datablocks)


def check_projection(collection, source, suffix=""):
    assert collection.name == f"HKX synthetic.HkX{suffix}"
    assert bpy.context.scene.collection.children.get(collection.name) == collection
    assert collection["hkx_source_path"] == source["sourcePath"]
    assert collection["hkx_snapshot_sha256"] == source["persistedSnapshotSha256"]
    assert collection["hkx_root_object_id"] == source["rootObjectId"]
    obj, = collection.objects
    assert obj.name == f"HKX animation skeleton{suffix}" and obj.parent is None
    armature = source["armature"]
    assert obj.type == "ARMATURE" and obj["hkx_object_id"] == armature["objectId"]
    assert obj.data.display_type == "OCTAHEDRAL"
    assert obj.data.show_names
    assert obj.data.show_bone_custom_shapes
    assert obj.data.show_bone_colors
    assert obj.show_in_front
    assert obj.data.show_axes
    assert obj.data.relation_line_position == "HEAD"
    assert json.loads(obj["hkx_armature_metadata"]) == {key: armature[key] for key in ("name", "floatSlots", "referenceFloats")}
    near(obj.matrix_world.translation, (0.0, 0.0, 0.0))

    bones = {bone["hkx_object_id"]: bone for bone in obj.data.bones}
    assert set(bones) == {record["objectId"] for record in armature["bones"]}
    for index, record in enumerate(armature["bones"]):
        bone = bones[record["objectId"]]
        assert bone["hkx_source_index"] == index
        assert bone["hkx_imported_name"] == bone.name
        assert bone.get("hkx_authored_name") == record["name"]
        assert bool(bone["hkx_lock_translation"]) == record["lockTranslation"]
        assert (bone.parent["hkx_object_id"] if bone.parent else None) == record["parentObjectId"]
        assert tuple(bone["hkx_reference_transform"]) == record["translationMetres"] + record["rotationXyzw"] + record["scale"]
        pose_bone = obj.pose.bones[bone.name]
        assert pose_bone.bone == bone and tuple(pose_bone.lock_scale) == (True, True, True)
        assert tuple(pose_bone.scale) == record["scale"]
        near(pose_bone.location, (0.0, 0.0, 0.0))
        near(pose_bone.rotation_quaternion, (1.0, 0.0, 0.0, 0.0))
        assert math.isclose(bone.length, 0.4, abs_tol=1e-5)

    left, right = (bones[UUID(int=number).urn] for number in (1, 4))
    assert bpy.utils.flip_name(left.name) == right.name
    assert bones[UUID(int=5).urn].name != right.name
    root = bones[RIG_ROOT_ID]
    near(root.head_local, (2.0, -1.0, 3.0))
    near(left.head_local, (2.0, 0.0, 5.0))
    for column, axis in zip(left.matrix_local.to_3x3().col, ((0, 1, 0), (0, 0, 1), (1, 0, 0)), strict=True):
        near(column, axis)
    bpy.context.view_layer.update()
    near(obj.pose.bones[left.name].head, (2.0, 1.0, -5.0))


def check_mirror_and_rename(collection, authored_name):
    obj, = collection.objects
    view_layer = bpy.context.view_layer
    for selected in bpy.context.selected_objects:
        selected.select_set(False)
    obj.select_set(True)
    view_layer.objects.active = obj
    assert bpy.ops.object.mode_set(mode="POSE") == {"FINISHED"}
    by_source_index = {pose.bone["hkx_source_index"]: pose for pose in obj.pose.bones}
    left, right, duplicate = (by_source_index[index] for index in (0, 3, 4))
    assert bpy.ops.pose.select_all(action="DESELECT") == {"FINISHED"}
    obj.data.bones.active = left.bone
    left.select = True
    assert bpy.ops.pose.select_mirror(extend=False) == {"FINISHED"}
    assert right.select and not left.select and not duplicate.select

    for pose in obj.pose.bones:
        original = pose.bone.get("hkx_authored_name")
        imported = pose.bone["hkx_imported_name"]
        assert authored_name(pose.name, original, imported) == original
    for pose, expected in ((left, "NPC L Wrist [LHnd]"), (duplicate, "NPC R Wrist [RHnd]")):
        pose.name = pose.name.replace("Hand", "Wrist")
        assert authored_name(pose.name, pose.bone["hkx_authored_name"], pose.bone["hkx_imported_name"]) == expected
    assert bpy.ops.object.mode_set(mode="OBJECT") == {"FINISHED"}


@contextmanager
def deny_first_edit_exit():
    mode_set = bpy.ops.object.mode_set
    denied = False

    def mode_set_with_failure(*args, **kwargs):
        nonlocal denied
        if kwargs.get("mode") == "OBJECT" and bpy.context.mode == "EDIT_ARMATURE" and not denied:
            denied = True
            assert len(bpy.context.object.data.edit_bones) > 0
            return {"CANCELLED"}
        return mode_set(*args, **kwargs)

    bpy.ops.object = SimpleNamespace(mode_set=mode_set_with_failure)
    try:
        yield
        assert denied, "Projection never reached leaving Edit Mode"
    finally:
        del bpy.ops.object


def check_rejected(project, source):
    before = scene_state()
    try:
        project(bpy.context, source)
    except (RuntimeError, ValueError):
        pass
    else:
        raise AssertionError("Invalid input or unavailable mode change was accepted")
    assert scene_state() == before, (scene_state(), before)


def check_ground_rollback(projection, source):
    paired = deepcopy(source)
    bound = dict(paired["armature"]["bones"][2], objectId=UUID(int=205).urn, bodyObjectId=UUID(int=206).urn)
    paired["ragdoll"] = {
        "objectId": UUID(int=207).urn, "skeletonObjectId": UUID(int=208).urn, "name": "Ragdoll with floor",
        "bones": [bound], "bodyObjectIds": [bound["bodyObjectId"]], "maps": [],
    }
    paired["groundBounds"] = {"minimumMetres": (-4.0, -8.0, 1.0), "maximumMetres": (5.0, -6.0, 2.0)}
    create_ground = projection.create_ground
    staged_floor = False

    def fail_after_ground(*args, **kwargs):
        nonlocal staged_floor
        floor = create_ground(*args, **kwargs)
        bpy.context.view_layer.update()
        near(floor.dimensions, (52.0, 40.0, 0.8))
        near(floor.location, (2.0, -28.0, -0.4))
        staged_floor = floor.get("hkx_preview_ground") is True
        raise RuntimeError("Injected projection failure after ground creation")

    projection.create_ground = fail_after_ground
    try:
        check_rejected(projection.project_skeleton, paired)
        assert staged_floor
    finally:
        projection.create_ground = create_ground


def main():
    projection, bone_names = load_extension_modules()
    project = projection.project_skeleton
    source = fixture()
    units = bpy.context.scene.unit_settings
    units.system = "METRIC"
    units.scale_length = 0.25
    bpy.data.objects["Camera"].select_set(True)
    selection = context_state()
    first = project(bpy.context, source)
    assert context_state() == selection
    check_projection(first, source)
    first.objects[0].select_set(True)
    selection = context_state()
    second = project(bpy.context, source)
    assert context_state() == selection
    check_projection(second, source, ".001")
    assert first.objects[0].data != second.objects[0].data

    for parent in (UUID(int=99).urn, UUID(int=1).urn):
        malformed = deepcopy(source)
        malformed["armature"]["bones"][0]["parentObjectId"] = parent
        check_rejected(project, malformed)
    malformed = deepcopy(source)
    malformed["armature"]["bones"][1]["objectId"] = malformed["armature"]["bones"][0]["objectId"]
    check_rejected(project, malformed)
    malformed = deepcopy(source)
    bound_bone = dict(malformed["armature"]["bones"][0], objectId=UUID(int=200).urn, bodyObjectId=UUID(int=201).urn)
    malformed["ragdoll"] = {
        "objectId": UUID(int=202).urn, "skeletonObjectId": UUID(int=203).urn, "name": "Broken ragdoll",
        "bones": [bound_bone], "bodyObjectIds": [bound_bone["bodyObjectId"]], "maps": [{"objectId": UUID(int=204).urn}],
    }
    # The rig and its map text are staged before the ragdoll projection sees the missing parent.
    check_rejected(project, malformed)
    assert bpy.ops.object.mode_set(mode="EDIT") == {"FINISHED"}
    check_rejected(project, source)
    assert bpy.ops.object.mode_set(mode="OBJECT") == {"FINISHED"}
    with deny_first_edit_exit():
        check_rejected(project, source)
    check_ground_rollback(projection, source)

    first_name, second_name = first.name, second.name
    scratch = EXTENSION_DIR / "bin"
    scratch.mkdir(exist_ok=True)
    with TemporaryDirectory(prefix="projection-test-", dir=scratch) as directory:
        blend = str(Path(directory) / "projection.blend")
        bpy.context.preferences.filepaths.file_preview_type = "NONE"
        assert bpy.ops.wm.save_as_mainfile(filepath=blend) == {"FINISHED"}
        assert bpy.ops.wm.open_mainfile(filepath=blend) == {"FINISHED"}
        check_projection(bpy.data.collections[first_name], source)
        check_projection(bpy.data.collections[second_name], source, ".001")
        check_mirror_and_rename(bpy.data.collections[first_name], bone_names.authored_bone_name)
    print("Animation skeleton projection passed geometry, pose, naming, display, metadata, rollback and .blend reopen checks.", flush=True)


if __name__ == "__main__":
    main()
