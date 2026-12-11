# SPDX-License-Identifier: GPL-3.0-only

"""Drive imported ragdolls on the working Blender timeline."""

import math
from contextlib import ExitStack
from dataclasses import dataclass

import bpy
from bpy.app.handlers import persistent

from .hkx3_bridge import read_edited_preview, read_ragdoll_preview
from .linked_skeleton import linked_skeleton_request, ragdoll_child, selected_hkx_collection
from .ragdoll_display import read_bone_transforms
from .ragdoll_ground import Ground, capture_ground
from .ragdoll_physics import authored_physics, physics_patches
from .ragdoll_pose import RagdollPose
from .ragdoll_solver import create_simulation
from .source_link import resolve_source_path


@dataclass
class _Samples:
    frame: int
    settings: tuple
    current: object
    previous: object = None


@dataclass
class _Run:
    scene: object
    collection: object
    sample_key: tuple
    model: RagdollPose
    ragdoll_collection: object
    ground: Ground | None
    settings: tuple
    release: int
    solver: object
    reverse: dict
    cleanup: ExitStack


_samples = {}
_pose_errors = {}
_run = None
_run_error = None
_updating = False


def _collections(scene):
    for collection in scene.collection.children_recursive:
        if "hkx_snapshot_sha256" in collection:
            ragdolls = [child for child in collection.children if "hkx_ragdoll_metadata" in child]
            if len(ragdolls) == 1:
                yield collection, ragdolls[0]


def _selected_collection(context):
    collection = selected_hkx_collection(context)
    try:
        return collection if ragdoll_child(collection) is not None else None
    except ValueError:
        return None


def _selected_ragdoll(context):
    collection = _selected_collection(context)
    return next((ragdoll for parent, ragdoll in _collections(context.scene) if parent == collection), None)


def _settings(scene):
    return scene.unit_settings.scale_length, scene.render.fps / scene.render.fps_base


def _apply_ragdoll(model, matrices):
    # Convert every goal through its requested parent's matrix, before RNA evaluates the pose again.
    by_name = {name: matrices[bone_id] for bone_id, name in model.ragdoll_names.items()}
    for name, goal in by_name.items():
        pose = model.ragdoll.pose.bones.get(name)
        if pose is None or (pose.parent is not None and pose.parent.name not in by_name):
            raise ValueError(f"Ragdoll bone {name!r} changed during the preview.")
        bone = pose.bone
        parent = bone.parent
        parent_frames = {} if parent is None else {
            "parent_matrix": by_name[parent.name], "parent_matrix_local": parent.matrix_local,
        }
        basis = bone.convert_local_to_pose(goal, bone.matrix_local, invert=True, **parent_frames)
        if any(abs(a - b) > 1e-6 for row, old in zip(basis, pose.matrix_basis, strict=True)
               for a, b in zip(row, old, strict=True)):
            pose.matrix_basis = basis


def _remember(scene, collection, capture):
    if scene.frame_subframe != 0.0:
        return
    key = scene.as_pointer(), collection.as_pointer()
    frame = scene.frame_current
    settings = _settings(scene)
    before = _samples.get(key)
    previous = None
    if before is not None and before.settings == settings:
        if before.frame == frame:
            previous = before.previous
        elif before.frame == frame - 1:
            previous = before.current
    _samples[key] = _Samples(frame, settings, capture, previous)


@persistent
def _pose_update(scene, depsgraph):
    global _updating
    if _updating or depsgraph.mode != "VIEWPORT":
        return
    _updating = True
    try:
        for collection, _ in _collections(scene):
            if _run is not None and _run.collection == collection and scene.frame_current >= _run.release:
                continue
            try:
                model = RagdollPose.from_collection(collection)
                if model.animation.mode == "EDIT" or model.animation.name not in depsgraph.objects:
                    continue
                capture = model.capture(depsgraph)
                _apply_ragdoll(model, model.ragdoll_pose(capture, scene.unit_settings.scale_length))
                _remember(scene, collection, capture)
                _pose_errors.pop(collection.as_pointer(), None)
            except (ValueError, RuntimeError) as error:
                _pose_errors[collection.as_pointer()] = str(error)
    finally:
        _updating = False


def _apply_simulation(run, capture, frame):
    ragdoll, animation = run.model.simulated_pose(capture, run.solver.body_poses(frame), run.settings[0])
    _apply_ragdoll(run.model, ragdoll)
    for bone_id, (target, constraint) in run.reverse.items():
        target.matrix_world = capture.animation_world @ animation[bone_id]
        constraint.influence = 1.0


@persistent
def _before_frame(scene, _depsgraph=None):
    if not _updating and _run is not None and _run.scene == scene and not bpy.app.is_job_running("RENDER"):
        # Sample the source Action before the independent reverse transforms take effect for this frame.
        try:
            for _, constraint in _run.reverse.values():
                constraint.influence = 0.0
        except ReferenceError:
            # Undo and save normally clean these up before Blender replaces the scene IDs.
            _end_failed_run(_run, "The simulation's animation constraints changed. Start the preview again.")


@persistent
def _after_frame(scene, depsgraph):
    global _updating
    if _updating or depsgraph.mode != "VIEWPORT":
        return
    run = _run
    if run is not None and run.scene == scene:
        _updating = True
        try:
            if _settings(scene) != run.settings:
                raise ValueError("Scene units or frame rate changed. Start the ragdoll simulation again.")
            if capture_ground(run.ragdoll_collection, depsgraph, run.settings[0]) != run.ground:
                raise ValueError("The ground plane changed. Start the ragdoll simulation again.")
            if scene.frame_current >= run.release:
                _apply_simulation(run, run.model.capture(depsgraph), scene.frame_current)
        except (RuntimeError, ValueError, ReferenceError) as error:
            _end_failed_run(run, str(error))
            return
        finally:
            _updating = False
    _pose_update(scene, depsgraph)


def _read_physics(collection, ragdoll, model):
    patches = physics_patches(ragdoll)
    if patches:
        physics = read_edited_preview(linked_skeleton_request(collection, ragdoll), patches)
    else:
        physics = read_ragdoll_preview(resolve_source_path(collection))
    if physics.get("schemaVersion") != 1:
        raise ValueError("Unsupported HKX ragdoll preview snapshot version.")
    if physics["persistedSnapshotSha256"] != collection["hkx_snapshot_sha256"]:
        raise ValueError("The linked HKX has changed since import. Reimport it to simulate this ragdoll.")
    if (physics["rootObjectId"] != collection["hkx_root_object_id"]
            or physics["ragdollObjectId"] != ragdoll["hkx_object_id"]
            or physics["skeletonObjectId"] != model.ragdoll["hkx_object_id"]
            or {body["objectId"] for body in physics["bodies"]} != set(model.body_ids)):
        raise ValueError("The linked HKX UUIDs do not match the import. Check its binary sidecar or reimport it.")
    return physics


def _remove_constraint(pose, constraint):
    # The user can remove the generated constraint or its armature while a run is active.
    try:
        pose.constraints.remove(constraint)
    except ReferenceError:
        pass


def _restore_generated_pose(rig, bases):
    try:
        for name, matrix in bases.items():
            if (pose := rig.pose.bones.get(name)) is not None:
                pose.matrix_basis = matrix
    except ReferenceError:
        # The generated armature can have been removed during the preview.
        return


def _reverse_outputs(scene, model, cleanup):
    helpers = bpy.data.collections.new("HKX3 Simulation Targets")
    cleanup.callback(bpy.data.collections.remove, helpers)
    scene.collection.children.link(helpers)
    reverse = {}
    ids = model.animation_driven_ids if model.keep_unmapped_local else model.animation_names
    for bone_id in ids:
        name = model.animation_names[bone_id]
        target = bpy.data.objects.new(f"HKX3 target {name}", None)
        cleanup.callback(bpy.data.objects.remove, target, do_unlink=True)
        target.hide_render = True
        target.hide_select = True
        target.empty_display_size = 0.0
        helpers.objects.link(target)
        pose = model.animation.pose.bones[name]
        constraint = pose.constraints.new("COPY_TRANSFORMS")
        cleanup.callback(_remove_constraint, pose, constraint)
        constraint.name = "HKX3 Simulation"
        constraint.target = target
        constraint.influence = 0.0
        reverse[bone_id] = target, constraint
    return reverse


def _start(context, collection, *, native_bodies=False):
    global _run, _run_error, _updating
    scene = context.scene
    if scene.frame_subframe != 0.0:
        raise ValueError("Choose a whole frame for ragdoll release.")
    settings = _settings(scene)
    if not all(math.isfinite(value) and value > 0 for value in settings):
        raise ValueError("Ragdoll simulation requires positive scene units and frame rate.")
    release = scene.frame_current
    sample_key = scene.as_pointer(), collection.as_pointer()
    model = RagdollPose.from_collection(collection)
    ragdoll = next(child for parent, child in _collections(scene) if parent == collection)
    physics = _read_physics(collection, ragdoll, model)

    _updating = True
    try:
        _stop()
        depsgraph = context.evaluated_depsgraph_get()
        ground = capture_ground(ragdoll, depsgraph, settings[0])
        capture = model.capture(depsgraph)
        targets = {}
        samples = _samples.get(sample_key)
        if samples is not None and samples.settings == settings:
            if samples.frame == release - 1:
                targets[release - 1] = model.targets(samples.current, settings[0])
            elif samples.frame == release and samples.previous is not None:
                targets[release - 1] = model.targets(samples.previous, settings[0])
        targets[release] = model.targets(capture, settings[0])

        with ExitStack() as cleanup:
            solver = create_simulation(context, physics, targets, release, settings[1], ground=ground,
                                       native_bodies=native_bodies)
            cleanup.callback(solver.close)
            reverse = _reverse_outputs(scene, model, cleanup)
            bases = {pose.name: pose.matrix_basis.copy() for pose in model.ragdoll.pose.bones}
            cleanup.callback(_restore_generated_pose, model.ragdoll, bases)
            run = _Run(scene, collection, sample_key, model, ragdoll, ground, settings, release, solver, reverse, cleanup)
            _apply_simulation(run, capture, release)
            run.cleanup = cleanup.pop_all()
        _run = run
        _run_error = None
        _pose_errors.pop(collection.as_pointer(), None)
        return solver.diagnostics
    finally:
        _updating = False


def _stop():
    global _run
    if _run is not None:
        run, _run = _run, None
        _samples.pop(run.sample_key, None)
        run.cleanup.close()


def _end_failed_run(run, message):
    global _run_error
    _run_error = (run.sample_key, message)
    _stop()


@persistent
def _reset(*_args):
    global _run_error
    _stop()
    _run_error = None
    _samples.clear()
    _pose_errors.clear()


class HKX3_OT_simulate_ragdoll(bpy.types.Operator):
    """! Release the selected imported ragdoll at the current frame."""

    bl_idname = "hkx3.simulate_ragdoll"
    bl_label = "Simulate"

    native_bodies: bpy.props.BoolProperty(
        name="Require Native Bullet Bodies",
        description="Start the native Bullet preview using the authored mass properties and contact rules",
        options={"HIDDEN", "SKIP_SAVE"},
    )

    @classmethod
    def poll(cls, context):
        return context.mode in {"OBJECT", "POSE"} and _selected_collection(context) is not None

    def execute(self, context):
        collection = _selected_collection(context)
        try:
            diagnostics = _start(context, collection, native_bodies=self.native_bodies)
        except (OSError, RuntimeError, ValueError) as error:
            self.report({"ERROR"}, str(error))
            return {"CANCELLED"}
        if diagnostics:
            self.report({"WARNING"}, " ".join(diagnostics))
        return {"FINISHED"}


class HKX3_OT_pose_ragdoll(bpy.types.Operator):
    """! Restore animation drive and discard the preview simulation."""

    bl_idname = "hkx3.pose_ragdoll"
    bl_label = "Pose"

    @classmethod
    def poll(cls, context):
        return _run is not None and _run.scene == context.scene

    def execute(self, context):
        _stop()
        _pose_update(context.scene, context.evaluated_depsgraph_get())
        return {"FINISHED"}


class HKX3_PT_ragdoll_preview(bpy.types.Panel):
    """! Show the driving mode controls for the selected imported ragdoll."""

    bl_label = "Ragdoll"
    bl_space_type = "VIEW_3D"
    bl_region_type = "UI"
    bl_category = "HKX3"

    @classmethod
    def poll(cls, context):
        return _selected_collection(context) is not None or (_run is not None and _run.scene == context.scene)

    def draw(self, context):
        row = self.layout.row(align=True)
        row.operator(HKX3_OT_pose_ragdoll.bl_idname)
        row.operator(HKX3_OT_simulate_ragdoll.bl_idname)
        collection = _selected_collection(context)
        if collection is not None:
            key = context.scene.as_pointer(), collection.as_pointer()
            error = _pose_errors.get(key[1])
            if _run_error is not None and _run_error[0] == key:
                error = _run_error[1]
            if error:
                self.layout.label(text=error, icon="ERROR")
            if _run is not None and _run.sample_key == key:
                self.layout.label(text=_run.solver.backend, icon="PHYSICS")
            ragdoll = _selected_ragdoll(context)
            if ragdoll is not None:
                if authored_physics(ragdoll) is None:
                    self.layout.operator("hkx3.load_physics")
                for warning in ragdoll.get("hkx_collider_warnings", "").splitlines():
                    self.layout.label(text=warning, icon="INFO")


def _draw_bone_transform(layout, title, values):
    box = layout.box()
    box.label(text=title)
    for label, coordinates in zip(("Position (m)", "Quaternion", "Scale"), values, strict=True):
        box.label(text=label)
        grid = box.grid_flow(columns=2, even_columns=True, align=True)
        for axis, value in zip("XYZW", coordinates):
            grid.label(text=f"{axis} {value:.6g}")


class HKX3_PT_ragdoll_transforms(bpy.types.Panel):
    """! Inspect authored and evaluated ragdoll frames without editing the rig."""

    bl_label = "Bone Transforms"
    bl_space_type = "VIEW_3D"
    bl_region_type = "UI"
    bl_parent_id = "HKX3_PT_ragdoll_preview"
    bl_options = {"DEFAULT_CLOSED"}

    @classmethod
    def poll(cls, context):
        return _selected_ragdoll(context) is not None

    def draw(self, context):
        ragdoll = _selected_ragdoll(context)
        rig = next((obj for obj in ragdoll.objects if obj.type == "ARMATURE"), None)
        if rig is None or not rig.pose.bones:
            return
        manager = context.window_manager
        self.layout.prop_search(manager, "hkx3_ragdoll_bone", rig.data, "bones", text="Bone")
        bone = rig.pose.bones.get(manager.hkx3_ragdoll_bone)
        if bone is None:
            bone = rig.pose.bones[0]
            self.layout.label(text=bone.name)
        authored, evaluated = read_bone_transforms(rig, bone.name, context.scene.unit_settings.scale_length)
        _draw_bone_transform(self.layout, "Authored parent-local", authored)
        _draw_bone_transform(self.layout, "Evaluated armature space", evaluated)


_CLASSES = (HKX3_OT_simulate_ragdoll, HKX3_OT_pose_ragdoll, HKX3_PT_ragdoll_preview, HKX3_PT_ragdoll_transforms)
_HANDLERS = (
    (bpy.app.handlers.depsgraph_update_post, _pose_update),
    (bpy.app.handlers.frame_change_pre, _before_frame),
    (bpy.app.handlers.frame_change_post, _after_frame),
    (bpy.app.handlers.load_pre, _reset),
    (bpy.app.handlers.undo_pre, _reset),
    (bpy.app.handlers.redo_pre, _reset),
    (bpy.app.handlers.save_pre, _reset),
)


def register():
    """! Register the working-scene preview controls and lifecycle callbacks."""
    bpy.types.WindowManager.hkx3_ragdoll_bone = bpy.props.StringProperty(name="Ragdoll Bone", options={"SKIP_SAVE"})
    for cls in _CLASSES:
        bpy.utils.register_class(cls)
    for handlers, callback in _HANDLERS:
        handlers.append(callback)


def unregister():
    """! Remove the controls and stop any owned simulation."""
    for handlers, callback in reversed(_HANDLERS):
        handlers.remove(callback)
    _reset()
    for cls in reversed(_CLASSES):
        bpy.utils.unregister_class(cls)
    del bpy.types.WindowManager.hkx3_ragdoll_bone
