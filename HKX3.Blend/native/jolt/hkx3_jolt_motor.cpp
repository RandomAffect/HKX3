// SPDX-License-Identifier: GPL-3.0-only

#include "hkx3_jolt_motor.h"
#include "hkx3_jolt_angular.h"

#include <Jolt/Physics/Constraints/ConstraintPart/AngleConstraintPart.h>
#include <Jolt/Physics/Constraints/ConstraintPart/AxisConstraintPart.h>

#include <algorithm>
#include <cmath>
#include <limits>

namespace {

using JPH::Body;
using JPH::Mat44;
using JPH::Mat44Arg;
using JPH::Quat;
using JPH::QuatArg;
using JPH::Vec3;
using JPH::Vec3Arg;

constexpr double full_turn = 6.28318530717958647692;
constexpr double float_max = std::numeric_limits<float>::max();

bool ragdoll_drive(const Hkx3JoltDriveV5 &drive) {
    return drive.coordinate >= HKX3_JOLT_DRIVE_RAGDOLL_TWIST && drive.coordinate <= HKX3_JOLT_DRIVE_RAGDOLL_CONE;
}

bool quaternion_target(const Hkx3JoltDriveV5 &drive) {
    return drive.flags & HKX3_JOLT_DRIVE_QUATERNION_TARGET;
}

bool coordinate_feedback(const Hkx3JoltDriveV5 &drive) {
    return drive.kind == HKX3_JOLT_DRIVE_POSITION || drive.kind == HKX3_JOLT_DRIVE_SPRING_DAMPER;
}

bool valid_scalar_target(const Hkx3JoltDriveV5 &drive, float target) {
    if (!std::isfinite(target))
        return false;
    const bool cyclic = drive.coordinate == HKX3_JOLT_DRIVE_ANGULAR
        && (coordinate_feedback(drive) || drive.kind == HKX3_JOLT_DRIVE_VELOCITY_FROM_TARGETS);
    return !cyclic || std::abs(double(target)) <= full_turn / 2.0 + 1e-6;
}

bool read_quaternion(const float value[4], Quat &rotation) {
    const double x = value[0], y = value[1], z = value[2], w = value[3];
    const double squared = x*x + y*y + z*z + w*w;
    if (!std::isfinite(squared) || squared <= 0)
        return false;
    const double scale = 1.0 / std::sqrt(squared);
    rotation = Quat(float(x*scale), float(y*scale), float(z*scale), float(w*scale));
    return true;
}

float bounded_float(double value) {
    return static_cast<float>(std::clamp(value, -float_max, float_max));
}

/// Shortest rotation in radians, in the frame in which the relative quaternion is expressed.
Vec3 rotation_vector(Quat rotation) {
    if (rotation.GetW() < 0)
        rotation = -rotation;
    const Vec3 vector = rotation.GetXYZ();
    const float length = vector.Length();
    return length > 0 ? vector * (2.0f * std::atan2(length, rotation.GetW()) / length) : vector;
}

Quat axis_frame(Mat44Arg frame, unsigned axis, unsigned reference) {
    const Vec3 primary = frame.GetColumn3(axis), tangent = frame.GetColumn3(reference);
    Mat44 rotation = Mat44::sIdentity();
    rotation.SetAxisX(primary);
    rotation.SetAxisY(tangent);
    rotation.SetAxisZ(primary.Cross(tangent));
    return rotation.GetQuaternion();
}

struct DriveSettings final : JPH::TwoBodyConstraintSettings {
    Mat44 frame_a = Mat44::sIdentity();
    Mat44 frame_b = Mat44::sIdentity();
    Quat indexed_a = Quat::sIdentity();
    Quat indexed_b = Quat::sIdentity();
    Quat initial_rotation = Quat::sIdentity();
    Hkx3JoltDriveV5 drive{};

    JPH::TwoBodyConstraint *Create(Body &a, Body &b) const override;
};

/// One velocity-level actuator per source slot. Jolt owns the coupled solve and hard stops.
class DriveConstraint final : public JPH::TwoBodyConstraint {
public:
    DriveConstraint(Body &a, Body &b, const DriveSettings &settings)
        : TwoBodyConstraint(a, b, settings), settings_(settings), target_(settings.drive.target),
          target_rotation_(settings.initial_rotation),
          target_rate_(settings.drive.kind == HKX3_JOLT_DRIVE_VELOCITY ? target_ : 0.0f) {}

    JPH::EConstraintSubType GetSubType() const override { return JPH::EConstraintSubType::User2; }
    Mat44 GetConstraintToBody1Matrix() const override { return settings_.frame_a; }
    Mat44 GetConstraintToBody2Matrix() const override { return settings_.frame_b; }

    void NotifyShapeChanged(const JPH::BodyID &id, Vec3Arg delta_com) override {
        if (id == mBody1->GetID())
            settings_.frame_a.SetTranslation(settings_.frame_a.GetTranslation() - delta_com);
        if (id == mBody2->GetID())
            settings_.frame_b.SetTranslation(settings_.frame_b.GetTranslation() - delta_com);
        ResetWarmStart();
    }

    void ResetWarmStart() override {
        linear_part_.Deactivate();
        angular_part_.Deactivate();
        axis_ = Vec3::sZero();
    }

    void SetupVelocityConstraint(float dt) override {
        const Hkx3JoltDriveV5 &drive = settings_.drive;
        last_impulse_ = 0;
        const Quat rotation_a = mBody1->GetRotation(), rotation_b = mBody2->GetRotation();
        Vec3 axis, r_a = Vec3::sZero(), r_b_plus_u = Vec3::sZero();
        float initial_speed;
        double error = 0.0;

        if (is_linear()) {
            axis = rotation_b * settings_.frame_b.GetColumn3(drive.axis);
            r_a = rotation_a * settings_.frame_a.GetTranslation();
            const Vec3 r_b = rotation_b * settings_.frame_b.GetTranslation();
            r_b_plus_u = Vec3(mBody1->GetCenterOfMassPosition() - mBody2->GetCenterOfMassPosition()) + r_a;
            initial_speed = axis.Dot(mBody1->GetPointVelocityCOM(r_a) - mBody2->GetPointVelocityCOM(r_b_plus_u));
            error = double(target_) - axis.Dot(r_b_plus_u - r_b);
        }
        else if (ragdoll_drive(drive)) {
            const Quat joint_a = rotation_a * settings_.frame_a.GetQuaternion();
            const Quat joint_b = rotation_b * settings_.frame_b.GetQuaternion();
            axis = rotation_b * settings_.frame_b.GetColumn3(drive.axis);
            initial_speed = axis.Dot(mBody1->GetAngularVelocity() - mBody2->GetAngularVelocity());
            if (coordinate_feedback(drive)) {
                const Quat relative = joint_b.Conjugated() * joint_a;
                error = rotation_vector(target_rotation_ * relative.Conjugated())[drive.axis];
            }
        }
        else {
            // Indexed angular motors and friction apply effort about the original A-frame axis.
            axis = rotation_a * settings_.frame_a.GetColumn3(drive.axis);
            initial_speed = axis.Dot(mBody1->GetAngularVelocity() - mBody2->GetAngularVelocity());
            if (coordinate_feedback(drive)) {
                const auto twist = hkx3_angular::twist_angle(rotation_a * settings_.indexed_a,
                                                           rotation_b * settings_.indexed_b, 0);
                if (!twist.defined) {
                    // Independent hard swing limits may restore a defined angular coordinate.
                    ResetWarmStart();
                    target_rate_ = 0;
                    return;
                }
                error = std::remainder(double(target_) - twist.angle, full_turn);
            }
        }

        if (axis_.Dot(axis) < 0.5f || drive.kind == HKX3_JOLT_DRIVE_SPRING_DAMPER)
            ResetWarmStart();
        axis_ = axis;
        minimum_impulse_ = bounded_float(double(drive.minimum_effort) * dt);
        maximum_impulse_ = bounded_float(double(drive.maximum_effort) * dt);

        // Preview laws follow the authored coordinates, gains and signed limits. Havok's
        // internal accumulated-error and stiffness-clamp laws are not assumed equivalent.
        double command = 0;
        switch (drive.kind) {
        case HKX3_JOLT_DRIVE_VELOCITY:
        case HKX3_JOLT_DRIVE_VELOCITY_FROM_TARGETS:
            command = double(initial_speed) + drive.tau * (double(target_rate_) - initial_speed);
            break;
        case HKX3_JOLT_DRIVE_POSITION:
            command = (1.0 - drive.damping) * initial_speed
                    + error * (double(drive.tau) / dt + drive.proportional_recovery);
            if (error != 0)
                command += std::copysign(double(drive.constant_recovery), error);
            target_rate_ = bounded_float(command);
            break;
        case HKX3_JOLT_DRIVE_SPRING_DAMPER: {
            const double effort = drive.stiffness * error - double(drive.damping) * initial_speed;
            const float impulse = std::clamp(bounded_float(effort * dt), minimum_impulse_, maximum_impulse_);
            minimum_impulse_ = maximum_impulse_ = impulse;
            break;
        }
        }

        const float bias = bounded_float(-command);
        if (is_linear())
            linear_part_.CalculateConstraintProperties(*mBody2, r_b_plus_u, *mBody1, r_a, axis_, bias);
        else
            angular_part_.CalculateConstraintProperties(*mBody2, *mBody1, axis_, bias);
    }

    void WarmStartVelocityConstraint(float ratio) override {
        if (linear_part_.IsActive())
            linear_part_.WarmStart(*mBody2, *mBody1, axis_, ratio);
        if (angular_part_.IsActive())
            angular_part_.WarmStart(*mBody2, *mBody1, ratio);
    }

    bool SolveVelocityConstraint(float) override {
        if (linear_part_.IsActive()) {
            const bool applied = linear_part_.SolveVelocityConstraint(*mBody2, *mBody1, axis_, minimum_impulse_, maximum_impulse_);
            last_impulse_ = linear_part_.GetTotalLambda();
            return applied;
        }
        if (angular_part_.IsActive()) {
            const bool applied = angular_part_.SolveVelocityConstraint(*mBody2, *mBody1, axis_, minimum_impulse_, maximum_impulse_);
            last_impulse_ = angular_part_.GetTotalLambda();
            return applied;
        }
        return false;
    }

    bool SolvePositionConstraint(float, float) override { return false; }

    void SaveState(JPH::StateRecorder &out) const override {
        TwoBodyConstraint::SaveState(out);
        linear_part_.SaveState(out);
        angular_part_.SaveState(out);
        out.Write(axis_);
        out.Write(target_);
        out.Write(target_rotation_);
        out.Write(target_rate_);
        out.Write(last_impulse_);
    }

    void RestoreState(JPH::StateRecorder &in) override {
        TwoBodyConstraint::RestoreState(in);
        linear_part_.RestoreState(in);
        angular_part_.RestoreState(in);
        in.Read(axis_);
        in.Read(target_);
        in.Read(target_rotation_);
        in.Read(target_rate_);
        in.Read(last_impulse_);
    }

    JPH::Ref<JPH::ConstraintSettings> GetConstraintSettings() const override {
        auto *result = new DriveSettings(settings_);
        result->drive.target = target_;
        result->initial_rotation = target_rotation_;
        ToConstraintSettings(*result);
        return result;
    }

    const char *validate_target(const Hkx3JoltDriveTargetV5 &target, float seconds) const {
        const Hkx3JoltDriveV5 &drive = settings_.drive;
        if (target.joint_index != drive.joint_index || target.slot != drive.slot)
            return "Target does not identify this joint drive slot";
        if (drive.kind == HKX3_JOLT_DRIVE_FRICTION)
            return "A friction row has no target to update";
        if (!std::isfinite(seconds) || seconds <= 0)
            return "The positive target sample interval must be finite";
        if (!valid_scalar_target(drive, target.target))
            return "The drive target must be finite and a cyclic angle must be within one signed turn";
        Quat rotation = Quat::sIdentity();
        if (quaternion_target(drive) && !read_quaternion(target.target_rotation_xyzw, rotation))
            return "A rotation target must have a finite nonzero quaternion";
        if (drive.kind == HKX3_JOLT_DRIVE_VELOCITY_FROM_TARGETS
            && std::abs(target_delta(target.target, rotation) / seconds) > float_max)
            return "Differentiating the supplied target over the interval overflows its rate";
        return nullptr;
    }

    void set_target(const Hkx3JoltDriveTargetV5 &target, float seconds) {
        const Hkx3JoltDriveV5 &drive = settings_.drive;
        Quat rotation = Quat::sIdentity();
        if (quaternion_target(drive))
            read_quaternion(target.target_rotation_xyzw, rotation);
        if (drive.kind == HKX3_JOLT_DRIVE_VELOCITY_FROM_TARGETS)
            target_rate_ = bounded_float(target_delta(target.target, rotation) / seconds);
        if (drive.kind == HKX3_JOLT_DRIVE_VELOCITY)
            target_rate_ = target.target;
        target_ = target.target;
        target_rotation_ = rotation;
        ResetWarmStart();
    }

    Hkx3JoltDriveStateV5 state() const {
        return {settings_.drive.joint_index, settings_.drive.slot, last_impulse_, target_rate_};
    }

private:
    bool is_linear() const { return settings_.drive.coordinate == HKX3_JOLT_DRIVE_LINEAR; }

    double target_delta(float scalar, QuatArg rotation) const {
        if (quaternion_target(settings_.drive))
            return rotation_vector(rotation * target_rotation_.Conjugated())[settings_.drive.axis];
        const double difference = double(scalar) - target_;
        return is_linear() ? difference : std::remainder(difference, full_turn);
    }

    DriveSettings settings_;
    JPH::AxisConstraintPart linear_part_;
    JPH::AngleConstraintPart angular_part_;
    Vec3 axis_ = Vec3::sZero();
    float minimum_impulse_ = 0;
    float maximum_impulse_ = 0;
    float target_;
    Quat target_rotation_;
    float target_rate_;
    float last_impulse_ = 0;
};

JPH::TwoBodyConstraint *DriveSettings::Create(Body &a, Body &b) const {
    return new DriveConstraint(a, b, *this);
}

const char *validate_drive(const Hkx3JoltJointV4 &joint, const Hkx3JoltDriveV5 &drive) {
    constexpr uint32_t flags = HKX3_JOLT_DRIVE_ENABLED | HKX3_JOLT_DRIVE_SWITCH_BODIES | HKX3_JOLT_DRIVE_QUATERNION_TARGET;
    if (drive.coordinate > HKX3_JOLT_DRIVE_RAGDOLL_CONE || drive.kind > HKX3_JOLT_DRIVE_VELOCITY_FROM_TARGETS
        || drive.axis > 2 || (drive.flags & ~flags) != 0)
        return "Unsupported joint drive kind, coordinate, axis or flags";
    if (ragdoll_drive(drive) && (drive.axis != drive.coordinate - HKX3_JOLT_DRIVE_RAGDOLL_TWIST
        || (joint.kind != HKX3_JOLT_JOINT_RAGDOLL && joint.kind != HKX3_JOLT_JOINT_PIVOTLESS_RAGDOLL)))
        return "Ragdoll drive slot does not match its authored joint or axis";
    if (!valid_scalar_target(drive, drive.target))
        return "The drive target must be finite and a cyclic angle must be within one signed turn";
    if (!std::isfinite(drive.minimum_effort) || !std::isfinite(drive.maximum_effort) || drive.minimum_effort > drive.maximum_effort)
        return "Ordered drive effort bounds must be finite";
    if (drive.kind == HKX3_JOLT_DRIVE_FRICTION && drive.minimum_effort != -drive.maximum_effort)
        return "Dry friction requires symmetric signed effort bounds";
    if (quaternion_target(drive) && !ragdoll_drive(drive))
        return "Quaternion drive targets require a ragdoll slot";
    if (ragdoll_drive(drive) && (coordinate_feedback(drive) || drive.kind == HKX3_JOLT_DRIVE_VELOCITY_FROM_TARGETS)
        && !quaternion_target(drive))
        return "This ragdoll drive requires an authored orientation target";
    if (drive.kind == HKX3_JOLT_DRIVE_SPRING_DAMPER && (!std::isfinite(drive.stiffness) || drive.stiffness < 0
        || !std::isfinite(drive.damping) || drive.damping < 0))
        return "Spring stiffness and damping must be finite and nonnegative";
    if (drive.kind == HKX3_JOLT_DRIVE_POSITION && (!std::isfinite(drive.damping) || drive.damping < 0 || drive.damping > 1
        || !std::isfinite(drive.proportional_recovery) || drive.proportional_recovery < 0
        || !std::isfinite(drive.constant_recovery) || drive.constant_recovery < 0))
        return "Position drive requires damping in [0, 1] and finite nonnegative recovery gains";
    if ((drive.kind == HKX3_JOLT_DRIVE_POSITION || drive.kind == HKX3_JOLT_DRIVE_VELOCITY
        || drive.kind == HKX3_JOLT_DRIVE_VELOCITY_FROM_TARGETS)
        && (!std::isfinite(drive.tau) || drive.tau < 0 || drive.tau > 1))
        return "Position and velocity drive tau must be in [0, 1]";
    return nullptr;
}

} // namespace

const char *create_drive_row(Body &a, Body &b, Mat44Arg frame_a, Mat44Arg frame_b,
                             const Hkx3JoltJointV4 &joint, const Hkx3JoltDriveV5 &drive,
                             JPH::Ref<JPH::TwoBodyConstraint> &constraint) {
    if (!(drive.flags & HKX3_JOLT_DRIVE_ENABLED))
        return nullptr;
    if (const char *error = validate_drive(joint, drive))
        return error;

    DriveSettings settings;
    settings.drive = drive;
    const bool swap = drive.flags & HKX3_JOLT_DRIVE_SWITCH_BODIES;
    settings.frame_a = swap ? frame_b : frame_a;
    settings.frame_b = swap ? frame_a : frame_b;
    if (quaternion_target(drive) && !read_quaternion(drive.target_rotation_xyzw, settings.initial_rotation))
        return "A rotation target must have a finite nonzero quaternion";
    if (drive.coordinate == HKX3_JOLT_DRIVE_ANGULAR && coordinate_feedback(drive)) {
        const Hkx3JoltAngularLimitV4 &limit = joint.angular[0];
        const unsigned reference = limit.enabled && limit.axis_a == drive.axis && limit.axis_b == drive.axis
                && limit.reference_axis <= 2 && limit.reference_axis != drive.axis
            ? limit.reference_axis : (drive.axis + 1) % 3;
        settings.indexed_a = axis_frame(settings.frame_a, drive.axis, reference);
        settings.indexed_b = axis_frame(settings.frame_b, drive.axis, reference);
    }
    constraint = settings.Create(swap ? b : a, swap ? a : b);
    return nullptr;
}

const char *validate_drive_target(const JPH::Constraint &constraint, const Hkx3JoltDriveTargetV5 &target, float seconds) {
    if (constraint.GetSubType() != JPH::EConstraintSubType::User2)
        return "The constraint does not own a custom drive target";
    return static_cast<const DriveConstraint &>(constraint).validate_target(target, seconds);
}

void set_drive_target(JPH::Constraint &constraint, const Hkx3JoltDriveTargetV5 &target, float seconds) {
    static_cast<DriveConstraint &>(constraint).set_target(target, seconds);
}

void read_drive_state(const JPH::Constraint &constraint, Hkx3JoltDriveStateV5 &state) {
    state = static_cast<const DriveConstraint &>(constraint).state();
}
