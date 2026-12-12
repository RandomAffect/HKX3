# SPDX-License-Identifier: GPL-3.0-only

"""! Run the installed Jolt preview against two local Skyrim human skeletons.

Use stock Blender in an isolated BLENDER_USER_RESOURCES directory and pass
-- ZIP RUN_DIRECTORY MALE_HKX MALE_XML FEMALE_HKX FEMALE_XML after --python.
The HKX inputs must have their matching UUID sidecars. Supply XML dumps with
the same UUIDs to measure the original joint frames and colliders independently.
Grounded cases check for sustained rest. Free-fall cases measure a fixed interval.
The runner reports all added grounded release timeouts in one run.
"""

from collections import Counter
from hashlib import sha256
from importlib import import_module
import json
from math import asin, atan2, degrees, isclose, isfinite, pi
from pathlib import Path
from re import findall
from runpy import run_path
from shutil import copyfile
import sys
from tempfile import mkdtemp
from time import perf_counter
from xml.etree import ElementTree
from zipfile import ZipFile

import bpy
from mathutils import Matrix, Quaternion, Vector


_GAME_UNITS = 69.99125
_AXES = tuple(Vector(axis) for axis in ((1, 0, 0), (0, 1, 0), (0, 0, 1)))
_RELEASE = 12
_CASES = ((24, 0.25, False, False), (48, 2.0, False, True),
          (60, 2.0, True, False), (60, 0.25, True, True))
_PEAK_JOINT_ERROR = (0.010, 8.0)
_SETTLED_JOINT_ERROR = (0.002, 2.0)
_PEAK_GROUND_DEPTH = 0.025
_SETTLED_GROUND_CLEARANCE = 0.010
_FREE_FALL_SECONDS = 2
_REST_DEADLINE_SECONDS = 12
_REST_DWELL_SECONDS = 1
_REST_MOTION_LIMITS = (0.005, 0.05, 0.002, 0.02)  # m/s, rad/s, m, rad
_MATCHED_RELEASE_VELOCITY = (0.46875, 0.0, 0.0)


class _RestTimeout(AssertionError):
    """! A grounded release missed its sustained-rest deadline."""


def _field(element, name):
    return element.find(f"hkparam[@name='{name}']")


def _text(element, name):
    return (_field(element, name).text or "").strip()


def _inline(element, name):
    return _field(element, name).find("hkobject")


def _groups(text):
    return [tuple(map(float, match.split())) for match in findall(r"\(([^)]*)\)", text)]


def _quat(values):
    x, y, z, w = values
    return Quaternion((w, x, y, z)).normalized()


def _rigid(text):
    x, y, z, translation = _groups(text)
    basis = Matrix((x, y, z)).transposed().to_quaternion()
    return Matrix.LocRotScale(Vector(translation) / _GAME_UNITS, basis, None)


def _local_pose(values):
    t, rotation, scale = values
    return Matrix.LocRotScale(Vector(t) / _GAME_UNITS, _quat(rotation), Vector(scale))


def _reference(skeleton):
    bones = [element.get("name") for element in _field(skeleton, "bones")]
    parents = [int(value) for value in _text(skeleton, "parentIndices").split()]
    values = iter(_groups(_text(skeleton, "referencePose")))
    local = [_local_pose(values) for values in zip(values, values, values, strict=True)]
    frames = []
    for parent, frame in zip(parents, local, strict=True):
        frames.append(frame if parent == -1 else frames[parent] @ frame)
    return dict(zip(bones, frames, strict=True))


def _mapper(records, source_id, target_id, source, target):
    mapping, = [mapping for record in records if record.get("class") == "hkaSkeletonMapper"
                if (mapping := _inline(record, "mapping")) is not None
                and (_text(mapping, "skeletonA"), _text(mapping, "skeletonB")) == (source_id, target_id)]
    assert _text(mapping, "keepUnmappedLocal") == "true"
    assert len(_field(mapping, "chainMappings")) == 0
    return {target[int(_text(row, "boneB"))]: (source[int(_text(row, "boneA"))],
            _local_pose(_groups(_text(row, "aFromBTransform"))))
            for row in _field(mapping, "simpleMappings")}


def _limit(atom, axis_a, axis_b, mode):
    if _text(atom, "isEnabled") in {"0", "false"}:
        return None
    if mode != "twist":
        expected = "ZERO_WHEN_VECTORS_PERPENDICULAR" if mode == "plane" else "ZERO_WHEN_VECTORS_ALIGNED"
        assert _text(atom, "angleMeasurementMode") == expected
    return (int(_text(atom, axis_a)), int(_text(atom, axis_b)), mode,
            float(_text(atom, "minAngle")), float(_text(atom, "maxAngle")))


def _read_expected(xml, bone_count):
    records = ElementTree.parse(xml).findall("hksection/hkobject")
    objects = {element.get("name"): element for element in records}

    def only(class_name):
        entry, = [element for element in records if element.get("class") == class_name]
        return entry

    animation_id = _text(only("hkaAnimationContainer"), "skeletons").split()[0]
    ragdoll = only("hkaRagdollInstance")
    ragdoll_id = _text(ragdoll, "skeleton")
    animation, ragdoll_frames = (_reference(objects[value]) for value in (animation_id, ragdoll_id))
    assert (len(animation), len(ragdoll_frames)) == (bone_count, 18)
    forward = _mapper(records, animation_id, ragdoll_id, list(animation), list(ragdoll_frames))
    reverse = _mapper(records, ragdoll_id, animation_id, list(ragdoll_frames), list(animation))
    assert len(forward) == len(reverse) == 18

    bodies = _text(ragdoll, "rigidBodies").split()
    binding = {bodies[int(index)]: bone for index, bone in
               zip(_text(ragdoll, "boneToRigidBodyMap").split(), ragdoll_frames, strict=True)}
    by_body = {body: binding[body] for body in bodies}
    assert len(by_body) == len(bodies) == 18
    capsules = {}
    for body in bodies:
        shape = _text(_inline(objects[body], "collidable"), "shape")
        motion = _inline(objects[body], "motion")
        state = _inline(motion, "motionState")
        assert objects[shape].get("class") == "hkpCapsuleShape"
        a, b = (Vector(_groups(_text(objects[shape], field))[0][:3]) / _GAME_UNITS
                for field in ("vertexA", "vertexB"))
        radius = float(_text(objects[shape], "radius")) / _GAME_UNITS
        inverse, = _groups(_text(motion, "inertiaAndMassInv"))
        center = Vector(_groups(_text(_inline(state, "sweptTransform"), "centerOfMassLocal"))[0][:3]) / _GAME_UNITS
        capsules[body] = (shape, a, b, radius, center, 1 / inverse[3],
                          tuple(1 / (_GAME_UNITS**2 * moment) for moment in inverse[:3]))
        _check_frame(_rigid(_text(state, "transform")), ragdoll_frames[by_body[body]], 3e-5, 1e-3)
    assert _text(only("hkpPhysicsData"), "worldCinfo") == "null"

    joints = {}
    kinds = Counter()
    for identifier in _text(ragdoll, "constraints").split():
        instance = objects[identifier]
        definition = objects[_text(instance, "data")]
        limits = _inline(definition, "atoms")
        transforms = _inline(limits, "transforms")
        frames = tuple(_rigid(_text(transforms, name)) for name in ("transformA", "transformB"))
        endpoints = tuple(_text(instance, "entities").split())
        kind = definition.get("class")
        kinds[kind] += 1
        if kind == "hkpLimitedHingeConstraintData":
            axis = int(_text(_inline(limits, "2dAng"), "freeRotationAxis"))
            angle = _limit(_inline(limits, "angLimit"), "limitAxis", "limitAxis", "twist")
            rows = ((axis, axis, "cone", 0, 0), angle)
            motor = _inline(limits, "angMotor")
        else:
            rows = (_limit(_inline(limits, "twistLimit"), "twistAxis", "twistAxis", "twist"),
                    _limit(_inline(limits, "coneLimit"), "twistAxisInA", "refAxisInB", "cone"),
                    _limit(_inline(limits, "planesLimit"), "twistAxisInA", "refAxisInB", "plane"))
            motor = _inline(limits, "ragdollMotors")
        assert _text(motor, "isEnabled") in {"0", "false"}
        joints[identifier] = (endpoints, frames, tuple(row for row in rows if row is not None), kind)
    assert kinds == {"hkpLimitedHingeConstraintData": 8, "hkpRagdollConstraintData": 9}
    return animation, ragdoll_frames, by_body, capsules, joints, forward, reverse


def _rotation_distance(a, b):
    relative = b.conjugated() @ a
    return 2 * atan2(Vector((relative.x, relative.y, relative.z)).length, abs(relative.w))


def _check_frame(actual, expected, meters=6e-5, radians=1e-3):
    error = (actual.translation - expected.translation).length
    angle = _rotation_distance(actual.to_quaternion(), expected.to_quaternion())
    assert error <= meters and angle <= radians, (error, degrees(angle), actual, expected)


def _metric(frame, units):
    return Matrix.LocRotScale(frame.translation * units, frame.to_quaternion(), None)


def _evaluated(rig, units):
    rig = rig.evaluated_get(bpy.context.evaluated_depsgraph_get())
    return {bone.bone["hkx_object_id"]: _metric(rig.matrix_world @ bone.matrix, units) for bone in rig.pose.bones}


def _body_frames(poses, by_body):
    return {body: Matrix.LocRotScale(Vector(position), _quat(rotation), None)
            for body, (position, rotation) in zip(by_body, poses, strict=True)}


def _interval_error(value, minimum, maximum, circular):
    if circular:
        midpoint = (maximum + minimum) * 0.5
        return max(0, abs((value - midpoint + pi) % (2 * pi) - pi) - (maximum - minimum) * 0.5)
    return max(minimum - value, value - maximum, 0)


def _joint_errors(body_frames, joints):
    gap = angle = 0.0
    for endpoints, frames, rows, _ in joints.values():
        a, b = (body_frames[body] @ frame for body, frame in zip(endpoints, frames, strict=True))
        gap = max(gap, (a.translation - b.translation).length)
        qa, qb = a.to_quaternion(), b.to_quaternion()
        relative = qb.conjugated() @ qa
        for index_a, index_b, mode, minimum, maximum in rows:
            if mode == "twist":
                lane = relative[index_a + 1]
                if lane * lane + relative.w * relative.w < 1e-10:
                    continue
                value = 2 * atan2(lane, relative.w)
            else:
                axis_a, axis_b = qa @ _AXES[index_a], qb @ _AXES[index_b]
                cosine = max(-1.0, min(1.0, axis_a.dot(axis_b)))
                value = asin(cosine) if mode == "plane" else atan2(axis_a.cross(axis_b).length, cosine)
            angle = max(angle, _interval_error(value, minimum, maximum, mode == "twist"))
    return gap, degrees(angle)


def _lowest_capsule(body_frames, capsules):
    return min((min((body_frames[body] @ a).z, (body_frames[body] @ b).z) - radius, body)
               for body, (_, a, b, radius, *_rest) in capsules.items())


def _center_of_mass_z(frames, capsules):
    weighted = sum((frames[body] @ center).z * mass
                   for body, (_, _, _, _, center, mass, _) in capsules.items())
    return weighted / sum(capsule[5] for capsule in capsules.values())


def _check_display(ragdoll, by_body, capsules, expected_frames, units, *, geometry=False):
    checked = set()
    for obj in ragdoll.all_objects:
        if not obj.get("hkx_ragdoll_collider"):
            continue
        body = obj["hkx_body_object_id"]
        shape, a, b, radius, *_rest = capsules[body]
        assert obj["hkx_shape_object_id"] == shape and obj["hkx_bone_object_id"] == by_body[body]
        assert obj.rigid_body is None and obj.hide_select and isclose(obj.color[3], 0.15, abs_tol=1e-6)
        frame = obj.evaluated_get(bpy.context.evaluated_depsgraph_get()).matrix_world
        _check_frame(_metric(frame, units), expected_frames[body])
        if geometry:
            material, = obj.data.materials
            shader, = [node for node in material.node_tree.nodes if node.type == "BSDF_PRINCIPLED"]
            assert material.surface_render_method == "DITHERED"
            assert isclose(shader.inputs["Alpha"].default_value, 0.15, abs_tol=1e-6)
            dimensions = b - a
            vertices = [vertex.co * units for vertex in obj.data.vertices]
            assert obj.data.polygons and vertices
            for vertex in vertices:
                t = max(0.0, min(1.0, (vertex - a).dot(dimensions) / dimensions.length_squared))
                assert isclose((vertex - (a + t * dimensions)).length, radius, abs_tol=5e-6)
            assert set(Counter(edge for face in obj.data.polygons for edge in face.edge_keys).values()) == {2}
        checked.add(body)
    assert checked == capsules.keys()


def _animate_all(rig, units, *, matched_fps=None):
    angles = {}
    previous_rotation = 0.5 if matched_fps is None else 1.0
    for index, bone in enumerate(rig.pose.bones):
        bone.rotation_mode = "QUATERNION"
        angle = 0.001 + 0.00003 * (index % 11)
        axis = _AXES[index % 3]
        for frame, factor in ((_RELEASE - 1, previous_rotation), (_RELEASE, 1.0)):
            bone.rotation_quaternion = Quaternion(axis, angle * factor)
            bone.keyframe_insert(data_path="rotation_quaternion", frame=frame)
        angles[bone.name] = Quaternion(axis, angle)
    if matched_fps is None:
        mover = next(bone for bone in rig.pose.bones if bone.parent is None)
        previous, current = Vector((0, 0, 0)), Vector((0.010, 0.003, 0.005))
    else:
        # Keep the COM x coordinates in one float32 exponent range at both frames so the
        # dyadic displacement produces the same native velocity for each body.
        mover = rig
        current = Vector((3.0, 0, 0))
        previous = current - Vector(_MATCHED_RELEASE_VELOCITY) / matched_fps
    for frame, value in ((_RELEASE - 1, previous), (_RELEASE, current)):
        mover.location = value / units
        mover.keyframe_insert(data_path="location", frame=frame)
    return angles


def _check_release(states, initial, previous, capsules, fps):
    for (body, pose), state in zip(initial.items(), states, strict=True):
        _, _, _, _, center, mass, inertia = capsules[body]
        assert isclose(state.mass, mass, rel_tol=1e-5)
        for axis, expected in enumerate(inertia):
            assert isclose(state.inertia[axis * 4], expected, rel_tol=0.001)
        expected_velocity = (pose @ center - previous[body] @ center) * fps if previous else Vector((0, 0, 0))
        assert (Vector(state.linear_velocity) - expected_velocity).length <= 2e-4, (body, expected_velocity, state)
        expected_angular = _rotation_distance(pose.to_quaternion(), previous[body].to_quaternion()) * fps if previous else 0
        assert isclose(Vector(state.angular_velocity).length, expected_angular, abs_tol=5e-4)


def _rest_violations(states, frames, start_frames):
    """! Measure every body's speed and its drift since the start of the rest interval."""
    violations = {}
    for (body, frame), state in zip(frames.items(), states, strict=True):
        start = start_frames[body]
        motion = (Vector(state.linear_velocity).length, Vector(state.angular_velocity).length,
                  (frame.translation - start.translation).length,
                  _rotation_distance(frame.to_quaternion(), start.to_quaternion()))
        if not all(value <= limit for value, limit in zip(motion, _REST_MOTION_LIMITS, strict=True)):
            violations[body] = motion
    return violations


def _play_case(source, expected, modules, import_fixture, fps, units, moving, ground, *, match_release=False):
    animation_ref, ragdoll_ref, by_body, capsules, joints, forward, reverse = expected
    scene = bpy.context.scene
    scene.unit_settings.system, scene.unit_settings.scale_length = "METRIC", units
    scene.render.fps, scene.render.fps_base = fps, 1
    scene.gravity = (0, 0, -9.81 / units)
    duration = _REST_DEADLINE_SECONDS if ground else _FREE_FALL_SECONDS
    last_frame = _RELEASE + duration * fps
    scene.frame_end = max(scene.frame_end, last_frame)
    scene.frame_set(1)
    name = import_fixture(source, use_absolute_path=True, create_ground_plane=ground)
    collection = scene.collection.children[name]
    ragdoll, = collection.children
    animation, = collection.objects
    generated, = [obj for obj in ragdoll.objects if obj.type == "ARMATURE"]
    assert generated.hide_select
    names = {bone["hkx_object_id"]: bone.name for bone in generated.data.bones}
    preview, projection, policy, _bridge, inspector = modules
    snapshot = projection.read_linked_simulation(collection, ragdoll)
    assert [body["objectId"] for body in snapshot["bodies"]] == list(by_body)
    assert [joint["objectId"] for joint in snapshot["joints"]] == list(joints)
    assert all(not joint["issue"] and all(slot["enabled"] is False for slot in joint["motorSlots"])
               for joint in snapshot["joints"])
    assert all(body["material"]["responseType"] == "simpleContact" for body in snapshot["bodies"])
    assert all(body["liveMotion"]["gravityMultiplier"] == 1 and body["liveMotion"]["linearDamping"] == 0
               for body in snapshot["bodies"])
    collision = policy.compile_contact_policy(snapshot, ground=True if ground else None)
    assert collision.body_pairs == bytes(int(ground and (a == 18) != (b == 18))
                                         for a in range(18 + ground) for b in range(18 + ground))

    for key, actual in _evaluated(animation, units).items():
        _check_frame(actual, animation_ref[key])
    for bone in generated.data.bones:
        _check_frame(_metric(bone.matrix_local, units), ragdoll_ref[bone["hkx_object_id"]])
    # Posed body placement uses rigid model-space offsets even for scaled animation hands.
    neutral = {bone: _metric(animation_ref[source], 1.0) @ offset for bone, (source, offset) in forward.items()}
    for key, actual in _evaluated(generated, units).items():
        _check_frame(actual, neutral[key])
    _check_display(ragdoll, by_body, capsules, {body: neutral[bone] for body, bone in by_body.items()},
                   units, geometry=not moving)
    spans = {obj["hkx_physics_object_id"]: obj for obj in ragdoll.all_objects if "hkx_physics_body" in obj}
    assert by_body.keys() <= spans.keys() and all(not spans[body].hide_select for body in by_body)
    bpy.ops.object.select_all(action="DESELECT")
    for body in by_body:
        span = spans[body]
        span.select_set(True)
        bpy.context.view_layer.objects.active = span
        assert span.select_get() and inspector.physics_owner(scene, span) == ragdoll
        span.select_set(False)
    lowest, _ = _lowest_capsule({body: ragdoll_ref[bone] for body, bone in by_body.items()}, capsules)
    floor_top = min(0, lowest - 0.001)
    floors = [obj for obj in ragdoll.objects if obj.get("hkx_preview_ground")]
    assert len(floors) == int(ground)
    if ground:
        floor, = floors
        actual_top = max((floor.matrix_world @ Vector(point)).z for point in floor.bound_box) * units
        assert isclose(actual_top, floor_top, abs_tol=1e-5)

    rotations = _animate_all(animation, units, matched_fps=fps if match_release else None) if moving else {}
    bpy.ops.object.select_all(action="DESELECT")
    animation.select_set(True)
    bpy.context.view_layer.objects.active = animation
    before = perf_counter()
    repeated = None
    for attempt in range(2):
        scene.frame_set(1)
        previous = {}
        if moving:
            scene.frame_set(_RELEASE - 1)
            previous_animation = _evaluated(animation, units)
            previous = {body: previous_animation[forward[bone][0]] @ forward[bone][1] for body, bone in by_body.items()}
        scene.frame_set(_RELEASE)
        source_action = animation.animation_data.action if moving else None
        for pose in animation.evaluated_get(bpy.context.evaluated_depsgraph_get()).pose.bones:
            if moving:
                assert _rotation_distance(pose.matrix_basis.to_quaternion(), rotations[pose.name]) < 1e-5
        evaluated_animation = _evaluated(animation, units)
        initial = {body: evaluated_animation[forward[bone][0]] @ forward[bone][1] for body, bone in by_body.items()}
        _check_display(ragdoll, by_body, capsules, initial, units)
        assert bpy.ops.hkx3.simulate_ragdoll() == {"FINISHED"}
        assert preview._run is not None and preview._run.solver.backend == "Jolt Physics" and scene.rigidbody_world is None
        world = preview._run.solver._world
        substeps = preview._run.solver._substeps
        release_states = world.body_states()
        _check_release(release_states, initial, previous, capsules, fps)
        initial_gap, initial_angle = _joint_errors(initial, joints)
        peak_gap = peak_angle = 0.0
        support = (float("inf"), 0, "")
        quiet_start = quiet_frames = checkpoint = None
        last_violation = None
        trajectory = []
        for frame in range(_RELEASE + 1, last_frame + 1):
            scene.frame_set(frame)
            assert preview._run is not None, preview._run_error
            poses = world.body_poses()
            body_frames = _body_frames(poses, by_body)
            trajectory.append(poses)
            gap, angle = _joint_errors(body_frames, joints)
            peak_gap, peak_angle = max(peak_gap, gap), max(peak_angle, angle)
            lowest, body = _lowest_capsule(body_frames, capsules)
            support = min(support, (lowest - floor_top, frame - _RELEASE, body))
            assert isfinite(gap) and isfinite(angle)
            if ground:
                if frame - _RELEASE == _FREE_FALL_SECONDS * fps:
                    checkpoint = gap, angle, lowest - floor_top
                violations = _rest_violations(world.body_states(), body_frames, quiet_frames or body_frames)
                if violations:
                    last_violation = frame, violations
                    quiet_start = quiet_frames = None
                elif quiet_start is None:
                    quiet_start, quiet_frames = frame, body_frames
                elif frame - quiet_start >= _REST_DWELL_SECONDS * fps:
                    break
        else:
            if ground:
                violated_at, violations = last_violation
                motions = ", ".join(f"{names[by_body[body]]} (speed {linear:.4f} m/s, "
                                    f"angular speed {angular:.4f} rad/s, drift {drift:.4f} m and {turn:.4f} rad)"
                                    for body, (linear, angular, drift, turn) in violations.items())
                quiet = (frame - quiet_start) / fps if quiet_start is not None else 0.0
                assert bpy.ops.hkx3.pose_ragdoll() == {"FINISHED"} and preview._run is None
                raise _RestTimeout(f"{source.name} at {fps} fps, {units:g} m/unit, moving={moving} did not "
                                   f"remain at rest for {_REST_DWELL_SECONDS:g} s within {duration:g} s. "
                                   f"Quiet for {quiet:.3f} s at timeout. Motion exceeded limits at "
                                   f"{(violated_at - _RELEASE) / fps:.3f} s on {motions}.")
        ragdoll_pose = _evaluated(generated, units)
        animation_pose = _evaluated(animation, units)
        for body, bone in by_body.items():
            _check_frame(ragdoll_pose[bone], body_frames[body])
        for bone, (source_bone, offset) in reverse.items():
            _check_frame(animation_pose[bone], ragdoll_pose[source_bone] @ offset)
        _check_display(ragdoll, by_body, capsules, body_frames, units)
        assert all(value <= limit for value, limit in zip((peak_gap, peak_angle), _PEAK_JOINT_ERROR)), (peak_gap, peak_angle)
        assert all(value <= limit for value, limit in zip((gap, angle), _SETTLED_JOINT_ERROR)), (gap, angle)
        if ground:
            settled_clearance = _lowest_capsule(body_frames, capsules)[0] - floor_top
            assert support[0] >= -_PEAK_GROUND_DEPTH and abs(settled_clearance) < _SETTLED_GROUND_CLEARANCE, (
                support, names[by_body[support[2]]], settled_clearance, peak_gap, peak_angle, gap, angle)
        else:
            initial_z = _center_of_mass_z(initial, capsules)
            initial_speed = (initial_z - _center_of_mass_z(previous, capsules)) * fps if previous else 0
            steps = duration * fps * substeps
            dt = 1 / (fps * substeps)
            expected_z = initial_z + initial_speed * duration - 9.81 * dt**2 * steps * (steps + 1) * 0.5
            actual_z = _center_of_mass_z(body_frames, capsules)
            assert isclose(actual_z, expected_z, abs_tol=5e-4), (actual_z, expected_z)
        replay_offset = min(fps, len(trajectory) // 2)
        replay_frame = _RELEASE + replay_offset
        scene.frame_set(replay_frame)
        replay = preview._run.solver.body_poses(replay_frame)
        for body, pose in _body_frames(trajectory[replay_offset - 1], by_body).items():
            _check_frame(replay[body], pose, 1e-7, 1e-6)
        _check_display(ragdoll, by_body, capsules, replay, units)
        if repeated is not None:
            assert trajectory == repeated, (str(source), fps, units, moving, ground)
        repeated = trajectory
        assert bpy.ops.hkx3.pose_ragdoll() == {"FINISHED"}
        assert preview._run is None and not any(item.get("hkx_jolt_preview_targets") for item in bpy.data.collections)
        assert not moving or animation.animation_data.action == source_action
        scene.frame_set(_RELEASE)
        _check_display(ragdoll, by_body, capsules, initial, units)
        if moving:
            scene.frame_set(_RELEASE + fps)
            _check_display(ragdoll, by_body, capsules, initial, units)

    if ground:
        floor_report = (f"ground clearance min={support[0]:.6f} m at {support[1] / fps:.3f} s "
                        f"on {names[by_body[support[2]]]}, at rest={settled_clearance:.6f} m, "
                        f"rest confirmed at {(frame - _RELEASE) / fps:.3f} s")
        if checkpoint is not None:
            checkpoint_gap, checkpoint_angle, checkpoint_clearance = checkpoint
            floor_report += (f", joint error at 2 s={checkpoint_gap:.6f} m/{checkpoint_angle:.4f}°, "
                             f"clearance at 2 s={checkpoint_clearance:.6f} m")
    else:
        floor_report = f"ballistic COM at {duration:g} s={actual_z:.6f} m vs {expected_z:.6f} m"
    print(f"{source.stem}: {fps} fps, {units:g} m/unit, moving={moving}, floor={ground}, "
          f"{substeps} substeps, release={_RELEASE}, initial={initial_gap:.6f} m/{initial_angle:.4f}°, "
          f"peak={peak_gap:.6f} m/{peak_angle:.4f}°, settled={gap:.6f} m/{angle:.4f}°, "
          f"{floor_report}, {perf_counter() - before:.2f} s", flush=True)
    return collection.name, release_states, substeps, trajectory


def _check_matched_frame_rates(source, expected, modules, import_fixture):
    _, slow_release, slow_steps, slow = _play_case(source, expected, modules, import_fixture, 30, 2.0, True, True,
                                                    match_release=True)
    _, fast_release, fast_steps, fast = _play_case(source, expected, modules, import_fixture, 60, 2.0, True, True,
                                                   match_release=True)
    assert all(body.linear_velocity == _MATCHED_RELEASE_VELOCITY and body.angular_velocity == (0, 0, 0)
               for body in slow_release), (source.name, slow_release)
    assert slow_release == fast_release, (source.name, slow_release, fast_release)
    assert 30 * slow_steps == 60 * fast_steps == 240
    # A finer observation cadence can confirm the same one-second interval earlier.
    assert abs(len(slow) * 2 - len(fast)) <= 2, (source.name, len(slow), len(fast))
    common_frames = min(len(slow), len(fast) // 2)
    for frame, (at_30, at_60) in enumerate(zip(slow, fast[1::2]), start=1):
        assert at_30 == at_60, (source.name, frame / 30, at_30, at_60)
    print(f"{source.stem}: identical release states and poses at {common_frames} common 30/60 fps samples, "
          f"rest confirmed at {len(slow) / 30:.3f}/{len(fast) / 60:.3f} s", flush=True)


def _check_exports(directory, stem, collection_name, modules):
    _, projection, _, bridge, inspector = modules
    collection = bpy.context.scene.collection.children[collection_name]
    ragdoll, = collection.children
    source = projection.read_linked_simulation(collection, ragdoll)
    body = source["bodies"][0]
    original_motion = body["liveMotion"]
    expected_mass = original_motion["massKilograms"] * 1.1
    editor = inspector.physics_collection(ragdoll)
    mass, = [value for value in editor.hkx3_physics_values
             if value.object_id == body["objectId"] and value.field_key == "massKg"]
    assert isclose(mass.value, original_motion["massKilograms"], abs_tol=1e-6)
    mass.value = expected_mass
    blend = directory / f"{stem}.blend"
    assert bpy.ops.wm.save_as_mainfile(filepath=str(blend), check_existing=False) == {"FINISHED"}
    assert bpy.ops.wm.open_mainfile(filepath=str(blend)) == {"FINISHED"}
    collection = bpy.context.scene.collection.children[collection_name]
    ragdoll, = collection.children
    edited = projection.read_linked_simulation(collection, ragdoll)
    edited_motion = edited["bodies"][0]["liveMotion"]
    assert isclose(edited_motion["massKilograms"], expected_mass, abs_tol=1e-5)
    assert edited_motion["inertiaAtCenterOfMassKgM2"] == original_motion["inertiaAtCenterOfMassKgM2"]
    assert edited["bodies"][1:] == source["bodies"][1:] and edited["joints"] == source["joints"]
    assert edited["bodies"][0]["referenceFrame"] == body["referenceFrame"]
    assert edited["bodies"][0]["shapeOccurrences"] == body["shapeOccurrences"]

    for encoding, suffix in (("BINARY", ".hkx"), ("XML", ".hkx.xml")):
        output = directory / f"{stem}-export{suffix}"
        binary = encoding == "BINARY"
        assert bpy.ops.export_scene.hkx3(filepath=str(output), collection_name=collection_name,
                                        export_format=encoding, write_sidecar=binary) == {"FINISHED"}
        exported = bridge.read_ragdoll_simulation(output)
        assert exported["bodies"] == edited["bodies"] and exported["joints"] == edited["joints"]
        if binary:
            sidecar = output.with_suffix(output.suffix + ".ids.json")
            assert json.loads(sidecar.read_bytes())["hkxSha256"] == sha256(output.read_bytes()).hexdigest()


def main():
    args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    if args == ["--help"] or len(args) != 6:
        print(__doc__, file=sys.stdout if args == ["--help"] else sys.stderr)
        if args != ["--help"]:
            raise ValueError("Expected ZIP RUN_DIRECTORY MALE_HKX MALE_XML FEMALE_HKX FEMALE_XML.")
        return
    archive, run_directory, male, male_xml, female, female_xml = (Path(arg).resolve(strict=True) for arg in args)
    repo = next(repo for repo in bpy.context.preferences.extensions.repos if repo.module == "user_default")
    assert bpy.app.background and not bpy.app.online_access
    for path in (repo.directory, bpy.utils.user_resource("CONFIG")):
        assert Path(path).resolve().is_relative_to(run_directory), "Use an isolated profile inside RUN_DIRECTORY."
    assert bpy.ops.extensions.package_install_files(filepath=str(archive), repo=repo.module,
                                                    enable_on_install=True) == {"FINISHED"}
    prefix = f"bl_ext.{repo.module}.hkx3"
    modules = tuple(import_module(f"{prefix}.{name}") for name in (
        "ragdoll_preview", "jolt_projection", "jolt_contact_policy", "hkx3_bridge", "ragdoll_physics"))
    shared = run_path(str(Path(__file__).with_name("test_installed_extension.py")))
    with ZipFile(archive) as package:
        platform = {"linux": "linux-x64", "win32": "win-x64"}[sys.platform]
        native_info, = [name for name in package.namelist() if name.startswith(f"native/{platform}/")
                        and name.endswith("/jolt-build.txt")]
        build = package.read(native_info).decode("utf-8").splitlines()
    print(f"Blender {bpy.app.version_string}, ZIP {sha256(archive.read_bytes()).hexdigest()}", flush=True)
    print("\n".join(build), flush=True)
    bpy.context.preferences.filepaths.file_preview_type = "NONE"
    results = Path(mkdtemp(prefix="human-ragdolls-", dir=run_directory))
    timeouts = []
    for source, xml, count, grounded_regressions in (
        (male, male_xml, 99, ((30, 2.0, True, True),)),
        (female, female_xml, 126, ((30, 2.0, True, True), (25, 2.0, False, True))),
    ):
        case_path = results / source.name
        copyfile(source, case_path)
        sidecar = source.with_suffix(source.suffix + ".ids.json")
        sidecar_copy = case_path.with_suffix(case_path.suffix + ".ids.json")
        copyfile(sidecar, sidecar_copy)
        digest = sha256(source.read_bytes()).hexdigest()
        assert json.loads(sidecar_copy.read_bytes())["hkxSha256"] == digest
        print(f"{source.name}: HKX SHA-256 {digest}, XML SHA-256 {sha256(xml.read_bytes()).hexdigest()}", flush=True)
        expected = _read_expected(xml, count)
        for fps, units, moving, ground in _CASES:
            collection, *_ = _play_case(case_path, expected, modules, shared["import_fixture"],
                                         fps, units, moving, ground)
        _check_exports(results, source.stem, collection, modules)
        _check_matched_frame_rates(case_path, expected, modules, shared["import_fixture"])
        for fps, units, moving, ground in grounded_regressions:
            try:
                _play_case(case_path, expected, modules, shared["import_fixture"], fps, units, moving, ground)
            except _RestTimeout as timeout:
                print(timeout, flush=True)
                timeouts.append(str(timeout))
        assert case_path.read_bytes() == source.read_bytes() and sidecar_copy.read_bytes() == sidecar.read_bytes()
    if timeouts:
        raise AssertionError("Grounded release timeouts\n" + "\n".join(timeouts))
    print("Both human ragdolls passed stock Blender Jolt kinematics and replay checks.", flush=True)


if __name__ == "__main__":
    main()
