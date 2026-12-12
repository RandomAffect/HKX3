# SPDX-License-Identifier: GPL-3.0-only

"""! Verify authored motor identity and installed linked Jolt preview response."""

from importlib import import_module
from itertools import count
from math import atan2, cos, isclose, pi, sin
from xml.etree import ElementTree

import bpy
from mathutils import Quaternion


_SCALE = 69.99125
_DT = 1 / 120
_ZERO = (0.0, 0.0, 0.0)
_IDENTITY = "(1 0 0)(0 1 0)(0 0 1)"
_NATIVE_CALLBACK = {"callbackType": 3, "userData0": 2**63 + 17, "userData1": 2**64 - 17, "userData2": 25}


def _field(owner, name, value=None, **attributes):
    field = owner.find(f"hkparam[@name='{name}']")
    if field is None:
        field = ElementTree.SubElement(owner, "hkparam", name=name, **attributes)
    if value is not None:
        field.text = str(value)
    return field


def _record(document, object_id, index):
    return document.find(f".//hkobject[@name='{object_id(index)}']")


def _base_fixture(physics_source, object_id, kind, motor_class, motor_fields, *,
                  enabled=True, reverse=False, track_max=0.55):
    document = ElementTree.parse(physics_source)
    serial = count(500)

    def record(index):
        return _record(document, object_id, index)

    def atom(owner, name, **fields):
        node = ElementTree.SubElement(_field(owner, name), "hkobject", name=object_id(next(serial)))
        for key, value in fields.items():
            _field(node, key, value)
        return node

    for body, motion, state in ((6, 18, 19), (40, 42, 43)):
        _field(record(motion), "gravityFactor", "1.875")  # Havok Half bit pattern for 1.0.
        _field(record(state), "timeFactor", "1.875")
        atom(record(body), "material", responseType="RESPONSE_SIMPLE_CONTACT")
    inverse = 1 / (4 * _SCALE**2)
    _field(record(18), "inertiaAndMassInv", f"({inverse} {inverse} {inverse} 0.5)")
    _field(record(51), "centerOfMassLocal", "(0 0 0 0)")

    motor = record(48)
    motor.set("class", motor_class)
    for child in list(motor):
        motor.remove(child)
    for key, value in motor_fields.items():
        _field(motor, key, value)
    _field(record(75), "isEnabled", "false")

    fixed_anchor = "(140 0 0)"
    first, second = (fixed_anchor, "(0 0 0)") if reverse else ("(0 0 0)", fixed_anchor)
    if reverse:
        _field(record(44), "entities", f"{object_id(40)} {object_id(6)}")
    transforms = record(61)
    _field(transforms, "transformA", f"{_IDENTITY}{first}")
    _field(transforms, "transformB", f"{_IDENTITY}{second}")
    definition, atoms = record(45), record(60)
    enabled = "true" if enabled else "false"
    if kind == "hinge":
        _field(record(62), "freeRotationAxis", 0)
        _field(record(63), "limitAxis", 0)
        _field(record(63), "minAngle", -pi / 2)
        _field(record(63), "maxAngle", pi / 2)
        _field(record(64), "isEnabled", 0)
        control = record(65)
        _field(control, "isEnabled", enabled)
        _field(control, "motorAxis", 0)
        _field(control, "targetAngle", 0.21)
        _field(control, "correspondingAngLimitSolverResultOffset", -1)
        return document

    for child in list(atoms):
        if child.get("name") != "transforms":
            atoms.remove(child)
    if kind == "slider":
        definition.set("class", "hkpPrismaticConstraintData")
        atom(atoms, "ang", firstConstrainedAxis=0, numConstrainedAxes=3)
        atom(atoms, "lin0", axisIndex=1)
        atom(atoms, "lin1", axisIndex=2)
        atom(atoms, "linLimit", axisIndex=0, min=-0.55 * _SCALE, max=track_max * _SCALE)
        atom(atoms, "motor", isEnabled=enabled, motorAxis=0, targetPosition=0.28 * _SCALE, motor=object_id(48))
    else:
        definition.set("class", "hkpRagdollConstraintData")
        angle = pi / 6
        basis = f"(1 0 0)(0 {cos(angle)} {sin(angle)})(0 {-sin(angle)} {cos(angle)})"
        _field(transforms, "transformB", f"{basis}{second}")
        group = atom(atoms, "ragdollMotors", isEnabled=enabled, target_bRca=basis)
        _field(group, "motors", f"{object_id(48)} null null", type="hkFixedArray3")
    return document


def _write(document, directory, name):
    path = directory / f"jolt-motor-{name}.xml"
    document.write(path, encoding="utf-8", xml_declaration=True)
    return path


def _import(source, import_fixture):
    name = import_fixture(source, use_absolute_path=True)
    collection = bpy.context.scene.collection.children[name]
    ragdoll, = collection.children
    return collection, ragdoll


def _world(projection, imported):
    snapshot = projection.read_linked_simulation(*imported)
    bodies = projection.project_bodies(snapshot)
    world = projection.create_projected_world(snapshot, bodies, ground=None, gravity=_ZERO, step_seconds=_DT)
    return world, tuple(body.object_id for body in bodies)


def _velocity_fields(kind, target, minimum, maximum):
    effort_scale = _SCALE if kind == "slider" else _SCALE**2
    return {"type": "TYPE_VELOCITY", "minForce": minimum * effort_scale, "maxForce": maximum * effort_scale,
            "tau": 1, "velocityTarget": target * (_SCALE if kind == "slider" else 1),
            "useVelocityTargetFromConstraintTargets": "false"}


def _check_rates(directory, physics_source, import_fixture, object_id, projection, inspector):
    steps = 12
    for kind, divisor, positive, negative in (("hinge", 4.0, 5.0, -3.0), ("slider", 2.0, 4.0, -2.0)):
        for reverse in (False, True):
            for effort in (positive, negative):
                fields = _velocity_fields(kind, 3.0 if effort > 0 else -3.0, min(0, effort), max(0, effort))
                document = _base_fixture(physics_source, object_id, kind, "hkpVelocityConstraintMotor", fields, reverse=reverse)
                source = _write(document, directory, f"{kind}-{effort}-{reverse}")
                original = source.read_bytes()
                imported = _import(source, import_fixture)
                world, identifiers = _world(projection, imported)
                index = identifiers.index(object_id(6))

                def check(world, cap):
                    world.step(steps)
                    state = world.body_states()[index]
                    velocity = state.angular_velocity if kind == "hinge" else state.linear_velocity
                    expected = (-1 if reverse else 1) * cap / divisor * (steps * _DT)
                    # Both saved bodies turn their local +X into world +Y.
                    assert isclose(velocity[1], expected, abs_tol=4e-4), (kind, reverse, velocity, expected)
                    assert abs(velocity[0]) + abs(velocity[2]) < 4e-4, (kind, reverse, velocity)

                with world:
                    check(world, effort)
                if not reverse and effort == positive:
                    editor = inspector.physics_collection(imported[1])
                    maximum, = [value for value in editor.hkx3_physics_values
                                if value.object_id == object_id(48) and value.field_key == "maxEffortNative"]
                    maximum.value = fields["maxForce"] / 2
                    restarted, order = _world(projection, imported)
                    assert order == identifiers
                    with restarted:
                        check(restarted, effort / 2)
                assert source.read_bytes() == original

    stop = _base_fixture(physics_source, object_id, "slider", "hkpVelocityConstraintMotor",
                         _velocity_fields("slider", 3.0, 0.0, 4.0), track_max=0.1)
    imported = _import(_write(stop, directory, "slider-stop"), import_fixture)
    world, identifiers = _world(projection, imported)
    with world:
        index = identifiers.index(object_id(6))
        release_y = world.body_states()[index].position[1]
        world.step(120)
        result = world.body_states()[index]
        assert isclose(result.position[1] - release_y, 0.1, abs_tol=0.003), result
        assert abs(result.linear_velocity[1]) < 0.015, result


def _check_shared_definition(directory, physics_source, import_fixture, object_id, projection, inspector):
    motor_fields = {"type": "TYPE_POSITION", "minForce": -3 * _SCALE**2, "maxForce": 5 * _SCALE**2,
                    "tau": 0.2, "damping": 0.7, "proportionalRecoveryVelocity": 1.0, "constantRecoveryVelocity": 0}
    document = _base_fixture(physics_source, object_id, "hinge", "hkpPositionConstraintMotor", motor_fields)
    constraints = _field(_record(document, object_id, 3), "constraints", f"{object_id(44)} {object_id(46)}")
    constraints.set("numelements", "2")
    _field(_record(document, object_id, 75), "targetAngle", -0.43)
    source = _write(document, directory, "shared-definition")
    original = source.read_bytes()
    imported = _import(source, import_fixture)

    def slots():
        joints = projection.read_linked_simulation(*imported)["joints"]
        assert [joint["objectId"] for joint in joints] == [object_id(44), object_id(46)]
        first, second = (joint["motorSlots"][0] for joint in joints)
        assert [slot["motorObjectId"] for slot in (first, second)] == [object_id(48), object_id(48)]
        assert [slot["enabled"] for slot in (first, second)] == [True, False]
        assert first["nativeAngularLimitSolverResultOffset"] == -1
        assert isclose(first["nativeTarget"], 0.21, abs_tol=1e-7) and isclose(second["nativeTarget"], -0.43, abs_tol=1e-7)
        return first, second

    initial = slots()
    for slot in initial:
        assert isclose(slot["metricParameters"]["maxEffort"], 5, abs_tol=1e-5)
    editor = inspector.physics_collection(imported[1])
    maximum, = [value for value in editor.hkx3_physics_values
                if value.object_id == object_id(48) and value.field_key == "maxTorqueNewtonMetres"]
    maximum.value = 2.5
    for slot in slots():
        assert isclose(slot["metricParameters"]["maxEffort"], 2.5, abs_tol=1e-5)
    assert source.read_bytes() == original

    # Align the two hinges so their opposing targets can expose their per-slot impulses.
    for name in ("transformA", "transformB"):
        frame = _field(_record(document, object_id, 61), name)
        _field(_record(document, object_id, 71), name, frame.text)
    _field(_record(document, object_id, 72), "freeRotationAxis", 0)
    _field(_record(document, object_id, 73), "limitAxis", 0)
    _field(_record(document, object_id, 74), "isEnabled", 0)
    _field(_record(document, object_id, 75), "motorAxis", 0)
    _field(_record(document, object_id, 75), "isEnabled", "true")
    source = _write(document, directory, "shared-active-definition")
    original = source.read_bytes()
    imported = _import(source, import_fixture)

    def check_impulses(expected):
        world, _ = _world(projection, imported)
        with world:
            world.step()
            first, second = world.drive_states()
            assert [(state.joint_id, state.slot) for state in (first, second)] == [(object_id(44), 0), (object_id(46), 0)]
            assert first.target_velocity > 0 and second.target_velocity < 0
            for state, effort in zip((first, second), expected, strict=True):
                assert isclose(state.applied_impulse, effort * _DT, abs_tol=1e-5), state

    check_impulses((5.0, -3.0))
    editor = inspector.physics_collection(imported[1])
    edits = {entry.field_key: entry for entry in editor.hkx3_physics_values if entry.object_id == object_id(48)}
    edits["maxTorqueNewtonMetres"].value = 2.5
    edits["minTorqueNewtonMetres"].value = -1.5
    check_impulses((2.5, -1.5))
    assert source.read_bytes() == original


def _check_ragdoll_frame(directory, physics_source, import_fixture, object_id, projection):
    fields = {"type": "TYPE_POSITION", "minForce": -20 * _SCALE**2, "maxForce": 20 * _SCALE**2,
              "tau": 0.2, "damping": 0.7, "proportionalRecoveryVelocity": 1.0, "constantRecoveryVelocity": 0}
    ragdoll = _base_fixture(physics_source, object_id, "ragdoll", "hkpPositionConstraintMotor", fields)
    imported = _import(_write(ragdoll, directory, "ragdoll-frame"), import_fixture)
    world, order = _world(projection, imported)
    with world:
        index = order.index(object_id(6))

        def orientation():
            x, y, z, w = world.body_states()[index].rotation_xyzw
            return Quaternion((w, x, y, z))

        initial_rotation = orientation()
        # The 20 N·m cap and 4 kg·m² inertia produce damped oscillation before the frame target settles.
        world.step(720)
        difference = orientation() @ initial_rotation.conjugated()
        assert isclose(2 * atan2(difference.y, difference.w), pi / 6, abs_tol=0.025), difference
        assert abs(difference.x) + abs(difference.z) < 0.015, difference
        assert abs(world.body_states()[index].angular_velocity[1]) < 0.015


def _check_springs(directory, physics_source, import_fixture, object_id, projection):
    for kind, inertia, stiffness, target in (("hinge", 4.0, 16.0, 0.21), ("slider", 2.0, 8.0, 0.28)):
        effort_scale = _SCALE if kind == "slider" else _SCALE**2
        gain_scale = 1 if kind == "slider" else _SCALE**2
        fields = {"type": "TYPE_SPRING_DAMPER", "minForce": -50 * effort_scale, "maxForce": 50 * effort_scale,
                  "springConstant": stiffness * gain_scale, "springDamping": 4 * gain_scale}
        document = _base_fixture(physics_source, object_id, kind, "hkpSpringDamperConstraintMotor", fields)
        imported = _import(_write(document, directory, f"spring-{kind}"), import_fixture)
        joint, = projection.read_linked_simulation(*imported)["joints"]
        slot, = joint["motorSlots"]
        assert isclose(slot["springStiffness"], stiffness, abs_tol=1e-5)
        assert isclose(slot["springDamping"], 4, abs_tol=1e-5)
        assert isclose(slot["nativeDefinition"]["springConstantNative"], stiffness * gain_scale, rel_tol=1e-6)
        world, order = _world(projection, imported)
        with world:
            # Release from rest. The force or torque after one step depends only on the initial spring error.
            world.step()
            state = world.body_states()[order.index(object_id(6))]
            velocity = state.angular_velocity if kind == "hinge" else state.linear_velocity
            assert isclose(velocity[1], stiffness * target / inertia * _DT, abs_tol=3e-4), (kind, velocity)


def _check_callbacks(module, directory, physics_source, import_fixture, object_id, projection, inspector, reject_simulation):
    bridge = import_module(f"{module}.hkx3_bridge")
    link = import_module(f"{module}.linked_skeleton").linked_skeleton_request
    native_type = "hkpCallbackConstraintMotor"
    fields = {"type": "TYPE_CALLBACK", "minForce": -10, "maxForce": 20, **_NATIVE_CALLBACK}
    disabled = _base_fixture(physics_source, object_id, "hinge", native_type, fields, enabled=False)
    source = _write(disabled, directory, "callback-disabled")
    original = source.read_bytes()
    imported = _import(source, import_fixture)
    initial, = projection.read_linked_simulation(*imported)["joints"]
    slot, = initial["motorSlots"]
    assert not slot["enabled"] and slot["motorType"] == native_type
    assert all(slot["nativeDefinition"][key] == value for key, value in _NATIVE_CALLBACK.items())
    world, identifiers = _world(projection, imported)
    with world:
        world.step(12)
        assert world.body_states()[identifiers.index(object_id(6))].angular_velocity == _ZERO
    output = directory / "jolt-disabled-callback.hkx"
    bridge.export_skeleton(link(*imported), inspector.physics_patches(imported[1]), str(output), sidecar=True)
    exported, = bridge.read_ragdoll_simulation(output)["joints"]
    assert exported["motorSlots"] == initial["motorSlots"] and source.read_bytes() == original

    _field(_record(disabled, object_id, 65), "isEnabled", "true")
    for discriminator, diagnostic in (("TYPE_CALLBACK", "callback"), ("TYPE_INVALID", "unsupported")):
        _field(_record(disabled, object_id, 48), "type", discriminator)
        collection, _ = _import(_write(disabled, directory, discriminator.lower()), import_fixture)
        animation, = collection.objects
        bpy.context.view_layer.objects.active = animation
        animation.select_set(True)
        reject_simulation(object_id(44), "slot 0", diagnostic)


def run(module, run_directory, physics_source, import_fixture, ragdoll_id, reject_simulation):
    """! Exercise edited motors through source verification, export and native integration."""
    projection = import_module(f"{module}.jolt_projection")
    inspector = import_module(f"{module}.ragdoll_physics")
    _check_rates(run_directory, physics_source, import_fixture, ragdoll_id, projection, inspector)
    _check_shared_definition(run_directory, physics_source, import_fixture, ragdoll_id, projection, inspector)
    _check_ragdoll_frame(run_directory, physics_source, import_fixture, ragdoll_id, projection)
    _check_springs(run_directory, physics_source, import_fixture, ragdoll_id, projection)
    _check_callbacks(module, run_directory, physics_source, import_fixture, ragdoll_id, projection, inspector, reject_simulation)
