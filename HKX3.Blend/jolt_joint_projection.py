# SPDX-License-Identifier: GPL-3.0-only

"""Translate authored joints and drives into Jolt's COM-local ABI."""

import math

from mathutils import Matrix, Quaternion

from .jolt_runtime import AngularLimit, Drive, Joint


_RAGDOLL_COORDINATES = ("twist", "plane", "cone")
# Reserve separate slot IDs for the authored friction axes.
_FRICTION_SLOT_BASE = 1 << 31


def _number(value):
    value = float(value)
    if not math.isfinite(value):
        raise ValueError("The joint contains a nonfinite field.")
    return value


def _axis(value):
    if type(value) is not int or not 0 <= value < 3:
        raise ValueError(f"Invalid joint axis {value!r}.")
    return value


def _angular(atom, *, cap=False):
    if atom is None:
        return AngularLimit()
    enabled = atom["enabledCode"]
    if type(enabled) is not int or not 0 <= enabled <= 255:
        raise ValueError(f"Invalid angular enable code {enabled!r}.")
    if not enabled:
        return AngularLimit()
    axis_a = _axis(atom["axisInA"])
    axis_b = _axis(atom["axisInB"])
    reference_axis = (axis_a + 1) % 3 if atom["referenceAxis"] is None else _axis(atom["referenceAxis"])
    mode = atom["measurementMode"] if cap else 0
    if type(mode) is not int or mode not in (0, 1):
        raise ValueError(f"Unsupported angular measurement mode {mode!r}.")
    minimum, maximum = (_number(atom[field]) for field in ("nativeMinRadians", "nativeMaxRadians"))
    if minimum > maximum:
        raise ValueError("The joint has reversed angular bounds.")
    tau = _number(atom["tauFactor"])
    if not 0 <= tau <= 1:
        raise ValueError("Angular limit stiffness is outside [0, 1].")
    return AngularLimit(1, axis_a, axis_b, reference_axis, mode, minimum, maximum, tau)


def _frame(endpoint, body, *, pivotless):
    position = (0.0, 0.0, 0.0) if pivotless else tuple(
        _number(value) - offset for value, offset in zip(endpoint["translationMetres"], body.center_of_mass, strict=True)
    )
    rotation = tuple(map(_number, endpoint["rotationXyzw"]))
    if len(rotation) != 4 or not any(rotation):
        raise ValueError("The joint frame requires a nonzero XYZW quaternion.")
    return position, rotation


def _prismatic(record):
    travel = record["linearTravelLimit"]
    axis = _axis(travel["axis"])
    minimum, maximum = (_number(travel[field]) for field in ("minMetres", "maxMetres"))
    if minimum > maximum:
        raise ValueError("The prismatic joint has reversed travel bounds.")
    constrained = tuple(map(_axis, record["linearConstraintAxes"]))
    if (len(constrained) != 2 or set(constrained) != {0, 1, 2} - {axis}
            or record["angularFirstAxis"] != 0 or record["angularAxisCount"] != 3):
        raise ValueError("The prismatic joint uses an unsupported indexed translation or rotation subset.")
    return {"free_axis": axis, "slide_min": minimum, "slide_max": maximum}


def _project_joint(record, bodies):
    kind = record["kind"]
    if record.get("issue"):
        raise ValueError(record["issue"])
    if record.get("modifiers"):
        raise ValueError("The joint has an unsupported active instance modifier.")
    if kind not in {"point", "hinge", "limitedHinge", "prismatic", "ragdoll", "hingeLimits", "ragdollLimits"}:
        raise ValueError(f"Unsupported joint kind {kind!r}.")

    a, b = record["bodyAObjectId"], record["bodyBObjectId"]
    if a == b or a not in bodies or b not in bodies:
        raise ValueError("The joint requires two distinct endpoints in the selected Jolt world.")
    if list(record["orderedBodyObjectIds"]) != [a, b]:
        raise ValueError("The joint endpoint order is inconsistent.")
    pivotless = kind in {"hingeLimits", "ragdollLimits"}
    position_a, rotation_a = _frame(record["frameA"], bodies[a], pivotless=pivotless)
    position_b, rotation_b = _frame(record["frameB"], bodies[b], pivotless=pivotless)
    settings = {}
    if kind in {"hinge", "limitedHinge", "hingeLimits"}:
        settings = {"free_axis": _axis(record["freeRotationAxis"]), "angular": (_angular(record["hingeLimit"]),)}
        if kind == "limitedHinge":
            kind = "hinge"
    elif kind == "prismatic":
        settings = _prismatic(record)
    elif kind in {"ragdoll", "ragdollLimits"}:
        limits = record["ragdollLimits"]
        settings = {"angular": (_angular(limits["twist"]), _angular(limits["cone"], cap=True),
                                _angular(limits["plane"], cap=True))}
    return Joint(record["objectId"], kind, a, b, position_a, rotation_a, position_b, rotation_b,
                 type_name=record["typeName"], **settings)


def project_joints(records, bodies):
    """! Resolve instance records in source order and preserve A/B endpoint order."""
    body_by_id = {body.object_id: body for body in bodies}
    result = []
    for record in records:
        try:
            result.append(_project_joint(record, body_by_id))
        except (KeyError, TypeError, ValueError) as error:
            raise ValueError(f"Cannot project Jolt joint {record.get('objectId')} ({record.get('typeName')}). {error}") from error
    return tuple(result)


def _drive_field(parameters, name):
    value = parameters.get(name)
    if value is None:
        raise ValueError(f"The drive has no finite {name} value.")
    return _number(value)


def _ragdoll_target(slot, joint):
    target = tuple(map(_number, slot["targetOrientation"]))
    if len(target) != 9:
        raise ValueError("The ragdoll motor requires a three-dimensional target basis.")
    # The bridge emits rows using System.Numerics' row-vector convention.
    # Havok's bRca maps A's constraint frame into B's body frame.
    body_target = Matrix((target[:3], target[3:6], target[6:])).transposed()
    axes = tuple(body_target.col)
    if (not math.isclose(body_target.determinant(), 1.0, abs_tol=1e-4)
            or any(not math.isclose(axis.length_squared, 1.0, abs_tol=1e-4) for axis in axes)):
        raise ValueError("The ragdoll motor target basis must be a rotation.")
    x, y, z, w = joint.rotation_b_xyzw
    constraint_b = Quaternion((w, x, y, z)).normalized()
    result = constraint_b.inverted() @ body_target.to_quaternion()
    return result.x, result.y, result.z, result.w


def _motor(slot, joint):
    parameters = slot["metricParameters"]
    kind = parameters.get("kind") if parameters else None
    if kind == "callback":
        raise ValueError("Unsupported active callback motor.")
    if kind not in {"position", "velocity", "springDamper"}:
        definition = slot["nativeDefinition"] or {}
        raise ValueError(f"Unsupported active motor {slot['motorType']} with discriminator {definition.get('typeDiscriminator')!r}.")
    axis = _axis(slot["axisIndex"])
    coordinate = slot["coordinate"]
    settings = {"switch_bodies": slot.get("switchBodies") is True}
    fixed_velocity = kind == "velocity" and not parameters.get("useVelocityTargetFromConstraintTargets")
    if coordinate == "angular" and joint.kind == "ragdoll":
        if not fixed_velocity:
            settings["target_rotation_xyzw"] = _ragdoll_target(slot, joint)
        coordinate = _RAGDOLL_COORDINATES[axis]
        target = 0.0
    elif coordinate == "angular" and joint.kind == "hinge":
        target = 0.0 if fixed_velocity else _drive_field(slot, "nativeTarget")
        if abs(target) > math.pi + 1e-6:
            raise ValueError("The motor requests a multi-revolution hinge target.")
    elif coordinate == "linear" and joint.kind == "prismatic":
        target = 0.0 if fixed_velocity else _drive_field(slot, "targetPositionMetres")
    else:
        raise ValueError(f"Unsupported active {coordinate} motor on {joint.kind}.")
    rate = math.radians if coordinate != "linear" else float
    if kind == "position":
        settings.update(tau=_drive_field(parameters, "tau"), damping=_drive_field(parameters, "damping"),
                        proportional_recovery=_drive_field(parameters, "proportionalRecoveryVelocity"),
                        constant_recovery=rate(_drive_field(parameters, "constantRecoveryVelocity")))
    elif kind == "velocity":
        settings["tau"] = _drive_field(parameters, "tau")
        if parameters.get("useVelocityTargetFromConstraintTargets"):
            kind = "velocityFromTargets"
        else:
            target = rate(_drive_field(parameters, "velocityTarget"))
    else:
        settings.update(stiffness=_drive_field(slot, "springStiffness"), damping=_drive_field(slot, "springDamping"))
    return Drive(joint.object_id, slot["index"], kind, coordinate, axis,
                 _drive_field(parameters, "minEffort"), _drive_field(parameters, "maxEffort"), target, **settings)


def _friction(record, joint):
    angular = record.get("angularFriction")
    if angular and angular["enabledCode"]:
        first = _axis(angular["firstAxis"])
        count = angular["axisCount"]
        if type(count) is not int or not 0 <= count <= 3 - first:
            raise ValueError("The angular friction atom uses an invalid axis range.")
        torque = _drive_field(angular, "maxTorqueNewtonMetres")
        if torque != 0.0:
            for axis in range(first, first + count):
                yield Drive(joint.object_id, _FRICTION_SLOT_BASE + 4 + axis, "friction", "angular", axis, -torque, torque)
    linear = record.get("linearFriction")
    if linear and linear["enabledCode"]:
        axis = _axis(linear["axis"])
        force = _drive_field(linear, "maxForceNewtons")
        if force != 0.0:
            yield Drive(joint.object_id, _FRICTION_SLOT_BASE + axis, "friction", "linear", axis, -force, force)


def project_drives(records, joints):
    """! Resolve active rows by instance and slot while keeping disabled source records detached."""
    result = []
    for record, joint in zip(records, joints, strict=True):
        label = f"Jolt joint {joint.object_id} ({joint.type_name or joint.kind})"
        try:
            result.extend(_friction(record, joint))
        except (KeyError, TypeError, ValueError) as error:
            raise ValueError(f"Cannot project {label} friction. {error}") from error
        for slot in record["motorSlots"]:
            if slot["enabled"] is False or slot["motorObjectId"] is None:
                continue
            try:
                if slot["enabled"] is not True:
                    raise ValueError("The motor enable state is unsupported.")
                result.append(_motor(slot, joint))
            except (KeyError, TypeError, ValueError) as error:
                raise ValueError(f"Cannot project {label} slot {slot['index']}. {error}") from error
    return tuple(result)
