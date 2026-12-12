// SPDX-License-Identifier: GPL-3.0-only

#include "hkx3_jolt_angular.h"

#include <Jolt/Core/Factory.h>
#include <Jolt/Core/JobSystemSingleThreaded.h>
#include <Jolt/Core/TempAllocator.h>
#include <Jolt/Physics/Body/BodyCreationSettings.h>
#include <Jolt/Physics/Collision/BroadPhase/BroadPhaseLayerInterfaceTable.h>
#include <Jolt/Physics/Collision/BroadPhase/ObjectVsBroadPhaseLayerFilterTable.h>
#include <Jolt/Physics/Collision/ObjectLayerPairFilterTable.h>
#include <Jolt/Physics/Collision/Shape/SphereShape.h>
#include <Jolt/Physics/PhysicsSystem.h>
#include <Jolt/Physics/StateRecorderImpl.h>
#include <Jolt/RegisterTypes.h>

#include <algorithm>
#include <cmath>
#include <cstdio>
#include <cstdlib>
#include <cstring>

namespace {

using namespace JPH;

constexpr float degree = 3.14159265358979323846f / 180.0f;
constexpr float angular_tolerance = 0.015f;

void check(bool condition, const char *message) {
    if (!condition) {
        std::fprintf(stderr, "%s\n", message);
        std::abort();
    }
}

void near(float actual, float expected, float tolerance, const char *message) {
    if (!std::isfinite(actual) || std::abs(actual - expected) > tolerance) {
        std::fprintf(stderr, "%s: expected %.8g, observed %.8g (tolerance %.8g)\n",
                     message, double(expected), double(actual), double(tolerance));
        std::abort();
    }
}

Quat turn(Vec3Arg axis, float degrees) {
    return Quat::sRotation(axis, degrees * degree);
}

/// Measure signed roll by parallel transporting B's perpendicular axis to A's twist axis.
float roll(QuatArg a, QuatArg b) {
    const Vec3 axis_a = a * Vec3::sAxisX(), axis_b = b * Vec3::sAxisX();
    const Vec3 reference_a = a * Vec3::sAxisY();
    const Vec3 transported = Quat::sFromTo(axis_b, axis_a) * (b * Vec3::sAxisY());
    return std::atan2(axis_a.Dot(transported.Cross(reference_a)), transported.Dot(reference_a));
}

float signed_plane(QuatArg a, QuatArg b) {
    const float dot = (a * Vec3::sAxisX()).Dot(b * Vec3::sAxisY());
    return std::asin(std::clamp(dot, -1.0f, 1.0f));
}

float cone(QuatArg a, QuatArg b) {
    const Vec3 axis_a = a * Vec3::sAxisX(), axis_b = b * Vec3::sAxisX();
    return std::atan2(axis_a.Cross(axis_b).Length(), axis_a.Dot(axis_b));
}

void check_gradients() {
    const Quat a = turn(Vec3(2, 3, -5).Normalized(), 75.0f);
    const Quat b = turn(Vec3(-1, 2, 1).Normalized(), -33.0f);
    const auto twist = hkx3_angular::twist_angle(a, b, 0.0);
    const auto projection = hkx3_angular::projected_angle(a * Vec3::sAxisX(), b * Vec3::sAxisY(), b * Vec3::sAxisZ());
    check(twist.defined, "Gradient fixture has undefined twist");
    near(twist.angle, roll(a, b), 2e-6f, "Shortest-swing roll differs from parallel transport");
    near(0.5f * 180.0f * degree - projection.angle, signed_plane(a, b), 2e-6f, "Signed plane value differs");

    constexpr float delta = 0.002f;
    for (Vec3 direction : {Vec3::sAxisX(), Vec3::sAxisY(), Vec3::sAxisZ()}) {
        const Quat plus = Quat::sRotation(direction, delta), minus = plus.Conjugated();
        const float twist_a = (roll(plus * a, b) - roll(minus * a, b)) / (2 * delta);
        const float twist_b = (roll(a, plus * b) - roll(a, minus * b)) / (2 * delta);
        const float plane_a = (signed_plane(plus * a, b) - signed_plane(minus * a, b)) / (2 * delta);
        const float plane_b = (signed_plane(a, plus * b) - signed_plane(a, minus * b)) / (2 * delta);
        near(twist.gradient.Dot(direction), twist_a, 2e-4f, "Invalid A twist gradient");
        near(-twist.gradient.Dot(direction), twist_b, 2e-4f, "Invalid B twist gradient");
        near(-projection.gradient.Dot(direction), plane_a, 2e-4f, "Invalid A signed plane gradient");
        near(projection.gradient.Dot(direction), plane_b, 2e-4f, "Invalid B signed plane gradient");
    }
}

class World {
public:
    explicit World(QuatArg pose_a, QuatArg pose_b = Quat::sIdentity()) {
        layers.MapObjectToBroadPhaseLayer(0, BroadPhaseLayer(0));
        world.Init(16, 0, 64, 64, layers, object_vs_broad, object_pairs);
        world.SetGravity(Vec3::sZero());
        PhysicsSettings settings = world.GetPhysicsSettings();
        settings.mNumVelocitySteps = 12;
        settings.mNumPositionSteps = 12;
        world.SetPhysicsSettings(settings);
        a = add_body(RVec3(4, 5, 6), pose_a, EMotionType::Dynamic);
        b = add_body(RVec3(-1, 0, 1), pose_b, EMotionType::Static);
    }

    ~World() {
        for (auto &constraint : constraints)
            world.RemoveConstraint(constraint.GetPtr());
        for (Body *body : {a, b}) {
            world.GetBodyInterface().RemoveBody(body->GetID());
            world.GetBodyInterface().DestroyBody(body->GetID());
        }
    }

    const char *add(const Hkx3JoltJointV4 &joint, Mat44Arg frame_a = Mat44::sIdentity(),
                    Mat44Arg frame_b = Mat44::sIdentity(), bool reverse = false) {
        Body &first = reverse ? *b : *a;
        Body &second = reverse ? *a : *b;
        const char *error = create_angular_joint(first, second, frame_a, frame_b, joint, constraints);
        if (error == nullptr)
            for (auto &constraint : constraints)
                world.AddConstraint(constraint.GetPtr());
        return error;
    }

    void step(unsigned count = 1) {
        for (unsigned step = 0; step < count; ++step) {
            check(world.Update(1.0f / 120.0f, 1, &allocator, &jobs) == EPhysicsUpdateError::None, "Jolt update failed");
            for (auto &constraint : constraints)
                check(angular_joint_issue(*constraint.GetPtr()) == nullptr, "Unexpected undefined twist during step");
        }
        check(world.GetBodyInterface().GetPosition(a->GetID()) == RVec3(4, 5, 6), "Pivotless rows moved body A");
        check(world.GetBodyInterface().GetPosition(b->GetID()) == RVec3(-1, 0, 1), "Pivotless rows moved body B");
        check(std::isfinite(a->GetRotation().GetW()), "Angular solve produced nonfinite rotation");
    }

    Quat rotation() const { return a->GetRotation(); }

    PhysicsSystem world;
    Body *a = nullptr;
    Body *b = nullptr;
    std::vector<Ref<TwoBodyConstraint>> constraints;

private:
    Body *add_body(RVec3Arg position, QuatArg orientation, EMotionType motion) {
        BodyCreationSettings settings(new SphereShape(0.2f), position, orientation, motion, 0);
        settings.mAllowSleeping = false;
        settings.mLinearDamping = settings.mAngularDamping = 0;
        Body *body = world.GetBodyInterface().CreateBody(settings);
        check(body != nullptr, "CreateBody failed");
        world.GetBodyInterface().AddBody(body->GetID(), motion == EMotionType::Dynamic ? EActivation::Activate : EActivation::DontActivate);
        return body;
    }

    ObjectLayerPairFilterTable object_pairs{1};
    BroadPhaseLayerInterfaceTable layers{1, 1};
    ObjectVsBroadPhaseLayerFilterTable object_vs_broad{layers, 1, object_pairs, 1};
    TempAllocatorImpl allocator{2 * 1024 * 1024};
    JobSystemSingleThreaded jobs{1024};
};

Hkx3JoltAngularLimitV4 limit(float lower, float upper, unsigned mode = HKX3_JOLT_ANGLE_ALIGNED,
                            unsigned a = 0, unsigned b = 0, unsigned reference = 1) {
    return {1, a, b, reference, mode, lower * degree, upper * degree, 1.0f};
}

Hkx3JoltJointV4 ragdoll() {
    Hkx3JoltJointV4 result{};
    result.kind = HKX3_JOLT_JOINT_PIVOTLESS_RAGDOLL;
    return result;
}

void check_cones() {
    auto joint = ragdoll();
    joint.angular[1] = limit(-1000, 5);
    for (Vec3 axis : {Vec3::sAxisY(), Vec3::sAxisZ()}) {
        World world(turn(axis, 4));
        check(world.add(joint) == nullptr, "Valid cone rejected");
        world.step(12);
        near(cone(world.rotation(), Quat::sIdentity()) / degree, 4, 0.001f, "Single allowed tilt moved");
    }
    {
        World world(turn(Vec3::sAxisY(), 4) * turn(Vec3::sAxisZ(), 4));
        check(world.add(joint) == nullptr, "Combined tilt constraint rejected");
        world.step(25);
        near(cone(world.rotation(), Quat::sIdentity()) / degree, 5, angular_tolerance, "Combined tilt did not reach cone boundary");
    }
    for (const auto [upper, release] : {std::pair{0.25f, 0.7f}, std::pair{179.75f, 180.0f}, std::pair{0.0f, 180.0f}}) {
        joint.angular[1] = limit(0, upper);
        World world(turn(Vec3::sAxisY(), release));
        check(world.add(joint) == nullptr, "Polar or narrow cone rejected");
        world.step(36);
        near(cone(world.rotation(), Quat::sIdentity()) / degree, upper, angular_tolerance, "Incorrect polar cone solution");
    }
    joint.angular[1] = limit(0, 0.25f);
    for (Vec3 axis : {Vec3::sAxisY(), Vec3::sAxisZ()}) {
        World launched(Quat::sIdentity());
        check(launched.add(joint) == nullptr, "Narrow cone launch rejected");
        launched.world.GetBodyInterface().SetAngularVelocity(launched.a->GetID(), axis * (240 * degree));
        launched.step();
        near(cone(launched.rotation(), Quat::sIdentity()) / degree, 0.25f, 0.002f, "Predictive stop missed cone departure");
    }
    joint.angular[1] = limit(0, 180);
    World free(turn(Vec3::sAxisY(), 180));
    check(free.add(joint) == nullptr && free.constraints.empty(), "Full cone created a restrictive row");
    joint.angular[1] = limit(-20, -1);
    check(free.add(joint) != nullptr, "Empty cone domain accepted");
}

void check_planes() {
    auto joint = ragdoll();
    joint.angular[2] = limit(-25, 10, HKX3_JOLT_ANGLE_PERPENDICULAR, 0, 1);
    for (const auto [initial, expected] : {std::pair{-15.0f, -15.0f}, std::pair{15.0f, 10.0f}, std::pair{-40.0f, -25.0f}}) {
        World world(turn(Vec3::sAxisZ(), initial));
        check(world.add(joint) == nullptr, "Signed plane rejected");
        world.step(35);
        near(signed_plane(world.rotation(), Quat::sIdentity()) / degree, expected, angular_tolerance, "Incorrect signed plane solution");
    }
    joint.angular[2] = limit(-17, -17, HKX3_JOLT_ANGLE_PERPENDICULAR, 0, 1);
    {
        World world(turn(Vec3::sAxisZ(), 45));
        check(world.add(joint) == nullptr, "Bilateral signed plane rejected");
        world.step(35);
        near(signed_plane(world.rotation(), Quat::sIdentity()) / degree, -17, angular_tolerance, "Signed plane equality drifted");
    }
    for (float sign : {-1.0f, 1.0f}) {
        joint.angular[2] = limit(sign * 90, sign * 90, HKX3_JOLT_ANGLE_PERPENDICULAR, 0, 1);
        World pole(turn(Vec3::sAxisZ(), -sign * 90));
        check(pole.add(joint) == nullptr, "Plane pole rejected");
        pole.step(35);
        const Vec3 axis = pole.rotation() * Vec3::sAxisX();
        near(axis.Dot(Vec3::sAxisY()), sign, 2e-6f, "Plane pole failed to recover from opposition");
    }
}

void check_twist() {
    auto joint = ragdoll();
    joint.angular[0] = limit(170, 190);
    for (float initial : {175.0f, -175.0f, 0.0f}) {
        World world(turn(Vec3::sAxisX(), initial));
        check(world.add(joint) == nullptr, "Wrap-crossing twist rejected");
        world.step(35);
        const float observed = roll(world.rotation(), Quat::sIdentity()) / degree;
        near(std::abs(observed), initial == 0 ? 170.0f : 175.0f, angular_tolerance, "Wrong wrapped twist boundary");
        if (initial != 0)
            near(observed, initial, 0.001f, "Admissible signed twist moved");
    }
    joint.angular[0] = limit(-0.25f, 0.25f);
    {
        World world(turn(Vec3::sAxisX(), 0.18f));
        check(world.add(joint) == nullptr, "Narrow twist rejected");
        world.step(22);
        near(roll(world.rotation(), Quat::sIdentity()) / degree, 0.18f, 0.001f, "Narrow twist snapped to a lock");
    }
    joint.angular[0] = limit(-25, 10);
    {
        World reversed(turn(Vec3::sAxisX(), 35));
        check(reversed.add(joint, Mat44::sIdentity(), Mat44::sIdentity(), true) == nullptr,
              "Reversed ordered twist rejected");
        reversed.step(35);
        near(roll(Quat::sIdentity(), reversed.rotation()) / degree, -25, angular_tolerance,
             "Reversing body order assigned the wrong twist sign");
    }
    joint.angular[0] = limit(-179.75f, 179.75f);
    {
        World world(turn(Vec3::sAxisX(), 179.9f));
        check(world.add(joint) == nullptr, "Near-full twist rejected");
        world.step(32);
        near(roll(world.rotation(), Quat::sIdentity()) / degree, 179.75f, angular_tolerance, "Near-full twist became free");
    }
    {
        const Quat opposition = turn(Vec3::sAxisY(), 180);
        World world(opposition);
        const char *error = world.add(joint);
        check(error && std::strstr(error, "undefined"), "Unrecoverable undefined twist had no diagnostic");
        joint.angular[1] = limit(0, 30);
        joint.angular[0] = limit(-7, 7);
        check(world.add(joint) == nullptr, "Twist refused a restoring cone");
        world.step(35);
        check(cone(world.rotation(), Quat::sIdentity()) / degree <= 30 + angular_tolerance, "Restoring cone did not recover opposition");
        check(std::abs(roll(world.rotation(), Quat::sIdentity()) / degree) <= 7 + angular_tolerance, "Recovered twist left its interval");
    }
    joint.angular[0] = limit(170, 530);
    joint.angular[1] = {};
    World full(turn(Vec3::sAxisY(), 180));
    check(full.add(joint) == nullptr && full.constraints.empty(), "Full turn required a defined twist");
}

void check_twist_frame_and_replay() {
    Hkx3JoltJointV4 joint{};
    joint.kind = HKX3_JOLT_JOINT_PIVOTLESS_HINGE;
    joint.free_axis = 2;
    joint.angular[0] = limit(-20, -20, HKX3_JOLT_ANGLE_ALIGNED, 2, 2, 0);
    const Quat endpoint_a = turn(Vec3::sAxisX(), 45);
    const Quat endpoint_b = turn(Vec3::sAxisY(), 180);
    World world(turn(Vec3::sAxisY(), 20));
    check(world.add(joint, Mat44::sRotation(endpoint_a), Mat44::sRotation(endpoint_b)) == nullptr,
          "Pivotless hinge rejected distinct authored frame axes");
    world.step(45);
    const Quat a = world.rotation() * endpoint_a;
    const Vec3 axis = a * Vec3::sAxisZ(), reference = a * Vec3::sAxisX();
    const Vec3 b_axis = endpoint_b * Vec3::sAxisZ(), b_reference = endpoint_b * Vec3::sAxisX();
    near(axis.Dot(b_axis), 1.0f, 2e-6f, "Pivotless hinge free axes did not align");
    const float signed_roll = std::atan2(b_axis.Dot(b_reference.Cross(reference)), b_reference.Dot(reference));
    near(signed_roll / degree, -20, angular_tolerance, "Rotated pivotless hinge used the wrong twist axis or phase");

    auto load = [&]() {
        world.world.GetBodyInterface().AddAngularImpulse(world.a->GetID(), b_axis * 0.02f);
        world.step();
    };
    load();
    StateRecorderImpl checkpoint;
    world.world.SaveState(checkpoint);
    const auto checkpoint_bytes = checkpoint.GetData();
    for (int i = 0; i < 6; ++i)
        load();
    const Quat expected = world.rotation();
    checkpoint.Rewind();
    check(world.world.RestoreState(checkpoint), "Could not restore angular warm-start state");
    StateRecorderImpl restored;
    world.world.SaveState(restored);
    check(checkpoint_bytes == restored.GetData(), "Angular checkpoint state changed on restore");
    for (int i = 0; i < 6; ++i)
        load();
    near(std::abs(expected.Dot(world.rotation())), 1, 2e-7f, "Custom angular checkpoint did not replay");
}

} // namespace

int main() {
    RegisterDefaultAllocator();
    Factory::sInstance = new Factory();
    RegisterTypes();
    check_gradients();
    check_cones();
    check_planes();
    check_twist();
    check_twist_frame_and_replay();
    UnregisterTypes();
    delete Factory::sInstance;
    Factory::sInstance = nullptr;
    std::puts("Verified authored angular geometry, Jacobians, polar recovery and Jolt replay.");
}
