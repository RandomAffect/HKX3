# SPDX-License-Identifier: GPL-3.0-only

"""Run with blender --background --factory-startup --python-exit-code 1 --python HKX3.Blend/tests/test_ragdoll_pose.py."""

from copy import deepcopy
import importlib
import importlib.util
import json
from math import cos, pi, sin, sqrt
from pathlib import Path
import sys
from uuid import UUID

import bpy
from mathutils import Matrix, Quaternion, Vector


EXTENSION_DIR = Path(__file__).resolve().parents[1]
METRES_PER_UNIT = 0.5


def modules():
    spec = importlib.util.spec_from_file_location(
        "_hkx3_ragdoll_pose_test", EXTENSION_DIR / "__init__.py",
        submodule_search_locations=[str(EXTENSION_DIR)],
    )
    package = importlib.util.module_from_spec(spec)
    sys.modules[spec.name] = package
    spec.loader.exec_module(package)
    return (
        importlib.import_module(f"{spec.name}.skeleton_projection"),
        importlib.import_module(f"{spec.name}.ragdoll_pose"),
    )


def uid(number):
    return UUID(int=number).urn


def transform(translation, rotation=(0, 0, 0, 1)):
    return {"translationMetres": translation, "rotationXyzw": rotation, "scale": (1, 1, 1)}


def bone(number, parent, name, offset, *, body=None):
    return {"objectId": uid(number), "parentObjectId": uid(parent) if parent is not None else None,
            "name": name, "lockTranslation": False, "bodyObjectId": uid(body) if body is not None else None,
            **transform(offset)}


def simple(source, destination, offset):
    return {"sourceBoneObjectId": uid(source), "destinationBoneObjectId": uid(destination), "offset": offset}


def chain(source_start, source_end, destination_start, destination_end, start_offset, end_offset):
    return {"sourceStartBoneObjectId": uid(source_start), "sourceEndBoneObjectId": uid(source_end),
            "destinationStartBoneObjectId": uid(destination_start), "destinationEndBoneObjectId": uid(destination_end),
            "startOffset": start_offset, "endOffset": end_offset}


def fixture():
    return {
        "schemaVersion": 2,
        "sourcePath": str(EXTENSION_DIR / "bin" / "chain-fixture.hkx"),
        "persistedSnapshotSha256": "a" * 64,
        "rootObjectId": uid(1),
        "armature": {
            "objectId": uid(1), "name": "Animation", "floatSlots": [], "referenceFloats": [],
            "bones": [bone(2, None, "Root", (0, 0, 0)), bone(3, 2, "Wing start", (0, 2, 0)),
                      bone(4, 3, "Wing bend", (0, 1, 0)), bone(5, 4, "Wing tip", (3, 0, 0)),
                      bone(6, 4, "Feather", (1, 0, 0))],
        },
        "ragdoll": {
            "objectId": uid(20), "skeletonObjectId": uid(21), "name": "Ragdoll", "bodyObjectIds": [uid(31), uid(32)],
            "bones": [bone(22, None, "Root", (0, 0, 0)), bone(23, 22, "Wing start", (1, 2, 0), body=31),
                      bone(24, 23, "Wing tip", (3, 1, 0), body=32)],
            "maps": [
                {"objectId": uid(41), "fromAnimation": True, "mappingType": 0, "keepUnmappedLocal": True,
                 "simpleMappings": [simple(2, 22, transform((0, 0, 0))),
                                    simple(3, 23, transform((1, 0, 0), (0, 0, 0, -1)))],
                 "chainMappings": [chain(3, 5, 23, 24, transform((1, 0, 0)), transform((1, 0, 0)))]},
                {"objectId": uid(42), "fromAnimation": False, "mappingType": 0, "keepUnmappedLocal": True,
                 "simpleMappings": [],
                 "chainMappings": [chain(23, 24, 3, 5, transform((-1, 0, 0)), transform((-1, 0, 0)))]},
            ],
        },
    }


def expect_translation(matrix, expected, *, metres_per_unit=1.0):
    assert all(abs(value * metres_per_unit - target) < 1e-5
               for value, target in zip(matrix.translation, expected, strict=True)), (matrix, expected)


def expect_orientation(matrix, angle):
    axis = matrix.to_quaternion() @ Vector((1, 0, 0))
    assert abs(axis.x - cos(angle)) < 1e-5 and abs(axis.y - sin(angle)) < 1e-5 and abs(axis.z) < 1e-5, axis


def test_forward(model):
    capture = model.capture(bpy.context.evaluated_depsgraph_get())
    targets = model.targets(capture, METRES_PER_UNIT)
    expect_translation(targets[uid(31)], (1, 2, 0))
    expect_translation(targets[uid(32)], (4, 3, 0))

    # Bending the middle animation bone swings the wing tip and its one-metre offset.
    bend = model.animation.pose.bones["Wing bend"]
    bend.rotation_mode = "QUATERNION"
    bend.rotation_quaternion = (sqrt(0.5), 0, 0, sqrt(0.5))
    capture = model.capture(bpy.context.evaluated_depsgraph_get())
    targets = model.targets(capture, METRES_PER_UNIT)
    expect_translation(targets[uid(31)], (1, 2, 0))
    expect_translation(targets[uid(32)], (0, 7, 0))
    expect_orientation(targets[uid(32)], pi / 2)
    posed = model.ragdoll_pose(capture, METRES_PER_UNIT)
    expect_translation(posed[uid(24)], (0, 7, 0), metres_per_unit=METRES_PER_UNIT)
    bend.rotation_quaternion = (1, 0, 0, 0)


def test_reverse(model, *, keep_local):
    assert model.animation_driven_ids == (uid(3), uid(4), uid(5))
    capture = model.capture(bpy.context.evaluated_depsgraph_get())
    end = Quaternion((0, 0, 1), pi / 2).to_matrix().to_4x4()
    end.translation = (5, 10, 3)
    body_poses = {uid(31): Matrix.Translation((3, 3, 1)), uid(32): end}
    ragdoll, animation = model.simulated_pose(capture, body_poses, METRES_PER_UNIT)
    expect_translation(ragdoll[uid(24)], (5, 10, 3), metres_per_unit=METRES_PER_UNIT)
    expect_translation(animation[uid(3)], (2, 3, 1), metres_per_unit=METRES_PER_UNIT)
    expect_translation(animation[uid(5)], (5, 9, 3), metres_per_unit=METRES_PER_UNIT)
    expect_orientation(animation[uid(3)], 0)
    expect_orientation(animation[uid(5)], pi / 2)

    # The unequal 1 m and 3 m baseline links put the interior one quarter along the span.
    # Moving the baseline with the start gives (2, 4, 1) and with the end gives (5, 6, 3).
    expect_translation(animation[uid(4)], (2.75, 4.5, 1.5), metres_per_unit=METRES_PER_UNIT)
    expect_orientation(animation[uid(4)], pi / 8)
    feather = (2.75 + cos(pi / 8), 4.5 + sin(pi / 8), 1.5) if keep_local else (1, 3, 0)
    expect_translation(animation[uid(6)], feather, metres_per_unit=METRES_PER_UNIT)


def test_coincident_span(model):
    bend = model.animation.pose.bones["Wing bend"]
    tip = model.animation.pose.bones["Wing tip"]
    bend.location = (0, -2, 0)
    tip.location = (-6, 0, 0)
    capture = model.capture(bpy.context.evaluated_depsgraph_get())
    bodies = {uid(31): Matrix.Translation((1, 2, 0)), uid(32): Matrix.Translation((1, 8, 0))}
    _, animation = model.simulated_pose(capture, bodies, METRES_PER_UNIT)
    expect_translation(animation[uid(3)], (0, 2, 0), metres_per_unit=METRES_PER_UNIT)
    expect_translation(animation[uid(4)], (0, 5, 0), metres_per_unit=METRES_PER_UNIT)
    expect_translation(animation[uid(5)], (0, 8, 0), metres_per_unit=METRES_PER_UNIT)
    bend.location = tip.location = (0, 0, 0)


def replace_maps(maps_text, records):
    maps_text.clear()
    maps_text.write(json.dumps(records))


def test_invalid_maps(model_type, collection, maps_text, original):
    cases = (
        ({"sourceEndBoneObjectId": uid(90)}, [], "source refers to an unresolved bone UUID"),
        ({"destinationStartBoneObjectId": uid(6)}, [], "destination end must be a descendant of its start"),
        ({"endOffset": {}}, [], "invalid chain mapping row"),
        ({}, [simple(23, 4, transform((0, 0, 0)))], "competing rows for destination interior 'Wing bend'"),
        ({}, [simple(24, 3, transform((-1, 0, 0)))], "competing rows for destination 'Wing start'"),
    )
    for updates, simple_rows, expected in cases:
        records = deepcopy(original)
        records[uid(42)]["chainMappings"][0].update(updates)
        records[uid(42)]["simpleMappings"] = simple_rows
        replace_maps(maps_text, records)
        try:
            model_type.from_collection(collection)
        except ValueError as error:
            assert expected in str(error), str(error)
        else:
            raise AssertionError(f"Expected mapping rejection: {expected}")


def run(projection, pose):
    """! Run the directional chain fixture against the selected add-on modules."""
    units = bpy.context.scene.unit_settings
    original_scale = units.scale_length
    datasets = (bpy.data.collections, bpy.data.objects, bpy.data.armatures, bpy.data.meshes,
                bpy.data.materials, bpy.data.texts)
    original_ids = {data for dataset in datasets for data in dataset}
    try:
        units.scale_length = METRES_PER_UNIT
        collection = projection.project_skeleton(bpy.context, fixture())
        check_chains(pose, collection)
    finally:
        units.scale_length = original_scale
        bpy.data.batch_remove(ids={data for dataset in datasets for data in dataset} - original_ids)


def check_chains(pose, collection):
    model_type = pose.RagdollPose
    model = model_type.from_collection(collection)
    test_forward(model)
    test_reverse(model, keep_local=True)
    test_coincident_span(model)
    ragdoll, = collection.children
    maps_text = ragdoll["hkx_skeleton_maps"]
    original = json.loads(maps_text.as_string())
    records = deepcopy(original)
    records[uid(42)]["keepUnmappedLocal"] = False
    records[uid(42)]["chainMappings"] *= 2
    replace_maps(maps_text, records)
    test_reverse(model_type.from_collection(collection), keep_local=False)
    test_invalid_maps(model_type, collection, maps_text, original)
    print("Ragdoll chain posing and simulation readback passed.")


if __name__ == "__main__":
    run(*modules())
