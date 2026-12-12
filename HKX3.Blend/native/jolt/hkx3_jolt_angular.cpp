// SPDX-License-Identifier: GPL-3.0-only

#include "hkx3_jolt_angular.h"

#include <Jolt/Physics/Constraints/ConstraintPart/AngleConstraintPart.h>

#include <algorithm>
#include <array>
#include <cmath>
#include <limits>

namespace {

using JPH::AngleConstraintPart;
using JPH::Body;
using JPH::Mat44;
using JPH::Mat44Arg;
using JPH::Quat;
using JPH::Vec3;
using JPH::Vec3Arg;

constexpr double pi = 3.14159265358979323846;
constexpr float angle_pi = static_cast<float>(pi);
constexpr float angle_half_pi = static_cast<float>(pi / 2.0);
constexpr float opposition_threshold = 1e-10f;
constexpr float position_tolerance = 1e-6f;
constexpr size_t max_bands = 3;
constexpr size_t rows_per_band = 3;

enum class Coordinate { projection, alignment, twist };
enum class Impulse { inactive, positive, negative, bilateral };

struct Band {
    Coordinate coordinate = Coordinate::projection;
    unsigned axis_a = 0;
    unsigned axis_b = 0;
    float lower = 0;
    float upper = 0;
    double twist_phase = 0;
    Quat twist_frame_a = Quat::sIdentity();
    Quat twist_frame_b = Quat::sIdentity();
};

struct Evaluation {
    Vec3 axis = Vec3::sZero();
    float error = 0;
    Impulse impulse = Impulse::inactive;
};

struct VelocityRow {
    AngleConstraintPart part;
    Vec3 axis = Vec3::sZero();
    Impulse impulse = Impulse::inactive;

    void reset() {
        part.Deactivate();
        axis = Vec3::sZero();
        impulse = Impulse::inactive;
    }

    void prepare(const Body &a, const Body &b, const Evaluation &row, float dt) {
        if (row.impulse == Impulse::inactive) {
            reset();
            return;
        }
        if (impulse != row.impulse || axis.Dot(row.axis) < 0.5f)
            part.Deactivate();
        axis = row.axis;
        impulse = row.impulse;
        // Predict a crossing from the allowed side. Correct existing error without changing momentum.
        float bias = 0;
        if (impulse == Impulse::positive)
            bias = std::max(0.0f, row.error) / dt;
        if (impulse == Impulse::negative)
            bias = std::min(0.0f, row.error) / dt;
        part.CalculateConstraintProperties(b, a, axis, bias);
    }

    bool solve(Body &a, Body &b) {
        if (!part.IsActive())
            return false;
        constexpr float limit = std::numeric_limits<float>::max();
        return part.SolveVelocityConstraint(b, a, axis,
            impulse == Impulse::positive ? 0.0f : -limit,
            impulse == Impulse::negative ? 0.0f : limit);
    }
};

} // namespace

namespace hkx3_angular {

Measurement projected_angle(Vec3Arg a, Vec3Arg b, Vec3Arg tangent_b) {
    const Vec3 cross = a.Cross(b);
    const float sine = cross.Length();
    const float cosine = a.Dot(b);
    // At a pole the gradient has no unique direction. The authored B frame supplies a tangent.
    return {sine > 1e-6f ? -cross / sine : tangent_b, std::atan2(sine, cosine)};
}

Measurement twist_angle(const Quat &a, const Quat &b, double phase) {
    const Quat relative = b.Conjugated() * a;
    const double x = relative.GetX(), y = relative.GetY(), z = relative.GetZ(), w = relative.GetW();
    const double denominator = x * x + w * w;
    if (denominator < opposition_threshold)
        return {Vec3::sZero(), 0, false};
    // q' = 1/2 (omega_relative * q). Differentiate 2 atan2(q.x, q.w) in B, then rotate to world.
    const Vec3 gradient_in_b(1.0f, static_cast<float>((w * z + x * y) / denominator),
                             static_cast<float>((x * z - w * y) / denominator));
    double angle = std::remainder(2.0 * std::atan2(x, w) - phase, 2.0 * pi);
    if (angle <= -pi)
        angle = pi;
    return {b * gradient_in_b, static_cast<float>(angle)};
}

} // namespace hkx3_angular

namespace {

using hkx3_angular::Measurement;
using hkx3_angular::projected_angle;
using hkx3_angular::twist_angle;

/// Rotation gradient of asin(a dot tangent_b) on the alignment lock's stable hemisphere.
Measurement transverse_angle(Vec3Arg a, Vec3Arg tangent_b) {
    const Vec3 cross = a.Cross(tangent_b);
    const float sine = cross.Length();
    return {cross / sine, std::atan2(a.Dot(tangent_b), sine)};
}

Evaluation row(const Measurement &value, float limit, Impulse impulse) {
    const float length = value.gradient.Length();
    return {value.gradient / length, (value.angle - limit) / length, impulse};
}

std::array<Evaluation, rows_per_band> interval(const Measurement &value, const Band &band) {
    std::array<Evaluation, rows_per_band> result{};
    if (!value.defined)
        return result;
    if (band.lower == band.upper) {
        result[0] = row(value, band.lower, Impulse::bilateral);
        return result;
    }
    const bool wrap = band.coordinate == Coordinate::twist;
    if ((wrap && value.angle <= band.upper) || (!wrap && band.lower > 0))
        result[0] = row(value, band.lower, Impulse::positive);
    if ((wrap && value.angle >= band.lower) || (!wrap && band.upper < angle_pi))
        result[1] = row(value, band.upper, Impulse::negative);
    return result;
}

std::array<Evaluation, rows_per_band> evaluate(const Band &band,
                                               const Quat &rotation_a, const Quat &rotation_b,
                                               Mat44Arg world_a, Mat44Arg world_b, Vec3Arg relative_speed) {
    if (band.coordinate == Coordinate::twist)
        return interval(twist_angle(rotation_a * band.twist_frame_a, rotation_b * band.twist_frame_b,
                                    band.twist_phase), band);

    const Vec3 a = world_a.GetColumn3(band.axis_a);
    const Vec3 b = world_b.GetColumn3(band.axis_b);
    const Vec3 tangent_b = world_b.GetColumn3((band.axis_b + 1) % 3);
    if (band.coordinate == Coordinate::projection) {
        Vec3 tangent = tangent_b;
        const float dot = a.Dot(b);
        // At an admitted pole, predict departure along the actual angular velocity. Outside
        // an interval (and for position correction), the authored tangent remains deterministic.
        if ((dot > 0.999999f && band.lower == 0) || (dot < -0.999999f && band.upper == angle_pi)) {
            const Vec3 transverse_speed = relative_speed - b * relative_speed.Dot(b);
            if (transverse_speed.LengthSq() > 1e-12f)
                tangent = (dot > 0 ? transverse_speed : -transverse_speed).Normalized();
        }
        return interval(projected_angle(a, b, tangent), band);
    }

    // Two transverse equalities lock the pole. Beyond the stable hemisphere, recover along
    // the shortest swing toward the directed pole before applying those equalities again.
    const Vec3 directed_b = band.lower == 0 ? b : -b;
    std::array<Evaluation, rows_per_band> result{};
    if (a.Dot(directed_b) < 0.5f) {
        result[2] = row(projected_angle(a, directed_b, tangent_b), 0, Impulse::negative);
    }
    else {
        result[0] = row(transverse_angle(a, tangent_b), 0, Impulse::bilateral);
        result[1] = row(transverse_angle(a, directed_b.Cross(tangent_b)), 0, Impulse::bilateral);
    }
    return result;
}

bool violated(const Evaluation &row) {
    switch (row.impulse) {
    case Impulse::positive: return row.error < -position_tolerance;
    case Impulse::negative: return row.error > position_tolerance;
    case Impulse::bilateral: return std::abs(row.error) > position_tolerance;
    case Impulse::inactive: return false;
    }
    return false;
}

struct AngularSettings final : JPH::TwoBodyConstraintSettings {
    Mat44 frame_a = Mat44::sIdentity();
    Mat44 frame_b = Mat44::sIdentity();
    std::array<Band, max_bands> bands;
    size_t count = 0;

    JPH::TwoBodyConstraint *Create(Body &a, Body &b) const override;
};

/// The independent authored angular limits solve on the original body pair inside Jolt.
class AngularConstraint final : public JPH::TwoBodyConstraint {
public:
    AngularConstraint(Body &a, Body &b, const AngularSettings &settings)
        : TwoBodyConstraint(a, b, settings), settings_(settings) {}

    JPH::EConstraintSubType GetSubType() const override { return JPH::EConstraintSubType::User1; }

    Mat44 GetConstraintToBody1Matrix() const override { return settings_.frame_a; }
    Mat44 GetConstraintToBody2Matrix() const override { return settings_.frame_b; }

    void NotifyShapeChanged(const JPH::BodyID &id, Vec3Arg delta_com) override {
        if (id == mBody1->GetID())
            settings_.frame_a.SetTranslation(settings_.frame_a.GetTranslation() - delta_com);
        if (id == mBody2->GetID())
            settings_.frame_b.SetTranslation(settings_.frame_b.GetTranslation() - delta_com);
    }

    void ResetWarmStart() override {
        for (auto &band : rows_)
            for (auto &current : band)
                current.reset();
    }

    void SetupVelocityConstraint(float dt) override {
        const Vec3 relative_speed = mBody1->GetAngularVelocity() - mBody2->GetAngularVelocity();
        for (size_t index = 0; index < settings_.count; ++index) {
            const auto values = evaluate_band(settings_.bands[index], relative_speed);
            for (size_t lane = 0; lane < values.size(); ++lane)
                rows_[index][lane].prepare(*mBody1, *mBody2, values[lane], dt);
        }
    }

    void WarmStartVelocityConstraint(float ratio) override {
        for (auto &band : rows_)
            for (auto &current : band)
                if (current.part.IsActive())
                    current.part.WarmStart(*mBody2, *mBody1, ratio);
    }

    bool SolveVelocityConstraint(float) override {
        bool applied = false;
        for (auto &band : rows_)
            for (auto &current : band)
                applied |= current.solve(*mBody1, *mBody2);
        return applied;
    }

    bool SolvePositionConstraint(float, float baumgarte) override {
        bool applied = false;
        AngleConstraintPart correction;
        for (size_t index = 0; index < settings_.count; ++index) {
            for (const Evaluation &value : evaluate_band(settings_.bands[index])) {
                if (!violated(value))
                    continue;
                correction.CalculateConstraintProperties(*mBody2, *mBody1, value.axis);
                if (correction.IsActive()) {
                    const float error = std::clamp(value.error, -0.35f, 0.35f);
                    applied |= correction.SolvePositionConstraint(*mBody2, *mBody1, error, baumgarte);
                }
            }
        }
        return applied;
    }

    void SaveState(JPH::StateRecorder &out) const override {
        TwoBodyConstraint::SaveState(out);
        for (const auto &band : rows_) {
            for (const auto &current : band) {
                current.part.SaveState(out);
                out.Write(current.axis);
                out.Write(current.impulse);
            }
        }
    }

    void RestoreState(JPH::StateRecorder &in) override {
        TwoBodyConstraint::RestoreState(in);
        for (auto &band : rows_) {
            for (auto &current : band) {
                current.part.RestoreState(in);
                in.Read(current.axis);
                in.Read(current.impulse);
            }
        }
    }

    JPH::Ref<JPH::ConstraintSettings> GetConstraintSettings() const override {
        auto *result = new AngularSettings(settings_);
        ToConstraintSettings(*result);
        return result;
    }

    const char *issue() const {
        for (size_t index = 0; index < settings_.count; ++index) {
            const Band &band = settings_.bands[index];
            if (band.coordinate != Coordinate::twist)
                continue;
            const Quat a = mBody1->GetRotation() * band.twist_frame_a;
            const Quat b = mBody2->GetRotation() * band.twist_frame_b;
            if (twist_angle(a, b, band.twist_phase).defined)
                continue;
            const Vec3 twist_axis = b * Vec3::sAxisX();
            bool recovering = false;
            for (size_t other = 0; other < settings_.count; ++other) {
                if (settings_.bands[other].coordinate == Coordinate::twist)
                    continue;
                for (const Evaluation &value : evaluate_band(settings_.bands[other]))
                    recovering |= violated(value) && std::abs(value.axis.Dot(twist_axis)) < 0.999f;
            }
            if (!recovering)
                return "Opposed twist axes have undefined roll and no restoring swing limit.";
        }
        return nullptr;
    }

private:
    std::array<Evaluation, rows_per_band> evaluate_band(const Band &band, Vec3Arg relative_speed = Vec3::sZero()) const {
        const Quat rotation_a = mBody1->GetRotation();
        const Quat rotation_b = mBody2->GetRotation();
        return evaluate(band, rotation_a, rotation_b,
            Mat44::sRotation(rotation_a).Multiply3x3(settings_.frame_a),
            Mat44::sRotation(rotation_b).Multiply3x3(settings_.frame_b), relative_speed);
    }

    AngularSettings settings_;
    std::array<std::array<VelocityRow, rows_per_band>, max_bands> rows_{};
};

JPH::TwoBodyConstraint *AngularSettings::Create(Body &a, Body &b) const {
    return new AngularConstraint(a, b, *this);
}

Quat twist_basis(Mat44Arg frame, unsigned axis, unsigned reference) {
    const Vec3 x = frame.GetColumn3(axis);
    const Vec3 y = frame.GetColumn3(reference);
    Mat44 basis = Mat44::sIdentity();
    basis.SetAxisX(x);
    basis.SetAxisY(y);
    basis.SetAxisZ(x.Cross(y));
    return basis.GetQuaternion();
}

const char *add_band(AngularSettings &settings, const Hkx3JoltAngularLimitV4 &limit, bool twist) {
    if (!limit.enabled)
        return nullptr;
    if (limit.axis_a > 2 || limit.axis_b > 2 || !std::isfinite(limit.minimum) || !std::isfinite(limit.maximum)
        || limit.minimum > limit.maximum)
        return "Invalid angular limit axes or bounds.";

    Band band;
    band.axis_a = limit.axis_a;
    band.axis_b = limit.axis_b;
    if (twist) {
        const double width = double(limit.maximum) - limit.minimum;
        if (width >= 2.0 * pi - 1e-6)
            return nullptr;
        if (limit.reference_axis > 2 || limit.reference_axis == limit.axis_a || limit.reference_axis == limit.axis_b)
            return "Twist requires a perpendicular reference axis in each authored frame.";
        band.coordinate = Coordinate::twist;
        band.twist_phase = std::remainder(double(limit.minimum) + 0.5 * width, 2.0 * pi);
        band.lower = -static_cast<float>(0.5 * width);
        band.upper = +static_cast<float>(0.5 * width);
        band.twist_frame_a = twist_basis(settings.frame_a, band.axis_a, limit.reference_axis);
        band.twist_frame_b = twist_basis(settings.frame_b, band.axis_b, limit.reference_axis);
    }
    else {
        switch (limit.mode) {
        case HKX3_JOLT_ANGLE_ALIGNED:
            band.lower = std::max(0.0f, limit.minimum);
            band.upper = std::min(angle_pi, limit.maximum);
            break;
        case HKX3_JOLT_ANGLE_PERPENDICULAR:
            band.lower = angle_half_pi - std::min(angle_half_pi, limit.maximum);
            band.upper = angle_half_pi - std::max(-angle_half_pi, limit.minimum);
            break;
        default:
            return "Unsupported cone or plane measurement mode.";
        }
        if (band.lower > band.upper)
            return "Angular bounds do not intersect the cone or plane measurement domain.";
        if (band.lower == 0 && band.upper == angle_pi)
            return nullptr;
        if (band.lower == band.upper && (band.lower == 0 || band.lower == angle_pi))
            band.coordinate = Coordinate::alignment;
    }
    settings.bands[settings.count++] = band;
    return nullptr;
}

} // namespace

const char *create_angular_joint(Body &a, Body &b, Mat44Arg frame_a, Mat44Arg frame_b,
                                 const Hkx3JoltJointV4 &joint,
                                 std::vector<JPH::Ref<JPH::TwoBodyConstraint>> &constraints) {
    AngularSettings settings;
    settings.frame_a = frame_a;
    settings.frame_b = frame_b;
    if (joint.kind == HKX3_JOLT_JOINT_PIVOTLESS_HINGE) {
        if (joint.free_axis > 2)
            return "Invalid free axis for a pivotless hinge.";
        settings.bands[settings.count++] = {Coordinate::alignment, joint.free_axis, joint.free_axis};
    }
    if (joint.kind == HKX3_JOLT_JOINT_RAGDOLL || joint.kind == HKX3_JOLT_JOINT_PIVOTLESS_RAGDOLL) {
        for (size_t index = 1; index <= 2; ++index)
            if (const char *error = add_band(settings, joint.angular[index], false))
                return error;
    }
    if (const char *error = add_band(settings, joint.angular[0], true))
        return error;
    if (!settings.count)
        return nullptr;

    JPH::Ref<AngularConstraint> result = new AngularConstraint(a, b, settings);
    if (const char *error = result->issue())
        return error;
    constraints.emplace_back(result.GetPtr());
    return nullptr;
}

const char *angular_joint_issue(const JPH::Constraint &constraint) {
    if (constraint.GetSubType() == JPH::EConstraintSubType::User1)
        return static_cast<const AngularConstraint &>(constraint).issue();
    return nullptr;
}
