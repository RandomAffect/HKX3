# SPDX-License-Identifier: GPL-3.0-only

"""Exercise Jolt animation handoff and lifecycle in the installed add-on."""

from copy import deepcopy
from hashlib import sha256
from importlib import import_module
from math import pi, radians
from unittest.mock import patch
from xml.etree import ElementTree

import bpy
from mathutils import Matrix, Quaternion, Vector


GAME_UNITS = 69.99125
METRES_PER_UNIT = 0.4
FPS = 48.0
RELEASE = 20
SCRUB = RELEASE + 4
FUTURE = RELEASE + 7
GRAVITY = Vector((0.75, -1.25, -7.75))
LOCAL_COM = Vector((0.25, -0.5, 0.125))
ANIMATION_BONE = "Animated bone"
UNMAPPED_CHILD = "Unmapped child"
BODY_BONE = "Bound bone"


def _fixture(run, ids, *, keyframed=False, unbound_fixed=False):
    source = ElementTree.parse(run / "ragdoll.xml")

    def record(serial):
        return source.find(f".//hkobject[@name='{ids(serial)}']")

    def field(obj, key, value):
        ElementTree.SubElement(obj, "hkparam", name=key).text = value

    body = record(6)
    material = ElementTree.SubElement(body, "hkparam", name="material")
    field(ElementTree.SubElement(material, "hkobject", name=ids(52)), "responseType", "RESPONSE_SIMPLE_CONTACT")
    motion = record(18)
    motion.find("hkparam[@name='gravityFactor']").text = "1.875"
    inertia = 1 / (0.04 * GAME_UNITS**2)
    motion.find("hkparam[@name='inertiaAndMassInv']").text = f"({inertia} {inertia} {inertia} 0.5)"
    if keyframed:
        motion.find("hkparam[@name='type']").text = "MOTION_KEYFRAMED"
        motion.find("hkparam[@name='inertiaAndMassInv']").text = "(0 0 0 0)"
    state = record(19)
    # HKX3 XML encodes Havok Half's 1.0 with the IEEE-half bit pattern for 1.875.
    field(state, "timeFactor", "1.875")
    sweep = ElementTree.SubElement(state, "hkparam", name="sweptTransform")
    sweep = ElementTree.SubElement(sweep, "hkobject", name=ids(51))
    components = " ".join(str(component * GAME_UNITS) for component in LOCAL_COM)
    field(sweep, "centerOfMassLocal", f"({components} 0)")
    kind = "keyframed" if keyframed else "dynamic"
    if unbound_fixed:
        kind = "unbound"
        fixed = deepcopy(body)
        for obj, serial in zip(fixed.iter("hkobject"), range(90, 96), strict=True):
            obj.set("name", ids(serial))
        fixed.find("hkparam[@name='name']").text = "Unbound fixed body"
        fixed.find(".//hkparam[@name='type']").text = "MOTION_FIXED"
        fixed.find(".//hkparam[@name='inertiaAndMassInv']").text = "(0 0 0 0)"
        fixed.find(".//hkparam[@name='transform']").text = "(0 1 0)(-1 0 0)(0 0 1)(175 -105 42)"
        source.find("hksection").append(fixed)
        bodies = record(3).find("hkparam[@name='rigidBodies']")
        bodies.set("numelements", "2")
        bodies.text += " " + ids(90)
    path = run / f"jolt-handoff-{kind}.xml"
    source.write(path, encoding="utf-8", xml_declaration=True)
    return path


def _root_pose(position, angle):
    return Matrix.LocRotScale(Vector(position) / METRES_PER_UNIT, Quaternion((0, 0, 1), radians(angle)), None)


def _frame(armature, bone):
    bpy.context.view_layer.update()
    evaluated = armature.evaluated_get(bpy.context.evaluated_depsgraph_get())
    return evaluated.matrix_world @ evaluated.pose.bones[bone].matrix


def _close_frame(actual, expected, tolerance=5e-5):
    for column, reference in zip(actual.col, expected.col, strict=True):
        assert (column - reference).length < tolerance, (actual, expected)


def _com(body):
    return (body @ (LOCAL_COM / METRES_PER_UNIT)) * METRES_PER_UNIT


def _bodies(name):
    collection = bpy.context.scene.collection.children[name]
    rig, = collection.objects
    ragdoll, = collection.children
    generated, = [obj for obj in ragdoll.objects if obj.type == "ARMATURE"]
    return collection, rig, generated


def _select(name):
    collection, rig, _ = _bodies(name)
    bpy.context.view_layer.objects.active = rig
    rig.select_set(True)
    return collection


def _animate(rig, poses):
    root = rig.pose.bones[ANIMATION_BONE]
    root.rotation_mode = "QUATERNION"
    child = rig.pose.bones[UNMAPPED_CHILD]
    for frame, pose, child_x in poses:
        root.location = pose.translation
        root.rotation_quaternion = pose.to_quaternion()
        root.keyframe_insert(data_path="location", frame=frame)
        root.keyframe_insert(data_path="rotation_quaternion", frame=frame)
        child.location.x = child_x
        child.keyframe_insert(data_path="location", frame=frame)


def _datablocks():
    return tuple(set(pool.keys()) for pool in (bpy.data.scenes, bpy.data.collections, bpy.data.objects,
                                               bpy.data.meshes, bpy.data.actions))


def _reject(operation, diagnostic):
    try:
        operation()
    except (OSError, RuntimeError, ValueError) as error:
        assert diagnostic.casefold() in str(error).casefold(), str(error)
    else:
        raise AssertionError(f"Expected the Jolt handoff to report {diagnostic!r}.")


def _check_unbound_body(name, start, stop, body_from_animation):
    _, animation, generated = _bodies(name)
    scene = bpy.context.scene
    armature_world = Matrix.Rotation(radians(31), 4, "Y")
    armature_world.translation = Vector((3, -2, 1))
    animation.matrix_world = armature_world
    reference_body = Matrix.Rotation(pi / 2, 4, "Z")
    reference_body.translation = Vector((175, -105, 42)) / (GAME_UNITS * METRES_PER_UNIT)
    expected_fixed = armature_world @ reference_body

    def fixed_pose(state):
        x, y, z, w = state.rotation_xyzw
        return Matrix.LocRotScale(Vector(state.position) / METRES_PER_UNIT, Quaternion((w, x, y, z)), None)

    scene.frame_set(RELEASE - 3)
    scene.frame_set(RELEASE)
    animation_release = _frame(animation, ANIMATION_BONE)
    active = start(name)
    _, fixed = active.solver._world.body_states()
    _close_frame(fixed_pose(fixed), expected_fixed)
    _close_frame(_frame(generated, BODY_BONE), animation_release @ body_from_animation)
    scene.frame_set(SCRUB)
    _, fixed = active.solver._world.body_states()
    _close_frame(fixed_pose(fixed), expected_fixed)
    simulated_bone = _frame(generated, BODY_BONE)
    assert (simulated_bone.translation - (animation_release @ body_from_animation).translation).length > 0.01
    _close_frame(_frame(animation, ANIMATION_BONE), simulated_bone @ body_from_animation.inverted())
    stop()


def run(run, module, import_fixture, ragdoll_id):
    """! Verify analytical release, animation ownership and cleanup using stock Blender."""
    preview = import_module(f"{module}.ragdoll_preview")
    scene = bpy.context.scene
    original_scale = scene.unit_settings.scale_length
    original_rate = scene.render.fps, scene.render.fps_base
    original_gravity = scene.use_gravity, scene.gravity.copy()
    original_frame = scene.frame_current, scene.frame_subframe
    scene.unit_settings.scale_length = METRES_PER_UNIT
    scene.render.fps, scene.render.fps_base = 60, 1.25
    scene.use_gravity, scene.gravity = True, GRAVITY / METRES_PER_UNIT
    runtime = import_module(f"{module}.jolt_runtime")
    source = _fixture(run, ragdoll_id)
    keyframed_source = _fixture(run, ragdoll_id, keyframed=True)
    source_bytes = source.read_bytes()
    keyframed_digest = sha256(keyframed_source.read_bytes()).hexdigest()
    primary = import_fixture(source, use_absolute_path=True, create_ground_plane=True)
    duplicate = import_fixture(source, use_absolute_path=True)
    keyframed = import_fixture(keyframed_source, use_absolute_path=True)
    unbound = import_fixture(_fixture(run, ragdoll_id, unbound_fixed=True), use_absolute_path=True)
    _, animation, generated = _bodies(primary)
    _, other, other_generated = _bodies(duplicate)
    _, kinematic, kinematic_ragdoll = _bodies(keyframed)
    before = _root_pose((0.0, 0.0, 5.1), 177)
    release = _root_pose((0.035, -0.02, 5.13), -177)
    later_action = _root_pose((0.91, 0.55, 4.63), -110)
    middle_action = _root_pose((0.3, -0.1, 5.8), -155)
    action_poses = ((RELEASE - 1, before, 0.1), (RELEASE, release, 0.2),
                    (SCRUB, middle_action, 0.45), (FUTURE, later_action, 0.76))
    _animate(animation, action_poses)
    _animate(kinematic, action_poses)
    action = animation.animation_data.action
    other.pose.bones[ANIMATION_BONE].location.z = 18.0
    body_from_animation = Matrix.Rotation(pi / 2, 4, "Z")
    body_from_animation.translation = Vector((70, 140, 0)) / (GAME_UNITS * METRES_PER_UNIT)
    before_body = before @ body_from_animation
    release_body = release @ body_from_animation

    had_world = scene.rigidbody_world is not None
    assert bpy.ops.mesh.primitive_cube_add(size=0.5, location=(30, 30, 0)) == {"FINISHED"}
    sentinel = bpy.context.object
    sentinel.name = "Jolt working scene cache sentinel"
    assert bpy.ops.rigidbody.object_add(type="PASSIVE") == {"FINISHED"}
    sentinel_name, sentinel_mesh = sentinel.name, sentinel.data.name
    working_world, cache = scene.rigidbody_world, scene.rigidbody_world.point_cache
    cache_range = cache.frame_start, cache.frame_end, cache.is_baked
    members = tuple(working_world.collection.objects)
    clean = _datablocks()

    def start(name=primary):
        frame = bpy.context.scene.frame_current
        _select(name)
        assert bpy.ops.hkx3.simulate_ragdoll() == {"FINISHED"}
        active = preview._run
        assert active is not None and active.solver.backend == "Jolt Physics"
        assert bpy.context.scene == scene and scene.frame_current == frame
        if name != keyframed:
            assert {item.name for item in bpy.data.scenes} == clean[0]
        return active

    def expect_clean():
        assert preview._run is None and not bpy.ops.hkx3.pose_ragdoll.poll()
        actual = _datablocks()
        assert actual == clean, tuple((current - previous, previous - current)
                                      for current, previous in zip(actual, clean, strict=True))
        for name in (primary, duplicate, keyframed, unbound):
            _, rig, _ = _bodies(name)
            assert all(not bone.constraints for bone in rig.pose.bones)

    def stop():
        world = preview._run.solver._world
        assert bpy.ops.hkx3.pose_ragdoll() == {"FINISHED"}
        expect_clean()
        _reject(world.body_states, "closed")

    def expect_reverse(body, child_x):
        root = _frame(animation, ANIMATION_BONE)
        _close_frame(root, body @ body_from_animation.inverted())
        expected_local = Matrix.Translation((child_x, 0, 70 / (GAME_UNITS * METRES_PER_UNIT)))
        _close_frame(root.inverted() @ _frame(animation, UNMAPPED_CHILD), expected_local)
        assert animation.animation_data.action == action

    def lead_in():
        scene.frame_set(RELEASE - 1)
        scene.frame_set(RELEASE)

    try:
        _check_unbound_body(unbound, start, stop, body_from_animation)
        lead_in()
        other_baseline = _frame(other_generated, BODY_BONE)
        _close_frame(_frame(generated, BODY_BONE), release_body)
        moving = start()
        state, = moving.solver._world.body_states()
        wanted_linear = (_com(release_body) - _com(before_body)) * FPS
        wanted_angular = Vector((0, 0, radians(6) * FPS))
        assert (Vector(state.linear_velocity) - wanted_linear).length < 4e-4, (state, wanted_linear)
        assert (Vector(state.angular_velocity) - wanted_angular).length < 4e-4, (state, wanted_angular)
        expect_reverse(release_body, 0.2)
        scene.frame_set(FUTURE)
        free = _frame(generated, BODY_BONE)
        expect_reverse(free, 0.76)
        frames = FUTURE - RELEASE
        elapsed = frames / FPS
        # Semi-implicit updates add at most half a frame of extra gravitational integration.
        expected_center = _com(release_body) + frames * (_com(release_body) - _com(before_body)) + 0.5 * GRAVITY * elapsed**2
        budget = 0.5 * GRAVITY.length * elapsed / FPS + 0.001
        assert (_com(free) - expected_center).length < budget, (_com(free), expected_center, budget)
        orientation = Quaternion((0, 0, 1), radians(6 * frames)) @ release_body.to_quaternion()
        _close_frame(free.to_quaternion().to_matrix(), orientation.to_matrix(), tolerance=0.0015)
        _close_frame(_frame(other_generated, BODY_BONE), other_baseline)

        scene.frame_set(SCRUB)
        scrubbed = _frame(generated, BODY_BONE)
        scene.frame_set(RELEASE - 1)
        _close_frame(_frame(animation, ANIMATION_BONE), before)
        _close_frame(_frame(generated, BODY_BONE), before_body)
        scene.frame_set(FUTURE)
        _close_frame(_frame(generated, BODY_BONE), free)
        stop()
        scene.frame_set(FUTURE)
        _close_frame(_frame(animation, ANIMATION_BONE), later_action)
        lead_in()
        replaced_world = start().solver._world
        for frame in range(RELEASE + 1, FUTURE + 1):
            scene.frame_set(frame)
            if frame == SCRUB:
                _close_frame(_frame(generated, BODY_BONE), scrubbed)
        _close_frame(_frame(generated, BODY_BONE), free)
        start(duplicate)
        assert preview._run.collection.name == duplicate
        _reject(replaced_world.body_states, "closed")
        _close_frame(_frame(animation, ANIMATION_BONE), later_action)
        stop()

        # A nonconsecutive jump leaves no usable previous sample.
        scene.frame_set(RELEASE - 3)
        scene.frame_set(RELEASE)
        state, = start().solver._world.body_states()
        assert Vector(state.linear_velocity).length < 1e-6 and Vector(state.angular_velocity).length < 1e-6
        scene.frame_set(SCRUB)
        rest = _frame(generated, BODY_BONE)
        elapsed = (SCRUB - RELEASE) / FPS
        from_rest = _com(release_body) + 0.5 * GRAVITY * elapsed**2
        assert (_com(rest) - from_rest).length < 0.5 * GRAVITY.length * elapsed / FPS + 0.001
        _close_frame(rest.to_3x3(), release_body.to_3x3())
        assert (_com(rest) - _com(scrubbed)).length > 0.04
        stop()

        lead_in()
        start(keyframed)
        _close_frame(_frame(kinematic_ragdoll, BODY_BONE), release_body)
        scene.frame_set(SCRUB)
        _close_frame(_frame(kinematic_ragdoll, BODY_BONE), middle_action @ body_from_animation)
        scene.frame_set(FUTURE)
        _close_frame(_frame(kinematic_ragdoll, BODY_BONE), later_action @ body_from_animation)
        _close_frame(_frame(kinematic, ANIMATION_BONE), later_action)
        scene.frame_set(SCRUB)
        _close_frame(_frame(kinematic_ragdoll, BODY_BONE), middle_action @ body_from_animation)
        stop()
        lead_in()
        start(keyframed)
        scene.frame_set(FUTURE)
        _close_frame(_frame(kinematic_ragdoll, BODY_BONE), later_action @ body_from_animation)
        stop()

        assert scene.rigidbody_world == working_world and working_world.point_cache == cache
        assert tuple(working_world.collection.objects) == members
        assert (cache.frame_start, cache.frame_end, cache.is_baked) == cache_range

        scene.frame_set(RELEASE, subframe=0.5)
        _reject(start, "whole frame")
        expect_clean()
        scene.frame_set(RELEASE)
        scene.render.fps, scene.render.fps_base = 1, 120.0
        try:
            _reject(start, "fixed-step range")
            expect_clean()
        finally:
            scene.render.fps, scene.render.fps_base = 60, 1.25
        try:
            source.write_bytes(source_bytes + b"\n")
            _reject(start, "digest changed")
            expect_clean()
        finally:
            source.write_bytes(source_bytes)

        # Inject failures at the two boundaries that cannot be forced by valid Blender inputs.
        real_apply = preview._apply_simulation
        opened_worlds = []

        def fail_after_creating_outputs(run, capture, frame):
            real_apply(run, capture, frame)
            opened_worlds.append(run.solver._world)
            raise runtime.JoltRuntimeError("startup failure fixture")

        with patch.object(preview, "_apply_simulation", side_effect=fail_after_creating_outputs):
            _reject(start, "startup failure fixture")
            expect_clean()
        failed_start_world, = opened_worlds
        _reject(failed_start_world.body_states, "closed")
        failure_world = start().solver._world
        with patch.object(runtime.World, "step", side_effect=runtime.JoltRuntimeError("step failure fixture")):
            scene.frame_set(RELEASE + 1)
        expect_clean()
        assert "step failure fixture" in preview._run_error[1]
        _reject(failure_world.body_states, "closed")

        lead_in()
        start()
        scene.render.fps_base = 1.0
        scene.frame_set(RELEASE + 1)
        expect_clean()
        assert "frame rate" in preview._run_error[1]
        scene.render.fps_base = 1.25

        scene.frame_set(RELEASE - 1)
        scene.render.fps_base = 1.0
        scene.frame_set(RELEASE)
        state, = start().solver._world.body_states()
        assert Vector(state.linear_velocity).length < 1e-6 and Vector(state.angular_velocity).length < 1e-6
        stop()
        scene.render.fps_base = 1.25

        lead_in()
        start()
        scene.unit_settings.scale_length = 0.5
        scene.frame_set(RELEASE + 1)
        expect_clean()
        assert "units" in preview._run_error[1].casefold()
        scene.unit_settings.scale_length = METRES_PER_UNIT

        lead_in()
        start()
        ragdoll, = _bodies(primary)[0].children
        ground, = [obj for obj in ragdoll.objects if obj.get("hkx_preview_ground")]
        ground.location.z += 0.5
        scene.frame_set(RELEASE + 1)
        expect_clean()
        assert "ground" in preview._run_error[1].casefold()

        lead_in()
        saving_world = start().solver._world
        blend = run / "jolt-handoff.blend"
        assert bpy.ops.wm.save_as_mainfile(filepath=str(blend), check_existing=False) == {"FINISHED"}
        expect_clean()
        _reject(saving_world.body_states, "closed")
        loading_world = start().solver._world
        assert bpy.ops.wm.open_mainfile(filepath=str(blend)) == {"FINISHED"}
        _reject(loading_world.body_states, "closed")
        reopened = _datablocks()
        assert all(current <= previous for current, previous in zip(reopened, clean, strict=True))
        clean = reopened
        expect_clean()
        scene = bpy.context.scene

        assert bpy.ops.ed.undo_push(message="Before Jolt preview lifecycle") == {"FINISHED"}
        scene["hkx_test_jolt_undo"] = True
        undoing_world = start(keyframed).solver._world
        scene.frame_set(scene.frame_current + 1)
        assert {item.name for item in bpy.data.scenes} > clean[0]
        assert bpy.ops.ed.undo_push(message="Snapshot with active Jolt preview") == {"FINISHED"}
        assert preview._run is not None and _datablocks() != clean
        assert bpy.ops.ed.undo() == {"FINISHED"}
        expect_clean()
        _reject(undoing_world.body_states, "closed")
        assert "hkx_test_jolt_undo" not in bpy.context.scene
        scene = bpy.context.scene
        redoing_world = start().solver._world
        assert bpy.ops.ed.redo() == {"FINISHED"}
        expect_clean()
        _reject(redoing_world.body_states, "closed")
        assert bpy.context.scene.get("hkx_test_jolt_undo") is True
        del bpy.context.scene["hkx_test_jolt_undo"]

        scene = bpy.context.scene
        disabling_world = start().solver._world
        assert bpy.ops.preferences.addon_disable(module=module) == {"FINISHED"}
        assert preview._run is None and _datablocks() == clean
        _reject(disabling_world.body_states, "closed")
        assert bpy.ops.preferences.addon_enable(module=module) == {"FINISHED"}
        assert source.read_bytes() == source_bytes and sha256(keyframed_source.read_bytes()).hexdigest() == keyframed_digest
    finally:
        preview._stop()
        scene = bpy.context.scene
        scene.unit_settings.scale_length = original_scale
        scene.render.fps, scene.render.fps_base = original_rate
        scene.use_gravity, scene.gravity = original_gravity
        if (obj := bpy.data.objects.get(sentinel_name)) is not None:
            bpy.data.objects.remove(obj, do_unlink=True)
        if (mesh := bpy.data.meshes.get(sentinel_mesh)) is not None and not mesh.users:
            bpy.data.meshes.remove(mesh)
        if not had_world and scene.rigidbody_world is not None:
            assert bpy.ops.rigidbody.world_remove() == {"FINISHED"}
        scene.frame_set(original_frame[0], subframe=original_frame[1])
