# SPDX-License-Identifier: GPL-3.0-only

"""Exercise the inertia override through Blender's native Bullet simulation."""

from itertools import product
from math import atan2
from pathlib import Path
import sys
from tempfile import TemporaryDirectory

import bpy
from mathutils import Quaternion, Vector


FPS = 60
AXES = tuple(Vector(axis) for axis in ((1, 0, 0), (0, 1, 0), (0, 0, 1)))
BOX_HALF_EXTENTS = (0.6, 0.5, 0.4)
MASS = 3.0
MOMENTS = (0.41, 0.52, 0.61)


def new_scene(*, gravity=0.0):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene = bpy.context.scene
    scene.gravity = (0, 0, -gravity)
    scene.render.fps = FPS
    bpy.ops.rigidbody.world_add()
    world = scene.rigidbody_world
    world.substeps_per_frame = 1
    world.solver_iterations = 40
    world.point_cache.frame_end = 40
    return scene


def rigid_body(name, kind, half_extents, position, *, passive=False, parent=None):
    mesh = bpy.data.meshes.new(name)
    mesh.from_pydata(list(product(*[(-size, size) for size in half_extents])), [], [])
    mesh.update()
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.scene.collection.objects.link(obj)
    obj.parent = parent
    obj.location = position
    obj.rotation_mode = "QUATERNION"
    with bpy.context.temp_override(object=obj, active_object=obj, selected_objects=[obj]):
        result = bpy.ops.rigidbody.object_add(type="PASSIVE" if passive else "ACTIVE")
    assert result == {"FINISHED"}, (name, result)
    settings = obj.rigid_body
    settings.collision_shape = kind
    settings.use_margin = True
    settings.collision_margin = 0.0
    settings.linear_damping = settings.angular_damping = 0.0
    settings.use_deactivation = False
    return obj


def motor_on_axis(body, axis, torque):
    origin = body.location
    anchor = rigid_body(f"{body.name} anchor", "BOX", (0.01,) * 3, origin, passive=True)
    motor = bpy.data.objects.new(f"{body.name} angular motor", None)
    bpy.context.scene.collection.objects.link(motor)
    motor.location = origin
    motor.rotation_mode = "QUATERNION"
    motor.rotation_quaternion = AXES[0].rotation_difference(axis)
    with bpy.context.temp_override(object=motor, active_object=motor, selected_objects=[motor]):
        result = bpy.ops.rigidbody.constraint_add(type="MOTOR")
    assert result == {"FINISHED"}, result
    constraint = motor.rigid_body_constraint
    constraint.object1 = anchor
    constraint.object2 = body
    constraint.disable_collisions = True
    constraint.use_motor_ang = True
    constraint.motor_ang_target_velocity = 100.0
    constraint.motor_ang_max_impulse = torque
    return constraint


def set_inertia(obj, mode, values):
    obj.rigid_body.set_inertia_override_v1(mode, values)


def evaluated_world(obj):
    return obj.evaluated_get(bpy.context.evaluated_depsgraph_get()).matrix_world.copy()


def check_close(actual, expected, tolerance, label):
    assert abs(actual - expected) <= tolerance, (label, actual, expected, tolerance)


def record_angles(scene, samples):
    angles = {body.name: [] for body, *_ in samples}
    for frame in range(1, 32):
        scene.frame_set(frame)
        if frame not in (11, 21, 31):
            continue
        for body, axis, _, initial_rotation in samples:
            delta = initial_rotation.inverted() @ evaluated_world(body).to_quaternion()
            vector = Vector((delta.x, delta.y, delta.z))
            along = vector.dot(axis)
            check_close((vector - along * axis).length, 0.0, 1e-5, f"{body.name} off-axis rotation")
            angles[body.name].append(2 * atan2(along, delta.w))
    return angles


def check_acceleration(samples, angles):
    for body, _, expected, _ in samples:
        before, middle, after = angles[body.name]
        acceleration = abs(after - 2 * middle + before) * (FPS / 10) ** 2
        check_close(acceleration, expected, expected * 0.001, f"{body.name} angular acceleration")


def test_angular_response(stock_control):
    scene = new_scene()
    orientation = Quaternion(Vector((1, 2, 3)).normalized(), 0.72)
    samples = []
    moments_by_mode = {"BOX": MOMENTS, "PRINCIPAL": (0.2, 0.3, 0.5)}
    for column, (mode, moments) in enumerate(moments_by_mode.items()):
        for index, axis in enumerate(AXES):
            position = (3 * index, 3 * column, 0)
            half_extents = BOX_HALF_EXTENTS if stock_control else (0.2, 0.2, 0.55)
            kind = "BOX" if stock_control else "CAPSULE"
            body = rigid_body(f"{mode} local axis {index}", kind, half_extents, position)
            body.rotation_quaternion = orientation
            body.rigid_body.mass = MASS
            torque = 0.2 * moments[index]
            if stock_control:
                torque = 0.2 * MOMENTS[index]
            else:
                set_inertia(body, mode, BOX_HALF_EXTENTS if mode == "BOX" else moments)
            motor_on_axis(body, orientation @ axis, torque)
            samples.append((body, axis, 0.2, orientation))

    bpy.context.view_layer.update()
    check_acceleration(samples, record_angles(scene, samples))

    # Box input follows the current mass. Explicit principal moments stay fixed.
    for body, _, _, _ in samples:
        body.rigid_body.mass = 2 * MASS
    updated = [
        (body, axis, nominal if not stock_control and body.name.startswith("PRINCIPAL") else nominal / 2, initial)
        for body, axis, nominal, initial in samples
    ]
    check_acceleration(updated, record_angles(scene, updated))

    if not stock_control:
        for body, _, _, _ in samples:
            body.rigid_body.collision_shape = "SPHERE"
        check_acceleration(updated, record_angles(scene, updated))

    scene.frame_set(1)
    for body, _, _, _ in samples:
        body.rigid_body.kinematic = True
        body.keyframe_insert(data_path="rigid_body.kinematic", frame=1)
        body.keyframe_insert(data_path="rigid_body.kinematic", frame=5)
        body.rigid_body.kinematic = False
        body.keyframe_insert(data_path="rigid_body.kinematic", frame=6)
    scene.frame_set(2)
    for body, _, _, _ in samples:
        check_close(
            evaluated_world(body).to_quaternion().rotation_difference(orientation).angle,
            0.0, 1e-5, f"{body.name} kinematic lead-in",
        )
    check_acceleration(updated, record_angles(scene, updated))

    if not stock_control:
        body = samples[0][0]
        scene.frame_set(1)
        for source, invalid in (("BOX", 0), ("BOX", float("inf")), ("PRINCIPAL", -0.5),
                                ("PRINCIPAL", float("nan"))):
            try:
                set_inertia(body, source, (0.5, invalid, 0.5))
            except (RuntimeError, ValueError):
                pass
            else:
                raise AssertionError(f"{source} inertia accepted invalid input {invalid!r}")
        check_acceleration(updated, record_angles(scene, updated))

        saved_samples = [(obj.name, axis, expected, initial) for obj, axis, expected, initial in updated]
        scratch = Path(__file__).resolve().parents[1] / "bin"
        scratch.mkdir(exist_ok=True)
        with TemporaryDirectory(prefix="native-inertia-", dir=scratch) as run_directory:
            path = str(Path(run_directory) / "inertia.blend")
            scene.frame_set(1)
            assert bpy.ops.wm.save_as_mainfile(filepath=path) == {"FINISHED"}
            assert bpy.ops.wm.open_mainfile(filepath=path) == {"FINISHED"}
            reopened = [(bpy.data.objects[name], axis, expected, initial) for name, axis, expected, initial in saved_samples]
            check_acceleration(reopened, record_angles(bpy.context.scene, reopened))

            body, axis, _, initial = reopened[0]
            set_inertia(body, "COLLISION_SHAPE", (0, 0, 0))
            sphere_moment = 0.4 * (2 * MASS) * 0.55**2
            restored = [(body, axis, 0.2 * MOMENTS[0] / sphere_moment, initial)]
            check_acceleration(restored, record_angles(bpy.context.scene, restored))


def test_contact_shape(stock_control):
    scene = new_scene()
    control = rigid_body("Control contact capsule", "CAPSULE", (0.2, 0.2, 0.55), (0, 0, 0))
    fitted = rigid_body("Contact capsule with box inertia", "CAPSULE", (0.2, 0.2, 0.55), (3, 0, 0))
    witness = rigid_body("Box volume positive control", "BOX", BOX_HALF_EXTENTS, (6, 0, 0))
    probe = rigid_body("Swept test sphere", "SPHERE", (0.04,) * 3, (0, 0, 4), passive=True)
    if not stock_control:
        set_inertia(fitted, "BOX", BOX_HALF_EXTENTS)
    bpy.context.view_layer.update()
    scene.frame_set(1)
    scene.frame_set(2)
    world = scene.rigidbody_world

    for axis, support in ((AXES[0], 0.24), (-AXES[0], 0.24), (AXES[1], 0.24),
                          (-AXES[1], 0.24), (AXES[2], 0.59), (-AXES[2], 0.59)):
        results = []
        for obj in (control, fitted):
            center = obj.location
            location, point, normal, hit = world.convex_sweep_test(probe, center + axis, center)
            assert hit, (obj.name, axis)
            height = (location - center).dot(axis)
            check_close(height, support, 0.002, f"{obj.name} capsule support")
            results.append((height, point - center, normal))
        check_close(results[0][0], results[1][0], 2e-6, "unchanged capsule support")
        for a, b in zip(results[0][1:], results[1][1:]):
            check_close((a - b).length, 0.0, 2e-6, "unchanged sweep point and normal")

    for obj, expected in ((control, False), (fitted, False), (witness, True)):
        # The sphere's path crosses the fitted box well outside the capsule.
        line = obj.location + Vector((0.45, 0, 0))
        _, _, _, hit = world.convex_sweep_test(probe, line + AXES[2], line - AXES[2])
        assert bool(hit) == expected, (obj.name, hit)

    scene.frame_set(1)
    gravity = 9.81
    scene.gravity = (0, 0, -gravity)
    drops = []
    for obj in (control, fitted, witness):
        obj.rigid_body.kinematic = True
        drop = rigid_body(f"{obj.name} drop", "SPHERE", (0.04,) * 3, obj.location + Vector((0.45, 0, 1)))
        drops.append(drop)
    bpy.context.view_layer.update()
    steps = 35
    for frame in range(1, steps + 2):
        scene.frame_set(frame)
    free_height = 1 - gravity * steps * (steps + 1) / (2 * FPS**2)
    for drop in drops[:2]:
        check_close(evaluated_world(drop).translation.z, free_height, 0.0001, f"{drop.name} unobstructed fall")
    check_close(evaluated_world(drops[2]).translation.z, 0.44, 0.005, "real box supported falling sphere")


def test_off_center_contact(stock_control):
    gravity = 9.81
    scene = new_scene(gravity=gravity)
    floor = rigid_body("Floor", "BOX", (4, 4, 0.5), (0, 0, -0.5), passive=True)
    floor.rigid_body.friction = 0.0
    floor.rigid_body.restitution = 0.9
    radius = 0.15
    arm = 0.15
    fall_steps = 14
    # Give the first contact only a small overlap so correction of penetration
    # cannot dominate the measured velocity change.
    fall = gravity * fall_steps * (fall_steps + 1) / (2 * FPS**2)
    body = rigid_body("Offset contact body", "COMPOUND", (0.01,) * 3, (0, 0, radius + fall - 0.00001))
    rigid_body("Offset contact sphere", "SPHERE", (radius,) * 3, (arm, 0, 0), passive=True, parent=body)
    body.rigid_body.mass = MASS
    body.rigid_body.friction = 0.0
    body.rigid_body.restitution = 0.9
    if stock_control:
        # Bullet's stock compound inertia uses the box bounding its children.
        moment = MASS * (2 * radius) ** 2 / 6
    else:
        moment = MOMENTS[1]
        set_inertia(body, "BOX", BOX_HALF_EXTENTS)
    bpy.context.view_layer.update()

    heights = []
    for frame in range(1, 24):
        scene.frame_set(frame)
        transform = evaluated_world(body)
        rotation = transform.to_quaternion()
        angle = 2 * atan2(rotation.y, rotation.w)
        heights.append(transform.translation.z)
        if abs(angle) < 1e-5:
            continue
        assert frame >= 3, frame
        before, at_contact, after = heights[-3:]
        impulse = MASS * ((after - 2 * at_contact + before) * FPS + gravity / FPS)
        assert impulse > 0.1, (frame, impulse)
        expected = -arm * impulse / moment
        check_close(angle * FPS, expected, 0.01 * abs(expected), "off-center contact angular impulse")
        break
    else:
        raise AssertionError("The off-center contact body did not rotate")


def main():
    args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    if args not in ([], ["--stock-control"]):
        raise ValueError("Expected only --stock-control after Blender's argument separator")
    stock_control = bool(args)
    if not stock_control and not bpy.types.RigidBodyObject.bl_rna.functions.get("set_inertia_override_v1"):
        raise RuntimeError("This test requires Blender with the HKX3 native inertia hook")
    test_angular_response(stock_control)
    test_contact_shape(stock_control)
    test_off_center_contact(stock_control)
    print("Stock Bullet inertia controls passed" if stock_control else "Native Bullet inertia hook passed")


if __name__ == "__main__":
    main()
