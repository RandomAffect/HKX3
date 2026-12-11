# SPDX-License-Identifier: GPL-3.0-only

"""Choose a metric ragdoll solver and keep its state off the working scene."""

import math
from contextlib import ExitStack
from dataclasses import dataclass

import bpy
from mathutils import Matrix, Quaternion, Vector

from .ragdoll_contact_policy import COLLISION_GROUPS, plan_contacts
from .ragdoll_contacts import make_contact_callback
from .ragdoll_dynamics import UnsupportedDynamics, create_dynamics
from .ragdoll_ground import box_vertices
from .ragdoll_inertia import fit_body_inertia


_Z_AXIS = Vector((0.0, 0.0, 1.0))
_PLACEMENT_TOLERANCE_METRES = 0.0001
_AXIS_COS_TOLERANCE = math.cos(math.radians(0.1))


def create_simulation(context, physics, targets_by_frame, release_frame, fps, *, ground=None, native_bodies=False):
    """! Create a private preview of the detached HKX ragdoll bodies and joints.

    @param targets_by_frame Integer lead-in frames through release, inclusive, with
        a world-from-body rigid matrix in metres per referenced body UUID.
    @param ground Optional metric box owned by the selected import.
    @param native_bodies Explicitly require the patched Blender body projection, without solver fallback.
    @return An isolated preview session with cached metric body poses.
    """
    if physics.get("schemaVersion") != 1:
        raise ValueError("Unsupported HKX ragdoll simulation snapshot version.")
    bodies = physics["bodies"]
    body_ids = {body["objectId"] for body in bodies}
    if not bodies or len(body_ids) != len(bodies):
        raise ValueError("The ragdoll needs a nonempty set of distinct rigid bodies for simulation.")
    frames = sorted(targets_by_frame)
    if (not frames or not all(isinstance(frame, int) for frame in frames)
            or frames[-1] != release_frame or len(frames) != release_frame - frames[0] + 1):
        raise ValueError("Ragdoll simulation needs a continuous, integer lead-in through the release frame.")
    if any(poses.keys() != body_ids for poses in targets_by_frame.values()):
        raise ValueError("Every lead-in frame must provide a target for each ragdoll rigid body.")
    if not math.isfinite(fps) or fps <= 0:
        raise ValueError("The preview needs a finite, positive frame rate.")

    native = contact_plan = None
    warnings = [*physics["warnings"], *physics.get("nativeWarnings", ())]
    if native_bodies:
        if not bpy.types.RigidBodyObject.bl_rna.functions.get("set_inertia_override_v1"):
            raise UnsupportedDynamics("The native ragdoll body preview requires Blender's set_inertia_override_v1 capability.")
        contact_plan = plan_contacts(physics, ground=ground is not None)
        native = {body["objectId"]: _prepare_native_body(body) for body in bodies}
        warnings.extend(contact_plan.warnings)
    else:
        missing_shapes = [body for body in bodies if body.get("shape") is None]
        for body in missing_shapes:
            if body["responseType"] == "simpleContact":
                raise UnsupportedDynamics(_legacy_shape_issue(body))
        try:
            contacts, contact_warnings = make_contact_callback(physics, ground)
            detached = {**physics, "warnings": [*physics["warnings"], *contact_warnings]}
            last_frame = max(context.scene.frame_end, release_frame + 1)
            return create_dynamics(detached, targets_by_frame, release_frame, fps, last_frame, contacts)
        except UnsupportedDynamics as error:
            if missing_shapes:
                raise UnsupportedDynamics(_legacy_shape_issue(missing_shapes[0])) from error
            warnings.extend(physics.get("legacyNativeWarnings", ()))
            if any(body["motionType"] == "dynamic" for body in bodies):
                warnings.append("Blender derives dynamic body inertia from the collision proxies.")
            warnings.append(f"Using Blender rigid bodies for this preview. {error}")

    physics = {**physics, "warnings": warnings}
    with ExitStack() as rollback:
        simulation = _Simulation(context, physics, targets_by_frame, frames, fps, rollback, ground, native, contact_plan)
        simulation._resources = rollback.pop_all()
        return simulation


@dataclass(slots=True)
class _CollisionLeaf:
    """! A native collision primitive or unexpanded convex core in body coordinates."""

    kind: str
    vertices: tuple
    body_from_leaf: Matrix
    margin: float = 0.0
    shape_id: str | None = None
    occurrence_path: str | None = None


class _Simulation:
    """! Own Blender's native solver, per-frame readback, and the preview datablocks."""

    backend = "Blender rigid bodies"

    def __init__(self, context, physics, targets, frames, fps, resources, ground, native, contact_plan):
        self._context = context
        self._first_sample = frames[0]
        # Bullet initializes kinematic motion on its first step. Hold the first
        # target for one extra step so two source samples can still seed velocity.
        self._first_frame = self._first_sample - 1
        self._last_frame = max(context.scene.frame_end, frames[-1] + 1, 1)
        self._scene = scene = _new_datablock(resources, bpy.data.scenes, "HKX Ragdoll Preview")
        self._view_layer = scene.view_layers[0]
        scene.unit_settings.system = "METRIC"
        scene.unit_settings.scale_length = 1.0
        scene.render.fps = max(1, round(fps))
        scene.render.fps_base = scene.render.fps / fps
        if not math.isclose(scene.render.fps / scene.render.fps_base, fps, rel_tol=1e-6):
            raise ValueError("The preview frame rate is outside Blender's supported range.")
        scene.frame_end = self._last_frame
        scene.frame_start = self._first_frame
        scene.frame_set(self._first_frame)
        body_collection = _new_datablock(resources, bpy.data.collections, "HKX Preview Bodies")
        joint_collection = _new_datablock(resources, bpy.data.collections, "HKX Preview Joints")
        scene.collection.children.link(body_collection)
        scene.collection.children.link(joint_collection)
        diagnostics = list(physics["warnings"])
        self._proxies = {}
        with self._override():
            if "FINISHED" not in bpy.ops.rigidbody.world_add():
                raise RuntimeError("Blender could not create the private rigid-body world.")
            world = scene.rigidbody_world
            world.collection = body_collection
            world.constraints = joint_collection
            cache = world.point_cache
            cache.frame_end = self._last_frame
            cache.frame_start = self._first_frame
            if (cache.frame_start, cache.frame_end) != (self._first_frame, self._last_frame):
                raise ValueError("The ragdoll preview frame range is outside Blender's rigid-body cache limits.")

            if ground is not None:
                proxy = _mesh_object(resources, body_collection, "HKX Ground Collider", box_vertices(ground.half_extents))
                proxy.matrix_world = Matrix(ground.world_from_box)
                settings = self._add_rigid_body(proxy, "PASSIVE", "BOX")
                settings.restitution = 0.0
                if contact_plan is not None:
                    settings.collision_collections = _collision_bits(contact_plan.ground_mask)

            for body in physics["bodies"]:
                body_id = body["objectId"]
                poses = {self._first_frame: targets[self._first_sample][body_id]}
                poses.update({frame: targets[frame][body_id] for frame in frames})
                projection = None if native is None else native[body_id]
                proxy, com_from_body = self._build_body(body_collection, body, poses, resources, diagnostics, projection)
                if contact_plan is not None:
                    proxy.rigid_body.collision_collections = _collision_bits(contact_plan.body_masks[body_id])
                self._proxies[body_id] = proxy, com_from_body
            joined_pairs = set()
            for joint in physics["joints"]:
                pair = frozenset((joint["bodyAObjectId"], joint["bodyBObjectId"]))
                joined_pairs.add(pair)
                disable_collisions = contact_plan is None or pair not in contact_plan.allowed_pairs
                self._build_joint(joint, targets[self._first_sample], resources, diagnostics, disable_collisions)
            if contact_plan is not None:
                for a, b in sorted(tuple(sorted(pair)) for pair in contact_plan.excluded_pairs - joined_pairs):
                    anchor = _new_datablock(resources, bpy.data.objects, "HKX Contact Exclusion", None)
                    constraint = self._add_constraint(anchor, "GENERIC", a, b)
                    # Bullet's pair exclusion does not require an enabled solver row.
                    constraint.enabled = False
                    constraint.disable_collisions = True
        self.diagnostics = tuple(dict.fromkeys(diagnostics))
        self._cache = {}
        self._simulated_frame = self._first_frame - 1

    def _override(self, **other):
        return self._context.temp_override(scene=self._scene, view_layer=self._view_layer, **other)

    def _add_rigid_body(self, obj, body_type, shape_type, margin=0.0):
        with self._override(object=obj, active_object=obj, selected_objects=[obj]):
            if "FINISHED" not in bpy.ops.rigidbody.object_add(type=body_type):
                raise RuntimeError(f"Blender could not create preview rigid body {obj.name!r}.")
        settings = obj.rigid_body
        settings.collision_shape = shape_type
        settings.use_margin = True
        settings.collision_margin = margin
        return settings

    def _build_body(self, collection, body, poses, resources, diagnostics, projection):
        name = body["name"] or body["objectId"]
        if projection is None:
            shape_type, half_extents, body_from_shape = _primitive(body["shape"], diagnostics)
            leaves = (_CollisionLeaf(shape_type, tuple(box_vertices(half_extents)), body_from_shape),)
            inertia = None
        else:
            leaves, inertia = projection
        # HKX already stores its supported principal moments in the body axes.
        body_from_com = Matrix.Translation(Vector(body["centerOfMassMetres"]))
        com_from_body = body_from_com.inverted()
        first_leaf = leaves[0]
        compound = len(leaves) > 1 or com_from_body @ first_leaf.body_from_leaf != Matrix.Identity(4)
        motion = _new_datablock(resources, bpy.data.actions, f"{name} lead-in")
        proxy = _mesh_object(resources, collection, name, () if projection is not None and compound else first_leaf.vertices)
        if projection is not None:
            proxy["hkx_body_object_id"] = body["objectId"]
        proxy.animation_data_create().action = motion
        proxy.rotation_mode = "QUATERNION"
        proxy.matrix_world = next(iter(poses.values())) @ body_from_com
        motion_type = body["motionType"]
        if motion_type not in {"fixed", "dynamic", "keyframed"}:
            raise ValueError(f"The Blender preview does not support HKX body {name!r} with motion {motion_type!r}.")
        body_type = "PASSIVE" if motion_type == "fixed" else "ACTIVE"
        if compound:
            settings = self._add_rigid_body(proxy, body_type, "COMPOUND")
            for leaf in leaves:
                primitive = _mesh_object(resources, collection, f"{name} shape {leaf.occurrence_path or ''}".rstrip(), leaf.vertices)
                primitive.parent = proxy
                if projection is not None:
                    primitive.rotation_mode = "QUATERNION"
                primitive.matrix_basis = com_from_body @ leaf.body_from_leaf
                _tag_collision_leaf(primitive, leaf)
                self._add_rigid_body(primitive, "PASSIVE", leaf.kind, leaf.margin)
        else:
            _tag_collision_leaf(proxy, first_leaf)
            settings = self._add_rigid_body(proxy, body_type, first_leaf.kind, first_leaf.margin)
        if motion_type == "dynamic":
            settings.mass = body["massKilograms"]
            if inertia is not None:
                settings.set_inertia_override_v1(*inertia)
        settings.friction = body["friction"]
        settings.restitution = body["restitution"]
        settings.linear_damping = min(1.0, body["linearDamping"])
        settings.angular_damping = min(1.0, body["angularDamping"])
        settings.use_deactivation = False
        if motion_type == "keyframed":
            diagnostics.append("Keyframed rigid bodies hold their final lead-in pose after release.")

        last_rotation = None
        for frame, body_pose in poses.items():
            center_pose = body_pose @ body_from_com
            proxy.location = center_pose.translation
            rotation = center_pose.to_quaternion()
            if last_rotation is not None and rotation.dot(last_rotation) < 0:
                rotation.negate()
            proxy.rotation_quaternion = last_rotation = rotation
            proxy.keyframe_insert(data_path="location", frame=frame)
            proxy.keyframe_insert(data_path="rotation_quaternion", frame=frame)
        settings.kinematic = True
        proxy.keyframe_insert(data_path="rigid_body.kinematic", frame=self._first_frame)
        if motion_type == "dynamic":
            settings.kinematic = False
            proxy.keyframe_insert(data_path="rigid_body.kinematic", frame=max(poses) + 1)
        return proxy, com_from_body

    def _build_joint(self, joint, first_targets, resources, diagnostics, disable_collisions):
        name = joint["name"] or joint["objectId"]
        body_a = joint["bodyAObjectId"]
        body_b = joint["bodyBObjectId"]
        first_frame_a = first_targets[body_a] @ _rigid_matrix(joint["frameA"])
        first_frame_b = first_targets[body_b] @ _rigid_matrix(joint["frameB"])
        pivot_a = first_frame_a.translation
        pivot_b = first_frame_b.translation
        if (pivot_a - pivot_b).length > _PLACEMENT_TOLERANCE_METRES:
            diagnostics.append(f"Joint {name!r} has separated start pivots. Blender uses their midpoint.")
        obj = _new_datablock(resources, bpy.data.objects, name, None)
        obj.location = (pivot_a + pivot_b) * 0.5
        obj.rotation_mode = "QUATERNION"
        kind = joint["kind"]
        hinge_limit = None
        native_type = "POINT"
        if kind in {"hinge", "limitedHinge"}:
            limit = joint.get("hingeLimit")
            index_b = joint["freeRotationAxis"]
            index_a = limit.get("axis", index_b) if limit and limit["enabled"] else index_b
            axis_a = first_frame_a.to_3x3().col[index_a]
            axis_b = first_frame_b.to_3x3().col[index_b]
            if abs(axis_a.dot(axis_b)) >= _AXIS_COS_TOLERANCE:
                native_type = "HINGE"
                obj.rotation_quaternion = _Z_AXIS.rotation_difference(axis_a)
                if limit and limit["enabled"]:
                    ref_a = first_frame_a.to_3x3().col[(index_a + 1) % 3]
                    ref_b = first_frame_b.to_3x3().col[(index_b + 1) % 3]
                    hinge_limit = _hinge_bounds(limit, axis_a, ref_a, ref_b)
                    if hinge_limit is None:
                        diagnostics.append(f"Joint {name!r} has a hinge limit outside Blender's angular range.")
            else:
                diagnostics.append(f"Joint {name!r} has nonparallel hinge axes at the start pose. It uses a point joint.")
        elif kind == "ragdoll":
            diagnostics.append("Havok ragdoll joints use Blender point joints without angular limits.")
        elif kind != "point":
            raise ValueError(f"The Blender preview does not support HKX joint {name!r} of kind {kind!r}.")

        constraint = self._add_constraint(obj, native_type, body_a, body_b)
        constraint.disable_collisions = disable_collisions
        if hinge_limit is not None:
            constraint.use_limit_ang_z = True
            constraint.limit_ang_z_lower, constraint.limit_ang_z_upper = hinge_limit

    def _add_constraint(self, obj, native_type, body_a, body_b):
        # The add operator registers the object in the world's constraint collection.
        self._scene.collection.objects.link(obj)
        with self._override(object=obj, active_object=obj, selected_objects=[obj]):
            if "FINISHED" not in bpy.ops.rigidbody.constraint_add(type=native_type):
                raise RuntimeError(f"Blender could not create preview constraint {obj.name!r}.")
        self._scene.collection.objects.unlink(obj)
        constraint = obj.rigid_body_constraint
        constraint.object1 = self._proxies[body_a][0]
        constraint.object2 = self._proxies[body_b][0]
        return constraint

    def body_poses(self, frame):
        """! Return detached, metric world-from-body matrices at an integer frame."""
        if self._scene is None:
            raise RuntimeError("The ragdoll preview has already ended.")
        if not isinstance(frame, int):
            raise ValueError("Ragdoll preview readback requires an integer frame.")
        frame = min(max(frame, self._first_sample), self._last_frame)
        with self._override():
            while self._simulated_frame < frame:
                next_frame = self._simulated_frame + 1
                self._scene.frame_set(next_frame)
                depsgraph = self._context.evaluated_depsgraph_get()
                self._cache[next_frame] = {
                    body_id: proxy.evaluated_get(depsgraph).matrix_world @ com_from_body
                    for body_id, (proxy, com_from_body) in self._proxies.items()
                }
                self._simulated_frame = next_frame
        return {body_id: pose.copy() for body_id, pose in self._cache[frame].items()}

    def close(self):
        """! Remove the preview scene, proxies, and owned solver cache."""
        if self._scene is not None:
            self._scene = None
            self._resources.close()
            self._cache.clear()
            self._proxies.clear()


def _new_datablock(resources, collection, *args):
    datablock = collection.new(*args)
    resources.callback(collection.remove, datablock, do_unlink=True)
    return datablock


def _mesh_object(resources, collection, name, vertices):
    # Blender gets dimensions and convex core points from the vertex data.
    mesh = _new_datablock(resources, bpy.data.meshes, name)
    mesh.from_pydata(vertices, [], [])
    obj = _new_datablock(resources, bpy.data.objects, name, mesh)
    collection.objects.link(obj)
    return obj


def _legacy_shape_issue(body):
    detail = body.get("contactIssue")
    message = f"The existing ragdoll preview has no supported primitive projection for body {body['objectId']!r}."
    return f"{message} {detail}" if detail else message


def _prepare_native_body(body):
    """! Resolve every collision leaf and the independent inertia before allocating a scene."""
    body_id = body["objectId"]
    if body.get("contactIssue"):
        raise UnsupportedDynamics(body["contactIssue"])
    if not body.get("contactLeaves"):
        raise UnsupportedDynamics(f"The native body preview has no supported collision leaves for body {body_id!r}.")
    leaves = tuple(_native_leaf(leaf, body_id) for leaf in body["contactLeaves"])
    motion_type = body["motionType"]
    if motion_type not in {"fixed", "dynamic", "keyframed"}:
        raise UnsupportedDynamics(f"The native body preview cannot apply motion {motion_type!r} to body {body_id!r}.")
    if motion_type != "dynamic":
        return leaves, None
    try:
        inertia = fit_body_inertia(body)
        _require_native_range("mass", body["massKilograms"])
    except ValueError as error:
        raise UnsupportedDynamics(f"Cannot project the authored inertia of body {body_id!r}. {error}") from error
    return leaves, inertia


def _native_leaf(leaf, body_id):
    shape = leaf["shape"]
    kind = shape["kind"]
    body_from_leaf = _rigid_matrix(leaf["frame"])
    margin = 0.0
    if kind == "hull":
        shape_type = "CONVEX_HULL"
        vertices = shape["verticesMetres"]
        margin = shape["convexRadiusMetres"]
    elif kind == "box" and shape["convexRadiusMetres"]:
        # A custom margin expands the bare hull core. A BOX margin is embedded.
        shape_type = "CONVEX_HULL"
        vertices = box_vertices(shape["halfExtentsMetres"])
        margin = shape["convexRadiusMetres"]
    elif kind in {"sphere", "capsule", "box"}:
        shape_type, half_extents, leaf_from_primitive = _primitive(shape, [])
        body_from_leaf = body_from_leaf @ leaf_from_primitive
        vertices = box_vertices(half_extents)
    else:
        raise UnsupportedDynamics(f"Unsupported native collision kind {kind!r} for body {body_id!r}, "
                                  f"shape {leaf['shapeObjectId']!r} at {leaf['occurrencePath']}.")
    try:
        _require_native_range("collision_margin", margin)
    except ValueError as error:
        raise UnsupportedDynamics(f"Cannot project collision shape {leaf['shapeObjectId']!r} at {leaf['occurrencePath']} "
                                  f"on body {body_id!r}. {error}") from error
    return _CollisionLeaf(shape_type, tuple(vertices), body_from_leaf, margin,
                          leaf["shapeObjectId"], leaf["occurrencePath"])


def _tag_collision_leaf(obj, leaf):
    if leaf.shape_id is not None:
        obj["hkx_shape_object_id"] = leaf.shape_id
        obj["hkx_shape_occurrence_path"] = leaf.occurrence_path


def _collision_bits(mask):
    return tuple(bool(mask & (1 << index)) for index in range(COLLISION_GROUPS))


def _require_native_range(name, value):
    prop = bpy.types.RigidBodyObject.bl_rna.properties[name]
    # JSON can use a shorter decimal spelling than the equivalent RNA float.
    if (not math.isfinite(value)
            or value < prop.hard_min and not math.isclose(value, prop.hard_min, rel_tol=5e-8)
            or value > prop.hard_max and not math.isclose(value, prop.hard_max, rel_tol=5e-8)):
        raise ValueError(f"{name.replace('_', ' ').capitalize()} {value:g} is outside Blender's range.")


def _rigid_matrix(frame):
    x, y, z, w = frame["rotationXyzw"]
    return Matrix.Translation(frame["translationMetres"]) @ Quaternion((w, x, y, z)).to_matrix().to_4x4()


def _primitive(shape, diagnostics):
    kind = shape["kind"]
    if kind == "transform":
        shape_type, half_extents, child_frame = _primitive(shape["child"], diagnostics)
        return shape_type, half_extents, _rigid_matrix(shape["frame"]) @ child_frame
    if kind == "sphere":
        return "SPHERE", Vector((shape["radiusMetres"],) * 3), Matrix.Identity(4)
    if kind == "capsule":
        start = Vector(shape["pointAMetres"])
        end = Vector(shape["pointBMetres"])
        direction = end - start
        radius = shape["radiusMetres"]
        center = Matrix.Translation((start + end) * 0.5)
        if direction.length == 0.0:
            return "SPHERE", Vector((radius,) * 3), center
        tilt = _Z_AXIS.rotation_difference(direction.normalized()).to_matrix().to_4x4()
        return "CAPSULE", Vector((radius, radius, radius + direction.length * 0.5)), center @ tilt
    if kind == "box":
        rounded_radius = shape["convexRadiusMetres"]
        if rounded_radius:
            diagnostics.append("Rounded Havok boxes use the outer extents of a Blender box.")
        return "BOX", Vector(shape["halfExtentsMetres"]) + Vector((rounded_radius,) * 3), Matrix.Identity(4)
    raise ValueError(f"The Blender rigid-body preview does not support HKX shape kind {kind!r}.")


def _hinge_bounds(limit, axis, ref_a, ref_b):
    # Blender uses a common world frame as zero at the start of simulation.
    start = math.atan2(axis.dot(ref_b.cross(ref_a)), ref_a.dot(ref_b))
    lower = math.radians(limit["minDegrees"]) - start
    upper = math.radians(limit["maxDegrees"]) - start
    if -math.pi <= lower <= upper <= math.pi:
        return lower, upper
    return None
