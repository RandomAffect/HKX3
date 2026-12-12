# SPDX-License-Identifier: GPL-3.0-only

"""Verify selectable body spans and the verified, undoable legacy migration."""

from copy import deepcopy
from importlib import import_module
import json
from math import isclose
from xml.etree import ElementTree

import bpy


def _write_fixture(source, ragdoll_id):
    document = ElementTree.parse(source)
    section = document.find("hksection")

    def record(serial):
        return section.find(f"hkobject[@name='{ragdoll_id(serial)}']")

    # The extra leaf shares the root body and has the same authored model-space transform.
    for serial, name, text in ((5, "parentIndices", "0"), (3, "boneToRigidBodyMap", "1"),
                               (5, "referencePose", "(0 0 0)(0 0 0 1)(1 1 1)")):
        field = record(serial).find(f"hkparam[@name='{name}']")
        field.set("numelements", "3")
        field.text += " " + text
    field = record(5).find("hkparam[@name='bones']")
    field.set("numelements", "3")
    bone = ElementTree.SubElement(field, "hkobject", name=ragdoll_id(80))
    ElementTree.SubElement(bone, "hkparam", name="name").text = "Shared body leaf"
    field = record(7).find(".//hkparam[@name='unmappedBones']")
    field.set("numelements", "2")
    field.text += " 2"

    companion = deepcopy(record(40))
    for obj, serial in zip(companion.iter("hkobject"), range(81, 85), strict=True):
        obj.set("name", ragdoll_id(serial))
    companion.find("hkparam[@name='name']").text = "Unbound companion"
    companion.find(".//hkparam[@name='transform']").text = "(1 0 0)(0 1 0)(0 0 1)(0 0 200)"
    section.append(companion)
    field = record(50).find("hkparam[@name='rigidBodies']")
    field.set("numelements", "3")
    field.text += " " + ragdoll_id(81)

    motion = record(6).find("hkparam[@name='motion']/hkobject")
    saved = deepcopy(motion)
    for obj, serial in zip(saved.iter("hkobject"), range(85, 88), strict=True):
        obj.set("name", ragdoll_id(serial))
    saved.set("class", "hkpMaxSizeMotion")
    saved.find("hkparam[@name='type']").text = "MOTION_BOX_INERTIA"
    saved.find("hkparam[@name='inertiaAndMassInv']").text = "(1 1 1 0.5)"
    section.append(saved)
    ElementTree.SubElement(motion, "hkparam", name="savedMotion").text = ragdoll_id(85)
    destination = source.with_name("ragdoll-body-spans.xml")
    document.write(destination, encoding="utf-8", xml_declaration=True)
    return destination


def _imported(name, inspector):
    collection = bpy.context.scene.collection.children[name]
    ragdoll, = collection.children
    return collection, ragdoll, inspector.physics_collection(ragdoll)


def _select(obj):
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj
    assert obj.select_get()


def _check_layout(name, inspector, ids):
    _, ragdoll, collection = _imported(name, inspector)
    span_owners = {obj["hkx_physics_object_id"]: obj for obj in ragdoll.all_objects if "hkx_physics_body" in obj}
    assert span_owners.keys() == {ids(6), ids(40), ids(81)}
    leaf, span, fallback = (span_owners[ids(index)] for index in (6, 40, 81))
    assert leaf.get("hkx_bone_object_id") == ids(17)
    assert (span.get("hkx_parent_bone_object_id"), span.get("hkx_child_bone_object_id")) == (ids(16), ids(17))
    assert fallback.get("hkx_physics_marker") == "mass" and fallback.type == "MESH"
    aliases = [obj for obj in ragdoll.all_objects if obj.get("hkx_physics_object_id") == ids(40) and obj != span]
    assert len(aliases) == 2 and {obj.type for obj in aliases} == {"EMPTY", "MESH"}
    assert all("hkx_physics_body" not in alias for alias in aliases)
    for obj in (leaf, span, fallback, *aliases):
        assert obj.visible_get() and not obj.hide_select and obj.rigid_body is None
        assert all(obj.lock_location) and all(obj.lock_rotation) and all(obj.lock_scale)
        _select(obj)
        assert inspector.HKX3_PT_ragdoll_physics.poll(bpy.context)
        assert inspector.physics_owner(bpy.context.scene, obj) == ragdoll
    split = json.loads(collection["hkx_authored_physics"].as_string())
    assert all(isinstance(identity, str) for identity in split["bodies"])
    assert all(not isinstance(row, dict) or row["kind"] != "body" for row in split["records"])
    physics = inspector.authored_physics(ragdoll)
    bodies = {body["objectId"]: body for body in physics["bodies"]}
    assert bodies[ids(6)]["shapeObjectId"] == ids(26)
    assert bodies[ids(6)]["motionObjectId"] == ids(18) and bodies[ids(6)]["savedMotionObjectId"] == ids(85)
    assert bodies[ids(81)]["boneObjectId"] is None
    fields = {(entry.object_id, entry.field_key): entry for entry in collection.hkx3_physics_values}
    for row in (json.loads(obj["hkx_physics_body"])["record"] for obj in span_owners.values()):
        assert all((row["objectId"], field["key"]) not in fields for field in row["fields"]
                   if field["key"].startswith(("inertia", "savedInertia", "centerOfMass")))
    assert not any(obj.get("hkx_inertia_box") for obj in ragdoll.all_objects)
    return fields


def _legacy_editor(name, inspector, ids):
    _, ragdoll, collection = _imported(name, inspector)
    snapshot = inspector.authored_physics(ragdoll)
    for body in snapshot["bodies"]:
        for key in ("shapeObjectId", "motionObjectId", "savedMotionObjectId"):
            del body[key]
    text = collection["hkx_authored_physics"]
    text.clear()
    text.write(json.dumps(snapshot))
    del collection["hkx_physics_body_layout"]
    for obj in ragdoll.all_objects:
        if "hkx_physics_body" in obj:
            del obj["hkx_physics_body"]
        if obj.get("hkx_physics_marker") == "body":
            del obj["hkx_physics_marker"]
            del obj["hkx_physics_object_id"]
            obj.hide_select = True
    former_mass = bpy.data.objects.new("Legacy bound mass glyph", None)
    former_mass["hkx_physics_marker"] = "mass"
    former_mass["hkx_physics_object_id"] = ids(6)
    collection.objects.link(former_mass)
    retired = bpy.data.collections.new("Legacy inertia display")
    retired["hkx_ragdoll_inertia"] = True
    ragdoll.children.link(retired)
    box = bpy.data.objects.new("Legacy inertia box", None)
    box["hkx_inertia_box"] = True
    retired.objects.link(box)
    outside = bpy.data.objects.new("Inertia display in another collection", None)
    outside["hkx_inertia_box"] = True
    bpy.context.scene.collection.objects.link(outside)
    mixed = bpy.data.collections.new("Legacy inertia display with user data")
    mixed["hkx_ragdoll_inertia"] = True
    ragdoll.children.link(mixed)
    mixed.objects.link(box)
    retained = bpy.data.objects.new("User object in generated display collection", None)
    mixed.objects.link(retained)
    return former_mass.name, retired.name, box.name, outside.name, mixed.name, retained.name


def run(run, module, import_fixture, ragdoll_id, physics_source):
    """! Check source-order owners, legacy undo/redo, and both export encodings."""
    inspector = import_module(f"{module}.ragdoll_physics")
    bridge = import_module(f"{module}.hkx3_bridge")
    path = _write_fixture(physics_source, ragdoll_id)
    source_bytes = path.read_bytes()
    first, second = (import_fixture(path, use_absolute_path=True) for _ in range(2))
    first_fields = _check_layout(first, inspector, ragdoll_id)
    _check_layout(second, inspector, ragdoll_id)
    live, saved = (ragdoll_id(6), "massKg"), (ragdoll_id(6), "savedMassKg")
    first_fields[live].value = 3.25
    first_fields[saved].value = 4.5
    mass, retired, box, outside, mixed, retained = _legacy_editor(first, inspector, ragdoll_id)
    root, _, collection = _imported(first, inspector)
    _select(root.objects[0])

    def check_old():
        _, old, _ = _imported(first, inspector)
        assert retired in old.children and box in old.all_objects
        assert old.all_objects[mass].get("hkx_physics_marker") == "mass"
        assert inspector.physics_patches(old) == [{"objectId": ragdoll_id(6),
                                                   "values": {"massKg": 3.25, "savedMassKg": 4.5}}]

    def rejection(diagnostic):
        try:
            result = bpy.ops.hkx3.load_physics()
        except RuntimeError as error:
            assert diagnostic in str(error).lower(), str(error)
        else:
            raise AssertionError(f"Load Physics Properties unexpectedly returned {result}.")

    try:
        path.write_bytes(source_bytes + b"\n")
        rejection("digest changed")
        check_old()
    finally:
        path.write_bytes(source_bytes)
    text = collection["hkx_authored_physics"]
    original = text.as_string()
    invalid = json.loads(original)
    invalid["bodies"][0]["centerOfMassMetres"][0] = 99
    text.clear()
    text.write(json.dumps(invalid))
    rejection("body records do not match")
    check_old()
    text.clear()
    text.write(original)

    assert bpy.ops.ed.undo_push(message="Before physics migration") == {"FINISHED"}
    assert bpy.ops.hkx3.load_physics() == {"FINISHED"}
    assert not bpy.ops.hkx3.load_physics.poll()
    assert bpy.ops.ed.undo_push(message="After physics migration") == {"FINISHED"}
    assert bpy.ops.ed.undo() == {"FINISHED"}
    check_old()
    assert bpy.ops.ed.redo() == {"FINISHED"}
    fields = _check_layout(first, inspector, ragdoll_id)
    assert fields[live].value == 3.25 and fields[saved].value == 4.5
    _, migrated, _ = _imported(first, inspector)
    assert retired not in migrated.children and box not in migrated.all_objects
    assert outside in bpy.context.scene.collection.objects and retained in migrated.children[mixed].objects
    other_fields = _check_layout(second, inspector, ragdoll_id)
    assert other_fields[live].value == 1.0 and other_fields[saved].value == 2.0

    blend = run / "ragdoll-body-spans.blend"
    assert bpy.ops.wm.save_as_mainfile(filepath=str(blend), check_existing=False) == {"FINISHED"}
    assert bpy.ops.wm.open_mainfile(filepath=str(blend)) == {"FINISHED"}
    for encoding, suffix in (("BINARY", ".hkx"), ("XML", ".hkx.xml")):
        fields = _check_layout(first, inspector, ragdoll_id)
        assert isclose(fields[live].value, 3.25, abs_tol=1e-6) and isclose(fields[saved].value, 4.5, abs_tol=1e-6)
        output = run / f"ragdoll-body-spans-export{suffix}"
        assert bpy.ops.export_scene.hkx3(filepath=str(output), collection_name=first,
                                        export_format=encoding, write_sidecar=encoding == "BINARY") == {"FINISHED"}
        load = bridge.read_binary_skeleton if encoding == "BINARY" else bridge.read_skeleton
        inventory = load(output)["ragdoll"]["physics"]["records"]
        body = next(record for record in inventory if record["objectId"] == ragdoll_id(6))
        values = {field["key"]: field["value"] for field in body["fields"]}
        assert isclose(values["massKg"], 3.25, abs_tol=1e-6), values
        assert isclose(values["savedMassKg"], 4.5, abs_tol=1e-6), values
        assert isclose(values["inertiaXX"], 1 / 69.99125**2, abs_tol=1e-9)
    assert path.read_bytes() == source_bytes
