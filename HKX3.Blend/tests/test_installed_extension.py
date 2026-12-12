# SPDX-License-Identifier: GPL-3.0-only

"""Smoke-test the packaged Blender extension with -- ZIP FIXTURE RUN_DIRECTORY."""

from collections import Counter
from copy import deepcopy
from hashlib import sha256
from importlib import import_module
import json
from math import atan2, isclose, pi
from os.path import relpath
from pathlib import Path
from runpy import run_path
from shutil import copyfile
from struct import pack
import sys
import tomllib
from uuid import UUID
from xml.etree import ElementTree
from zipfile import ZipFile

import bpy
from mathutils import Matrix, Quaternion, Vector


XML_ROOT_ID = "urn:uuid:6e053d85-e71b-4efb-95b9-1ad48720b9af"
XML_BONE_IDS = {
    "Base": "urn:uuid:02a81cde-aaa1-4375-929b-de578d27f001",
    "Joint": "urn:uuid:02a81cde-aaa1-4375-929b-de578d27f002",
}


def check_archive(path):
    with ZipFile(path) as package:
        members = package.namelist()
        libraries = [
            member for member in members
            if member.startswith("lib/") and member.count("/") == 2 and member.endswith("/HKX3.Blend.dll")
        ]
        assert len(libraries) == 1, f"Expected one packaged HKX3.Blend.dll: {libraries}"
        directory = libraries[0].rsplit("/", 1)[0]
        digest = directory.removeprefix("lib/")
        assert len(digest) == 64 and all(character in "0123456789abcdef" for character in digest), directory
        config_name = f"{directory}/HKX3.Blend.runtimeconfig.json"
        required = {
            "blender_manifest.toml", "LICENSE.HKX3.txt", "LICENSE.HKX2Library.txt",
            f"{directory}/HKX3.dll", f"{directory}/HKX3.Blend.deps.json", config_name,
        }
        missing = required.difference(members)
        assert not missing, f"Missing extension ZIP members: {sorted(missing)}"
        damaged = package.testzip()
        assert damaged is None, f"Corrupt extension ZIP member: {damaged}"

        manifest = tomllib.loads(package.read("blender_manifest.toml").decode("utf-8"))
        assert manifest["id"] == "hkx3" and manifest["type"] == "add-on"
        assert sorted(manifest["platforms"]) == ["linux-x64", "windows-x64"], manifest["platforms"]
        runtime = json.loads(package.read(config_name))["runtimeOptions"]
        assert runtime["tfm"] == "net10.0" and runtime["framework"]["name"] == "Microsoft.NETCore.App", runtime


def check_registration(module, enabled):
    assert (module in bpy.context.preferences.addons) == enabled
    for operators, menu in ((bpy.ops.import_scene, bpy.types.TOPBAR_MT_file_import),
                            (bpy.ops.export_scene, bpy.types.TOPBAR_MT_file_export)):
        assert ("hkx3" in dir(operators)) == enabled
        callbacks = getattr(menu.draw, "_draw_funcs", ())
        owners = (callback.__module__ for callback in callbacks)
        assert sum(owner == module or owner.startswith(module + ".") for owner in owners) == int(enabled)


def import_fixture(path, **options):
    children = bpy.context.scene.collection.children
    before = set(children.keys())
    assert bpy.ops.import_scene.hkx3(filepath=str(path), **options) == {"FINISHED"}
    name, = set(children.keys()) - before
    return name


def read_linkage(name):
    collection = bpy.context.scene.collection.children[name]
    assert not collection.children
    rig, = collection.objects
    assert rig.type == "ARMATURE"
    bones = {bone.name: bone["hkx_object_id"] for bone in rig.data.bones}
    assert bones.keys() == {"Base", "Joint"}, bones
    root = collection["hkx_root_object_id"]
    assert root == rig["hkx_object_id"]
    return collection["hkx_source_path"], collection["hkx_snapshot_sha256"], root, bones


def check_linkage(name, source, identity, relative_to=None):
    source_path, digest, root, bones = read_linkage(name)
    expected = str(source) if relative_to is None else "//" + relpath(source, relative_to)
    if sys.platform == "win32":
        assert source_path.startswith("//") == expected.startswith("//")
        offset = 2 if expected.startswith("//") else 0
        assert Path(source_path[offset:]) == Path(expected[offset:]), (source_path, expected)
    else:
        assert source_path == expected, (source_path, expected)
    assert (digest, root, bones) == identity
    start = None if bpy.data.is_saved or relative_to is None else str(relative_to)
    assert Path(bpy.path.abspath(source_path, start=start)).resolve(strict=True) == source


def check_relative_linkages(linkages, save_directory=None):
    for name, (source, identity, initial_base) in linkages.items():
        check_linkage(name, source, identity, save_directory or initial_base)


def scene_objects():
    datablocks = (
        bpy.context.scene.collection.children, bpy.data.collections, bpy.data.objects, bpy.data.armatures, bpy.data.texts,
    )
    return tuple(set(group.keys()) for group in datablocks)


def check_rejected(path, *diagnostics):
    before = scene_objects()
    try:
        result = bpy.ops.import_scene.hkx3(filepath=str(path))
    except RuntimeError as error:
        message = str(error)
        assert all(diagnostic in message for diagnostic in diagnostics), message
    else:
        raise AssertionError(f"Expected an import error for {path.name}, got {result}")
    assert scene_objects() == before
    assert not path.with_name(path.name + ".ids.json").exists()


def import_xml_fixtures(run, source_bytes, home):
    digest = sha256(source_bytes).hexdigest()
    imported = {}
    for filename in ("import-fixture.XML", "import-fixture.hkx.xml"):
        path = run / filename
        path.write_bytes(source_bytes)
        name = import_fixture(path)
        assert name == f"HKX {filename}"
        identity = (digest, XML_ROOT_ID, XML_BONE_IDS)
        check_linkage(name, path, identity, home)
        assert path.read_bytes() == source_bytes
        assert not path.with_name(path.name + ".ids.json").exists()
        imported[name] = path, identity, home
    return imported


def check_xml_ids(run, source_bytes):
    document = ElementTree.fromstring(source_bytes)
    root, base, _ = document.iter("hkobject")
    for kind, record, other_id, location, invalid_message in (
        ("standalone", root, XML_BONE_IDS["Base"], "class 'hkaSkeleton'", "Invalid object UUID"),
        ("inline", base, XML_ROOT_ID, "inline field 'bones' at index 0", "Invalid inline object UUID"),
    ):
        original_id = record.attrib.pop("name")
        for case, value, diagnostic in (
            ("missing", None, "Missing required object UUID"),
            ("invalid", "#legacy", f"{invalid_message} '#legacy'"),
            ("duplicate", other_id, f"Duplicate UUID '{other_id}'"),
        ):
            if value is not None:
                record.set("name", value)
            path = run / f"{case}-{kind}.hkx.xml"
            malformed = ElementTree.tostring(document, encoding="utf-8", xml_declaration=True)
            path.write_bytes(malformed)
            check_rejected(path, path.name, "has invalid object IDs", diagnostic, location, "hkx-to-xml")
            assert path.read_bytes() == malformed
        record.set("name", original_id)


def ragdoll_id(serial):
    return f"urn:uuid:7d5465ac-ca5d-43bc-b038-40547595{serial:04d}"


def check_position(actual, expected, *, tolerance=1e-5):
    assert (actual - Vector(expected)).length < tolerance, (tuple(actual), tuple(expected))


def check_ragdoll_display(collection):
    ragdoll, = collection.children
    rig, = [obj for obj in ragdoll.objects if obj.type == "ARMATURE"]
    bpy.context.view_layer.update()
    depsgraph = bpy.context.evaluated_depsgraph_get()
    evaluated = rig.evaluated_get(depsgraph)
    world = {pose.bone["hkx_object_id"]: evaluated.matrix_world @ pose.matrix for pose in evaluated.pose.bones}
    expected_edges = {(bone.parent["hkx_object_id"], bone["hkx_object_id"]) for bone in rig.data.bones if bone.parent}
    expected_leaves = {bone["hkx_object_id"] for bone in rig.data.bones if not bone.children}
    actual_edges, actual_leaves = [], []
    colliders = {}
    for obj in ragdoll.all_objects:
        if obj.get("hkx_ragdoll_link"):
            parent = obj["hkx_parent_bone_object_id"]
            child = obj["hkx_child_bone_object_id"]
            actual_edges.append((parent, child))
            matrix = obj.evaluated_get(depsgraph).matrix_world
            assert obj.type == "MESH" and obj.data.polygons
            assert obj.hide_select == (obj.get("hkx_physics_marker") != "body")
            assert any(vertex.co.length < 1e-6 for vertex in obj.data.vertices)
            assert any((vertex.co - Vector((0, 1, 0))).length < 1e-6 for vertex in obj.data.vertices)
            check_position(matrix.translation, world[parent].translation)
            check_position(matrix @ Vector((0, 1, 0)), world[child].translation)
        elif obj.get("hkx_ragdoll_leaf"):
            bone = obj["hkx_bone_object_id"]
            actual_leaves.append(bone)
            assert obj.hide_select == (obj.get("hkx_physics_marker") != "body")
            check_position(obj.evaluated_get(depsgraph).matrix_world.translation, world[bone].translation)
        elif obj.get("hkx_ragdoll_collider"):
            bone = obj["hkx_bone_object_id"]
            assert obj.hide_select and obj.rigid_body is None and "hkx_object_id" not in obj
            assert obj.hide_render and not obj.hide_viewport
            assert obj["hkx_body_object_id"] == ragdoll_id(6)
            matrix = obj.evaluated_get(depsgraph).matrix_world
            for column, expected in zip(matrix.col, world[bone].col, strict=True):
                check_position(column, expected)
            colliders[obj["hkx_shape_object_id"]] = obj

    assert Counter(actual_edges) == Counter(expected_edges)
    assert Counter(actual_leaves) == Counter(expected_leaves)
    return colliders


def check_collider_mesh(obj, units, minimum, maximum):
    assert obj.type == "MESH" and obj.data.polygons
    edges = Counter(edge for polygon in obj.data.polygons for edge in polygon.edge_keys)
    assert set(edges.values()) == {2}, "The collider surface is not closed"
    material, = obj.data.materials
    shader, = [node for node in material.node_tree.nodes if node.type == "BSDF_PRINCIPLED"]
    for alpha in (obj.color[3], material.diffuse_color[3], shader.inputs["Alpha"].default_value):
        assert 0 < alpha < 0.3, alpha
    vertices = [vertex.co * units for vertex in obj.data.vertices]
    check_position(Vector(min(point[axis] for point in vertices) for axis in range(3)), minimum, tolerance=0.001)
    check_position(Vector(max(point[axis] for point in vertices) for axis in range(3)), maximum, tolerance=0.001)
    return vertices


def check_ragdoll_linkage(name, source):
    collection = bpy.context.scene.collection.children[name]
    animation, = collection.objects
    ragdoll, = collection.children
    rig, = ragdoll.objects
    assert collection["hkx_source_path"] == str(source)
    assert collection["hkx_snapshot_sha256"] == sha256(source.read_bytes()).hexdigest()
    assert collection["hkx_root_object_id"] == ragdoll_id(1)
    assert animation["hkx_object_id"] == ragdoll_id(4) and not animation.hide_select
    assert ragdoll["hkx_object_id"] == ragdoll_id(3)
    assert json.loads(ragdoll["hkx_ragdoll_metadata"]) == {"name": "Ragdoll rig", "bodyObjectIds": [ragdoll_id(6)]}
    assert rig.type == "ARMATURE" and rig["hkx_object_id"] == ragdoll_id(5) and rig.hide_select
    root = rig.data.bones["Ragdoll root"]
    bound = rig.data.bones["Bound bone"]
    assert root["hkx_object_id"] == ragdoll_id(16) and root.get("hkx_body_object_id") is None
    assert bound["hkx_object_id"] == ragdoll_id(17) and bound["hkx_body_object_id"] == ragdoll_id(6)
    assert bound.parent == root
    pose = rig.pose.bones[bound.name]
    assert all(pose.lock_location) and all(pose.lock_rotation) and all(pose.lock_scale)

    # The parent turns 140 local X game units onto model Y. Both tolerable body deltas must be absent from the bone frame.
    game_units_per_metre = 69.99125
    units_per_blender_unit = game_units_per_metre * bpy.context.scene.unit_settings.scale_length
    position = (70 / units_per_blender_unit, 140 / units_per_blender_unit, 0)
    assert all(isclose(actual, expected, abs_tol=2e-6) for actual, expected in zip(bound.head_local, position, strict=True))
    direction = bound.matrix_local.to_3x3().col[0]
    assert all(isclose(actual, expected, abs_tol=2e-6) for actual, expected in zip(direction, (0, 1, 0), strict=True))
    collider, = check_ragdoll_display(collection).values()
    assert collider["hkx_shape_object_id"] == ragdoll_id(26)
    check_collider_mesh(collider, units_per_blender_unit, (-7, -7, -7), (7, 7, 7))

    maps = json.loads(ragdoll["hkx_skeleton_maps"].as_string())
    assert set(maps) == {ragdoll_id(7), ragdoll_id(8)}
    forward = maps[ragdoll_id(7)]
    reverse = maps[ragdoll_id(8)]
    assert forward["fromAnimation"] and forward["keepUnmappedLocal"] and not reverse["fromAnimation"]
    assert forward["unmappedBoneObjectIds"] == [root["hkx_object_id"]]
    assert reverse["keepUnmappedLocal"] and reverse["unmappedBoneObjectIds"] == [ragdoll_id(24)]
    for mapper, source_id, destination_id, offset in ((forward, 15, 17, (70, 140, 0)), (reverse, 17, 15, (-140, 70, 0))):
        mapping, = mapper["simpleMappings"]
        assert mapping["sourceBoneObjectId"] == ragdoll_id(source_id)
        assert mapping["destinationBoneObjectId"] == ragdoll_id(destination_id)
        expected = (value / game_units_per_metre for value in offset)
        actual = mapping["offset"]["translationMetres"]
        assert all(isclose(a, b, abs_tol=1e-6) for a, b in zip(actual, expected, strict=True))
    return maps


def check_ragdoll_fixtures(run):
    bpy.context.scene.unit_settings.scale_length = 0.25
    imported = {}
    maps = []
    for source in (run / "ragdoll.xml", run / "ragdoll.hkx"):
        source_bytes = source.read_bytes()
        name = import_fixture(source, use_absolute_path=True)
        maps.append(check_ragdoll_linkage(name, source))
        assert source.read_bytes() == source_bytes
        imported[name] = source
    assert maps[0] == maps[1]

    baseline = (run / "ragdoll.xml").read_bytes()
    for case, original, replacement, diagnostics in (
        ("translation", b"70.0035 140 0", b"70.02 140 0", (" m", " deg")),
        ("rotation", b"-0.0008726645 0.9999996192 0)(-0.9999996192 -0.0008726645 0",
         b"-0.003490651 0.9999939077 0)(-0.9999939077 -0.003490651 0", (" m", " deg")),
        ("invalid-body", b"(0 0 1)(70.0035 140 0)", b"(0 0 0)(70.0035 140 0)", ("invalid saved body frame",)),
        ("invalid-bone", b"(140 0 0)(0 0 0 1)", b"(140 0 0)(0 0 0 0)", ("invalid reference pose",)),
    ):
        assert baseline.count(original) == 1
        path = run / f"ragdoll-{case}.xml"
        source_bytes = baseline.replace(original, replacement)
        path.write_bytes(source_bytes)
        check_rejected(path, "Bound bone", ragdoll_id(17), "Bound body", ragdoll_id(6), *diagnostics)
        assert path.read_bytes() == source_bytes
    return imported


def write_simulation_fixture(source, filename, body_records):
    """! Give a synthetic source explicit contact and metric gravity settings."""
    document = ElementTree.parse(source)

    def record(serial):
        return document.find(f".//hkobject[@name='{ragdoll_id(serial)}']")

    for body_id, motion_id, state_id, material_id in body_records:
        material = ElementTree.SubElement(record(body_id), "hkparam", name="material")
        fields = ElementTree.SubElement(material, "hkobject", name=ragdoll_id(material_id))
        ElementTree.SubElement(fields, "hkparam", name="responseType").text = "RESPONSE_SIMPLE_CONTACT"
        record(motion_id).find("hkparam[@name='gravityFactor']").text = "1.875"
        ElementTree.SubElement(record(state_id), "hkparam", name="timeFactor").text = "1.875"
    path = source.with_name(filename)
    document.write(path, encoding="utf-8", xml_declaration=True)
    return path


def select_animation(collection):
    animation, = collection.objects
    bpy.context.view_layer.objects.active = animation
    animation.select_set(True)
    return animation


def reject_simulation(module, *diagnostics):
    preview = import_module(f"{module}.ragdoll_preview")
    before = scene_objects()
    scenes = set(bpy.data.scenes.keys())
    try:
        bpy.ops.hkx3.simulate_ragdoll()
    except RuntimeError as error:
        assert all(part.casefold() in str(error).casefold() for part in diagnostics), str(error)
    else:
        raise AssertionError(f"Expected Simulate to report {diagnostics!r}.")
    assert preview._run is None and not bpy.ops.hkx3.pose_ragdoll.poll()
    assert scene_objects() == before and set(bpy.data.scenes.keys()) == scenes


def check_ragdoll_preview(collection, module):
    scene = bpy.context.scene
    animation, = collection.objects
    ragdoll_collection, = collection.children
    ragdoll, = ragdoll_collection.objects
    bpy.context.view_layer.objects.active = animation
    animation.select_set(True)
    assert bpy.ops.rigidbody.world_add() == {"FINISHED"}
    working_world = scene.rigidbody_world
    working_bodies = working_world.collection
    root = animation.pose.bones["Animated bone"]
    child = animation.pose.bones["Unmapped child"]

    def sample(rig, bone):
        bpy.context.view_layer.update()
        return rig.evaluated_get(bpy.context.evaluated_depsgraph_get()).pose.bones[bone].matrix.copy()

    def check_position(actual, expected):
        assert (actual - Vector(expected)).length < 0.001, (tuple(actual), tuple(expected))

    def owned_datablocks():
        return tuple(set(blocks.keys()) for blocks in (bpy.data.scenes, bpy.data.collections, bpy.data.objects,
                                                       bpy.data.meshes, bpy.data.actions))

    # The authored forward offset remains constant through a manual pose and keyed playback.
    units = 69.99125 * scene.unit_settings.scale_length
    offset = Vector((70 / units, 140 / units, 0))
    root.location = (2, 0, 8)
    check_position(sample(ragdoll, "Bound bone").translation, offset + Vector((2, 0, 8)))
    assert set(check_ragdoll_display(collection)) == {ragdoll_id(26)}
    for frame, position in ((4, (0, 0, 8)), (5, (1, 0, 8)), (8, (1, 0, 8))):
        root.location = position
        root.keyframe_insert(data_path="location", frame=frame)
    for frame, x in ((5, 0.25), (8, 1.75)):
        child.location.x = x
        child.keyframe_insert(data_path="location", frame=frame)
    action = animation.animation_data.action

    scene.frame_set(4)
    check_position(sample(ragdoll, "Bound bone").translation, offset + Vector((0, 0, 8)))
    scene.frame_set(5)
    release = sample(animation, root.name).translation
    check_position(sample(ragdoll, "Bound bone").translation, offset + release)
    before = owned_datablocks()

    assert bpy.ops.hkx3.simulate_ragdoll() == {"FINISHED"}
    preview = import_module(f"{module}.ragdoll_preview")
    assert preview._run.solver.backend == "Jolt Physics"
    check_position(sample(animation, root.name).translation, release)
    check_position(sample(ragdoll, "Bound bone").translation, offset + release)
    scene.frame_set(8)
    falling = sample(animation, root.name)
    assert falling.translation.x > release.x + 0.05, tuple(falling.translation)
    assert falling.translation.z < release.z - 0.05, tuple(falling.translation)
    check_position(sample(ragdoll, "Bound bone").translation, offset + falling.translation)
    assert set(check_ragdoll_display(collection)) == {ragdoll_id(26)}
    local_child = falling.inverted() @ sample(animation, child.name)
    check_position(local_child.translation, (1.75, 0, 70 / units))
    assert animation.animation_data.action == action
    scene.frame_set(6)
    scene.frame_set(8)
    check_position(sample(animation, root.name).translation, falling.translation)

    assert bpy.ops.hkx3.pose_ragdoll() == {"FINISHED"}
    check_position(sample(animation, root.name).translation, (1, 0, 8))
    check_position(sample(ragdoll, "Bound bone").translation, offset + Vector((1, 0, 8)))
    assert owned_datablocks() == before
    assert scene.rigidbody_world == working_world and working_world.collection == working_bodies

    # Seeking directly to release starts a fresh run without the previous run's horizontal momentum.
    scene.frame_set(5)
    assert bpy.ops.hkx3.simulate_ragdoll() == {"FINISHED"}
    scene.frame_set(8)
    stationary = sample(animation, root.name).translation
    assert isclose(stationary.x, 1, abs_tol=0.001) and stationary.z < 7.95, tuple(stationary)
    assert bpy.ops.hkx3.pose_ragdoll() == {"FINISHED"}
    assert owned_datablocks() == before

    maps = ragdoll_collection["hkx_skeleton_maps"]
    original = maps.as_string()
    changed = json.loads(original)
    changed[ragdoll_id(7)]["chainMappings"] = [{}]
    maps.clear()
    maps.write(json.dumps(changed))
    try:
        bpy.ops.hkx3.simulate_ragdoll()
    except RuntimeError as error:
        assert "invalid chain mapping row" in str(error), str(error)
    else:
        raise AssertionError("Expected the preview to reject a malformed chain row.")
    finally:
        maps.clear()
        maps.write(original)
    assert owned_datablocks() == before


def ground_plane(name):
    ragdoll, = bpy.context.scene.collection.children[name].children
    floor, = [obj for obj in ragdoll.objects if obj.get("hkx_preview_ground")]
    assert floor.type == "MESH" and not floor.hide_viewport and floor.parent is None
    assert floor.users_collection == (ragdoll,)
    assert "hkx_object_id" not in floor and floor.rigid_body is None
    return floor


def ground_height(floor, metres_per_unit):
    bpy.context.view_layer.update()
    return max((floor.matrix_world @ Vector(corner)).z for corner in floor.bound_box) * metres_per_unit


def check_ground_planes(run, armature_source, simulation_source, simulation_name):
    scene = bpy.context.scene
    working_world = scene.rigidbody_world
    working_bodies = working_world.collection
    working_cache = working_world.point_cache
    working_objects = tuple(working_bodies.objects) if working_bodies is not None else ()
    metres_per_game_unit = 1 / 69.99125
    radius = 7 * metres_per_game_unit
    center = (70 * metres_per_game_unit, 140 * metres_per_game_unit)
    top = -radius - 0.001
    ground_imports = {}

    # Exercise the skips through the real operator even though the remaining rig still imports.
    name = import_fixture(armature_source, create_ground_plane=True)
    assert not scene.collection.children[name].children
    xml = simulation_source
    no_shape = run / "ragdoll-no-shape.xml"
    shape_link = f'<hkparam name="shape">{ragdoll_id(26)}</hkparam>'.encode()
    xml_bytes = xml.read_bytes()
    assert xml_bytes.count(shape_link) == 1
    no_shape.write_bytes(xml_bytes.replace(shape_link, b""))
    name = import_fixture(no_shape, create_ground_plane=True)
    ragdoll, = scene.collection.children[name].children
    assert all(not obj.get("hkx_preview_ground") for obj in ragdoll.objects)

    binary_source = simulation_source.with_suffix(".hkx")
    select_animation(scene.collection.children[simulation_name])
    assert bpy.ops.export_scene.hkx3(filepath=str(binary_source), export_format="BINARY", write_sidecar=True) == {"FINISHED"}
    for suffix, scale in (("xml", 1.0), ("hkx", 0.25)):
        scene.unit_settings.scale_length = scale
        source = xml if suffix == "xml" else binary_source
        before = source.read_bytes()
        name = import_fixture(source, use_absolute_path=True, create_ground_plane=True)
        floor = ground_plane(name)
        assert isclose(ground_height(floor, scale), top, abs_tol=1e-5)
        assert tuple(floor.scale) == (1.0, 1.0, 1.0)
        assert (floor.dimensions * scale - Vector((10, 10, 0.2))).length < 1e-5
        assert (floor.location * scale - Vector((*center, top - 0.1))).length < 1e-5
        assert source.read_bytes() == before
        ground_imports[suffix] = name

    assert scene.rigidbody_world == working_world and working_world.collection == working_bodies
    assert working_world.point_cache == working_cache
    assert working_bodies is None or tuple(working_bodies.objects) == working_objects

    metric_scale = scene.unit_settings.scale_length
    binary = ground_imports["hkx"]
    floor = ground_plane(binary)
    other_floor = ground_plane(ground_imports["xml"])
    other_floor.location.z += 4.0

    def start_drop(name):
        scene.frame_set(10)
        animation, = scene.collection.children[name].objects
        bpy.context.view_layer.objects.active = animation
        animation.select_set(True)
        root = animation.pose.bones["Animated bone"]
        root.location = (0, 0, 1.5 / metric_scale)
        bpy.context.view_layer.update()
        assert bpy.ops.hkx3.simulate_ragdoll() == {"FINISHED"}
        return animation, root.name

    def finish_drop(animation, bone):
        scene.frame_set(80)
        bpy.context.view_layer.update()
        dependency = bpy.context.evaluated_depsgraph_get()
        return animation.evaluated_get(dependency).pose.bones[bone].matrix.translation.z * metric_scale

    bare = start_drop(simulation_name)
    assert finish_drop(*bare) < top - 1.0
    assert bpy.ops.hkx3.pose_ragdoll() == {"FINISHED"}
    settled = start_drop(binary)
    assert isclose(finish_drop(*settled), top + radius, abs_tol=0.004)

    # Editing the selected floor invalidates the cache, and restarting uses the fresh transform and dimensions.
    floor.location.z += 0.35 / metric_scale
    floor.scale.z = 2.0
    moved_top = top + 0.45
    assert isclose(ground_height(floor, metric_scale), moved_top, abs_tol=1e-5)
    scene.frame_set(81)
    assert not bpy.ops.hkx3.pose_ragdoll.poll()
    assert len(bpy.data.scenes) == 1
    shifted = start_drop(binary)
    assert isclose(finish_drop(*shifted), moved_top + radius, abs_tol=0.004)
    assert bpy.ops.hkx3.pose_ragdoll() == {"FINISHED"}
    assert len(bpy.data.scenes) == 1
    assert scene.rigidbody_world == working_world and working_world.collection == working_bodies
    assert working_world.point_cache == working_cache
    assert working_bodies is None or tuple(working_bodies.objects) == working_objects

    path = run / "project" / "ground.blend"
    assert bpy.ops.wm.save_as_mainfile(filepath=str(path)) == {"FINISHED"}
    assert bpy.ops.wm.open_mainfile(filepath=str(path)) == {"FINISHED"}
    assert isclose(ground_height(ground_plane(binary), metric_scale), moved_top, abs_tol=1e-5)
    assert ground_plane(ground_imports["xml"]).name != ground_plane(binary).name

    # Blender background mode needs explicit global undo snapshots for scripted operators.
    assert bpy.ops.ed.undo_push(message="Before ground import") == {"FINISHED"}
    name = import_fixture(xml, create_ground_plane=True)
    assert isclose(ground_height(ground_plane(name), metric_scale), top, abs_tol=1e-5)
    assert bpy.ops.ed.undo_push(message="After ground import") == {"FINISHED"}
    assert bpy.ops.ed.undo() == {"FINISHED"}
    assert name not in bpy.context.scene.collection.children
    assert bpy.ops.ed.redo() == {"FINISHED"}
    assert isclose(ground_height(ground_plane(name), metric_scale), top, abs_tol=1e-5)


def write_display_fixture(run):
    document = ElementTree.parse(run / "ragdoll.xml")
    section = document.find("hksection")

    def record(serial):
        return section.find(f"hkobject[@name='{ragdoll_id(serial)}']")

    def param(owner, name, value=None, **attributes):
        result = ElementTree.SubElement(owner, "hkparam", name=name, **attributes)
        result.text = value
        return result

    def add_object(owner, serial, type_name=None):
        fields = {"class": type_name} if type_name else {}
        return ElementTree.SubElement(owner, "hkobject", name=ragdoll_id(serial), **fields)

    for owner, field, suffix in ((5, "parentIndices", "0"), (3, "boneToRigidBodyMap", "-1"),
                                 (5, "referencePose", "(0 35 70)(0 0 0 1)(1 1 1)")):
        values = record(owner).find(f"hkparam[@name='{field}']")
        values.set("numelements", "3")
        values.text += " " + suffix
    bones = record(5).find("hkparam[@name='bones']")
    bones.set("numelements", "3")
    param(add_object(bones, 27), "name", "Branch bone")
    unmapped = record(7).find(".//hkparam[@name='unmappedBones']")
    unmapped.set("numelements", "2")
    unmapped.text += " 2"

    record(6).find(".//hkparam[@name='shape']").text = ragdoll_id(30)
    compound = add_object(section, 30, "hkpListShape")
    slots = param(compound, "childInfo", numelements="4")
    for serial, shape_id in ((31, 34), (32, 35), (33, 26), (39, 38)):
        param(add_object(slots, serial), "shape", ragdoll_id(shape_id))
    param(compound, "numDisabledChildren", "1")
    param(compound, "enabledChildren", "11 0 0 0 0 0 0 0", type="hkFixedArray8")

    capsule = add_object(section, 34, "hkpCapsuleShape")
    param(capsule, "radius", "3.5")
    param(capsule, "vertexA", "(-7 0 0 0)")
    param(capsule, "vertexB", "(14 0 0 0)")
    wrapper = add_object(section, 35, "hkpConvexTranslateShape")
    param(wrapper, "translation", "(7 -14 21 0)")
    param(add_object(param(wrapper, "childShape"), 36), "childShape", ragdoll_id(37))
    box = add_object(section, 37, "hkpBoxShape")
    param(box, "halfExtents", "(10.5 14 3.5 0)")
    param(box, "radius", "3.5")
    plane = add_object(section, 38, "hkpPlaneShape")
    param(plane, "plane", "(0 0 1 0)")
    param(plane, "aabbHalfExtents", "(1 1 1 0)")

    source = run / "ragdoll-display.xml"
    document.write(source, encoding="utf-8", xml_declaration=True)
    return source


def check_branch_and_compound_display(run, module):
    source = write_display_fixture(run)
    bridge = import_module(f"{module}.hkx3_bridge")
    warnings = bridge.read_skeleton(source)["colliderWarnings"]
    assert len(warnings) == 1 and "hkpPlaneShape" in warnings[0], warnings

    scene = bpy.context.scene
    scene.unit_settings.scale_length = 0.5
    first = import_fixture(source, use_absolute_path=True)
    second = import_fixture(source, use_absolute_path=True)

    def check_shapes(name):
        colliders = check_ragdoll_display(bpy.context.scene.collection.children[name])
        assert set(colliders) == {ragdoll_id(34), ragdoll_id(37)}, colliders
        units = 69.99125 * bpy.context.scene.unit_settings.scale_length
        capsule = check_collider_mesh(colliders[ragdoll_id(34)], units, (-10.5, -3.5, -3.5), (17.5, 3.5, 3.5))
        for point in capsule:
            segment_x = max(-7, min(point.x, 14))
            assert isclose((point - Vector((segment_x, 0, 0))).length, 3.5, abs_tol=0.001)
        rounded = check_collider_mesh(colliders[ragdoll_id(37)], units, (-7, -31.5, 14), (21, 3.5, 28))
        for point in rounded:
            outside = Vector(max(0, abs(value) - half) for value, half in
                             zip(point - Vector((7, -14, 21)), (10.5, 14, 3.5), strict=True))
            assert outside.length <= 3.501, point
        return colliders[ragdoll_id(34)].matrix_world.translation.copy()

    first_rest = check_shapes(first)
    second_rest = check_shapes(second)
    check_position(first_rest, second_rest)
    rig, = scene.collection.children[first].objects
    root = rig.pose.bones["Animated bone"]
    root.location.x = 2
    root.rotation_mode = "QUATERNION"
    rotation = Quaternion((0, 0, 1), pi / 2)
    root.rotation_quaternion = rotation
    moved = rotation @ first_rest + Vector((2, 0, 0))
    check_position(check_shapes(first), moved)
    check_position(check_shapes(second), second_rest)

    bpy.context.view_layer.objects.active = rig
    preview = import_module(f"{module}.ragdoll_preview")
    assert preview.HKX3_PT_ragdoll_transforms.poll(bpy.context)
    manager = bpy.context.window_manager
    manager.hkx3_ragdoll_bone = "Bound bone"
    ragdoll_collection, = scene.collection.children[first].children
    generated, = ragdoll_collection.objects
    inspector = import_module(f"{module}.ragdoll_display")
    authored, evaluated = inspector.read_bone_transforms(generated, manager.hkx3_ragdoll_bone, 0.5)
    check_position(Vector(authored[0]), (140 / 69.99125, 0, 0))
    assert authored[1:] == ((0, 0, 0, 1), (1, 1, 1))
    check_position(Vector(evaluated[0]), moved * 0.5)
    check_position(Vector(evaluated[2]), (1, 1, 1))
    assert isclose(abs(evaluated[1][2]), 1, abs_tol=1e-5)

    path = run / "project" / "ragdoll-display.blend"
    assert bpy.ops.wm.save_as_mainfile(filepath=str(path)) == {"FINISHED"}
    assert bpy.ops.wm.open_mainfile(filepath=str(path)) == {"FINISHED"}
    check_position(check_shapes(first), moved)
    check_position(check_shapes(second), second_rest)


def write_physics_fixture(run):
    document = ElementTree.parse(run / "ragdoll.xml")
    section = document.find("hksection")

    def record(serial):
        return section.find(f"hkobject[@name='{ragdoll_id(serial)}']")

    def param(owner, name, text=None, **attributes):
        field = ElementTree.SubElement(owner, "hkparam", name=name, **attributes)
        field.text = text
        return field

    def add_object(owner, serial, class_name=None):
        attributes = {"class": class_name} if class_name else {}
        return ElementTree.SubElement(owner, "hkobject", name=ragdoll_id(serial), **attributes)

    # The bound child remains dynamic. The root supplies a fixed second body at its reference frame.
    fixed = deepcopy(record(6))
    for obj, serial in zip(fixed.iter("hkobject"), (40, 41, 42, 43), strict=True):
        obj.set("name", ragdoll_id(serial))
    fixed.find("hkparam[@name='name']").text = "Fixed root body"
    fixed.find(".//hkparam[@name='type']").text = "MOTION_FIXED"
    fixed.find(".//hkparam[@name='transform']").text = "(0 1 0)(-1 0 0)(0 0 1)(70 0 0)"
    fixed.find(".//hkparam[@name='inertiaAndMassInv']").text = "(0 0 0 0)"
    section.append(fixed)
    motion_state = record(6).find(f".//hkobject[@name='{ragdoll_id(19)}']")
    swept = add_object(param(motion_state, "sweptTransform"), 51)
    param(swept, "centerOfMassLocal", "(0 7 0 0)")
    param(swept, "centerOfMass0", "(63 140 0 0)")
    param(swept, "centerOfMass1", "(63 140 0 0)")
    for name in ("rotation0", "rotation1"):
        param(swept, name, "(0 0 0.70710678 0.70710678)")

    body_pair = f"{ragdoll_id(6)} {ragdoll_id(40)}"
    bodies = record(3).find("hkparam[@name='rigidBodies']")
    bodies.set("numelements", "2")
    bodies.text = body_pair
    record(3).find("hkparam[@name='boneToRigidBodyMap']").text = "1 0"
    param(record(3), "constraints", ragdoll_id(44), numelements="1")

    motor = add_object(section, 48, "hkpPositionConstraintMotor")
    for key, value in (("type", "TYPE_POSITION"), ("minForce", "-120"), ("maxForce", "240"), ("tau", "0.25"),
                       ("damping", "0.5"), ("proportionalRecoveryVelocity", "1.25"), ("constantRecoveryVelocity", "2")):
        param(motor, key, value)

    # The two definitions share one motor, but have separate editable joint fields.
    for instance_id, definition_id, first_inline, name, torque in (
        (44, 45, 60, "Ragdoll hinge", "20"), (46, 47, 70, "Companion hinge", "40"),
    ):
        instance = add_object(section, instance_id, "hkpConstraintInstance")
        param(instance, "name", name)
        param(instance, "data", ragdoll_id(definition_id))
        param(instance, "entities", body_pair, type="hkFixedArray2")
        definition = add_object(section, definition_id, "hkpLimitedHingeConstraintData")
        atoms = add_object(param(definition, "atoms"), first_inline)
        transforms = add_object(param(atoms, "transforms"), first_inline + 1)
        # These authored values expose normalization or a lossy units round trip on untouched lanes.
        param(transforms, "transformA", "(0.99995 0 0)(0 1 0)(0 0 1)(-70 0.037 0)")
        param(transforms, "transformB", "(0.99995 0 0)(0 1 0)(0 0 1)(70 0 0)")
        param(add_object(param(atoms, "2dAng"), first_inline + 2), "freeRotationAxis", "1")
        limit = add_object(param(atoms, "angLimit"), first_inline + 3)
        for key, value in (("isEnabled", "1"), ("limitAxis", "1"), ("minAngle", "-0.5"), ("maxAngle", "0.4843")):
            param(limit, key, value)
        friction = add_object(param(atoms, "angFriction"), first_inline + 4)
        for key, value in (("isEnabled", "1"), ("firstFrictionAxis", "1"), ("numFrictionAxes", "1"),
                           ("maxFrictionTorque", torque)):
            param(friction, key, value)
        control = add_object(param(atoms, "angMotor"), first_inline + 5)
        param(control, "isEnabled", "true")
        param(control, "motorAxis", "1")
        param(control, "motor", ragdoll_id(48))

    variants = record(1).find("hkparam[@name='namedVariants']")
    variants.set("numelements", "5")
    variant = add_object(variants, 52)
    param(variant, "name", "Companion physics")
    param(variant, "className", "hkpPhysicsData")
    param(variant, "variant", ragdoll_id(49))
    physics = add_object(section, 49, "hkpPhysicsData")
    param(physics, "systems", ragdoll_id(50), numelements="1")
    system = add_object(section, 50, "hkpPhysicsSystem")
    param(system, "rigidBodies", body_pair, numelements="2")
    param(system, "constraints", ragdoll_id(46), numelements="1")

    path = run / "ragdoll-physics.xml"
    document.write(path, encoding="utf-8", xml_declaration=True)
    return path


def check_metric_preview(run, module, physics_source):
    scale = 69.99125
    bridge = import_module(f"{module}.hkx3_bridge")
    preview = import_module(f"{module}.ragdoll_preview")
    scene = bpy.context.scene
    original = scene.unit_settings.scale_length, scene.render.fps, scene.render.fps_base
    original_gravity = scene.use_gravity, scene.gravity.copy()

    def posed_body(armature):
        bpy.context.view_layer.update()
        depsgraph = bpy.context.evaluated_depsgraph_get()
        return armature.evaluated_get(depsgraph).pose.bones["Bound bone"].matrix.copy()

    def start(source, metres_per_unit, fps, height_metres, ground=False):
        scene.unit_settings.scale_length = metres_per_unit
        scene.render.fps, scene.render.fps_base = fps, 1.0
        scene.use_gravity, scene.gravity = True, (0.0, 0.0, -9.81 / metres_per_unit)
        name = import_fixture(source, use_absolute_path=True, create_ground_plane=ground)
        collection = scene.collection.children[name]
        animation, = collection.objects
        ragdoll, = collection.children
        rig = next(obj for obj in ragdoll.objects if obj.type == "ARMATURE")
        bpy.context.view_layer.objects.active = animation
        animation.select_set(True)
        animation.pose.bones["Animated bone"].location.z = height_metres / metres_per_unit
        scene.frame_set(9)
        scene.frame_set(10)
        bpy.context.view_layer.update()
        assert bpy.ops.hkx3.simulate_ragdoll() == {"FINISHED"}
        assert preview._run.solver.backend == "Jolt Physics"
        return rig

    def write_metric_source(source, filename, with_motor):
        document = ElementTree.parse(source)

        def record(serial):
            return document.find(f".//hkobject[@name='{ragdoll_id(serial)}']")

        def set_field(owner, name, value):
            field = owner.find(f"hkparam[@name='{name}']")
            if field is None:
                field = ElementTree.SubElement(owner, "hkparam", name=name)
            field.text = None if value is None else str(value)
            return field

        for serial, inline in ((6, 90), (40, 91)) if with_motor else ((6, 90),):
            material = ElementTree.SubElement(set_field(record(serial), "material", None),
                                              "hkobject", name=ragdoll_id(inline))
            set_field(material, "responseType", "RESPONSE_SIMPLE_CONTACT")
            set_field(material, "friction", "0.5")
        # Deliberately choose moments very different from a 0.10 m sphere's inferred inertia.
        inverse = 1 / scale ** 2
        motion = record(18)
        set_field(motion, "type", "MOTION_BOX_INERTIA")
        set_field(motion, "inertiaAndMassInv", f"({inverse / 2} {inverse / 3} {inverse / 4} 0.5)")
        # XML exposes the word as IEEE Half. The physics reader decodes the
        # same high binary32 word as Havok half (0x3f00 -> 0.5, 0x3f80 -> 1).
        set_field(motion, "gravityFactor", "0" if with_motor else "1.75")
        set_field(record(19), "timeFactor", "1.875")
        set_field(record(26), "radius", "7")
        if with_motor:
            set_field(record(51), "centerOfMassLocal", "(0 0 0 0)")
            set_field(record(61), "transformA", "(1 0 0)(0 1 0)(0 0 1)(0 0 0)")
            set_field(record(61), "transformB", "(1 0 0)(0 1 0)(0 0 1)(140 0 0)")
            set_field(record(62), "freeRotationAxis", "2")
            set_field(record(63), "limitAxis", "2")
            set_field(record(63), "minAngle", -pi / 2)
            set_field(record(63), "maxAngle", pi / 2)
            set_field(record(64), "isEnabled", "0")
            set_field(record(65), "motorAxis", "2")
            motor = record(48)
            motor.set("class", "hkpVelocityConstraintMotor")
            set_field(motor, "type", "TYPE_VELOCITY")
            set_field(motor, "minForce", -5 * scale ** 2)
            set_field(motor, "maxForce", 5 * scale ** 2)
            set_field(motor, "tau", "1")
            set_field(motor, "velocityTarget", "1")
            set_field(motor, "useVelocityTargetFromConstraintTargets", "false")
        result = run / filename
        document.write(result, encoding="utf-8", xml_declaration=True)
        return result

    fall = write_metric_source(run / "ragdoll.xml", "metric-drop.xml", False)
    driven = write_metric_source(physics_source, "metric-motor.xml", True)

    drop, = bridge.read_ragdoll_simulation(fall)["bodies"]
    drop_shape, = drop["shapeOccurrences"]
    drop_body = drop["liveMotion"]
    assert isclose(drop_shape["shape"]["radiusMetres"], 7 / scale, rel_tol=1e-6)
    assert drop_body["massKilograms"] == 2.0
    assert drop_body["gravityMultiplier"] == 0.5
    for i, row in enumerate(drop_body["inertiaAtCenterOfMassKgM2"]):
        for j, lane in enumerate(row):
            assert isclose(lane, (2.0, 3.0, 4.0)[i] if i == j else 0.0, abs_tol=1e-6)

    for metres_per_unit, fps in ((0.25, 24), (2.0, 48), (0.25, 60)):
        rig = start(fall, metres_per_unit, fps, height_metres=3.0, ground=True)
        z = [posed_body(rig).translation.z * metres_per_unit]
        assert isclose(z[0], 3.0, abs_tol=1e-5)
        for offset in (fps // 4, fps // 2):
            scene.frame_set(10 + offset)
            z.append(posed_body(rig).translation.z * metres_per_unit)
        gravity = (2 * z[1] - z[0] - z[2]) / 0.25 ** 2
        assert isclose(gravity, 4.905, abs_tol=0.005), (metres_per_unit, fps, gravity, z)
        expected_drop = 0.5 * 4.905 * 0.5 * (0.5 + 1 / 240)
        assert isclose(z[0] - z[2], expected_drop, abs_tol=2e-5), (metres_per_unit, fps, z)
        scene.frame_set(10 + 3 * fps)
        support = posed_body(rig).translation.z * metres_per_unit
        scene.frame_set(11 + 3 * fps)
        settled = posed_body(rig).translation.z * metres_per_unit
        # The authored floor tops out 1 mm below the reference sphere and the
        # preview configures a 5 mm contact penetration slop.
        assert -0.0065 <= support <= 0.001 and isclose(settled, support, abs_tol=1e-5), (support, settled)
        assert bpy.ops.hkx3.pose_ragdoll() == {"FINISHED"}
        print(f"Metric drop at {metres_per_unit} m/BU, {fps} fps: g={gravity:.6f} m/s², "
              f"vertical displacement after 0.5 s={z[2]-z[0]:.6f} m, supported center Z={support:.6f} m.")

    joint, = bridge.read_ragdoll_simulation(driven)["joints"]
    slot, = joint["motorSlots"]
    motor = slot["metricParameters"]
    assert isclose(joint["frameB"]["translationMetres"][0], 140 / scale, rel_tol=1e-6)
    assert isclose(joint["hingeLimit"]["maxDegrees"], 90, abs_tol=1e-5)
    assert isclose(motor["maxEffort"], 5, abs_tol=1e-6)
    assert isclose(motor["velocityTarget"], 180 / pi, abs_tol=1e-5)

    rig = start(driven, 0.25, 120, height_metres=0.0)
    rest = posed_body(rig)

    def angle_at(offset):
        scene.frame_set(10 + offset)
        rotation = rest.to_quaternion().rotation_difference(posed_body(rig).to_quaternion())
        return 2 * atan2(rotation.z, rotation.w)

    quarter, half = angle_at(30), angle_at(60)
    acceleration = (half - 2 * quarter) / 0.25 ** 2
    rate = (angle_at(150) - angle_at(120)) / 0.25
    assert isclose(acceleration, 5 / 4, abs_tol=0.005), (acceleration, quarter, half)
    assert isclose(rate, 1, abs_tol=0.005), rate
    assert bpy.ops.hkx3.pose_ragdoll() == {"FINISHED"}
    print(f"Metric hinge: angular acceleration={acceleration:.6f} rad/s² at 5 N·m on 4 kg·m², "
          f"settled speed={rate:.6f} rad/s for a stored target of 1 rad/s.")
    scene.unit_settings.scale_length, scene.render.fps, scene.render.fps_base = original
    scene.use_gravity, scene.gravity = original_gravity


def check_physics_editing(run, module, source):
    source = write_simulation_fixture(source, "ragdoll-editable-simulation.xml",
                                      ((6, 18, 19, 53), (40, 42, 43, 54)))
    source_bytes = source.read_bytes()
    name = import_fixture(source, use_absolute_path=True, create_ground_plane=True)
    inspector = import_module(f"{module}.ragdoll_physics")
    bridge = import_module(f"{module}.hkx3_bridge")

    def collect():
        collection = bpy.context.scene.collection.children[name]
        ragdoll, = collection.children
        physics, = [child for child in ragdoll.children if child.get("hkx_ragdoll_physics")]
        fields = {(item.object_id, item.field_key): item for item in physics.hkx3_physics_values}
        markers = [obj for obj in ragdoll.all_objects if obj.get("hkx_physics_marker")]
        return collection, ragdoll, physics, fields, markers

    def select(obj):
        bpy.context.view_layer.objects.active = obj
        obj.select_set(True)
        bpy.context.view_layer.update()
        assert obj.select_get()

    def for_owner(markers, role, serial):
        return [obj for obj in markers if obj["hkx_physics_marker"] == role
                and obj["hkx_physics_object_id"] == ragdoll_id(serial)]

    def try_export(path, **kwargs):
        return bpy.ops.export_scene.hkx3(filepath=str(path), **kwargs)

    def reject_export(path, diagnostic, **kwargs):
        try:
            result = try_export(path, **kwargs)
        except RuntimeError as error:
            assert diagnostic in str(error).lower(), str(error)
        else:
            raise AssertionError(f"Export unexpectedly returned {result} for {path}")

    def field_map(xml):
        objects = {obj.get("name"): obj for obj in ElementTree.parse(xml).iter("hkobject")}

        def field(serial, label):
            return objects[ragdoll_id(serial)].find(f".//hkparam[@name='{label}']").text

        return field

    def real_components(text):
        return tuple(map(float, text.replace("(", " ").replace(")", " ").split()))

    def packed_components(text):
        values = real_components(text)
        return pack(f"<{len(values)}f", *values)

    collection, _, physics, _, markers = collect()
    animation, = collection.objects
    select(animation)
    assert markers and not bpy.ops.hkx3.load_physics.poll()
    for marker in markers:
        if marker.get("hkx_physics_marker") == "body":
            for key in ("hkx_physics_marker", "hkx_physics_object_id", "hkx_physics_body"):
                if key in marker:
                    del marker[key]
            marker.hide_select = True
    bpy.data.collections.remove(physics)
    legacy = run / "project" / "legacy-ragdoll.blend"
    assert bpy.ops.wm.save_as_mainfile(filepath=str(legacy)) == {"FINISHED"}
    assert bpy.ops.wm.open_mainfile(filepath=str(legacy)) == {"FINISHED"}
    assert bpy.ops.hkx3.load_physics.poll()
    assert bpy.ops.hkx3.load_physics() == {"FINISHED"}
    assert not bpy.ops.hkx3.load_physics.poll() and source.read_bytes() == source_bytes

    collection, ragdoll, physics, fields, markers = collect()
    motion, = for_owner(markers, "body", 6)
    select(motion)
    assert inspector.HKX3_PT_ragdoll_physics.poll(bpy.context)
    joints = for_owner(markers, "joint", 45)
    assert {obj["hkx_physics_endpoint"] for obj in joints} == {"A", "B"}
    assert all(obj["hkx_physics_joint_id"] == ragdoll_id(44) for obj in joints)
    motor_slots = for_owner(markers, "motor", 48)
    assert {obj["hkx_physics_joint_id"] for obj in motor_slots} == {ragdoll_id(44), ragdoll_id(46)}
    assert all(obj["hkx_physics_motor_slot"] == 0 for obj in motor_slots)
    assert all(obj.visible_get() and not obj.hide_select and obj.rigid_body is None for obj in markers)
    assert all(obj.type == "MESH" and len(obj.data.polygons) for obj in markers if obj.get("hkx_physics_marker") != "body")
    assert (ragdoll_id(6), "inertiaXX") not in fields and (ragdoll_id(40), "massKg") not in fields
    inventory = inspector.authored_physics(ragdoll)
    body = next(record for record in inventory["records"] if record["objectId"] == ragdoll_id(6))
    inertia = {field["key"]: field for field in body["fields"]}["inertiaXX"]
    assert not inertia["editable"] and inertia["value"] > 0

    rig, = [obj for obj in ragdoll.objects if obj.type == "ARMATURE"]
    depsgraph = bpy.context.evaluated_depsgraph_get()
    rig_pose = rig.evaluated_get(depsgraph)
    metres_per_unit = bpy.context.scene.unit_settings.scale_length
    bound_frame = rig_pose.matrix_world @ rig_pose.pose.bones["Bound bone"].matrix
    check_position(motion.evaluated_get(depsgraph).matrix_world.translation, bound_frame.translation)

    desired = {
        (ragdoll_id(6), "massKg"): 4.0,
        (ragdoll_id(45), "minDegrees"): -15.0,
        (ragdoll_id(45), "maxFrictionTorqueNewtonMetres"): 0.03,
        (ragdoll_id(45), "frameA.positionX"): -0.8,
        (ragdoll_id(48), "tau"): 0.75,
    }
    for key, value in desired.items():
        fields[key].value = value
    assert source.read_bytes() == source_bytes
    patches = inspector.physics_patches(ragdoll)
    assert len(patches) == 3
    assert {(item["objectId"], key) for item in patches for key in item["values"]} == desired.keys()
    bpy.context.view_layer.update()
    joint_a, = [obj for obj in joints if obj["hkx_physics_endpoint"] == "A"]
    depsgraph = bpy.context.evaluated_depsgraph_get()
    check_position(joint_a.evaluated_get(depsgraph).matrix_world.translation,
                   bound_frame @ Vector((-0.8 / metres_per_unit, 0.037 / (69.99125 * metres_per_unit), 0)))

    animation, = collection.objects
    animation.pose.bones["Animated bone"].location.z = 2.0
    ground_plane(name).location.z -= 1.0
    scene = bpy.context.scene
    scene.frame_set(15)
    select(animation)
    assert bpy.ops.hkx3.simulate_ragdoll() == {"FINISHED"}
    preview = import_module(f"{module}.ragdoll_preview")
    assert preview._run.solver.backend == "Jolt Physics"
    state = preview._run.solver._world.body_states()[0]
    assert isclose(state.mass, 4.0, abs_tol=1e-6)
    scene.frame_set(19)
    assert bpy.ops.hkx3.pose_ragdoll.poll()
    assert source.read_bytes() == source_bytes
    blend = run / "project" / "physics-edits.blend"
    assert bpy.ops.wm.save_as_mainfile(filepath=str(blend)) == {"FINISHED"}
    assert bpy.ops.wm.open_mainfile(filepath=str(blend)) == {"FINISHED"}
    collection, ragdoll, _, fields, markers = collect()
    for key, value in desired.items():
        assert isclose(fields[key].value, value, abs_tol=1e-6)
    select(for_owner(markers, "motor", 48)[0])
    assert inspector.HKX3_PT_ragdoll_physics.poll(bpy.context)
    assert source.read_bytes() == source_bytes

    source_digest = sha256(source_bytes).hexdigest()
    assert collection["hkx_source_path"] == str(source)
    assert collection["hkx_snapshot_sha256"] == source_digest
    rejected = run / "reject-stale.hkx.xml"
    try:
        source.write_bytes(source_bytes + b"\n")
        reject_export(rejected, "digest", export_format="XML")
        assert not rejected.exists() and collection["hkx_snapshot_sha256"] == source_digest
    finally:
        source.write_bytes(source_bytes)

    xml = run / "edited-physics.hkx.xml"
    existing_output = b"previous destination contents\n"
    xml.write_bytes(existing_output)
    minimum = fields[ragdoll_id(45), "minDegrees"]
    minimum.value = 80.0
    try:
        reject_export(xml, "limits must be ordered", export_format="XML")
        assert xml.read_bytes() == existing_output and collection["hkx_snapshot_sha256"] == source_digest
    finally:
        minimum.value = desired[ragdoll_id(45), "minDegrees"]
    assert try_export(xml, export_format="XML") == {"FINISHED"}
    assert collection["hkx_source_path"] == str(xml)
    assert collection["hkx_snapshot_sha256"] == sha256(xml.read_bytes()).hexdigest()
    assert inspector.physics_patches(ragdoll) == []
    original = field_map(source)
    edited = field_map(xml)
    assert real_components(edited(6, "inertiaAndMassInv")) == (1.0, 1.0, 1.0, 0.25)
    assert isclose(float(edited(63, "minAngle")), -pi / 12, abs_tol=1e-6)
    assert packed_components(edited(63, "maxAngle")) == packed_components(original(63, "maxAngle"))
    assert isclose(float(edited(64, "maxFrictionTorque")), 0.03 * 69.99125 ** 2, rel_tol=1e-6)
    frame_a = packed_components(edited(61, "transformA"))
    original_frame_a = packed_components(original(61, "transformA"))
    assert isclose(real_components(edited(61, "transformA"))[-3], -0.8 * 69.99125, rel_tol=1e-6)
    assert frame_a[:-12] == original_frame_a[:-12] and frame_a[-8:] == original_frame_a[-8:]
    assert packed_components(edited(61, "transformB")) == packed_components(original(61, "transformB"))
    assert float(edited(74, "maxFrictionTorque")) == float(original(74, "maxFrictionTorque"))
    assert float(edited(48, "tau")) == 0.75
    for motor_atom in (65, 75):
        assert edited(motor_atom, "motor") == original(motor_atom, "motor") == ragdoll_id(48)
    assert packed_components(edited(6, "transform")) == packed_components(original(6, "transform"))
    assert packed_components(edited(40, "transform")) == packed_components(original(40, "transform"))
    assert packed_components(edited(6, "centerOfMassLocal")) == packed_components(original(6, "centerOfMassLocal"))
    assert "HKX Ground" not in xml.read_text() and source.read_bytes() == source_bytes

    xml_digest = sha256(xml.read_bytes()).hexdigest()
    delivery = run / "delivery-physics.hkx"
    delivery_sidecar = delivery.with_name(delivery.name + ".ids.json")
    delivery_sidecar.write_bytes(b"unrelated sidecar\n")
    assert try_export(delivery, export_format="BINARY", write_sidecar=False) == {"FINISHED"}
    assert delivery.is_file() and delivery_sidecar.read_bytes() == b"unrelated sidecar\n"
    assert collection["hkx_source_path"] == str(xml) and collection["hkx_snapshot_sha256"] == xml_digest

    binary = run / "edited-physics.hkx"
    assert try_export(binary, export_format="BINARY", write_sidecar=True) == {"FINISHED"}
    sidecar = binary.with_name(binary.name + ".ids.json")
    sidecar_bytes = sidecar.read_bytes()
    payload = json.loads(sidecar_bytes)
    digest = sha256(binary.read_bytes()).hexdigest()
    assert payload["hkxSha256"] == digest
    assert collection["hkx_source_path"] == str(binary) and collection["hkx_snapshot_sha256"] == digest
    reopened = bridge.read_skeleton(binary)
    assert reopened["persistedSnapshotSha256"] == digest and reopened["rootObjectId"] == ragdoll_id(1)
    motor = next(record for record in reopened["ragdoll"]["physics"]["records"] if record["objectId"] == ragdoll_id(48))
    assert next(field["value"] for field in motor["fields"] if field["key"] == "tau") == 0.75
    assert sidecar.read_bytes() == sidecar_bytes
    reject_export(binary, "source", export_format="BINARY", write_sidecar=False)
    assert sha256(binary.read_bytes()).hexdigest() == digest and sidecar.read_bytes() == sidecar_bytes

    failed = run / "rejected-physics.hkx.xml"
    try:
        sidecar.unlink()
        reject_export(failed, "sidecar", export_format="XML")
        assert not failed.exists() and not sidecar.exists()

        # A valid sidecar can swap definitions while preserving the set of all UUIDs.
        swapped = deepcopy(payload)
        definition_ids = {UUID(ragdoll_id(serial)) for serial in (45, 47)}
        first, second = (entry for entry in swapped["objects"] if UUID(entry["id"]) in definition_ids)
        first["id"], second["id"] = second["id"], first["id"]
        sidecar.write_text(json.dumps(swapped), encoding="utf-8")
        reject_export(failed, "uuid", export_format="XML")
        assert not failed.exists()

        for entry in payload["objects"]:
            if UUID(entry["id"]) == UUID(ragdoll_id(48)):
                entry["id"] = ragdoll_id(149)
                break
        else:
            raise AssertionError("The published binary sidecar lost the shared motor UUID.")
        sidecar.write_text(json.dumps(payload), encoding="utf-8")
        reject_export(failed, "uuid", export_format="XML")
        assert not failed.exists() and collection["hkx_snapshot_sha256"] == digest
    finally:
        sidecar.write_bytes(sidecar_bytes)


def main():
    arguments = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    if len(arguments) != 3:
        raise ValueError("Expected -- ZIP FIXTURE RUN_DIRECTORY")
    archive, fixture, run = (Path(argument).resolve(strict=True) for argument in arguments)
    assert bpy.app.background and not bpy.app.online_access
    check_archive(archive)
    tests = Path(__file__).parent
    jolt_tests = run_path(str(tests / "test_jolt_runtime.py"))
    with ZipFile(archive) as package:
        jolt_members = jolt_tests["check_jolt_archive"](package)

    prefs = bpy.context.preferences
    profile = run / "blender"
    config = Path(bpy.utils.user_resource("CONFIG")).resolve()
    repository = next(repo for repo in prefs.extensions.repos if repo.module == "user_default")
    for path in (repository.directory, config):
        assert Path(path).resolve().is_relative_to(profile), f"Expected an isolated Blender profile in {profile}, got {path}"

    module = f"bl_ext.{repository.module}.hkx3"
    check_registration(module, False)
    assert bpy.ops.extensions.package_install_files(
        filepath=str(archive), repo=repository.module, enable_on_install=False
    ) == {"FINISHED"}
    jolt_libraries = {platform: (Path(repository.directory) / "hkx3" / member).resolve(strict=True)
                      for platform, member in jolt_members.items()}
    assert all(library.is_relative_to(profile) for library in jolt_libraries.values()), profile
    jolt_library = jolt_libraries[jolt_tests["current_platform"]()]
    with jolt_tests["without_library"](jolt_library):
        assert bpy.ops.preferences.addon_enable(module=module) == {"FINISHED"}
        check_registration(module, True)
        jolt_tests["check_missing_library"](module, jolt_library)
    properties = bpy.ops.import_scene.hkx3.get_rna_type().properties
    assert "native_bodies" not in bpy.ops.hkx3.simulate_ragdoll.get_rna_type().properties
    assert {"*.hkx", "*.xml"} <= set(properties["filter_glob"].default.split(";"))
    absolute_option = properties["use_absolute_path"]
    assert absolute_option.default is False and absolute_option.is_skip_save
    ground_option = properties["create_ground_plane"]
    assert ground_option.name == "Create Ground Plane" and ground_option.default is False and ground_option.is_skip_save

    history = config / "recent-files.txt"
    home = Path.home()
    assert not bpy.data.is_saved and not history.exists()

    source = run / "import-fixture.HkX"
    sidecar = source.with_name(source.name + ".ids.json")
    assert not source.exists() and not sidecar.exists()
    copyfile(fixture, source)
    source_bytes = source.read_bytes()
    first = import_fixture(source)
    _, digest, root, bones = read_linkage(first)
    linkage = (digest, root, bones)
    assert digest == sha256(source_bytes).hexdigest()
    check_linkage(first, source, linkage, home)
    sidecar_bytes = sidecar.read_bytes()
    identity = json.loads(sidecar_bytes)
    assert identity["version"] == 3 and identity["hkxSha256"] == digest
    imported_ids = {UUID(root)} | {UUID(value) for value in bones.values()}
    assert len(imported_ids) == 3 and imported_ids <= {UUID(entry["id"]) for entry in identity["objects"]}
    # Valid extra whitespace reveals a rewrite even if the generated IDs are unchanged.
    sidecar_bytes += b"\n"
    sidecar.write_bytes(sidecar_bytes)

    absolute = import_fixture(source, use_absolute_path=True)
    check_linkage(absolute, source, linkage)

    xml_bytes = (run / "skeleton.xml").read_bytes()
    relative_linkages = import_xml_fixtures(run, xml_bytes, home)
    relative_linkages[first] = source, linkage, home
    check_xml_ids(run, xml_bytes)
    ragdoll_linkages = check_ragdoll_fixtures(run)

    recent_directory = run / "history" / "recent"
    recent_directory.mkdir(parents=True)
    config.mkdir(parents=True, exist_ok=True)
    history.write_text(f"\n{recent_directory / 'previous.blend'}\n", encoding="utf-8")
    recent = import_fixture(source)
    check_linkage(recent, source, linkage, recent_directory)
    relative_linkages[recent] = source, linkage, recent_directory
    history.unlink()

    invalid = run / "invalid.hkx"
    invalid.write_text("<not-hkx/>", encoding="utf-8")
    check_rejected(invalid, "Unsupported XML root")
    missing = run / "missing.hkx"
    check_rejected(missing, missing.name)

    prefs.filepaths.file_preview_type = "NONE"
    project = run / "project"
    project.mkdir()
    bad_destination = project / "directory.blend"
    bad_destination.mkdir()
    try:
        bpy.ops.wm.save_as_mainfile(filepath=str(bad_destination), check_existing=False)
    except RuntimeError as error:
        if sys.platform != "win32":
            assert "is a directory" in str(error), str(error)
        assert bad_destination.is_dir()
    else:
        raise AssertionError("Expected saving to a directory to fail")
    assert not bpy.data.is_saved
    check_relative_linkages(relative_linkages)
    check_linkage(absolute, source, linkage)

    blend = project / "imported.blend"
    assert bpy.ops.wm.save_as_mainfile(filepath=str(blend)) == {"FINISHED"}
    check_relative_linkages(relative_linkages, blend.parent)
    check_linkage(absolute, source, linkage)

    copied = recent_directory / "copied.blend"
    assert bpy.ops.wm.save_as_mainfile(filepath=str(copied), copy=True) == {"FINISHED"}
    assert bpy.data.filepath == str(blend)
    check_relative_linkages(relative_linkages, blend.parent)
    check_linkage(absolute, source, linkage)

    assert bpy.ops.preferences.addon_disable(module=module) == {"FINISHED"}
    check_registration(module, False)
    for saved in (copied, blend):
        assert bpy.ops.wm.open_mainfile(filepath=str(saved)) == {"FINISHED"}
        check_registration(module, False)
        check_relative_linkages(relative_linkages, saved.parent)
        check_linkage(absolute, source, linkage)

    assert bpy.ops.preferences.addon_enable(module=module) == {"FINISHED"}
    check_registration(module, True)
    second = import_fixture("//../import-fixture.HkX")
    assert second != first and read_linkage(second) == read_linkage(first)
    check_linkage(second, source, linkage, blend.parent)
    relative_linkages[second] = source, linkage, blend.parent

    relocated = recent_directory / "relocated.blend"
    assert bpy.ops.wm.save_as_mainfile(filepath=str(relocated)) == {"FINISHED"}
    assert bpy.ops.wm.open_mainfile(filepath=str(relocated)) == {"FINISHED"}
    check_relative_linkages(relative_linkages, relocated.parent)
    check_linkage(absolute, source, linkage)
    for name, ragdoll_source in ragdoll_linkages.items():
        check_ragdoll_linkage(name, ragdoll_source)

    simulation_source = write_simulation_fixture(run / "ragdoll.xml", "ragdoll-simulate.xml", ((6, 18, 19, 53),))
    with jolt_tests["without_library"](jolt_library):
        simulation_name = import_fixture(simulation_source, use_absolute_path=True)
        collection = bpy.context.scene.collection.children[simulation_name]
        animation = select_animation(collection)
        animation.pose.bones["Animated bone"].location.x = 1.0
        assert set(check_ragdoll_display(collection)) == {ragdoll_id(26)}
        ragdoll, = collection.children
        rig, = ragdoll.objects
        depsgraph = bpy.context.evaluated_depsgraph_get()
        posed = rig.evaluated_get(depsgraph).pose.bones["Bound bone"].matrix.translation
        units = 69.99125 * bpy.context.scene.unit_settings.scale_length
        check_position(posed, (1 + 70 / units, 140 / units, 0))
        reject_simulation(module, "missing", jolt_library.name)
        inspector = import_module(f"{module}.ragdoll_physics")
        assert inspector.authored_physics(ragdoll)["records"]
        original = simulation_source.read_bytes()
        offline_output = run / "while-jolt-missing.hkx"
        assert bpy.ops.export_scene.hkx3(filepath=str(offline_output), export_format="BINARY",
                                        write_sidecar=False) == {"FINISHED"}
        assert offline_output.is_file()
        assert simulation_source.read_bytes() == original
        animation.pose.bones["Animated bone"].location.x = 0.0

    assert bpy.ops.preferences.addon_disable(module=module) == {"FINISHED"}
    check_registration(module, False)
    assert bpy.ops.extensions.package_install_files(filepath=str(archive), repo=repository.module,
                                                     enable_on_install=False) == {"FINISHED"}
    assert bpy.ops.preferences.addon_enable(module=module) == {"FINISHED"}
    check_registration(module, True)
    def reject_preview(*parts):
        reject_simulation(module, *parts)

    select_animation(bpy.context.scene.collection.children[simulation_name])
    jolt_tests["run"](module, jolt_libraries, run, reject_preview)
    check_ragdoll_preview(bpy.context.scene.collection.children[simulation_name], module)
    check_ground_planes(run, source, simulation_source, simulation_name)
    check_branch_and_compound_display(run, module)
    physics_source = write_physics_fixture(run)
    projection = run_path(str(tests / "test_ragdoll_preview_projection.py"))
    bridge = import_module(f"{module}.hkx3_bridge")
    projection["check_slider_projection"](run, bridge.read_ragdoll_simulation, physics_source, ragdoll_id)
    saved_source = projection["check_jolt_body_projection"](run, bridge.read_ragdoll_simulation, physics_source, ragdoll_id)
    run_path(str(tests / "test_jolt_joint_projection.py"))["run"](run, bridge, physics_source, ragdoll_id)
    check_metric_preview(run, module, physics_source)
    check_physics_editing(run, module, physics_source)
    run_path(str(tests / "test_ragdoll_body_spans.py"))["run"](run, module, import_fixture, ragdoll_id, physics_source)
    body_fixtures = run_path(str(tests / "test_ragdoll_body_display.py"))
    run_path(str(tests / "test_jolt_bodies.py"))["run"](module, run, saved_source, import_fixture, ragdoll_id, body_fixtures)
    run_path(str(tests / "test_jolt_contact_policy.py"))["run"](module)
    run_path(str(tests / "test_jolt_handoff.py"))["run"](run, module, import_fixture, ragdoll_id)
    run_path(str(tests / "test_jolt_joint_limits.py"))["run"](module, run, physics_source, import_fixture, ragdoll_id)
    run_path(str(tests / "test_jolt_motor_projection.py"))["run"](
        module, run, physics_source, import_fixture, ragdoll_id, reject_preview
    )
    run_path(str(tests / "test_ragdoll_pose.py"))["run"](
        import_module(f"{module}.skeleton_projection"), import_module(f"{module}.ragdoll_pose")
    )
    body_fixtures["run"](run, module, import_fixture, ragdoll_id)
    assert source.read_bytes() == source_bytes and sidecar.read_bytes() == sidecar_bytes
    print(f"HKX3 installed extension smoke test passed on Blender {bpy.app.version_string}.", flush=True)


if __name__ == "__main__":
    main()
