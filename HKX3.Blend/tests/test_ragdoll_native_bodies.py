# SPDX-License-Identifier: GPL-3.0-only

"""Check installed HKX3 body projection through Blender's native rigid-body world."""

from collections import Counter
from importlib import import_module
from math import atan2, isclose, sqrt
from pathlib import Path
from runpy import run_path
from xml.etree import ElementTree

import bpy
from mathutils import Matrix, Vector


GAME_UNITS_PER_METRE = 69.99125
MASS = 3.0
MOMENTS = (0.41, 0.52, 0.61)
BOX_LENGTHS = (1.2, 1.0, 0.8)
COM = Vector((0, 0, 7 / GAME_UNITS_PER_METRE))
CAPSULE_RADIUS = 3.5 / GAME_UNITS_PER_METRE
RELEASE = 10
FPS = 60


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

    path = run / "native-bodies.xml"
    document.write(path, encoding="utf-8", xml_declaration=True)
    return path


def inverse_mass_lanes(moments):
    moments = (1 / (moment * GAME_UNITS_PER_METRE**2) for moment in moments)
    return "(" + " ".join(map(str, (*moments, 1 / MASS))) + ")"


def write_body_variant(source, ragdoll_id, suffix, *, motion_type=None, moments=None, unsupported_shape=False):
    document = ElementTree.parse(source)
    motion = document.find(f".//hkobject[@name='{ragdoll_id(18)}']")
    if motion_type is not None:
        motion.find("hkparam[@name='type']").text = motion_type
    if moments is not None:
        motion.find("hkparam[@name='inertiaAndMassInv']").text = inverse_mass_lanes(moments)
    elif motion_type is not None:
        motion.find("hkparam[@name='inertiaAndMassInv']").text = "(0 0 0 0)"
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


def check_box(name, body_id, lengths, *, initially_hidden=False):
    _, ragdoll = imported(name)
    box, = inertia_display(ragdoll)
    container, = box.users_collection
    assert container.get("hkx_ragdoll_inertia") is True
    if initially_hidden:
        assert container.hide_viewport
    assert box.type == "MESH" and box.hide_select and box.rigid_body is None
    assert box["hkx_body_object_id"] == body_id
    assert all(box.lock_location) and all(box.lock_rotation) and all(box.lock_scale)
    container.hide_viewport = False
    try:
        bpy.context.view_layer.update()
        depsgraph = bpy.context.evaluated_depsgraph_get()
        evaluated = box.evaluated_get(depsgraph)
        scale = bpy.context.scene.unit_settings.scale_length
        check_vector(evaluated.dimensions * scale, lengths)
        rig, = [obj for obj in ragdoll.objects if obj.type == "ARMATURE"]
        rig = rig.evaluated_get(depsgraph)
        world_from_body = rig.matrix_world @ rig.pose.bones["Bound bone"].matrix
        check_vector(evaluated.matrix_world.translation, world_from_body @ (COM / scale))
    finally:
        container.hide_viewport = True


def check_authored_leaves(snapshot, ragdoll_id):
    body, = snapshot["bodies"]
    assert body["objectId"] == ragdoll_id(6) and not body.get("contactIssue"), body
    leaves = body["contactLeaves"]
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
    check_vector(body["centerOfMassMetres"], COM)


def start_native(module, name, *, use_ground=True):
    collection, ragdoll = imported(name)
    context = bpy.context
    metres_per_unit = context.scene.unit_settings.scale_length
    pose_module = import_module(f"{module}.ragdoll_pose")
    preview = import_module(f"{module}.ragdoll_preview")
    solver = import_module(f"{module}.ragdoll_solver")
    ground_module = import_module(f"{module}.ragdoll_ground")
    context.scene.frame_set(RELEASE)
    context.view_layer.update()
    depsgraph = context.evaluated_depsgraph_get()
    model = pose_module.RagdollPose.from_collection(collection)
    targets = model.targets(model.capture(depsgraph), metres_per_unit)
    physics = preview._read_physics(collection, ragdoll, model)
    ground = ground_module.capture_ground(ragdoll, depsgraph, metres_per_unit) if use_ground else None
    return solver.create_simulation(context, physics, {RELEASE: targets}, RELEASE, FPS,
                                    ground=ground, native_bodies=True), targets


def check_strict_rejection(module, name, *parts):
    before = set(bpy.data.scenes.keys()), set(bpy.data.objects.keys())
    try:
        session, _ = start_native(module, name)
    except (RuntimeError, ValueError) as error:
        assert all(part.lower() in str(error).lower() for part in parts), str(error)
    else:
        session.close()
        raise AssertionError(f"Strict native body projection unexpectedly accepted {name!r}")
    assert before == (set(bpy.data.scenes.keys()), set(bpy.data.objects.keys()))


def check_native_torque(session, body, body_id, initial, expected_moment):
    motor_on_axis = run_path(str(Path(__file__).with_name("test_native_inertia.py")))["motor_on_axis"]
    rotation = initial.to_quaternion()
    axis = rotation @ Vector((0, 0, 1))
    torque = 0.2 * expected_moment
    with session._override():
        drive = motor_on_axis(body, axis, torque)
    motor, anchor = drive.id_data, drive.object1
    mesh = anchor.data
    try:
        angles = []
        for frame in (RELEASE + 5, RELEASE + 15, RELEASE + 25):
            delta = rotation.inverted() @ session.body_poses(frame)[body_id].to_quaternion()
            angles.append(2 * atan2(delta.z, delta.w))
        a, b, c = angles
        acceleration = abs(c - 2 * b + a) * (FPS / 10) ** 2
        assert isclose(acceleration, 0.2, rel_tol=0.002), (acceleration, expected_moment)
        return session.body_poses(RELEASE + 60)[body_id]
    finally:
        bpy.data.objects.remove(motor, do_unlink=True)
        bpy.data.objects.remove(anchor, do_unlink=True)
        bpy.data.meshes.remove(mesh)


def check_native_compound(module, name, body_id, capsule_id, mass, *, ground, expected_top=None):
    current = bpy.context.scene
    working_world = current.rigidbody_world
    before = set(bpy.data.scenes.keys()), set(bpy.data.objects.keys())
    session, targets = start_native(module, name, use_ground=ground)
    try:
        scene_name, = set(bpy.data.scenes.keys()) - before[0]
        scene = bpy.data.scenes[scene_name]
        assert scene != current and scene.unit_settings.scale_length == 1.0
        world = scene.rigidbody_world
        parent, = [obj for obj in world.collection.objects if obj.rigid_body.type == "ACTIVE"]
        assert parent["hkx_body_object_id"] == body_id and parent.rigid_body.collision_shape == "COMPOUND"
        assert isclose(parent.rigid_body.mass, mass, abs_tol=1e-6)
        initial = targets[body_id]
        check_vector(parent.matrix_world.translation, initial @ COM)
        leaves = {obj["hkx_shape_occurrence_path"]: obj for obj in parent.children}
        assert set(leaves) == {"$[0]", "$[1].child", "$[3].child"}, leaves
        for path, expected_axis, expected_center in (
            ("$[0]", (1, 0, 0), (0, 0, 0)),
            ("$[1].child", (0, 1, 0), (0, 0, 21 / GAME_UNITS_PER_METRE)),
        ):
            leaf = leaves[path]
            assert leaf["hkx_shape_object_id"] == capsule_id
            assert leaf.rigid_body.collision_shape == "CAPSULE"
            check_vector(leaf.dimensions, (2 * CAPSULE_RADIUS, 2 * CAPSULE_RADIUS,
                                           28 / GAME_UNITS_PER_METRE + 2 * CAPSULE_RADIUS))
            body_from_capsule = Matrix.Translation(COM) @ leaf.matrix_basis
            check_vector(body_from_capsule.translation, expected_center)
            actual_axis = body_from_capsule.to_3x3() @ Vector((0, 0, 1))
            assert isclose(abs(actual_axis.dot(Vector(expected_axis))), 1.0, abs_tol=1e-6)
        rounded_box = leaves["$[3].child"]
        assert rounded_box.rigid_body.collision_shape == "CONVEX_HULL"
        assert rounded_box.rigid_body.use_margin
        assert isclose(rounded_box.rigid_body.collision_margin, 2.1 / GAME_UNITS_PER_METRE, abs_tol=1e-7)
        check_vector(rounded_box.dimensions, Vector((14, 21, 7)) / GAME_UNITS_PER_METRE)

        passive_roots = [obj for obj in world.collection.objects if obj.parent is None and obj != parent]
        assert len(passive_roots) == int(ground), passive_roots
        if ground:
            check_pose(session.body_poses(RELEASE)[body_id], initial)
            assert passive_roots[0].rigid_body.collision_shape == "BOX"
            assert passive_roots[0].rigid_body.type == "PASSIVE"
            # The large inertia box already extends below the slab at release.
            # Early free fall and the eventual capsule support exclude box contacts.
            assert session.body_poses(RELEASE + 8)[body_id].translation.z < initial.translation.z - 0.005
            settled = session.body_poses(RELEASE + 90)[body_id]
            assert isclose(settled.translation.z, expected_top + CAPSULE_RADIUS, abs_tol=0.004), settled.translation
        else:
            free = check_native_torque(session, parent, body_id, initial, MOMENTS[2])
            assert free.translation.z < initial.translation.z - 4.0, free.translation
    finally:
        session.close()
    assert current.rigidbody_world == working_world
    assert before == (set(bpy.data.scenes.keys()), set(bpy.data.objects.keys()))


def run(run, module, import_fixture, ragdoll_id):
    """! Check generated inertia boxes, and run the strict body path when the host supports it."""
    scene = bpy.context.scene
    scene.unit_settings.scale_length = 0.5
    bridge = import_module(f"{module}.hkx3_bridge")
    body_id = ragdoll_id(6)
    capsule_id = ragdoll_id(34)
    source = write_compound(run, ragdoll_id)
    name = import_fixture(source, use_absolute_path=True, create_ground_plane=True)
    _, ragdoll = imported(name)
    check_box(name, body_id, BOX_LENGTHS, initially_hidden=True)
    displayed = Counter(obj["hkx_shape_object_id"] for obj in ragdoll.all_objects if obj.get("hkx_ragdoll_collider"))
    assert displayed == {capsule_id: 2, ragdoll_id(38): 1}, displayed
    check_authored_leaves(bridge.read_ragdoll_preview(source), ragdoll_id)

    binary = source.with_suffix(".hkx")
    select_animation(name)
    assert bpy.ops.export_scene.hkx3(filepath=str(binary), collection_name=name,
                                    export_format="BINARY", write_sidecar=True) == {"FINISHED"}
    binary_name = import_fixture(binary, use_absolute_path=True, create_ground_plane=True)
    check_box(binary_name, body_id, BOX_LENGTHS, initially_hidden=True)
    check_authored_leaves(bridge.read_ragdoll_preview(binary), ragdoll_id)

    variant_names = {}
    for key, kwargs in (
        ("degenerate", {"moments": (1, 1, 2)}),
        ("invalid", {"moments": (1, 2, 4)}),
        ("fixed", {"motion_type": "MOTION_FIXED"}),
        ("keyframed", {"motion_type": "MOTION_KEYFRAMED"}),
        ("unsupported", {"unsupported_shape": True}),
    ):
        variant = write_body_variant(source, ragdoll_id, key, **kwargs)
        variant_name = import_fixture(variant, use_absolute_path=True)
        variant_names[key] = variant_name
        if key != "unsupported":
            assert not inertia_display(imported(variant_name)[1]), key

    animation = select_animation(name)
    animation.pose.bones["Animated bone"].location.z = 0.2 / scene.unit_settings.scale_length
    floor, = [obj for obj in ragdoll.objects if obj.get("hkx_preview_ground")]
    initial_top = -CAPSULE_RADIUS - 0.001
    other_floor, = [obj for obj in imported(binary_name)[1].objects if obj.get("hkx_preview_ground")]
    other_floor.location.z += 5.0
    native_available = bpy.types.RigidBodyObject.bl_rna.functions.get("set_inertia_override_v1") is not None
    if native_available:
        check_native_compound(module, name, body_id, capsule_id, MASS, ground=False)
        check_native_compound(module, name, body_id, capsule_id, MASS, ground=True, expected_top=initial_top)
        check_strict_rejection(module, variant_names["invalid"], body_id, "inertia")
        check_strict_rejection(module, variant_names["unsupported"], body_id, "$[2]")
        for key in ("degenerate", "fixed", "keyframed"):
            session, targets = start_native(module, variant_names[key])
            try:
                check_pose(session.body_poses(RELEASE)[body_id], targets[body_id])
                final = session.body_poses(RELEASE + 15)[body_id]
                if key == "degenerate":
                    assert final.translation.z < targets[body_id].translation.z - 0.1
                else:
                    check_pose(final, targets[body_id])
            finally:
                session.close()
    else:
        check_strict_rejection(module, name, "inertia")

    physics, = [obj for obj in ragdoll.children if obj.get("hkx_ragdoll_physics")]
    mass, = [item for item in physics.hkx3_physics_values if item.field_key == "massKg" and item.object_id == body_id]
    mass.value = 2 * MASS
    expected_dimensions = tuple(length / sqrt(2) for length in BOX_LENGTHS)
    check_box(name, body_id, expected_dimensions)
    floor.location.z += 0.05 / scene.unit_settings.scale_length
    floor.scale.z = 1.2
    shifted_top = initial_top + 0.07
    if native_available:
        check_native_compound(module, name, body_id, capsule_id, 2 * MASS, ground=True, expected_top=shifted_top)
        check_native_compound(module, name, body_id, capsule_id, 2 * MASS, ground=False)

    blend = run / "native-bodies.blend"
    assert bpy.ops.wm.save_as_mainfile(filepath=str(blend), check_existing=False) == {"FINISHED"}
    assert bpy.ops.wm.open_mainfile(filepath=str(blend)) == {"FINISHED"}
    check_box(name, body_id, expected_dimensions, initially_hidden=True)
    if native_available:
        check_native_compound(module, name, body_id, capsule_id, 2 * MASS, ground=True, expected_top=shifted_top)

    exported = run / "native-bodies-edited.hkx.xml"
    select_animation(name)
    assert bpy.ops.export_scene.hkx3(filepath=str(exported), collection_name=name,
                                    export_format="XML") == {"FINISHED"}
    snapshot = bridge.read_ragdoll_preview(exported)
    check_authored_leaves(snapshot, ragdoll_id)
    body, = snapshot["bodies"]
    assert isclose(body["massKilograms"], 2 * MASS, abs_tol=1e-6)
    for index, moment in enumerate(MOMENTS):
        assert isclose(body["inertiaAtCenterOfMassKgM2"][index][index], moment, abs_tol=1e-6)
    text = exported.read_text(encoding="utf-8")
    assert "hkx_inertia_box" not in text and "HKX Ground" not in text
