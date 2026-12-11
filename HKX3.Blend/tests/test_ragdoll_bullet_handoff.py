# SPDX-License-Identifier: GPL-3.0-only

"""Exercise animation handoff through the installed native Blender preview operator."""

from importlib import import_module
from math import atan2, isclose, pi
from pathlib import Path
from runpy import run_path
from xml.etree import ElementTree

import bpy
from mathutils import Matrix, Quaternion, Vector


GAME_UNITS_PER_METRE = 69.99125
METRES_PER_UNIT = 0.5
FPS = 30
RELEASE = 20
LATER = RELEASE + 8
FURTHER = RELEASE + 12
HEIGHT = 5.0
Z_AXIS = (0, 0, 1)


def write_source(run_directory, ragdoll_id):
    document = ElementTree.parse(run_directory / "ragdoll.xml")
    body = document.find(f".//hkobject[@name='{ragdoll_id(6)}']")
    motion = body.find(f".//hkobject[@name='{ragdoll_id(18)}']")
    # The XML Half spelling 1.875 has the bit pattern of Havok's stored 1.0.
    motion.find("hkparam[@name='gravityFactor']").text = "1.875"
    state = motion.find("hkparam[@name='motionState']/hkobject")
    ElementTree.SubElement(state, "hkparam", name="timeFactor").text = "1.875"
    material_field = ElementTree.SubElement(body, "hkparam", name="material")
    material = ElementTree.SubElement(material_field, "hkobject", name=ragdoll_id(52))
    ElementTree.SubElement(material, "hkparam", name="responseType").text = "RESPONSE_SIMPLE_CONTACT"
    path = run_directory / "bullet-handoff.xml"
    document.write(path, encoding="utf-8", xml_declaration=True)
    return path


def rigid_pose(x_metres, angle):
    pose = Quaternion(Z_AXIS, angle).to_matrix().to_4x4()
    pose.translation = Vector((x_metres, 0, HEIGHT)) / METRES_PER_UNIT
    return pose


def action_pose(armature, name):
    bpy.context.view_layer.update()
    depsgraph = bpy.context.evaluated_depsgraph_get()
    rig = armature.evaluated_get(depsgraph)
    return rig.matrix_world @ rig.pose.bones[name].matrix


def expect_pose(actual, expected, tolerance=3e-5):
    for left, right in zip(actual.col, expected.col, strict=True):
        assert (left - right).length < tolerance, (actual, expected)


def preview_datablocks():
    return tuple(set(blocks.keys()) for blocks in (
        bpy.data.scenes, bpy.data.collections, bpy.data.objects, bpy.data.meshes, bpy.data.actions,
    ))


def fail_start(*parts):
    before = preview_datablocks()
    try:
        bpy.ops.hkx3.simulate_ragdoll(native_bodies=True)
    except RuntimeError as error:
        assert all(part.lower() in str(error).lower() for part in parts), str(error)
    else:
        raise AssertionError(f"Expected startup to report {parts}")
    assert preview_datablocks() == before and not bpy.ops.hkx3.pose_ragdoll.poll()


def run(run_directory, module, import_fixture, ragdoll_id):
    """! Verify moving and stationary release, native replay, and preview ownership."""
    source = write_source(run_directory, ragdoll_id)
    original_bytes = source.read_bytes()
    scene = bpy.context.scene
    scene.unit_settings.scale_length = METRES_PER_UNIT
    scene.render.fps, scene.render.fps_base = FPS, 1.0
    name = import_fixture(source, use_absolute_path=True)
    preview = import_module(f"{module}.ragdoll_preview")

    def select_rig():
        collection = bpy.context.scene.collection.children[name]
        animation, = collection.objects
        ragdoll, = collection.children
        rig, = [obj for obj in ragdoll.objects if obj.type == "ARMATURE"]
        bpy.context.view_layer.objects.active = animation
        animation.select_set(True)
        return animation, rig

    animation, rig = select_rig()
    root = animation.pose.bones["Animated bone"]
    child = animation.pose.bones["Unmapped child"]
    root_name, child_name = root.name, child.name
    previous = rigid_pose(0.0, 0.0)
    release = rigid_pose(0.02, 0.03)
    first = rigid_pose(-0.06, -0.12)
    later_animation = rigid_pose(0.8, 0.45)
    animation_from_body = Quaternion(Z_AXIS, pi / 2).to_matrix().to_4x4()
    animation_from_body.translation = Vector((70, 140, 0)) / (GAME_UNITS_PER_METRE * METRES_PER_UNIT)

    root.rotation_mode = "QUATERNION"
    for frame, pose in ((1, first), (RELEASE - 1, previous), (RELEASE, release), (LATER, later_animation)):
        root.location = pose.translation
        root.rotation_quaternion = pose.to_quaternion()
        root.keyframe_insert(data_path="location", frame=frame)
        root.keyframe_insert(data_path="rotation_quaternion", frame=frame)
    for frame, x in ((1, 0.0), (RELEASE, 0.2), (LATER, 0.75)):
        child.location.x = x
        child.keyframe_insert(data_path="location", frame=frame)
    action = animation.animation_data.action

    scene.frame_set(RELEASE - 1)
    expect_pose(action_pose(rig, "Bound bone"), previous @ animation_from_body)
    scene.frame_set(RELEASE)
    expect_pose(action_pose(rig, "Bound bone"), release @ animation_from_body)
    capability = bpy.types.RigidBodyObject.bl_rna.functions.get("set_inertia_override_v1")
    if capability is None:
        fail_start("set_inertia_override_v1")
        return

    rigid_body = run_path(str(Path(__file__).with_name("test_native_inertia.py")))["rigid_body"]
    sentinel = rigid_body("Handoff working-scene body", "BOX", (0.5,) * 3, (30, 30, 0), passive=True)
    working_world = scene.rigidbody_world
    working_bodies = working_world.collection
    working_objects = tuple(working_bodies.objects)
    working_cache = working_world.point_cache
    working_range = working_cache.frame_start, working_cache.frame_end
    assert sentinel in working_objects
    clean = preview_datablocks()

    def start():
        assert bpy.ops.hkx3.simulate_ragdoll(native_bodies=True) == {"FINISHED"}
        active = preview._run
        assert active is not None and active.solver.backend == "Blender rigid bodies"
        private, = [item for item in bpy.data.scenes if item.name not in clean[0]]
        native, = [obj for obj in private.rigidbody_world.collection.objects
                   if obj.get("hkx_body_object_id") == ragdoll_id(6)]
        assert native.rigid_body.collision_shape == "SPHERE"

    def expect_clean():
        assert preview._run is None and not bpy.ops.hkx3.pose_ragdoll.poll()
        assert preview_datablocks() == clean

    def expect_driven(root_pose, child_x):
        expect_pose(action_pose(rig, "Bound bone"), root_pose @ animation_from_body)
        child_local = root_pose.inverted() @ action_pose(animation, child_name)
        expect_pose(child_local, Matrix.Translation((child_x, 0, 70 / (GAME_UNITS_PER_METRE * METRES_PER_UNIT))))
        assert animation.animation_data.action == action

    start()
    expect_pose(action_pose(animation, root_name), release)
    expect_driven(release, 0.2)
    scene.frame_set(LATER)
    falling = action_pose(animation, root_name)
    expect_driven(falling, 0.75)
    at_release = release @ animation_from_body
    delta = at_release.inverted() @ (falling @ animation_from_body)
    spin = delta.to_quaternion()
    angle = 2 * atan2(spin.z, spin.w)
    expected_angle = (LATER - RELEASE) * 0.03
    assert isclose(angle, expected_angle, abs_tol=0.003), (angle, expected_angle)
    # The stored body offset rotates during the lead-in. Compare momentum at
    # the body origin, which coincides with the center of mass in this fixture.
    previous_body = previous @ animation_from_body
    expected_delta = (at_release.translation - previous_body.translation) * (LATER - RELEASE)
    actual_delta = (falling @ animation_from_body).translation - at_release.translation
    assert (actual_delta.xy - expected_delta.xy).length * METRES_PER_UNIT < 0.006, (actual_delta, expected_delta)
    assert actual_delta.z * METRES_PER_UNIT < -0.25, actual_delta

    scene.frame_set(RELEASE - 1)
    expect_pose(action_pose(animation, root_name), previous)
    expect_pose(action_pose(rig, "Bound bone"), previous_body)
    scene.frame_set(LATER)
    expect_pose(action_pose(animation, root_name), falling)
    scene.frame_set(FURTHER)
    after_seek = action_pose(animation, root_name)
    assert bpy.ops.hkx3.pose_ragdoll() == {"FINISHED"}
    expect_clean()
    scene.frame_set(LATER)
    expect_pose(action_pose(animation, root_name), later_animation)
    expect_driven(later_animation, 0.75)

    scene.frame_set(RELEASE - 1)
    scene.frame_set(RELEASE)
    start()
    for frame in range(RELEASE + 1, FURTHER + 1):
        scene.frame_set(frame)
    expect_pose(action_pose(animation, root_name), after_seek)
    # Restarting replaces the owned preview rather than stacking another world and reverse outputs.
    start()
    assert bpy.ops.hkx3.pose_ragdoll() == {"FINISHED"}
    expect_clean()

    scene.frame_set(1)
    start()
    expect_pose(action_pose(animation, root_name), first)
    scene.frame_set(9)
    stationary = action_pose(animation, root_name)
    assert isclose(stationary.translation.x, first.translation.x, abs_tol=1e-5), stationary
    assert isclose(stationary.translation.y, first.translation.y, abs_tol=1e-5), stationary
    assert abs(stationary.to_quaternion().rotation_difference(first.to_quaternion()).angle) < 1e-5, stationary
    assert stationary.translation.z < first.translation.z - 0.25 / METRES_PER_UNIT, stationary
    assert bpy.ops.hkx3.pose_ragdoll() == {"FINISHED"}
    expect_clean()
    assert scene.rigidbody_world == working_world
    assert working_world.collection == working_bodies and tuple(working_bodies.objects) == working_objects
    assert working_world.point_cache == working_cache
    assert (working_cache.frame_start, working_cache.frame_end) == working_range

    scene.frame_set(RELEASE, subframe=0.5)
    fail_start("whole frame")
    scene.frame_set(RELEASE)
    source.write_bytes(original_bytes + b"\n")
    try:
        fail_start("linked HKX has changed")
    finally:
        source.write_bytes(original_bytes)

    start()
    blend = run_directory / "bullet-handoff.blend"
    assert bpy.ops.wm.save_as_mainfile(filepath=str(blend), check_existing=False) == {"FINISHED"}
    expect_clean()
    assert bpy.ops.wm.open_mainfile(filepath=str(blend)) == {"FINISHED"}
    reopened = preview_datablocks()
    # Reopening may discard old unused datablocks from the surrounding smoke suite.
    assert all(actual <= previous for actual, previous in zip(reopened, clean, strict=True))
    clean = reopened
    expect_clean()

    select_rig()
    assert bpy.ops.ed.undo_push(message="Before native handoff") == {"FINISHED"}
    bpy.context.scene["hkx_test_handoff_undo_marker"] = True
    assert bpy.ops.ed.undo_push(message="Native handoff undo control") == {"FINISHED"}
    start()
    assert bpy.ops.ed.undo() == {"FINISHED"}
    expect_clean()
    assert "hkx_test_handoff_undo_marker" not in bpy.context.scene
    select_rig()
    start()
    assert bpy.ops.ed.redo() == {"FINISHED"}
    expect_clean()
    assert bpy.context.scene.get("hkx_test_handoff_undo_marker") is True
    del bpy.context.scene["hkx_test_handoff_undo_marker"]

    select_rig()
    start()
    assert bpy.ops.preferences.addon_disable(module=module) == {"FINISHED"}
    assert preview._run is None and preview_datablocks() == clean
    assert bpy.ops.preferences.addon_enable(module=module) == {"FINISHED"}
    assert source.read_bytes() == original_bytes
