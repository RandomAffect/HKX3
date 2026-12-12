# SPDX-License-Identifier: GPL-3.0-only

"""Release metric animation targets into Jolt and cache whole-frame poses."""

import math
from dataclasses import replace

from mathutils import Matrix, Quaternion, Vector

from .jolt_projection import create_projected_world, project_bodies
from .ragdoll_pose import _rotation_vector


def _xyzw(rotation):
    return rotation.x, rotation.y, rotation.z, rotation.w


def _released_body(body, current, previous, fps):
    rotation = current.to_quaternion()
    released = replace(body, position=tuple(current.translation), rotation_xyzw=_xyzw(rotation))
    if body.motion_type != "dynamic" or previous is None:
        return released
    center = Vector(body.center_of_mass)
    linear = (current @ center - previous @ center) * fps
    delta = (rotation @ previous.to_quaternion().conjugated()).normalized()
    return replace(released, linear_velocity=tuple(linear), angular_velocity=tuple(_rotation_vector(delta) * fps))


def create_jolt_simulation(snapshot, targets_by_frame, release_frame, fps, *, last_frame,
                           gravity, ground, sample_targets, saved_dynamic_ids=()):
    """! Start a private run from one or two consecutive world-from-body samples in metres."""
    if not math.isfinite(fps) or fps <= 0:
        raise ValueError("Jolt simulation requires a finite, positive frame rate.")
    frames = set(targets_by_frame)
    if frames not in ({release_frame}, {release_frame - 1, release_frame}):
        raise ValueError("Jolt release needs its pose and optionally the preceding whole frame.")
    bodies = project_bodies(snapshot, saved_dynamic_ids=saved_dynamic_ids)
    ids = tuple(body.object_id for body in bodies)
    body_ids = set(ids)
    if any(poses.keys() != body_ids for poses in targets_by_frame.values()):
        raise ValueError("Every Jolt release sample requires one pose for each body UUID.")
    current = targets_by_frame[release_frame]
    previous = targets_by_frame.get(release_frame - 1, {})
    bodies = tuple(_released_body(body, current[body.object_id], previous.get(body.object_id), fps)
                   for body in bodies)
    keyframed = tuple((index, body.object_id) for index, body in enumerate(bodies) if body.motion_type == "keyframed")
    if keyframed and sample_targets is None:
        raise ValueError("Keyframed Jolt bodies require a source for future animation targets.")
    # Use the same 240 Hz step at 24, 48 and 60 fps, with a bounded count at lower frame rates.
    substeps = math.ceil(240.0 / max(240.0 / 32, fps))
    step_seconds = 1.0 / (fps * substeps)
    if not 0 < step_seconds <= 1.0:
        raise ValueError("The frame rate is outside Jolt's fixed-step range.")
    world = create_projected_world(snapshot, bodies, ground=ground, gravity=gravity, step_seconds=step_seconds)
    try:
        return _JoltSimulation(world, ids, keyframed, release_frame, max(last_frame, release_frame + 1),
                               substeps, sample_targets)
    except BaseException:
        world.close()
        raise


class _JoltSimulation:
    """! Own the native world and ordered pose cache for one release."""

    backend = "Jolt Physics"

    def __init__(self, world, ids, keyframed, release, last_frame, substeps, sample_targets):
        self._world = world
        self._ids = ids
        self._keyframed = keyframed
        self._release = self._frame = release
        self._last_frame = last_frame
        self._substeps = substeps
        self._sample_targets = sample_targets
        self._cache = {release: world.body_poses()}
        self._closed = False

    def _targets(self, frame):
        poses = self._sample_targets(frame)
        if any(body_id not in poses for _, body_id in self._keyframed):
            raise ValueError(f"Animation has no target for every keyframed Jolt body at frame {frame}.")
        return tuple((index, tuple(poses[body_id].translation), _xyzw(poses[body_id].to_quaternion()))
                     for index, body_id in self._keyframed)

    def body_poses(self, frame):
        """! Return independent world-from-body matrices in metres at an integer frame."""
        if self._closed:
            raise RuntimeError("The Jolt preview has ended.")
        if type(frame) is not int or frame < self._release:
            raise ValueError("Jolt readback requires a whole frame at or after release.")
        frame = min(frame, self._last_frame)
        while self._frame < frame:
            next_frame = self._frame + 1
            targets = self._targets(next_frame) if self._keyframed else None
            self._world.step(self._substeps, targets=targets)
            self._cache[next_frame] = self._world.body_poses()
            self._frame = next_frame
        return {body_id: Matrix.LocRotScale(position, Quaternion((w, x, y, z)), None)
                for body_id, (position, (x, y, z, w)) in zip(self._ids, self._cache[frame], strict=True)}

    def close(self):
        """! Tear down the Jolt world and discard all recorded poses."""
        self._closed = True
        self._world.close()
        self._cache.clear()
        self._sample_targets = None
