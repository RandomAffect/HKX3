# SPDX-License-Identifier: GPL-3.0-only

"""! Compare Jolt joint motion against independent authored-frame measurements."""

from importlib import import_module
from math import acos, asin, atan2, degrees, isclose, isfinite, pi, radians
from xml.etree import ElementTree

import bpy
from mathutils import Quaternion, Vector


AXES = tuple(Vector(axis) for axis in ((1, 0, 0), (0, 1, 0), (0, 0, 1)))
INERTIA = (0.18, 0, 0, 0, 0.20, 0, 0, 0, 0.22)
ZERO = (0.0, 0.0, 0.0)
IDENTITY = Quaternion((1, 0, 0, 0))


def xyzw(rotation):
    return rotation.x, rotation.y, rotation.z, rotation.w


def rotate(axis, angle):
    return Quaternion(AXES[axis], radians(angle))


def orientation(rotation_xyzw):
    x, y, z, w = rotation_xyzw
    return Quaternion((w, x, y, z))


def wrapped(value):
    return (value + pi) % (2 * pi) - pi


def angle_violation(value, lower, upper, *, circular=False):
    if circular:
        if upper - lower >= 2 * pi - 1e-6:
            return 0.0
        midpoint = (lower + upper) / 2
        return max(0.0, abs(wrapped(value - midpoint)) - (upper - lower) / 2)
    return max(lower - value, value - upper, 0.0)


def coordinate(rotation_a, rotation_b, row, *, twist=False):
    """! Measure axes directly from the authored world-space endpoint frames."""
    if twist:
        local = rotation_b.conjugated() @ rotation_a
        imaginary = (local.x, local.y, local.z)[row.axis_a]
        if imaginary * imaginary + local.w * local.w < 1e-12:
            return None
        return wrapped(2.0 * atan2(imaginary, local.w))
    vector_a = rotation_a @ AXES[row.axis_a]
    vector_b = rotation_b @ AXES[row.axis_b]
    projection = max(-1.0, min(1.0, vector_a.dot(vector_b)))
    return asin(projection) if row.mode == 1 else acos(projection)


def joint_angles(poses, joint):
    rotation_a = orientation(poses[0][1]) @ orientation(joint.rotation_a_xyzw)
    rotation_b = orientation(poses[1][1]) @ orientation(joint.rotation_b_xyzw)
    return tuple(coordinate(rotation_a, rotation_b, row, twist=index == 0) if row.enabled else None
                 for index, row in enumerate(joint.angular))


def angular_error(poses, joint):
    return max((angle_violation(value, row.minimum, row.maximum, circular=index == 0)
                for index, (value, row) in enumerate(zip(joint_angles(poses, joint), joint.angular, strict=True))
                if value is not None), default=0.0)


def pivot_gap(bodies, poses, joint):
    a, b = bodies[:2]
    pose_a, pose_b = poses[:2]
    anchor_a = Vector(pose_a[0]) + orientation(pose_a[1]) @ (Vector(joint.position_a) + Vector(a.center_of_mass))
    anchor_b = Vector(pose_b[0]) + orientation(pose_b[1]) @ (Vector(joint.position_b) + Vector(b.center_of_mass))
    return (anchor_a - anchor_b).length


def body(runtime, identity, *, motion="dynamic", position=ZERO, rotation=IDENTITY, center=ZERO,
         linear=ZERO, angular=ZERO):
    dynamics = {"mass": 2.0, "inertia": INERTIA} if motion == "dynamic" else {}
    return runtime.Body(identity, motion, (runtime.Shape("$", "sphere", 0.22),), **dynamics,
                        position=position, rotation_xyzw=xyzw(rotation), center_of_mass=center,
                        linear_velocity=linear, angular_velocity=angular)


def open_world(runtime, policy, bodies, joint, *, allowed=(), dt=1 / 120, gravity=ZERO):
    width = len(bodies)
    table = bytearray(width * width)
    for a, b in allowed:
        table[a * width + b] = table[b * width + a] = 1
    return runtime.create_body_world(bodies, joints=(joint,), contact_policy=policy(bytes(table), None),
                                     gravity=gravity, step_seconds=dt)


def limit(runtime, lower, upper, *, axis_a=0, axis_b=0, ref=1, mode=0):
    return runtime.AngularLimit(1, axis_a, axis_b, ref, mode, radians(lower), radians(upper), 1.0)


def check_separate_angle_rows(runtime, policy):
    blank = runtime.AngularLimit()
    cone = limit(runtime, -6000, 5)
    plane = limit(runtime, -25, 10, axis_b=1, mode=1)
    twist = limit(runtime, 170, 190)
    cases = (
        ("cone with pure pitch", (blank, cone, blank), rotate(1, 4), True, 0.15),
        ("cone with pure yaw", (blank, cone, blank), rotate(2, 4), True, 0.15),
        ("cone with combined pitch and yaw", (blank, cone, blank), rotate(1, 4) @ rotate(2, 4), False, 0.20),
        ("plane negative side", (blank, blank, plane), rotate(2, -15), True, 0.15),
        ("plane positive side", (blank, blank, plane), rotate(2, 15), False, 0.20),
        ("twist before wrap", (twist, blank, blank), rotate(0, 175), True, 0.15),
        ("twist after wrap", (twist, blank, blank), rotate(0, -175), True, 0.15),
        ("twist outside wrap", (twist, blank, blank), IDENTITY, False, 0.35),
        ("narrow cone", (blank, limit(runtime, 0, 0.25), blank), rotate(1, 2), False, 0.05),
        ("nearly full cone", (blank, limit(runtime, 0, 179.75), blank), rotate(1, 179.95), False, 0.05),
        ("directed alignment from opposition", (blank, limit(runtime, 0, 0), blank), rotate(2, 180), False, 0.30),
        ("full cone", (blank, limit(runtime, 0, 180), blank), rotate(1, 170), True, 0.15),
        ("signed plane equality", (blank, blank, limit(runtime, -12, -12, axis_b=1, mode=1)),
         rotate(2, 15), False, 0.20),
        ("narrow twist", (limit(runtime, 13.75, 14.25), blank, blank), rotate(0, 21), False, 0.10),
    )
    for label, rows, rotation, accepted, tolerance in cases:
        a = body(runtime, "a", position=(2.0, 1.0, 3.0), rotation=rotation)
        b = body(runtime, "b", motion="fixed")
        bodies = (a, b)
        joint = runtime.Joint(label, "ragdollLimits", "a", "b", angular=rows)
        with open_world(runtime, policy, bodies, joint) as world:
            before = world.body_poses()
            assert (degrees(angular_error(before, joint)) < 0.08) == accepted, (label, joint_angles(before, joint))
            world.step(240)
            after = world.body_poses()
            assert all(isfinite(component) for pose in after for lane in pose for component in lane), label
            assert degrees(angular_error(after, joint)) < tolerance, (label, joint_angles(after, joint))
            assert (Vector(after[0][0]) - Vector(before[0][0])).length < 1e-6, label
            if accepted:
                assert abs(orientation(after[0][1]).dot(orientation(before[0][1]))) > 0.999999, label

    # Change which endpoint is fixed and rotate both local frames by the same half-turn.
    mirrored = xyzw(rotate(0, 180))
    bound = limit(runtime, -25, 10, axis_b=1, mode=1)
    reversed_bodies = (body(runtime, "first", motion="fixed", rotation=rotate(2, -12)),
                       body(runtime, "second", position=(1.0, -1.0, 0.5), rotation=rotate(2, 8)))
    joint = runtime.Joint("mirrored", "ragdollLimits", "first", "second", rotation_a_xyzw=mirrored,
                          rotation_b_xyzw=mirrored, angular=(blank, blank, bound))
    with open_world(runtime, policy, reversed_bodies, joint) as world:
        assert degrees(angular_error(world.body_poses(), joint)) > 5.0
        world.step(240)
        assert degrees(angular_error(world.body_poses(), joint)) < 0.25


def check_native_hinge_slider_and_pairs(runtime, policy):
    a = body(runtime, "a", position=(0, 0.30, 0), linear=(0, 2.5, 0), angular=(1.0, 0, 0))
    b = body(runtime, "b", motion="fixed")
    slider = runtime.Joint("one-sided slider", "prismatic", "a", "b", free_axis=1, slide_min=0.20, slide_max=0.45)
    with open_world(runtime, policy, (a, b), slider) as world:
        world.step(100)
        (position, rotation), _ = world.body_poses()
        assert isclose(position[1], 0.45, abs_tol=0.004), position
        assert abs(position[0]) + abs(position[2]) < 0.002, position
        assert abs(orientation(rotation).dot(IDENTITY)) > 0.99999, rotation

    limited = runtime.Joint("locked phase", "hinge", "a", "b", angular=(limit(runtime, 12, 12),))
    with open_world(runtime, policy, (body(runtime, "a", rotation=rotate(0, -22)), b), limited) as world:
        world.step(140)
        poses = world.body_poses()
        assert degrees(angular_error(poses, limited)) < 0.15, joint_angles(poses, limited)

    # A live angular-only joint leaves the pair free to separate when its filter permits contact.
    pair = (body(runtime, "a", position=(0.34, 0, 0)), b)
    hinge = runtime.Joint("joint with contact filtering", "hingeLimits", "a", "b")
    for allowed in ((), ((0, 1),)):
        with open_world(runtime, policy, pair, hinge, allowed=allowed) as world:
            world.step(60)
            position = world.body_poses()[0][0][0]
            if allowed:
                assert position > 0.40, position
            else:
                assert isclose(position, 0.34, abs_tol=1e-6), position


def check_impacts(runtime, policy):
    for motion_b in ("fixed", "dynamic"):
        for frequency in (120, 240):
            a = body(runtime, "a", position=(0, 0, 0.8), center=(0, 0, 0.13), angular=(1.7, 0.6, -0.2))
            b = body(runtime, "b", position=(0, 0, 0.8), motion=motion_b, center=(0, 0, -0.15))
            projectile = body(runtime, "impact", position=(-1.0, 0.02, 0.76), linear=(4, 0, 0))
            bodies = (a, b, projectile)
            rows = (limit(runtime, -12, 13), limit(runtime, 0, 15), limit(runtime, -12, 12, axis_b=1, mode=1))
            joint = runtime.Joint("loaded ragdoll", "ragdoll", "a", "b", position_a=(0, 0, 0.27),
                                  position_b=(0, 0, 0.55), angular=rows)
            with open_world(runtime, policy, bodies, joint, allowed=((0, 2),), dt=1 / frequency) as world:
                release = world.body_poses()
                assert pivot_gap(bodies, release, joint) < 1e-5 and angular_error(release, joint) < 1e-5
                peaks = [0.0, 0.0]
                for _ in range(frequency * 2):
                    world.step()
                    poses = world.body_poses()
                    gap, angle = pivot_gap(bodies, poses, joint), degrees(angular_error(poses, joint))
                    peaks[0], peaks[1] = max(peaks[0], gap), max(peaks[1], angle)
                assert world.body_states()[2].linear_velocity[0] < 3.5, "The projectile must deliver a contact impulse."
                print(f"Jolt joint impact {motion_b} {frequency} Hz, peak {peaks[0]:.6f} m/{peaks[1]:.4f} deg, "
                      f"settled {gap:.6f} m/{angle:.4f} deg.", flush=True)
                assert peaks[0] < 0.0015 and peaks[1] < 0.15, (motion_b, frequency, peaks)
                assert gap < 0.0005 and angle < 0.08, (motion_b, frequency, gap, angle)


def check_linked_hinge(module, directory, physics_source, import_fixture, ragdoll_id):
    """! Exercise authored endpoint order and staged limit edits through preview startup."""
    document = ElementTree.parse(physics_source)

    def record(serial):
        return document.find(f".//hkobject[@name='{ragdoll_id(serial)}']")

    def field(owner, name, value):
        entry = owner.find(f"hkparam[@name='{name}']")
        if entry is None:
            entry = ElementTree.SubElement(owner, "hkparam", name=name)
        entry.text = value
        return entry

    for serial, motion_serial, state_serial, material_serial in ((6, 18, 19, 132), (40, 42, 43, 133)):
        # The XML spelling 1.875 encodes the Havok Half bit pattern of 1.0.
        field(record(motion_serial), "gravityFactor", "1.875")
        field(record(state_serial), "timeFactor", "1.875")
        material = ElementTree.SubElement(field(record(serial), "material", None), "hkobject", name=ragdoll_id(material_serial))
        field(material, "responseType", "RESPONSE_SIMPLE_CONTACT")
    # Give the loaded bridge fixture the moments of a 1 kg, 0.5 m sphere in SI.
    scale = 69.99125
    radius = 0.5
    inverse_moment = 1 / (0.4 * radius**2 * scale**2)
    field(record(26), "radius", str(radius * scale))
    field(record(18), "inertiaAndMassInv", f"({inverse_moment} {inverse_moment} {inverse_moment} 1)")
    field(record(65), "isEnabled", "false")
    source = directory / "jolt-linked-hinge.xml"
    document.write(source, encoding="utf-8", xml_declaration=True)
    before = source.read_bytes()

    name = import_fixture(source, use_absolute_path=True)
    scene = bpy.context.scene
    collection = scene.collection.children[name]
    ragdoll, = collection.children
    physics = import_module(f"{module}.ragdoll_physics").physics_collection(ragdoll)
    minimum, = [entry for entry in physics.hkx3_physics_values
                if entry.object_id == ragdoll_id(45) and entry.field_key == "minDegrees"]
    minimum.value = -8.0
    projection = import_module(f"{module}.jolt_projection")
    joint_projection = import_module(f"{module}.jolt_joint_projection")
    preview = import_module(f"{module}.ragdoll_preview")
    snapshot = projection.read_linked_simulation(collection, ragdoll)
    authored, = snapshot["joints"]
    assert (authored["objectId"], authored["bodyAObjectId"], authored["bodyBObjectId"]) == tuple(map(ragdoll_id, (44, 6, 40)))
    assert isclose(authored["hingeLimit"]["nativeMinRadians"], radians(-8), abs_tol=1e-7)
    bodies = projection.project_bodies(snapshot)
    projected, = joint_projection.project_joints(snapshot["joints"], bodies)
    pair = tuple(next(body for body in bodies if body.object_id == identity) for identity in (projected.body_a, projected.body_b))
    original = scene.use_gravity, scene.gravity.copy()
    try:
        scene.use_gravity = True
        scene.gravity = (0, 0, -9.81 / scene.unit_settings.scale_length)
        scene.frame_set(1)
        animation, = collection.objects
        bpy.context.view_layer.objects.active = animation
        animation.select_set(True)
        assert bpy.ops.hkx3.simulate_ragdoll() == {"FINISHED"}
        active = preview._run
        assert active is not None and active.solver.backend == "Jolt Physics"
        def read_joint_poses(frame):
            matrices = active.solver.body_poses(frame)
            return tuple((tuple(matrices[body.object_id].translation), xyzw(matrices[body.object_id].to_quaternion()))
                         for body in pair)

        initial_gap = pivot_gap(pair, read_joint_poses(1), projected)
        scene.frame_set(50)
        assert preview._run is active
        poses = read_joint_poses(50)
        gap = pivot_gap(pair, poses, projected)
        angle = degrees(angular_error(poses, projected))
        assert gap < 0.002 and angle < 0.30, (initial_gap, gap, angle, poses)
    finally:
        if bpy.ops.hkx3.pose_ragdoll.poll():
            assert bpy.ops.hkx3.pose_ragdoll() == {"FINISHED"}
        scene.use_gravity, scene.gravity = original
    assert source.read_bytes() == before

    unsupported_type = "hkpPointToPlaneConstraintData"
    definition = record(45)
    definition.set("class", unsupported_type)
    atoms = definition.find("hkparam[@name='atoms']/hkobject")
    for child in list(atoms):
        if child.get("name") != "transforms":
            atoms.remove(child)
    linear = ElementTree.SubElement(field(atoms, "lin", None), "hkobject", name=ragdoll_id(134))
    field(linear, "axisIndex", "1")
    source = directory / "jolt-linked-unsupported-joint.xml"
    document.write(source, encoding="utf-8", xml_declaration=True)
    bad_name = import_fixture(source, use_absolute_path=True)
    animation, = scene.collection.children[bad_name].objects
    bpy.context.view_layer.objects.active = animation
    animation.select_set(True)
    before = len(bpy.data.collections), len(bpy.data.objects)
    try:
        bpy.ops.hkx3.simulate_ragdoll()
    except RuntimeError as error:
        assert ragdoll_id(44) in str(error) and unsupported_type in str(error), str(error)
    else:
        raise AssertionError("An unsupported active joint started a Jolt preview.")
    assert preview._run is None and (len(bpy.data.collections), len(bpy.data.objects)) == before


def run(module, directory=None, physics_source=None, import_fixture=None, ragdoll_id=None):
    """! Exercise installed native constraints using independent pose and load fixtures."""
    runtime = import_module(f"{module}.jolt_runtime")
    policy = import_module(f"{module}.jolt_contact_policy").ContactPolicy
    check_separate_angle_rows(runtime, policy)
    check_native_hinge_slider_and_pairs(runtime, policy)
    check_impacts(runtime, policy)
    if directory is not None:
        check_linked_hinge(module, directory, physics_source, import_fixture, ragdoll_id)
