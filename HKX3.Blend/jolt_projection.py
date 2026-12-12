# SPDX-License-Identifier: GPL-3.0-only

"""Project verified HKX body and collider records into a detached Jolt world."""

import math

from mathutils import Matrix, Quaternion

from .hkx3_bridge import read_edited_ragdoll_simulation
from .jolt_contact_policy import compile_contact_policy
from .jolt_joint_projection import project_drives, project_joints
from .jolt_runtime import Body, GroundBox, Shape, create_body_world
from .linked_skeleton import linked_skeleton_request
from .ragdoll_physics import physics_patches


def _shape(occurrence):
    geometry = occurrence["shape"]
    frame = occurrence["frame"]
    kind = geometry["kind"]
    path = occurrence["occurrencePath"]
    translation = tuple(frame["translationMetres"])
    rotation = tuple(frame["rotationXyzw"])
    if kind == "sphere":
        return Shape(path, kind, geometry["radiusMetres"], translation, rotation)
    if kind == "capsule":
        return Shape(path, kind, geometry["radiusMetres"], translation, rotation,
                     point_a=tuple(geometry["pointAMetres"]), point_b=tuple(geometry["pointBMetres"]))
    if kind == "box":
        return Shape(path, kind, geometry["convexRadiusMetres"], translation, rotation,
                     half_extents=tuple(geometry["halfExtentsMetres"]))
    if kind == "hull":
        return Shape(path, kind, geometry["convexRadiusMetres"], translation, rotation,
                     vertices=tuple(tuple(vertex) for vertex in geometry["verticesMetres"]))
    raise ValueError(f"Unsupported collision shape {kind!r}.")


def _collision_shapes(record):
    object_id = record["objectId"]
    shapes = []
    for occurrence in record["shapeOccurrences"]:
        if not occurrence["enabled"]:
            continue
        path = occurrence["occurrencePath"]
        if occurrence["issue"] is not None:
            raise ValueError(f"Body {object_id} at {path}. {occurrence['issue']}")
        if occurrence["kind"] == "leaf":
            try:
                shapes.append(_shape(occurrence))
            except (KeyError, TypeError, ValueError) as error:
                raise ValueError(f"Body {object_id} at {path} has invalid collision geometry. {error}") from error
    if not shapes:
        raise ValueError(f"Body {object_id} at $ has no enabled collision geometry.")
    return tuple(shapes)


def _scalar(record, field):
    value = record[field]
    if value is None or not math.isfinite(value):
        raise ValueError(f"The {field} value is missing or nonfinite.")
    return value


def _project_body(record, use_saved):
    object_id = record["objectId"]
    shapes = _collision_shapes(record)
    try:
        motion = record["savedMotion"] if use_saved else record["liveMotion"]
        if use_saved and (motion is None or motion["motionType"] != "dynamic"):
            raise ValueError("The selected saved motion is not dynamic.")
        kind = motion["motionType"]
        if kind not in {"fixed", "keyframed", "dynamic"}:
            raise ValueError(f"Unsupported body motion {motion['nativeMotionType']!r}.")

        material = record["material"]
        if material["responseType"] == "simpleContact" and _scalar(material, "rollingFrictionMultiplier") != 0:
            raise ValueError("Jolt body projection does not support authored rolling friction.")

        frame = record["referenceFrame"]
        settings = {}
        if kind == "dynamic":
            if _scalar(motion, "timeFactor") != 1:
                raise ValueError("Jolt body projection requires a unit per-body time factor.")
            inertia = motion["inertiaAtCenterOfMassKgM2"]
            if inertia is None or len(inertia) != 3 or any(len(row) != 3 for row in inertia):
                raise ValueError("A dynamic body requires a three-axis inertia tensor.")
            settings = {
                "mass": _scalar(motion, "massKilograms"),
                "inertia": tuple(float(value) for row in inertia for value in row),
                "linear_damping": _scalar(motion, "linearDamping"),
                "angular_damping": _scalar(motion, "angularDamping"),
                "gravity_factor": _scalar(motion, "gravityMultiplier"),
            }
        return Body(
            object_id, kind, shapes, position=tuple(frame["translationMetres"]),
            rotation_xyzw=tuple(frame["rotationXyzw"]), center_of_mass=tuple(map(float, motion["centerOfMassMetres"])),
            friction=_scalar(material, "friction"), restitution=_scalar(material, "restitution"), **settings,
        )
    except (KeyError, TypeError, ValueError) as error:
        raise ValueError(f"Cannot project Jolt body {object_id}. {error}") from error


def project_bodies(snapshot, *, saved_dynamic_ids=()):
    """! Project ordered body records at reference poses with zero release velocities."""
    if snapshot.get("schemaVersion") != 1:
        raise ValueError("Unsupported HKX ragdoll body snapshot version.")
    records = snapshot["bodies"]
    identifiers = {record["objectId"] for record in records}
    if not records or len(identifiers) != len(records):
        raise ValueError("The HKX body snapshot requires unique body UUIDs.")
    saved_dynamic_ids = set(saved_dynamic_ids)
    if unknown := saved_dynamic_ids - identifiers:
        raise ValueError(f"No saved motion can be selected for unknown bodies {sorted(unknown)!r}.")
    return tuple(_project_body(record, record["objectId"] in saved_dynamic_ids) for record in records)


def read_linked_simulation(collection, ragdoll):
    """! Verify the linked graph and use one edited snapshot for bodies and joints."""
    request = linked_skeleton_request(collection, ragdoll)
    return read_edited_ragdoll_simulation(request, physics_patches(ragdoll))


def unbound_body_frames(snapshot):
    """! Return metric model frames for ragdoll bodies with no bone target."""
    frames = {}
    for body in snapshot["bodies"]:
        if not body["boneObjectIds"]:
            frame = body["referenceFrame"]
            x, y, z, w = frame["rotationXyzw"]
            frames[body["objectId"]] = Matrix.LocRotScale(frame["translationMetres"], Quaternion((w, x, y, z)), None)
    return frames


def create_projected_world(snapshot, bodies, *, ground, gravity, step_seconds):
    """! Build a world from metric bodies, contact eligibility, and optional joints and drives."""
    contact_policy = compile_contact_policy(snapshot, ground)
    joint_records = snapshot.get("joints", ())
    joints = project_joints(joint_records, bodies)
    drives = project_drives(joint_records, joints)
    if ground is not None:
        frame = Matrix(ground.world_from_box)
        rotation = frame.to_quaternion()
        ground = GroundBox(ground.half_extents, tuple(frame.translation),
                           (rotation.x, rotation.y, rotation.z, rotation.w))
    return create_body_world(bodies, ground=ground, gravity=gravity, step_seconds=step_seconds,
                             contact_policy=contact_policy, joints=joints, drives=drives)
