# SPDX-License-Identifier: GPL-3.0-only

"""Load the packaged HKX3 Jolt adapter and manage its native worlds."""

import ctypes
import platform
import re
import sys
from dataclasses import dataclass
from operator import index
from pathlib import Path
from threading import Lock
from weakref import finalize


_ABI_VERSION = 6
_PLATFORM_LIBRARIES = {
    "linux": ("linux-x64", "libhkx3_jolt.so"),
    "win32": ("win-x64", "hkx3_jolt.dll"),
}
_LOAD_LIBRARY_SEARCH_DLL_LOAD_DIR = 0x00000100
_LOAD_LIBRARY_SEARCH_SYSTEM32 = 0x00000800
_ERROR_SIZE = 1024
_UINT32_MAX = (1 << 32) - 1
_UINT32 = ctypes.c_uint32
_VEC3 = ctypes.c_float * 3
_QUATERNION = ctypes.c_float * 4
_TENSOR = ctypes.c_float * 9
_ERROR_POINTER = ctypes.POINTER(ctypes.c_char)
_HANDLE_POINTER = ctypes.POINTER(ctypes.c_void_p)
_BYTE_POINTER = ctypes.POINTER(ctypes.c_uint8)
_MOTION_TYPES = {"fixed": 0, "keyframed": 1, "dynamic": 2}
_SHAPE_TYPES = {"sphere": 0, "capsule": 1, "box": 2, "hull": 3}
_JOINT_TYPES = {"point": 0, "hinge": 1, "prismatic": 2, "hingeLimits": 3, "ragdoll": 4, "ragdollLimits": 5}
_DRIVE_KINDS = {"friction": 0, "velocity": 1, "position": 2, "springDamper": 3, "velocityFromTargets": 4}
_DRIVE_COORDINATES = {"linear": 0, "angular": 1, "twist": 2, "plane": 3, "cone": 4}
_BODY_DIAGNOSTIC = re.compile(r"\bBody (\d+)(?: leaf (\d+))?\b")
_JOINT_DIAGNOSTIC = re.compile(r"\bJoint (\d+)\b")
_ZERO = (0.0, 0.0, 0.0)
_IDENTITY = (0.0, 0.0, 0.0, 1.0)


class JoltRuntimeError(RuntimeError):
    """! The packaged Jolt adapter could not perform an operation."""


@dataclass(frozen=True, slots=True)
class Shape:
    """! A primitive occurrence in the body-local frame, in metres."""

    path: str
    kind: str
    radius: float
    translation: tuple = _ZERO
    rotation_xyzw: tuple = _IDENTITY
    point_a: tuple = _ZERO
    point_b: tuple = _ZERO
    half_extents: tuple = _ZERO
    vertices: tuple = ()


@dataclass(frozen=True, slots=True)
class Body:
    """! One metric Jolt body. The tensor is row-major about the local center of mass."""

    object_id: str
    motion_type: str
    shapes: tuple[Shape, ...]
    position: tuple = _ZERO
    rotation_xyzw: tuple = _IDENTITY
    linear_velocity: tuple = _ZERO
    angular_velocity: tuple = _ZERO
    center_of_mass: tuple = _ZERO
    mass: float = 0.0
    inertia: tuple = (0.0,) * 9
    friction: float = 0.0
    restitution: float = 0.0
    linear_damping: float = 0.0
    angular_damping: float = 0.0
    gravity_factor: float = 1.0
    max_linear_speed: float = 0.0
    max_angular_speed: float = 0.0


@dataclass(frozen=True, slots=True)
class GroundBox:
    """! A passive box at its evaluated world pose, in metres."""

    half_extents: tuple
    position: tuple = _ZERO
    rotation_xyzw: tuple = _IDENTITY
    friction: float = 0.8


@dataclass(frozen=True, slots=True)
class AngularLimit:
    """! An authored angular row with indexed axes and bounds in radians."""

    enabled: int = 0
    axis_a: int = 0
    axis_b: int = 0
    reference_axis: int = 0
    mode: int = 0
    minimum: float = 0.0
    maximum: float = 0.0
    tau: float = 0.0


@dataclass(frozen=True, slots=True)
class Joint:
    """! Ordered body endpoints, with positions relative to the respective body COMs."""

    object_id: str
    kind: str
    body_a: str
    body_b: str
    position_a: tuple = _ZERO
    rotation_a_xyzw: tuple = _IDENTITY
    position_b: tuple = _ZERO
    rotation_b_xyzw: tuple = _IDENTITY
    free_axis: int = 0
    slide_min: float = 0.0
    slide_max: float = 0.0
    angular: tuple[AngularLimit, ...] = ()
    type_name: str | None = None


@dataclass(frozen=True, slots=True)
class Drive:
    """! One authored joint slot or friction row in SI units and radians."""

    joint_id: str
    slot: int
    kind: str
    coordinate: str
    axis: int
    minimum_effort: float
    maximum_effort: float
    target: float = 0.0
    tau: float = 0.0
    damping: float = 0.0
    stiffness: float = 0.0
    proportional_recovery: float = 0.0
    constant_recovery: float = 0.0
    target_rotation_xyzw: tuple | None = None
    switch_bodies: bool = False


@dataclass(frozen=True, slots=True)
class DriveTarget:
    """! A target sample in the same coordinate and frame as its drive."""

    joint_id: str
    slot: int
    target: float = 0.0
    target_rotation_xyzw: tuple = _IDENTITY


@dataclass(frozen=True, slots=True)
class DriveState:
    """! Signed impulse from the last substep and the sampled target velocity."""

    joint_id: str
    slot: int
    applied_impulse: float
    target_velocity: float


@dataclass(frozen=True, slots=True)
class BodyState:
    """! Readback of body-origin pose, world velocities and local mass properties."""

    position: tuple
    rotation_xyzw: tuple
    linear_velocity: tuple
    angular_velocity: tuple
    center_of_mass: tuple
    mass: float
    inertia: tuple


class _WorldConfig(ctypes.Structure):
    _fields_ = (("gravity", _VEC3), ("step_seconds", ctypes.c_float))


class _Pose(ctypes.Structure):
    _fields_ = (("position", _VEC3), ("rotation_xyzw", _QUATERNION))


class _Body(ctypes.Structure):
    _fields_ = (
        ("motion_type", _UINT32), ("first_leaf", _UINT32), ("leaf_count", _UINT32),
        ("mass", ctypes.c_float), ("position", _VEC3), ("rotation_xyzw", _QUATERNION),
        ("linear_velocity", _VEC3), ("angular_velocity", _VEC3), ("center_of_mass", _VEC3),
        ("inertia", _TENSOR), ("friction", ctypes.c_float), ("restitution", ctypes.c_float),
        ("linear_damping", ctypes.c_float), ("angular_damping", ctypes.c_float),
        ("gravity_factor", ctypes.c_float), ("max_linear_speed", ctypes.c_float),
        ("max_angular_speed", ctypes.c_float),
    )


class _Shape(ctypes.Structure):
    _fields_ = (
        ("kind", _UINT32), ("first_vertex", _UINT32), ("vertex_count", _UINT32),
        ("radius", ctypes.c_float), ("translation", _VEC3), ("rotation_xyzw", _QUATERNION),
        ("point_a", _VEC3), ("point_b", _VEC3), ("half_extents", _VEC3),
    )


class _GroundBox(ctypes.Structure):
    _fields_ = (("position", _VEC3), ("rotation_xyzw", _QUATERNION),
                ("half_extents", _VEC3), ("friction", ctypes.c_float))


class _BodyState(ctypes.Structure):
    _fields_ = (
        ("position", _VEC3), ("rotation_xyzw", _QUATERNION),
        ("linear_velocity", _VEC3), ("angular_velocity", _VEC3), ("center_of_mass", _VEC3),
        ("mass", ctypes.c_float), ("inertia", _TENSOR),
    )


class _KinematicTarget(ctypes.Structure):
    _fields_ = (("body_index", _UINT32), ("position", _VEC3), ("rotation_xyzw", _QUATERNION))


class _AngularLimit(ctypes.Structure):
    _fields_ = (
        ("enabled", _UINT32), ("axis_a", _UINT32), ("axis_b", _UINT32), ("reference_axis", _UINT32),
        ("mode", _UINT32), ("minimum", ctypes.c_float), ("maximum", ctypes.c_float), ("tau", ctypes.c_float),
    )


class _Joint(ctypes.Structure):
    _fields_ = (
        ("kind", _UINT32), ("body_a", _UINT32), ("body_b", _UINT32), ("free_axis", _UINT32),
        ("position_a", _VEC3), ("rotation_a_xyzw", _QUATERNION),
        ("position_b", _VEC3), ("rotation_b_xyzw", _QUATERNION),
        ("slide_min", ctypes.c_float), ("slide_max", ctypes.c_float), ("angular", _AngularLimit * 3),
    )


class _Drive(ctypes.Structure):
    _fields_ = (
        ("joint_index", _UINT32), ("slot", _UINT32), ("kind", _UINT32), ("coordinate", _UINT32),
        ("axis", _UINT32), ("flags", _UINT32), ("minimum_effort", ctypes.c_float), ("maximum_effort", ctypes.c_float),
        ("target", ctypes.c_float), ("tau", ctypes.c_float), ("damping", ctypes.c_float), ("stiffness", ctypes.c_float),
        ("proportional_recovery", ctypes.c_float), ("constant_recovery", ctypes.c_float),
        ("target_rotation_xyzw", _QUATERNION),
    )


class _DriveTarget(ctypes.Structure):
    _fields_ = (("joint_index", _UINT32), ("slot", _UINT32), ("target", ctypes.c_float),
                ("target_rotation_xyzw", _QUATERNION))


class _DriveState(ctypes.Structure):
    _fields_ = (("joint_index", _UINT32), ("slot", _UINT32), ("applied_impulse", ctypes.c_float),
                ("target_velocity", ctypes.c_float))


def _host_library():
    """! Resolve the bundled platform and library name for the running process."""
    machine = platform.machine()
    library = _PLATFORM_LIBRARIES.get(sys.platform)
    if library and machine.casefold() in {"x86_64", "amd64"} and ctypes.sizeof(ctypes.c_void_p) == 8:
        return library
    raise JoltRuntimeError(
        "The HKX3 Jolt runtime requires 64-bit x86 Windows or Linux. "
        f"This process reports {sys.platform} on {machine or 'an unknown architecture'}."
    )


def _find_library():
    """! Locate the one regular Jolt library for this host in the extension package."""
    platform_name, library_name = _host_library()
    native_root = Path(__file__).resolve().parent / "native"
    root = native_root / platform_name
    libraries = []
    try:
        for parent in (native_root, root):
            if parent.is_symlink() or parent.is_junction() or (parent.exists() and not parent.is_dir()):
                raise JoltRuntimeError(f"Expected a regular HKX3 native library directory at {parent}.")
        if root.is_dir():
            for directory in root.iterdir():
                name = directory.name
                if len(name) != 64 or any(character not in "0123456789abcdef" for character in name):
                    continue
                if directory.is_symlink() or directory.is_junction() or not directory.is_dir():
                    raise JoltRuntimeError(f"Expected a regular HKX3 Jolt bundle directory at {directory}.")
                library = directory / library_name
                if library.is_symlink() or (library.exists() and not library.is_file()):
                    raise JoltRuntimeError(f"The HKX3 Jolt library must be a regular package file. {library}")
                if library.is_file():
                    libraries.append(library)
    except OSError as error:
        raise JoltRuntimeError(f"Could not inspect the HKX3 native library directory {root}. {error}") from error
    if not libraries:
        raise JoltRuntimeError(f"The HKX3 extension package is missing {library_name} under {root}.")
    if len(libraries) != 1:
        raise JoltRuntimeError(f"The HKX3 extension package contains multiple Jolt libraries under {root}.")
    return libraries[0]


def _bind(library, name, result_type, *argument_types):
    try:
        function = getattr(library, name)
    except AttributeError as error:
        raise JoltRuntimeError(f"The HKX3 Jolt library at {library._name} is missing {name}.") from error
    function.argtypes = argument_types
    function.restype = result_type
    return function


class _Runtime:
    """! Keep the shared library and the validated ABI entry points alive."""

    def __init__(self):
        path = _find_library()
        try:
            if sys.platform == "win32":
                self.library = ctypes.CDLL(
                    path, winmode=_LOAD_LIBRARY_SEARCH_DLL_LOAD_DIR | _LOAD_LIBRARY_SEARCH_SYSTEM32
                )
            else:
                self.library = ctypes.CDLL(path)
        except OSError as error:
            raise JoltRuntimeError(f"Could not load the HKX3 Jolt library at {path}. {error}") from error

        version = _bind(self.library, "hkx3_jolt_abi_version", _UINT32)()
        if version != _ABI_VERSION:
            raise JoltRuntimeError(
                f"Incompatible HKX3 Jolt ABI in {path}. Expected {_ABI_VERSION}, found {version}."
            )

        self.create = _bind(
            self.library, "hkx3_jolt_world_create_v5", _UINT32,
            ctypes.POINTER(_WorldConfig), _UINT32, ctypes.POINTER(_Body), _UINT32, _UINT32,
            ctypes.POINTER(_Shape), _UINT32, _UINT32, ctypes.POINTER(ctypes.c_float), _UINT32,
            ctypes.POINTER(_GroundBox), _UINT32, _BYTE_POINTER, _UINT32, _BYTE_POINTER, _UINT32,
            ctypes.POINTER(_Joint), _UINT32, _UINT32,
            ctypes.POINTER(_Drive), _UINT32, _UINT32, _HANDLE_POINTER, _ERROR_POINTER, _UINT32,
        )
        self.step = _bind(
            self.library, "hkx3_jolt_world_step", _UINT32,
            ctypes.c_void_p, _UINT32, _ERROR_POINTER, _UINT32,
        )
        self.step_targets = _bind(
            self.library, "hkx3_jolt_world_step_targets_v3", _UINT32,
            ctypes.c_void_p, _UINT32, ctypes.POINTER(_KinematicTarget), _UINT32, _UINT32,
            _ERROR_POINTER, _UINT32,
        )
        self.read_poses = _bind(
            self.library, "hkx3_jolt_world_read_poses", _UINT32,
            ctypes.c_void_p, ctypes.POINTER(_Pose), _UINT32, _UINT32, _ERROR_POINTER, _UINT32,
        )
        self.read_body_states = _bind(
            self.library, "hkx3_jolt_world_read_body_states_v2", _UINT32,
            ctypes.c_void_p, ctypes.POINTER(_BodyState), _UINT32, _UINT32, _ERROR_POINTER, _UINT32,
        )
        self.set_drive_targets = _bind(
            self.library, "hkx3_jolt_world_set_drive_targets_v5", _UINT32,
            ctypes.c_void_p, ctypes.POINTER(_DriveTarget), _UINT32, _UINT32, ctypes.c_float, _ERROR_POINTER, _UINT32,
        )
        self.read_drive_states = _bind(
            self.library, "hkx3_jolt_world_read_drive_states_v5", _UINT32,
            ctypes.c_void_p, ctypes.POINTER(_DriveState), _UINT32, _UINT32, _ERROR_POINTER, _UINT32,
        )
        self.destroy = _bind(self.library, "hkx3_jolt_world_destroy", None, _HANDLE_POINTER)


def _check_status(operation, status, error, bodies=(), joints=()):
    if status != 0:
        message = error.value.decode("utf-8", errors="replace")
        match = _BODY_DIAGNOSTIC.search(message) if bodies else None
        if match and (index_value := int(match[1])) < len(bodies):
            body = bodies[index_value]
            label = f"Body {body.object_id}"
            if match[2] is not None and (leaf := int(match[2])) < len(body.shapes):
                label += f" at {body.shapes[leaf].path}"
            message = message[:match.start()] + label + message[match.end():]
        match = _JOINT_DIAGNOSTIC.search(message) if joints else None
        if match and (joint_index := int(match[1])) < len(joints):
            joint = joints[joint_index]
            label = f"Joint {joint.object_id} ({joint.type_name or joint.kind})"
            message = message[:match.start()] + label + message[match.end():]
        raise JoltRuntimeError(f"{operation} failed with status {status}. {message}".rstrip())


def _vector(array_type, values, name):
    values = tuple(values)
    if len(values) != array_type._length_:
        raise ValueError(f"{name} requires {array_type._length_} components.")
    return array_type(*values)


def _destroy_world(runtime, handle, lock):
    with lock:
        if handle.value:
            runtime.destroy(ctypes.byref(handle))


class World:
    """! Own a Jolt world created by create_body_world until it is closed."""

    def __init__(self, runtime, body_count, joints, drive_count):
        self._runtime = runtime
        self._body_count = body_count
        self._joints = joints
        self._joint_indices = {joint.object_id: row for row, joint in enumerate(joints)}
        self._drive_count = drive_count
        self._lock = Lock()
        self._handle = ctypes.c_void_p()
        self._finalizer = finalize(self, _destroy_world, runtime, self._handle, self._lock)

    def _require_open(self):
        if not self._handle.value:
            raise JoltRuntimeError("The Jolt world is closed.")

    def __enter__(self):
        with self._lock:
            self._require_open()
        return self

    def __exit__(self, *_exception):
        self.close()

    def close(self):
        """! Release the native world once."""
        self._finalizer()

    def step(self, steps=1, *, targets=None):
        """! Advance fixed timesteps towards optional keyframed body-origin targets.

        Targets are (body index, world position XYZ in metres, world rotation XYZW).
        """
        steps = index(steps)
        if not 1 <= steps <= _UINT32_MAX:
            raise ValueError(f"Jolt step count must be between 1 and {_UINT32_MAX}.")
        with self._lock:
            self._require_open()
            error = ctypes.create_string_buffer(_ERROR_SIZE)
            if targets is None:
                status = self._runtime.step(self._handle, steps, error, len(error))
            else:
                targets = tuple(targets)
                if len(targets) > self._body_count:
                    raise ValueError("Jolt target count cannot exceed body count.")
                native = (_KinematicTarget * len(targets))()
                for row, (body, position, rotation) in enumerate(targets):
                    body = index(body)
                    if not 0 <= body < self._body_count:
                        raise ValueError(f"Jolt target body index {body} is outside the world.")
                    native[row] = _KinematicTarget(body, _vector(_VEC3, position, "Target position"),
                                                   _vector(_QUATERNION, rotation, "Target rotation"))
                status = self._runtime.step_targets(
                    self._handle, steps, native if targets else None,
                    ctypes.sizeof(_KinematicTarget) if targets else 0, len(targets), error, len(error),
                )
            _check_status("Stepping the Jolt world", status, error, joints=self._joints)

    def body_poses(self):
        """! Return (position XYZ, rotation XYZW) tuples in creation order."""
        with self._lock:
            self._require_open()
            poses = (_Pose * self._body_count)()
            error = ctypes.create_string_buffer(_ERROR_SIZE)
            status = self._runtime.read_poses(
                self._handle, poses, ctypes.sizeof(_Pose), len(poses), error, len(error)
            )
            _check_status("Reading Jolt body poses", status, error)
        return tuple((tuple(pose.position), tuple(pose.rotation_xyzw)) for pose in poses)

    def body_states(self):
        """! Read authored-body states and reconstructed inertia in creation order."""
        with self._lock:
            self._require_open()
            states = (_BodyState * self._body_count)()
            error = ctypes.create_string_buffer(_ERROR_SIZE)
            status = self._runtime.read_body_states(
                self._handle, states, ctypes.sizeof(_BodyState), len(states), error, len(error)
            )
            _check_status("Reading Jolt body states", status, error)
        return tuple(BodyState(tuple(state.position), tuple(state.rotation_xyzw), tuple(state.linear_velocity),
                               tuple(state.angular_velocity), tuple(state.center_of_mass), state.mass,
                               tuple(state.inertia)) for state in states)

    def set_drive_targets(self, targets, *, interval_seconds):
        """! Apply distinct joint-slot samples with the time since their prior sample."""
        targets = tuple(targets)
        if len(targets) > self._drive_count:
            raise ValueError("Jolt target count cannot exceed drive count.")
        native = (_DriveTarget * len(targets))()
        for row, target in enumerate(targets):
            if target.joint_id not in self._joint_indices:
                raise ValueError(f"Joint {target.joint_id} slot {target.slot} is outside the Jolt world.")
            native[row] = _DriveTarget(
                self._joint_indices[target.joint_id], _drive_slot(target.slot), target.target,
                _vector(_QUATERNION, target.target_rotation_xyzw, "Drive target rotation"),
            )
        with self._lock:
            self._require_open()
            error = ctypes.create_string_buffer(_ERROR_SIZE)
            status = self._runtime.set_drive_targets(
                self._handle, native if targets else None, ctypes.sizeof(_DriveTarget) if targets else 0,
                len(native), interval_seconds, error, len(error),
            )
            _check_status("Setting Jolt drive targets", status, error, joints=self._joints)

    def drive_states(self):
        """! Return one drive state in creation order for every projected row."""
        with self._lock:
            self._require_open()
            if not self._drive_count:
                return ()
            states = (_DriveState * self._drive_count)()
            error = ctypes.create_string_buffer(_ERROR_SIZE)
            status = self._runtime.read_drive_states(
                self._handle, states, ctypes.sizeof(_DriveState), len(states), error, len(error),
            )
            _check_status("Reading Jolt drive states", status, error, joints=self._joints)
            return tuple(DriveState(self._joints[state.joint_index].object_id, state.slot, state.applied_impulse,
                                    state.target_velocity) for state in states)


def _pair_buffer(values, size):
    if type(values) is not bytes or len(values) != size * size:
        raise ValueError(f"Jolt pair matrix requires {size * size} bytes in body or occurrence order.")
    return (ctypes.c_uint8 * len(values)).from_buffer_copy(values)


def _pack_joints(joints, body_indices):
    result = (_Joint * len(joints))()
    for row, joint in enumerate(joints):
        try:
            if len(joint.angular) > 3:
                raise ValueError("At most three angular rows can be supplied.")
            limits = (_AngularLimit * 3)(*(_AngularLimit(
                limit.enabled, limit.axis_a, limit.axis_b, limit.reference_axis, limit.mode,
                limit.minimum, limit.maximum, limit.tau,
            ) for limit in joint.angular))
            result[row] = _Joint(
                _JOINT_TYPES[joint.kind], body_indices[joint.body_a], body_indices[joint.body_b], joint.free_axis,
                _vector(_VEC3, joint.position_a, "Joint position A"),
                _vector(_QUATERNION, joint.rotation_a_xyzw, "Joint rotation A"),
                _vector(_VEC3, joint.position_b, "Joint position B"),
                _vector(_QUATERNION, joint.rotation_b_xyzw, "Joint rotation B"), joint.slide_min, joint.slide_max, limits,
            )
        except (KeyError, TypeError, ValueError) as error:
            raise ValueError(f"Invalid Jolt joint {joint.object_id} ({joint.type_name or joint.kind}). {error}") from error
    return result


def _drive_slot(slot):
    slot = index(slot)
    if not 0 <= slot <= _UINT32_MAX:
        raise ValueError(f"Jolt drive slot {slot} is outside the ABI range.")
    return slot


def _pack_drives(drives, joints):
    joint_indices = {joint.object_id: row for row, joint in enumerate(joints)}
    result = (_Drive * len(drives))()
    for row, drive in enumerate(drives):
        try:
            axis = index(drive.axis)
            if not 0 <= axis < 3:
                raise ValueError(f"Invalid drive axis {axis}.")
            rotation = drive.target_rotation_xyzw
            flags = 1 | (2 if drive.switch_bodies else 0) | (4 if rotation is not None else 0)
            result[row] = _Drive(
                joint_indices[drive.joint_id], _drive_slot(drive.slot), _DRIVE_KINDS[drive.kind],
                _DRIVE_COORDINATES[drive.coordinate], axis, flags, drive.minimum_effort, drive.maximum_effort,
                drive.target, drive.tau, drive.damping, drive.stiffness, drive.proportional_recovery,
                drive.constant_recovery, _vector(_QUATERNION, _IDENTITY if rotation is None else rotation, "Drive rotation"),
            )
        except (KeyError, TypeError, ValueError) as error:
            raise ValueError(f"Invalid Jolt drive on joint {drive.joint_id} slot {drive.slot}. {error}") from error
    return result


def create_body_world(bodies, *, contact_policy, ground=None, gravity=(0.0, 0.0, -9.81), step_seconds=1 / 60,
                      joints=(), drives=()):
    """! Create ordered metric bodies with an explicit contact policy and optional ground and joint data."""
    bodies = tuple(bodies)
    body_indices = {body.object_id: index for index, body in enumerate(bodies)}
    if len(body_indices) != len(bodies):
        raise ValueError("Jolt requires one body per HKX UUID.")
    joints = tuple(joints)
    if len(joints) > _UINT32_MAX or len({joint.object_id for joint in joints}) != len(joints):
        raise ValueError("Jolt requires a representable count of distinct joint UUIDs.")
    drives = tuple(drives)
    if len(drives) > _UINT32_MAX:
        raise ValueError("The Jolt drive count exceeds the ABI count limit.")
    config = _WorldConfig(_vector(_VEC3, gravity, "Gravity"), step_seconds)
    shape_count = sum(len(body.shapes) for body in bodies)
    vertex_offsets = {(): 0}
    vertex_values = []
    for body in bodies:
        for shape in body.shapes:
            if shape.vertices not in vertex_offsets:
                vertex_offsets[shape.vertices] = len(vertex_values)
                vertex_values.extend(shape.vertices)
    vertex_count = len(vertex_values)
    if max(len(bodies), shape_count, vertex_count) > _UINT32_MAX:
        raise ValueError("The Jolt input exceeds the ABI count limit.")
    native_bodies = (_Body * len(bodies))()
    shapes = (_Shape * shape_count)()
    vertices = (_VEC3 * vertex_count)(*(_vector(_VEC3, value, "Hull vertex") for value in vertex_values))
    shape_index = 0
    for body_index, body in enumerate(bodies):
        if body.motion_type not in _MOTION_TYPES:
            raise ValueError(f"Body {body.object_id} has unsupported Jolt motion type {body.motion_type!r}.")
        native_bodies[body_index] = _Body(
            _MOTION_TYPES[body.motion_type], shape_index, len(body.shapes), body.mass,
            _vector(_VEC3, body.position, "Position"), _vector(_QUATERNION, body.rotation_xyzw, "Rotation"),
            _vector(_VEC3, body.linear_velocity, "Linear velocity"),
            _vector(_VEC3, body.angular_velocity, "Angular velocity"),
            _vector(_VEC3, body.center_of_mass, "Center of mass"), _vector(_TENSOR, body.inertia, "Inertia"),
            body.friction, body.restitution, body.linear_damping, body.angular_damping,
            body.gravity_factor, body.max_linear_speed, body.max_angular_speed,
        )
        for shape in body.shapes:
            if shape.kind not in _SHAPE_TYPES:
                raise ValueError(f"Body {body.object_id} at {shape.path} has unsupported shape {shape.kind!r}.")
            shapes[shape_index] = _Shape(
                _SHAPE_TYPES[shape.kind], vertex_offsets[shape.vertices], len(shape.vertices), shape.radius,
                _vector(_VEC3, shape.translation, "Shape translation"),
                _vector(_QUATERNION, shape.rotation_xyzw, "Shape rotation"),
                _vector(_VEC3, shape.point_a, "Capsule end A"), _vector(_VEC3, shape.point_b, "Capsule end B"),
                _vector(_VEC3, shape.half_extents, "Box half extents"),
            )
            shape_index += 1
    native_ground = None if ground is None else _GroundBox(
        _vector(_VEC3, ground.position, "Ground position"),
        _vector(_QUATERNION, ground.rotation_xyzw, "Ground rotation"),
        _vector(_VEC3, ground.half_extents, "Ground half extents"), ground.friction,
    )
    ground_count = int(ground is not None)
    body_pairs = _pair_buffer(contact_policy.body_pairs, len(bodies) + ground_count)
    leaf_pairs = (None if contact_policy.leaf_pairs is None
                  else _pair_buffer(contact_policy.leaf_pairs, shape_count + ground_count))
    native_joints = _pack_joints(joints, body_indices) if joints else None
    native_drives = _pack_drives(drives, joints) if drives else None

    runtime = _Runtime()
    world = World(runtime, len(bodies), joints, len(drives))
    error = ctypes.create_string_buffer(_ERROR_SIZE)
    try:
        status = runtime.create(
            ctypes.byref(config), ctypes.sizeof(_WorldConfig), native_bodies, ctypes.sizeof(_Body), len(bodies),
            shapes if shape_count else None, ctypes.sizeof(_Shape), shape_count,
            ctypes.cast(vertices, ctypes.POINTER(ctypes.c_float)) if vertex_count else None, vertex_count,
            ctypes.byref(native_ground) if native_ground is not None else None,
            ctypes.sizeof(_GroundBox) if native_ground is not None else 0,
            body_pairs, len(body_pairs), leaf_pairs, 0 if leaf_pairs is None else len(leaf_pairs),
            native_joints, ctypes.sizeof(_Joint) if joints else 0, len(joints),
            native_drives, ctypes.sizeof(_Drive) if drives else 0, len(drives),
            ctypes.byref(world._handle), error, len(error),
        )
        _check_status("Creating a Jolt world", status, error, bodies, joints)
        if not world._handle.value:
            raise JoltRuntimeError("The HKX3 Jolt adapter returned no world.")
    except BaseException:
        world.close()
        raise
    return world
