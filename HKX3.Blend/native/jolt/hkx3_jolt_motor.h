// SPDX-License-Identifier: GPL-3.0-only

#pragma once

#include "hkx3_jolt.h"

#include <Jolt/Jolt.h>
#include <Jolt/Physics/Constraints/TwoBodyConstraint.h>

/// Add one signed, effort-capped drive. The endpoint frames are body-COM local.
const char *create_drive_row(JPH::Body &a, JPH::Body &b, JPH::Mat44Arg frame_a, JPH::Mat44Arg frame_b,
                             const Hkx3JoltJointV4 &joint, const Hkx3JoltDriveV5 &drive,
                             JPH::Ref<JPH::TwoBodyConstraint> &constraint);

/// Validate every requested target before a batch updates the constraint-owned histories.
const char *validate_drive_target(const JPH::Constraint &constraint, const Hkx3JoltDriveTargetV5 &target,
                                  float interval_seconds);

/// Update one validated target between physics updates.
void set_drive_target(JPH::Constraint &constraint, const Hkx3JoltDriveTargetV5 &target, float interval_seconds);

/// Return the last substep's signed impulse and the active target rate.
void read_drive_state(const JPH::Constraint &constraint, Hkx3JoltDriveStateV5 &state);
