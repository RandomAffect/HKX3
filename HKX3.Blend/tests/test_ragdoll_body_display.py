# SPDX-License-Identifier: GPL-3.0-only

"""Check installed HKX3 body projection through Jolt and the body inspector."""

from collections import Counter
from importlib import import_module
import json
from math import isclose
from xml.etree import ElementTree

import bpy
from mathutils import Vector


GAME_UNITS_PER_METRE = 69.99125
MASS = 3.0
MOMENTS = (0.41, 0.52, 0.61)
COM = Vector((0, 0, 7 / GAME_UNITS_PER_METRE))
CAPSULE_RADIUS = 3.5 / GAME_UNITS_PER_METRE
RELEASE = 10


def write_compound(run, ragdoll_id):
    document = ElementTree.parse(run / "ragdoll.xml")
    section = document.find("hksection")

    def record(serial):
        return section.find(f".//hkobject[@name='{ragdoll_id(serial)}']")

    def param(owner, name, text=None, **attrs):
        entry = ElementTree.SubElement(owner, "hkparam", name=name, **attrs)
        entry.text = text
        return entry

    def new_object(owner, serial, kind=None):
        attrs = {"class": kind} if kind is not None else {}
        return ElementTree.SubElement(owner, "hkobject", name=ragdoll_id(serial), **attrs)

    record(25).find("hkparam[@name='shape']").text = ragdoll_id(30)
    shape_list = new_object(section, 30, "hkpListShape")
    slots = param(shape_list, "childInfo", numelements="4")
    for slot, child in ((31, 34), (32, 35), (33, 26), (39, 37)):
        param(new_object(slots, slot), "shape", ragdoll_id(child))
    param(shape_list, "numDisabledChildren", "1")
    param(shape_list, "enabledChildren", "11 0 0 0 0 0 0 0", type="hkFixedArray8")

    capsule = new_object(section, 34, "hkpCapsuleShape")
    param(capsule, "radius", "3.5")
    param(capsule, "vertexA", "(-14 0 0 0)")
    param(capsule, "vertexB", "(14 0 0 0)")
    wrapper = new_object(section, 35, "hkpConvexTransformShape")
    param(new_object(param(wrapper, "childShape"), 36), "childShape", ragdoll_id(34))
    param(wrapper, "transform", "(0 1 0)(-1 0 0)(0 0 1)(0 0 21)")
    translate = new_object(section, 37, "hkpConvexTranslateShape")
    param(new_object(param(translate, "childShape"), 40), "childShape", ragdoll_id(38))
    param(translate, "translation", "(0 0 42 0)")
    box = new_object(section, 38, "hkpBoxShape")
    param(box, "halfExtents", "(7 10.5 3.5 0)")
    param(box, "radius", "2.1")
    # If the disabled occurrence leaks into display or collision, it changes the floor footprint.
    record(26).find("hkparam[@name='radius']").text = "70"

    motion = record(18)
    motion.find("hkparam[@name='type']").text = "MOTION_BOX_INERTIA"
    motion.find("hkparam[@name='inertiaAndMassInv']").text = inverse_mass_lanes(MOMENTS)
    # XML spells the packed Havok Half value 1.0 as an IEEE Half with bits 0x3f80.
    motion.find("hkparam[@name='gravityFactor']").text = "1.875"
    state = record(19)
    param(state, "timeFactor", "1.875")
    swept_transform = new_object(param(state, "sweptTransform"), 51)
    param(swept_transform, "centerOfMassLocal", "(0 0 7 0)")
    material = new_object(param(record(6), "material"), 52)
    param(material, "responseType", "RESPONSE_SIMPLE_CONTACT")
    param(material, "friction", "0")
    param(material, "restitution", "0")

    path = run / "compound-body.xml"
    document.write(path, encoding="utf-8", xml_declaration=True)
    return path


def inverse_mass_lanes(moments):
    moments = (1 / (moment * GAME_UNITS_PER_METRE**2) for moment in moments)
    return "(" + " ".join(map(str, (*moments, 1 / MASS))) + ")"


def write_body_variant(source, ragdoll_id, suffix, *, motion_type=None, moments=None, unsupported_shape=False, sharp=False):
    document = ElementTree.parse(source)
    motion = document.find(f".//hkobject[@name='{ragdoll_id(18)}']")
    if motion_type is not None:
        motion.find("hkparam[@name='type']").text = motion_type
    if moments is not None:
        motion.find("hkparam[@name='inertiaAndMassInv']").text = inverse_mass_lanes(moments)
    elif motion_type is not None:
        motion.find("hkparam[@name='inertiaAndMassInv']").text = "(0 0 0 0)"
    if sharp:
        box = document.find(f".//hkobject[@name='{ragdoll_id(38)}']")
        box.find("hkparam[@name='radius']").text = "0"
    if unsupported_shape:
        shape = document.find(f".//hkobject[@name='{ragdoll_id(26)}']")
        shape.set("class", "hkpPlaneShape")
        for entry in tuple(shape):
            shape.remove(entry)
        ElementTree.SubElement(shape, "hkparam", name="plane").text = "(0 0 1 0)"
        ElementTree.SubElement(shape, "hkparam", name="aabbHalfExtents").text = "(1 1 1 0)"
        document.find(".//hkparam[@name='enabledChildren']").text = "15 0 0 0 0 0 0 0"
        document.find(".//hkparam[@name='numDisabledChildren']").text = "0"
    destination = source.with_stem(f"{source.stem}-{suffix}")
    document.write(destination, encoding="utf-8", xml_declaration=True)
    return destination


def check_vector(actual, expected, *, tolerance=2e-5):
    assert (Vector(actual) - Vector(expected)).length < tolerance, (tuple(actual), tuple(expected))


def check_pose(actual, expected):
    for left, right in zip(actual.col, expected.col, strict=True):
        check_vector(left, right)


def imported(name):
    collection = bpy.context.scene.collection.children[name]
    ragdoll, = collection.children
    return collection, ragdoll


def select_animation(name):
    collection, _ = imported(name)
    animation, = collection.objects
    bpy.context.view_layer.objects.active = animation
    animation.select_set(True)
    return animation


def inertia_display(ragdoll):
    return [obj for obj in ragdoll.all_objects if obj.get("hkx_inertia_box")]


def check_body_display(name, body_id, expected_mass):
    _, ragdoll = imported(name)
    assert not inertia_display(ragdoll)
    owner, = [obj for obj in ragdoll.all_objects if obj.get("hkx_physics_object_id") == body_id]
    assert owner.get("hkx_ragdoll_leaf") is True and not owner.hide_select and owner.rigid_body is None
    assert all(owner.lock_location) and all(owner.lock_rotation) and all(owner.lock_scale)
    payload = json.loads(owner["hkx_physics_body"])
    assert payload["body"]["objectId"] == payload["record"]["objectId"] == body_id
    check_vector(payload["body"]["centerOfMassMetres"], COM)
    fields = {field["key"]: field for field in payload["record"]["fields"]}
    for axis, moment in zip("XYZ", MOMENTS, strict=True):
        field = fields[f"inertia{axis}{axis}"]
        assert not field["editable"] and isclose(field["value"], moment, abs_tol=1e-6)
    physics, = [child for child in ragdoll.children if child.get("hkx_ragdoll_physics")]
    mass, = [item for item in physics.hkx3_physics_values if (item.object_id, item.field_key) == (body_id, "massKg")]
    assert isclose(mass.value, expected_mass, abs_tol=1e-6)

    bpy.context.view_layer.update()
    depsgraph = bpy.context.evaluated_depsgraph_get()
    rig, = [obj.evaluated_get(depsgraph) for obj in ragdoll.objects if obj.type == "ARMATURE"]
    expected = rig.matrix_world @ rig.pose.bones["Bound bone"].matrix
    check_pose(owner.evaluated_get(depsgraph).matrix_world, expected)


def check_authored_leaves(snapshot, ragdoll_id):
    body, = snapshot["bodies"]
    assert body["objectId"] == ragdoll_id(6), body
    leaves = [leaf for leaf in body["shapeOccurrences"] if leaf["enabled"] and leaf["kind"] == "leaf"]
    assert all(not leaf["issue"] for leaf in leaves), leaves
    assert [leaf["occurrencePath"] for leaf in leaves] == ["$[0]", "$[1].child", "$[3].child"], leaves
    for leaf in leaves[:2]:
        assert leaf["shapeObjectId"] == ragdoll_id(34)
        shape = leaf["shape"]
        assert shape["kind"] == "capsule"
        assert isclose(shape["radiusMetres"], CAPSULE_RADIUS, abs_tol=1e-7)
        check_vector(shape["pointAMetres"], (-14 / GAME_UNITS_PER_METRE, 0, 0))
        check_vector(shape["pointBMetres"], (+14 / GAME_UNITS_PER_METRE, 0, 0))
    check_vector(leaves[0]["frame"]["translationMetres"], (0, 0, 0))
    check_vector(leaves[1]["frame"]["translationMetres"], (0, 0, 21 / GAME_UNITS_PER_METRE))
    box = leaves[2]
    assert box["shapeObjectId"] == ragdoll_id(38) and box["shape"]["kind"] == "box"
    check_vector(box["frame"]["translationMetres"], (0, 0, 42 / GAME_UNITS_PER_METRE))
    check_vector(body["liveMotion"]["centerOfMassMetres"], COM)


def check_rejection(module, name, *parts):
    preview = import_module(f"{module}.ragdoll_preview")
    select_animation(name)
    bpy.context.scene.frame_set(RELEASE)
    before = set(bpy.data.scenes.keys()), set(bpy.data.objects.keys()), set(bpy.data.collections.keys())
    try:
        bpy.ops.hkx3.simulate_ragdoll()
    except RuntimeError as error:
        assert all(part.casefold() in str(error).casefold() for part in parts), str(error)
    else:
        raise AssertionError(f"Simulate unexpectedly accepted {name!r}.")
    assert preview._run is None and not bpy.ops.hkx3.pose_ragdoll.poll()
    assert before == (set(bpy.data.scenes.keys()), set(bpy.data.objects.keys()), set(bpy.data.collections.keys()))


def check_simulation(module, name, body_id, expected_mass=None, *, expected_top=None, fixed=False):
    scene = bpy.context.scene
    original_world = scene.rigidbody_world
    scene.frame_set(RELEASE - 2)
    scene.frame_set(RELEASE)
    select_animation(name)
    preview = import_module(f"{module}.ragdoll_preview")
    assert bpy.ops.hkx3.simulate_ragdoll() == {"FINISHED"}
    run = preview._run
    assert run.solver.backend == "Jolt Physics" and scene.rigidbody_world == original_world
    try:
        state, = run.solver._world.body_states()
        initial = run.solver.body_poses(RELEASE)[body_id]
        if expected_mass is not None:
            assert isclose(state.mass, expected_mass, abs_tol=1e-6)
            check_vector(state.center_of_mass, COM)
            for axis, moment in enumerate(MOMENTS):
                assert isclose(state.inertia[4 * axis], moment, abs_tol=1e-6)
        scene.frame_set(RELEASE + 90)
        assert preview._run is run
        final = run.solver.body_poses(RELEASE + 90)[body_id]
        if fixed:
            check_pose(final, initial)
        elif expected_top is None:
            assert final.translation.z < initial.translation.z - 1, final.translation
        else:
            assert isclose(final.translation.z, expected_top + CAPSULE_RADIUS, abs_tol=0.02), final.translation
    finally:
        if bpy.ops.hkx3.pose_ragdoll.poll():
            assert bpy.ops.hkx3.pose_ragdoll() == {"FINISHED"}
    assert scene.rigidbody_world == original_world


def run(run, module, import_fixture, ragdoll_id):
    """! Check compound display, Jolt startup and staged mass after reopening."""
    scene = bpy.context.scene
    scene.unit_settings.scale_length = 0.5
    bridge = import_module(f"{module}.hkx3_bridge")
    body_id = ragdoll_id(6)
    capsule_id = ragdoll_id(34)
    source = write_compound(run, ragdoll_id)
    rounded = import_fixture(source, use_absolute_path=True)
    _, ragdoll = imported(rounded)
    check_body_display(rounded, body_id, MASS)
    displayed = Counter(obj["hkx_shape_object_id"] for obj in ragdoll.all_objects if obj.get("hkx_ragdoll_collider"))
    assert displayed == {capsule_id: 2, ragdoll_id(38): 1}, displayed
    check_authored_leaves(bridge.read_ragdoll_simulation(source), ragdoll_id)
    check_rejection(module, rounded, body_id, "$[3].child", "radius")

    sharp = write_body_variant(source, ragdoll_id, "sharp", sharp=True)
    name = import_fixture(sharp, use_absolute_path=True, create_ground_plane=True)
    _, ragdoll = imported(name)
    binary = sharp.with_suffix(".hkx")
    select_animation(name)
    assert bpy.ops.export_scene.hkx3(filepath=str(binary), collection_name=name,
                                    export_format="BINARY", write_sidecar=True) == {"FINISHED"}
    binary_name = import_fixture(binary, use_absolute_path=True)
    check_body_display(binary_name, body_id, MASS)
    check_authored_leaves(bridge.read_ragdoll_simulation(binary), ragdoll_id)
    check_simulation(module, binary_name, body_id, MASS)

    for key, kwargs in (
        ("degenerate", {"moments": (1, 1, 2)}),
        ("invalid", {"moments": (1, 2, 4)}),
        ("fixed", {"motion_type": "MOTION_FIXED"}),
        ("keyframed", {"motion_type": "MOTION_KEYFRAMED"}),
        ("unsupported", {"unsupported_shape": True}),
    ):
        variant = write_body_variant(source, ragdoll_id, key, sharp=True, **kwargs)
        variant_name = import_fixture(variant, use_absolute_path=True)
        assert not inertia_display(imported(variant_name)[1]), key
        if key == "invalid":
            check_rejection(module, variant_name, body_id, "inertia")
        elif key == "unsupported":
            check_rejection(module, variant_name, body_id, "$[2]")
        else:
            check_simulation(module, variant_name, body_id, fixed=key in {"fixed", "keyframed"})

    animation = select_animation(name)
    animation.pose.bones["Animated bone"].location.z = 0.2 / scene.unit_settings.scale_length
    floor, = [obj for obj in ragdoll.objects if obj.get("hkx_preview_ground")]
    initial_top = -CAPSULE_RADIUS - 0.001
    check_simulation(module, name, body_id, MASS, expected_top=initial_top)

    physics, = [obj for obj in ragdoll.children if obj.get("hkx_ragdoll_physics")]
    mass, = [item for item in physics.hkx3_physics_values if item.field_key == "massKg" and item.object_id == body_id]
    mass.value = 2 * MASS
    check_body_display(name, body_id, 2 * MASS)
    floor.location.z += 0.05 / scene.unit_settings.scale_length
    floor.scale.z = 1.2
    shifted_top = initial_top + 0.07

    blend = run / "compound-body-display.blend"
    assert bpy.ops.wm.save_as_mainfile(filepath=str(blend), check_existing=False) == {"FINISHED"}
    assert bpy.ops.wm.open_mainfile(filepath=str(blend)) == {"FINISHED"}
    check_body_display(name, body_id, 2 * MASS)
    check_simulation(module, name, body_id, 2 * MASS, expected_top=shifted_top)

    exported = run / "compound-body-edited.hkx.xml"
    select_animation(name)
    assert bpy.ops.export_scene.hkx3(filepath=str(exported), collection_name=name,
                                    export_format="XML") == {"FINISHED"}
    snapshot = bridge.read_ragdoll_simulation(exported)
    check_authored_leaves(snapshot, ragdoll_id)
    body, = snapshot["bodies"]
    motion = body["liveMotion"]
    assert isclose(motion["massKilograms"], 2 * MASS, abs_tol=1e-6)
    for index, moment in enumerate(MOMENTS):
        assert isclose(motion["inertiaAtCenterOfMassKgM2"][index][index], moment, abs_tol=1e-6)
    text = exported.read_text(encoding="utf-8")
    assert "hkx_inertia_box" not in text and "HKX Ground" not in text
