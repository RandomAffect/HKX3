// SPDX-License-Identifier: GPL-3.0-only

#pragma once

#include "hkx3_jolt.h"

#include <Jolt/Jolt.h>
#include <Jolt/Physics/Constraints/TwoBodyConstraint.h>

#include <vector>

namespace hkx3_angular {

/// Derivative for a relative world angular velocity, A minus B. Angles are radians.
struct Measurement {
    JPH::Vec3 gradient;
    float angle;
    bool defined = true;
};

/// Aligned-zero angle. Negating its gradient gives the perpendicular-zero plane derivative.
Measurement projected_angle(JPH::Vec3Arg a, JPH::Vec3Arg b, JPH::Vec3Arg tangent_b);

/// Signed shortest-swing twist in X with a directed arc centered at phase.
Measurement twist_angle(const JPH::Quat &a, const JPH::Quat &b, double phase);

} // namespace hkx3_angular

/// Add the authored rotation-only rows. Frames are body-COM local, in HKX A/B order.
/// Returns a static diagnostic on invalid limits or a persistent undefined twist at release.
const char *create_angular_joint(JPH::Body &body_a, JPH::Body &body_b,
                                 JPH::Mat44Arg frame_a, JPH::Mat44Arg frame_b,
                                 const Hkx3JoltJointV4 &joint,
                                 std::vector<JPH::Ref<JPH::TwoBodyConstraint>> &constraints);

/// Read an angular recoverability diagnostic after Jolt finishes an update.
const char *angular_joint_issue(const JPH::Constraint &constraint);
