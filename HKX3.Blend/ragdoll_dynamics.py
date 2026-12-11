# SPDX-License-Identifier: GPL-3.0-only

"""Detached metric rigid-body preview with body-local joint anchors."""

from dataclasses import dataclass
import math

from mathutils import Matrix, Quaternion, Vector


_ZERO = Vector((0.0, 0.0, 0.0))
_AXES = tuple(Matrix.Identity(3).col)
_BIAS = 0.2
_ITERATIONS = 10
_CONTACT_SLOP_METRES = 0.0005
_BOUNCE_THRESHOLD_METRES_PER_SECOND = 0.2


class UnsupportedDynamics(ValueError):
    """! The source requires a capability unavailable in the detached preview."""


@dataclass(frozen=True, slots=True)
class Contact:
    """! A metric world-space contact with a unit normal from B toward A.

    `body_b` is None for a static collider outside the imported rigid-body set.
    """

    body_a: str
    body_b: str | None
    point: Vector
    normal: Vector
    penetration: float
    friction: float
    restitution: float


def create_dynamics(physics, targets_by_frame, release_frame, fps, last_frame, contacts, *,
                    gravity=(0.0, 0.0, -9.81)):
    """! Start a private preview from the supplied world-from-body samples.

    @param contacts Narrow-phase callback receiving world-from-body matrices and returning Contacts.
    @return A session providing detached poses at integer frames.
    """
    return _Dynamics(physics, targets_by_frame, release_frame, fps, last_frame, contacts, Vector(gravity))


class _Dynamics:
    backend = "Detached HKX physics preview"

    def __init__(self, physics, targets, release_frame, fps, last_frame, contacts, gravity):
        self._substeps = min(32, max(1, math.ceil(120 / fps)))
        self._dt = 1.0 / (fps * self._substeps)
        self._first_frame = min(targets)
        self._last_frame = last_frame
        self._frame = release_frame
        self._cache = {
            frame: {body_id: pose.copy() for body_id, pose in poses.items()}
            for frame, poses in targets.items()
        }
        self._gravity = gravity
        self._closed = False
        diagnostics = list(physics["warnings"])
        self._bodies = {}
        previous = targets.get(release_frame - 1, targets[release_frame])
        for record in physics["bodies"]:
            body_id = record["objectId"]
            self._bodies[body_id] = _Body(record, previous[body_id], targets[release_frame][body_id], fps, diagnostics)
        self._joints = tuple(_Joint(record, self._bodies, diagnostics) for record in physics["joints"])
        self._contacts = contacts
        self.diagnostics = tuple(dict.fromkeys(diagnostics))

    def _step(self):
        dt = self._dt
        for body in self._bodies.values():
            body.accelerate(self._gravity, dt)
        poses = self._current_poses()
        joints = [row for joint in self._joints for row in joint.rows(poses, dt)]
        contacts = [_ContactRows(contact, self._bodies, dt) for contact in self._contacts(poses)]
        for _ in range(_ITERATIONS):
            for row in joints:
                row.solve()
            for contact in contacts:
                contact.solve()
        for body in self._bodies.values():
            body.advance(dt)

    def _current_poses(self):
        return {body_id: body.matrix() for body_id, body in self._bodies.items()}

    def body_poses(self, frame):
        """! Return independent world-from-body matrices in metres at an integer frame."""
        if self._closed:
            raise RuntimeError("The ragdoll preview has already ended.")
        if not isinstance(frame, int):
            raise ValueError("Ragdoll preview readback requires an integer frame.")
        frame = min(max(frame, self._first_frame), self._last_frame)
        while self._frame < frame:
            for _ in range(self._substeps):
                self._step()
            self._frame += 1
            self._cache[self._frame] = self._current_poses()
        return {body_id: matrix.copy() for body_id, matrix in self._cache[frame].items()}

    def close(self):
        """! Release the session's simulation state and pose cache."""
        self._closed = True
        self._cache.clear()
        self._joints = ()
        self._bodies.clear()
        self._contacts = None


class _Body:
    def __init__(self, record, previous, current, fps, diagnostics):
        body_name = record["name"] or record["objectId"]
        self.local_center = Vector(record["centerOfMassMetres"])
        self.position = current @ self.local_center
        self.rotation = current.to_quaternion()
        self.velocity = _ZERO.copy()
        self.momentum = _ZERO.copy()
        self.inverse_mass = 0.0
        self.inverse_inertia = Matrix(((0.0, 0.0, 0.0),) * 3)

        kind = record["motionType"]
        if kind == "keyframed":
            diagnostics.append("Keyframed rigid bodies hold their release pose after handoff.")
        if kind in {"fixed", "keyframed"}:
            return
        if kind != "dynamic":
            raise UnsupportedDynamics(f"Rigid body {body_name!r} uses unsupported motion {kind!r}.")
        if record.get("inertiaAtCenterOfMassKgM2") is None:
            raise UnsupportedDynamics(f"Rigid body {body_name!r} has no authored inertia tensor.")

        mass = record["massKilograms"]
        if mass is None or not math.isfinite(mass) or mass <= 0.0:
            raise ValueError(f"Rigid body {body_name!r} needs a positive, finite mass.")
        self.inverse_mass = 1.0 / mass
        inertia = _validated_inertia(record["inertiaAtCenterOfMassKgM2"], body_name)
        try:
            self.local_inverse_inertia = inertia.inverted()
        except ValueError as error:
            raise UnsupportedDynamics(f"Rigid body {body_name!r} has non-invertible authored inertia.") from error
        self._update_inertia()
        self.velocity = (self.position - previous @ self.local_center) * fps
        rotation_delta = self.rotation @ previous.to_quaternion().conjugated()
        angular_velocity = _rotation_vector(rotation_delta) * fps
        basis = self.rotation.to_matrix()
        self.momentum = basis @ inertia @ basis.transposed() @ angular_velocity
        self.linear_damping = record["linearDamping"]
        self.angular_damping = record["angularDamping"]
        self.gravity_multiplier = record.get("gravityMultiplier", 1.0)
        if self.gravity_multiplier is None:
            diagnostics.append("The detached preview uses standard gravity for bodies with an invalid gravity multiplier.")
            self.gravity_multiplier = 1.0
        if record.get("timeFactor", 1.0) != 1.0:
            diagnostics.append("The detached preview uses the timeline speed for all bodies.")

    def _update_inertia(self):
        basis = self.rotation.to_matrix()
        self.inverse_inertia = basis @ self.local_inverse_inertia @ basis.transposed()

    def matrix(self):
        result = self.rotation.to_matrix().to_4x4()
        result.translation = self.position - self.rotation @ self.local_center
        return result

    def accelerate(self, gravity, dt):
        if self.inverse_mass:
            self.velocity = (self.velocity + gravity * (self.gravity_multiplier * dt)) * math.exp(-self.linear_damping * dt)
            self.momentum *= math.exp(-self.angular_damping * dt)

    def advance(self, dt):
        if self.inverse_mass:
            self.position += self.velocity * dt
            rotation_vector = (self.inverse_inertia @ self.momentum) * dt
            angle = rotation_vector.length
            if angle:
                half_angle = 0.5 * angle
                imaginary = rotation_vector * (math.sin(half_angle) / angle)
                increment = Quaternion((math.cos(half_angle), *imaginary))
                self.rotation = increment @ self.rotation
                self.rotation.normalize()
                self._update_inertia()


def _validated_inertia(rows, body_name):
    # Sylvester's criterion uses the leading principal minors of the symmetric tensor.
    scale = max(abs(value) for row in rows for value in row)
    if not math.isfinite(scale) or not scale:
        raise UnsupportedDynamics(f"Rigid body {body_name!r} has invalid authored inertia.")
    a, b, c = (value / scale for value in rows[0])
    _, d, e = (value / scale for value in rows[1])
    _, _, f = (value / scale for value in rows[2])
    symmetric = all(math.isfinite(value) and math.isclose(value, rows[j][i], rel_tol=1e-6, abs_tol=scale * 1e-8)
                    for i, row in enumerate(rows) for j, value in enumerate(row))
    if (not symmetric or a <= 0.0 or a * d <= b * b
            or a * (d * f - e * e) - b * (b * f - c * e) + c * (b * e - c * d) <= 0.0):
        raise UnsupportedDynamics(f"Rigid body {body_name!r} needs a positive-definite authored inertia tensor.")
    return Matrix(rows)


def _rotation_vector(rotation):
    if rotation.w < 0.0:
        rotation = -rotation
    imaginary = Vector((rotation.x, rotation.y, rotation.z))
    length = imaginary.length
    return imaginary * (2.0 * math.atan2(length, rotation.w) / length) if length else imaginary


class _ImpulseRow:
    """One signed impulse row with a substep-wide accumulator."""

    __slots__ = ("a", "b", "linear", "angular_a", "angular_b", "inverse_effective_mass", "accumulated",
                 "target", "minimum", "maximum")

    def __init__(self, a, b, linear, angular_a, angular_b, target=0.0, minimum=-math.inf, maximum=math.inf):
        self.a, self.b = a, b
        self.linear, self.angular_a, self.angular_b = linear, angular_a, angular_b
        denominator = a.inverse_mass * linear.length_squared + angular_a.dot(a.inverse_inertia @ angular_a)
        if b is not None:
            denominator += b.inverse_mass * linear.length_squared + angular_b.dot(b.inverse_inertia @ angular_b)
        self.inverse_effective_mass = 1.0 / denominator if denominator > 0.0 else 0.0
        self.accumulated = 0.0
        self.target, self.minimum, self.maximum = target, minimum, maximum

    def speed(self):
        speed = self.linear.dot(self.a.velocity) + self.angular_a.dot(self.a.inverse_inertia @ self.a.momentum)
        if self.b is not None:
            speed += self.angular_b.dot(self.b.inverse_inertia @ self.b.momentum) - self.linear.dot(self.b.velocity)
        return speed

    def desired_impulse(self):
        return self.accumulated + (self.target - self.speed()) * self.inverse_effective_mass

    def apply(self, accumulated):
        impulse = accumulated - self.accumulated
        if not impulse or not self.inverse_effective_mass:
            return
        self.accumulated = accumulated
        if self.a.inverse_mass:
            self.a.velocity += self.linear * (self.a.inverse_mass * impulse)
            self.a.momentum += self.angular_a * impulse
        if self.b is not None and self.b.inverse_mass:
            self.b.velocity -= self.linear * (self.b.inverse_mass * impulse)
            self.b.momentum += self.angular_b * impulse

    def solve(self):
        if self.inverse_effective_mass:
            self.apply(_clamp(self.desired_impulse(), self.minimum, self.maximum))


def _linear_row(a, b, axis, point_a, point_b, **controls):
    angular_a = (point_a - a.position).cross(axis)
    angular_b = (b.position - point_b).cross(axis) if b is not None else _ZERO
    return _ImpulseRow(a, b, axis, angular_a, angular_b, **controls)


def _angular_row(a, b, axis, **controls):
    return _ImpulseRow(a, b, _ZERO, axis, -axis, **controls)


class _ContactRows:
    def __init__(self, contact, bodies, dt):
        a = bodies[contact.body_a]
        b = bodies[contact.body_b] if contact.body_b is not None else None
        point = contact.point
        normal = contact.normal
        self.normal = _linear_row(a, b, normal, point, point, minimum=0.0)
        speed = self.normal.speed()
        bounce = -speed * min(contact.restitution, 1.0) if speed < -_BOUNCE_THRESHOLD_METRES_PER_SECOND else 0.0
        correction = max(0.0, contact.penetration - _CONTACT_SLOP_METRES)
        self.normal.target = max(bounce, _bias(correction, dt, 4.0))
        self.friction = contact.friction
        if self.friction:
            first = normal.orthogonal().normalized()
            second = normal.cross(first)
            self.tangents = (_linear_row(a, b, first, point, point), _linear_row(a, b, second, point, point))

    def solve(self):
        self.normal.solve()
        if self.friction:
            first, second = self.tangents
            x, y = first.desired_impulse(), second.desired_impulse()
            magnitude = math.hypot(x, y)
            maximum = self.friction * self.normal.accumulated
            scale = min(1.0, maximum / magnitude) if magnitude else 1.0
            first.apply(x * scale)
            second.apply(y * scale)


class _Joint:
    def __init__(self, record, bodies, diagnostics):
        self.name = record["name"] or record["objectId"]
        self.kind = record["kind"]
        if self.kind not in {"point", "hinge", "limitedHinge", "prismatic", "ragdoll"}:
            raise UnsupportedDynamics(f"Joint {self.name!r} uses unsupported type {self.kind!r}.")
        self.id_a, self.id_b = record["bodyAObjectId"], record["bodyBObjectId"]
        self.a, self.b = bodies[self.id_a], bodies[self.id_b]
        self.local_a = _local_frame(record["frameA"])
        self.local_b = _local_frame(record["frameB"])
        self.hinge_axis = record.get("freeRotationAxis")
        self.hinge_limit = _hinge_limit(record.get("hingeLimit"), self.name)
        self.hinge_axis_a = self.hinge_limit[2] if self.hinge_limit else self.hinge_axis
        self.travel = record.get("linearTravelLimit")
        self.linear_axes = record.get("linearConstraintAxes")
        self.angular_axes = record.get("angularConstraintAxes")
        self.angular_friction = record.get("angularFriction")
        self.linear_friction = record.get("linearFriction")
        if self.kind == "prismatic" and (self.travel is None or self.linear_axes is None or self.angular_axes is None):
            raise UnsupportedDynamics(f"Prismatic joint {self.name!r} has no detached slider settings.")
        limits = record.get("ragdollLimits")
        if limits and any(limits[key] for key in ("coneEnabled", "planeEnabled", "twistEnabled")):
            diagnostics.append("The detached preview omits Havok ragdoll cone, plane, and twist limits.")
        self.motors = tuple(motor for motor in record.get("motors", ()) if self._accept_motor(motor, diagnostics))

    def _accept_motor(self, motor, diagnostics):
        if motor["enabled"] is False:
            return False
        coord = motor["coordinate"]
        kind = motor["kind"]
        angular = self.kind == "limitedHinge" and coord == "angular" and motor["axisIndex"] == self.hinge_axis_a
        linear = self.kind == "prismatic" and coord == "linear" and motor["axisIndex"] == self.travel["axis"]
        bounded = _finite_values(motor, "minEffort", "maxEffort")
        targeted = (
            (kind == "position" and _finite_values(motor, "targetAngleDegrees" if angular else "targetPositionMetres",
                                                   "tau", "damping", "proportionalRecoveryVelocity", "constantRecoveryVelocity"))
            or (kind == "velocity" and _finite_values(motor, "velocityTarget", "tau")
                and not motor.get("useVelocityTargetFromConstraintTargets"))
            or (kind == "springDamper" and linear and _finite_values(motor, "targetPositionMetres",
                                                                     "linearSpringStiffness", "linearSpringDamping"))
        )
        if not ((angular or linear) and bounded and targeted):
            diagnostics.append(f"The detached preview omits the enabled {kind} motor on joint {self.name!r}.")
            return False
        if motor["minEffort"] > motor["maxEffort"]:
            raise ValueError(f"An enabled motor on joint {self.name!r} has reversed effort bounds.")
        diagnostics.append("Enabled motors use detached preview effort laws.")
        return True

    def rows(self, poses, dt):
        if not (self.a.inverse_mass or self.b.inverse_mass):
            return
        world_a = poses[self.id_a] @ self.local_a
        world_b = poses[self.id_b] @ self.local_b
        point_a, point_b = world_a.translation, world_b.translation
        separation = point_a - point_b
        axes_a, axes_b = world_a.to_3x3().col, world_b.to_3x3().col

        if self.kind == "prismatic":
            # The slider direction rotates with B, so the axis-row Jacobian uses
            # A's current anchor as the common application point.
            for index in self.linear_axes:
                axis = axes_b[index]
                yield _linear_row(self.a, self.b, axis, point_a, point_a, target=-_bias(separation.dot(axis), dt, 4.0))
            delta = world_a.to_quaternion() @ world_b.to_quaternion().conjugated()
            error = _rotation_vector(delta)
            for index in self.angular_axes:
                axis = axes_a[index]
                yield _angular_row(self.a, self.b, axis, target=-_bias(error.dot(axis), dt, 8.0))
            slide_axis = axes_b[self.travel["axis"]]
            position = separation.dot(slide_axis)
            for motor in self.motors:
                row = _linear_row(self.a, self.b, slide_axis, point_a, point_a)
                yield _motor_row(row, motor, position, dt, angular=False)
            if self.linear_friction:
                axis = axes_b[self.linear_friction["axis"]]
                maximum = self.linear_friction["maxForceNewtons"] * dt
                yield _linear_row(self.a, self.b, axis, point_a, point_a, minimum=-maximum, maximum=maximum)
            yield from _range_rows(
                lambda **kwargs: _linear_row(self.a, self.b, slide_axis, point_a, point_a, **kwargs),
                position, self.travel["minMetres"], self.travel["maxMetres"], dt, 4.0,
            )
        else:
            for axis in _AXES:
                yield _linear_row(self.a, self.b, axis, point_a, point_b, target=-_bias(separation.dot(axis), dt, 4.0))

        if self.angular_friction:
            friction = self.angular_friction
            maximum = friction["maxTorqueNewtonMetres"] * dt
            for index in range(friction["firstAxis"], friction["firstAxis"] + friction["axisCount"]):
                yield _angular_row(self.a, self.b, axes_a[index], minimum=-maximum, maximum=maximum)

        if self.hinge_axis is not None:
            yield from self._hinge_rows(axes_a, axes_b, dt)

    def _hinge_rows(self, axes_a, axes_b, dt):
        idx_a, idx_b = self.hinge_axis_a, self.hinge_axis
        axis_a, axis_b = axes_a[idx_a], axes_b[idx_b]
        alignment = _rotation_vector(axis_b.rotation_difference(axis_a))
        ref_b, other_b = axes_b[(idx_b + 1) % 3], axes_b[(idx_b + 2) % 3]
        for axis in (ref_b, other_b):
            yield _angular_row(self.a, self.b, axis, target=-_bias(alignment.dot(axis), dt, 8.0))

        if self.hinge_limit or self.motors:
            ref_a = axes_a[(idx_a + 1) % 3]
            angle = math.atan2(ref_a.dot(other_b), ref_a.dot(ref_b))
            for motor in self.motors:
                row = _angular_row(self.a, self.b, axis_a)
                yield _motor_row(row, motor, angle, dt, angular=True)
            if self.hinge_limit:
                lower, upper, _ = self.hinge_limit
                if lower <= -math.pi and upper >= math.pi:
                    return
                yield from _range_rows(lambda **kwargs: _angular_row(self.a, self.b, axis_a, **kwargs),
                                       angle, lower, upper, dt, 8.0)


def _local_frame(frame):
    x, y, z, w = frame["rotationXyzw"]
    result = Quaternion((w, x, y, z)).to_matrix().to_4x4()
    result.translation = frame["translationMetres"]
    return result


def _hinge_limit(limit, name):
    if limit and limit["enabled"]:
        lower, upper = math.radians(limit["minDegrees"]), math.radians(limit["maxDegrees"])
        if lower < -math.pi - 1e-6 or upper > math.pi + 1e-6:
            raise UnsupportedDynamics(f"Joint {name!r} has limits outside the detached hinge angle range.")
        return max(lower, -math.pi), min(upper, math.pi), limit["axis"]
    return None


def _range_rows(make_row, value, lower, upper, dt, max_correction_speed):
    if lower == upper:
        yield make_row(target=_bias(lower - value, dt, max_correction_speed))
        return
    remaining_lower, remaining_upper = lower - value, upper - value
    low_speed = _bias(remaining_lower, dt, max_correction_speed) if value < lower else remaining_lower / dt
    high_speed = _bias(remaining_upper, dt, max_correction_speed) if value > upper else remaining_upper / dt
    yield make_row(target=low_speed, minimum=0.0)
    yield make_row(target=high_speed, maximum=0.0)


def _motor_row(row, motor, coordinate, dt, *, angular):
    convert_rate = math.radians if angular else float
    row.minimum, row.maximum = motor["minEffort"] * dt, motor["maxEffort"] * dt
    speed = row.speed()
    kind = motor["kind"]
    if kind == "velocity":
        target = convert_rate(motor["velocityTarget"])
        row.target = speed + motor["tau"] * (target - speed)
    elif kind == "position":
        target = math.radians(motor["targetAngleDegrees"]) if angular else motor["targetPositionMetres"]
        error = target - coordinate
        if angular:
            error = math.remainder(error, math.tau)
        recovery = error * (motor["tau"] / dt + motor["proportionalRecoveryVelocity"])
        if error:
            recovery += convert_rate(motor["constantRecoveryVelocity"]) * math.copysign(1.0, error)
        row.target = recovery + (1.0 - motor["damping"]) * speed
    else:
        error = motor["targetPositionMetres"] - coordinate
        effort = motor["linearSpringStiffness"] * error - motor["linearSpringDamping"] * speed
        row.minimum = row.maximum = _clamp(effort * dt, row.minimum, row.maximum)
    return row


def _finite_values(record, *keys):
    return all(record.get(key) is not None and math.isfinite(record[key]) for key in keys)


def _bias(error, dt, max_speed):
    return _clamp(error * (_BIAS / dt), -max_speed, max_speed)


def _clamp(value, minimum, maximum):
    return min(max(value, minimum), maximum)
