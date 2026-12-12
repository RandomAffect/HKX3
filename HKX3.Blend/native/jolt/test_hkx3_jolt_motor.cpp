// SPDX-License-Identifier: GPL-3.0-only

#include "hkx3_jolt_motor.h"

#include <Jolt/Core/Factory.h>
#include <Jolt/Core/JobSystemSingleThreaded.h>
#include <Jolt/Core/TempAllocator.h>
#include <Jolt/Physics/Body/BodyCreationSettings.h>
#include <Jolt/Physics/Collision/BroadPhase/BroadPhaseLayerInterfaceTable.h>
#include <Jolt/Physics/Collision/BroadPhase/ObjectVsBroadPhaseLayerFilterTable.h>
#include <Jolt/Physics/Collision/ObjectLayerPairFilterTable.h>
#include <Jolt/Physics/Collision/Shape/SphereShape.h>
#include <Jolt/Physics/Constraints/SliderConstraint.h>
#include <Jolt/Physics/PhysicsSystem.h>
#include <Jolt/Physics/StateRecorderImpl.h>
#include <Jolt/RegisterTypes.h>

#include <cmath>
#include <cstdio>
#include <cstdlib>

namespace {

using namespace JPH;

constexpr float degree = 3.14159265358979323846f / 180.0f;
constexpr float dt = 1.0f / 120.0f;
constexpr float mass = 2.0f;
constexpr float inertia = 4.0f;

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

void store_quaternion(QuatArg rotation, float lanes[4]) {
    for (unsigned index = 0; index < 4; ++index)
        lanes[index] = rotation.GetXYZW()[index];
}

class World {
public:
    explicit World(float start = 0, QuatArg rotation_a = Quat::sIdentity(), QuatArg rotation_b = Quat::sIdentity()) {
        layers.MapObjectToBroadPhaseLayer(0, BroadPhaseLayer(0));
        physics.Init(16, 0, 64, 64, layers, object_vs_broad, object_pairs);
        physics.SetGravity(Vec3::sZero());
        PhysicsSettings settings = physics.GetPhysicsSettings();
        settings.mNumVelocitySteps = settings.mNumPositionSteps = 12;
        physics.SetPhysicsSettings(settings);
        a = create(start, rotation_a, EMotionType::Dynamic);
        b = create(0, rotation_b, EMotionType::Static);
    }

    ~World() {
        for (auto &constraint : constraints)
            physics.RemoveConstraint(constraint.GetPtr());
        for (Body *body : {a, b}) {
            bodies().RemoveBody(body->GetID());
            bodies().DestroyBody(body->GetID());
        }
    }

    JPH::Ref<TwoBodyConstraint> add(const Hkx3JoltDriveV5 &drive, const Hkx3JoltJointV4 &joint = {},
                                   Mat44Arg frame_a = Mat44::sIdentity(), Mat44Arg frame_b = Mat44::sIdentity()) {
        Ref<TwoBodyConstraint> row;
        const char *error = create_drive_row(*a, *b, frame_a, frame_b, joint, drive, row);
        check(error == nullptr, error);
        if (row != nullptr) {
            constraints.push_back(row);
            physics.AddConstraint(row.GetPtr());
        }
        return row;
    }

    void add_stop(float minimum, float maximum) {
        SliderConstraintSettings settings;
        settings.mSpace = EConstraintSpace::LocalToBodyCOM;
        settings.mAutoDetectPoint = false;
        settings.mLimitsMin = minimum;
        settings.mLimitsMax = maximum;
        Ref<TwoBodyConstraint> stop = settings.Create(*b, *a);
        constraints.push_back(stop);
        physics.AddConstraint(stop.GetPtr());
    }

    void step(unsigned count = 1, float step_seconds = dt) {
        for (unsigned i = 0; i < count; ++i)
            check(physics.Update(step_seconds, 1, &allocator, &jobs) == EPhysicsUpdateError::None, "Jolt update failed");
    }

    BodyInterface &bodies() { return physics.GetBodyInterface(); }

    PhysicsSystem physics;
    Body *a = nullptr;
    Body *b = nullptr;

private:
    Body *create(float x, QuatArg orientation, EMotionType motion) {
        BodyCreationSettings settings(new SphereShape(0.2f), RVec3(x, 0, 0), orientation, motion, 0);
        settings.mAllowSleeping = false;
        settings.mLinearDamping = settings.mAngularDamping = 0;
        settings.mOverrideMassProperties = EOverrideMassProperties::MassAndInertiaProvided;
        settings.mMassPropertiesOverride.mMass = mass;
        settings.mMassPropertiesOverride.mInertia = Mat44::sScale(Vec3::sReplicate(inertia));
        Body *body = bodies().CreateBody(settings);
        check(body != nullptr, "CreateBody failed");
        bodies().AddBody(body->GetID(), motion == EMotionType::Dynamic ? EActivation::Activate : EActivation::DontActivate);
        return body;
    }

    ObjectLayerPairFilterTable object_pairs{1};
    BroadPhaseLayerInterfaceTable layers{1, 1};
    ObjectVsBroadPhaseLayerFilterTable object_vs_broad{layers, 1, object_pairs, 1};
    TempAllocatorImpl allocator{2 * 1024 * 1024};
    JobSystemSingleThreaded jobs{1024};
    std::vector<Ref<TwoBodyConstraint>> constraints;
};

Hkx3JoltDriveV5 drive(uint32_t kind, uint32_t coordinate, float target, float lower, float upper) {
    Hkx3JoltDriveV5 input{};
    input.kind = kind;
    input.coordinate = coordinate;
    input.flags = HKX3_JOLT_DRIVE_ENABLED;
    input.target = target;
    input.minimum_effort = lower;
    input.maximum_effort = upper;
    input.tau = 1;
    input.damping = 1;
    return input;
}

Hkx3JoltDriveStateV5 state(const Constraint &row) {
    Hkx3JoltDriveStateV5 output{};
    read_drive_state(row, output);
    return output;
}

void check_caps() {
    for (float step_seconds : {dt, dt / 2}) {
        for (float direction : {-1, 1}) {
            {
                World world;
                const auto row = world.add(drive(HKX3_JOLT_DRIVE_VELOCITY, HKX3_JOLT_DRIVE_LINEAR, direction * 20, -2, 4));
                world.step(8, step_seconds);
                const float effort = direction < 0 ? -2 : 4;
                near(world.a->GetLinearVelocity().GetX(), effort * 8 * step_seconds / mass, 1e-6f, "Signed linear acceleration");
                near(state(*row.GetPtr()).applied_impulse, effort * step_seconds, 1e-7f, "Signed linear impulse cap");
            }
            {
                World world;
                const auto row = world.add(drive(HKX3_JOLT_DRIVE_VELOCITY, HKX3_JOLT_DRIVE_ANGULAR, direction * 20, -3, 5));
                world.step(8, step_seconds);
                const float effort = direction < 0 ? -3 : 5;
                near(world.a->GetAngularVelocity().GetX(), effort * 8 * step_seconds / inertia, 1e-6f, "Signed angular acceleration");
                near(state(*row.GetPtr()).applied_impulse, effort * step_seconds, 1e-7f, "Signed angular impulse cap");
            }
        }
    }
    World one_sided;
    auto input = drive(HKX3_JOLT_DRIVE_VELOCITY, HKX3_JOLT_DRIVE_LINEAR, -20, 0, 4);
    const auto row = one_sided.add(input);
    one_sided.step();
    near(state(*row.GetPtr()).applied_impulse, 0, 0, "One-sided drive used a forbidden impulse direction");

    World offset;
    const auto offset_row = offset.add(drive(HKX3_JOLT_DRIVE_VELOCITY, HKX3_JOLT_DRIVE_LINEAR, 20, -2, 4), {},
                                       Mat44::sTranslation(Vec3(0, 0.3f, 0)));
    offset.step();
    near(offset.a->GetAngularVelocity().GetZ(), -0.3f * 4 * dt / inertia, 1e-6f,
         "Off-center linear effort did not produce the authored pivot torque");
    near(state(*offset_row.GetPtr()).applied_impulse, 4 * dt, 1e-7f, "Off-center pivot changed the effort cap");

    World switched;
    input.flags |= HKX3_JOLT_DRIVE_SWITCH_BODIES;
    input.target = 20;
    const auto reverse = switched.add(input);
    switched.step();
    near(switched.a->GetLinearVelocity().GetX(), -4 * dt / mass, 1e-6f, "Switching endpoints did not reverse effective motion");
    near(state(*reverse.GetPtr()).applied_impulse, 4 * dt, 1e-7f, "Switching endpoints reversed the declared impulse sign");
}

void check_friction_and_spring() {
    {
        World world;
        const auto friction = world.add(drive(HKX3_JOLT_DRIVE_FRICTION, HKX3_JOLT_DRIVE_LINEAR, 0, -2, 2));
        world.bodies().SetLinearVelocity(world.a->GetID(), Vec3(0.05f, 0, 0));
        world.step();
        near(state(*friction.GetPtr()).applied_impulse, -2 * dt, 1e-7f, "Linear friction did not oppose motion at its cap");
        world.step(15);
        near(world.a->GetLinearVelocity().GetX(), 0, 1e-6f, "Linear friction overshot rest");
    }
    {
        World world(0, Quat::sRotation(Vec3::sAxisZ(), 90 * degree));
        const auto row = world.add(drive(HKX3_JOLT_DRIVE_FRICTION, HKX3_JOLT_DRIVE_ANGULAR, 0, -3, 3));
        world.bodies().SetAngularVelocity(world.a->GetID(), Vec3(0, -1, 0));
        world.step();
        near(world.a->GetAngularVelocity().GetY(), -1 + 3 * dt / inertia, 1e-6f, "Angular friction did not use the rotated A-frame axis");
        near(state(*row.GetPtr()).applied_impulse, 3 * dt, 1e-7f, "Angular friction had wrong signed torque");
    }
    for (uint32_t coordinate : {HKX3_JOLT_DRIVE_LINEAR, HKX3_JOLT_DRIVE_ANGULAR}) {
        World world;
        auto input = drive(HKX3_JOLT_DRIVE_SPRING_DAMPER, coordinate, 0.2f, -5, 5);
        input.stiffness = 10;
        input.damping = 3;
        const auto row = world.add(input);
        if (coordinate == HKX3_JOLT_DRIVE_LINEAR)
            world.bodies().SetLinearVelocity(world.a->GetID(), Vec3(0.1f, 0, 0));
        else
            world.bodies().SetAngularVelocity(world.a->GetID(), Vec3(0.1f, 0, 0));
        world.step();
        const float effort = 10 * 0.2f - 3 * 0.1f;
        const float velocity = coordinate == HKX3_JOLT_DRIVE_LINEAR
            ? world.a->GetLinearVelocity().GetX() : world.a->GetAngularVelocity().GetX();
        near(velocity, 0.1f + effort * dt / (coordinate == HKX3_JOLT_DRIVE_LINEAR ? mass : inertia),
             1e-6f, "Spring-damper force and damping response");
        near(state(*row.GetPtr()).applied_impulse, effort * dt, 1e-7f, "Spring-damper exerted the wrong impulse");
    }
}

void check_recovery_and_stop() {
    {
        World world;
        auto input = drive(HKX3_JOLT_DRIVE_POSITION, HKX3_JOLT_DRIVE_LINEAR, 0.25f, -2000, 2000);
        input.tau = 0.1f;
        input.damping = 0.6f;
        input.proportional_recovery = 0.4f;
        input.constant_recovery = 0.15f;
        const auto motor = world.add(input);
        world.bodies().SetLinearVelocity(world.a->GetID(), Vec3(0.5f, 0, 0));
        world.step();
        const float expected = 0.4f * 0.5f + 0.25f * (0.1f / dt + 0.4f) + 0.15f;
        near(world.a->GetLinearVelocity().GetX(), expected, 1e-5f, "Position recovery did not include all authored gains");
        near(state(*motor.GetPtr()).target_velocity, expected, 1e-5f, "Position feedback reported incorrect active rate");
    }
    {
        World world;
        auto input = drive(HKX3_JOLT_DRIVE_POSITION, HKX3_JOLT_DRIVE_LINEAR, 0.2f, -100, 100);
        input.tau = 0.12f;
        world.add(input);
        world.step(120);
        near(float(world.a->GetPosition().GetX()), 0.2f, 2e-5f, "Position servo did not settle at its target");
    }
    {
        World world(0.1f);
        world.add_stop(-0.1f, 0.1f);
        const auto row = world.add(drive(HKX3_JOLT_DRIVE_POSITION, HKX3_JOLT_DRIVE_LINEAR, 0.4f, -4, 4));
        world.step(35);
        near(float(world.a->GetPosition().GetX()), 0.1f, 1e-5f, "Hard slider stop yielded under the motor");
        near(state(*row.GetPtr()).applied_impulse, 4 * dt, 1e-7f, "Beyond-stop target stopped exerting its bounded effort");
    }
}

void check_target_history() {
    World world;
    auto input = drive(HKX3_JOLT_DRIVE_VELOCITY_FROM_TARGETS, HKX3_JOLT_DRIVE_ANGULAR, 179 * degree, -150, 150);
    const auto first = world.add(input);
    input.slot = 1;
    input.axis = 1;
    input.target = 10 * degree;
    const auto second = world.add(input);
    world.step();
    near(world.a->GetAngularVelocity().Length(), 0, 0, "A lone stored target invented a derivative");

    Hkx3JoltDriveTargetV5 first_sample{};
    first_sample.target = -179 * degree;
    check(validate_drive_target(*first.GetPtr(), first_sample, 0) != nullptr, "Invalid sample interval was accepted");
    first_sample.target = -181 * degree;
    check(validate_drive_target(*first.GetPtr(), first_sample, 0.25f) != nullptr, "Unwrapped angular target was accepted");
    near(state(*first.GetPtr()).target_velocity, 0, 0, "Validation mutated target history");
    first_sample.target = -179 * degree;
    check(validate_drive_target(*first.GetPtr(), first_sample, 0.25f) == nullptr, "Valid wrapped target rejected");
    set_drive_target(*first.GetPtr(), first_sample, 0.25f);
    world.step();
    near(state(*first.GetPtr()).target_velocity, 8 * degree, 2e-6f, "Wrapped velocity used the long arc");
    near(state(*second.GetPtr()).target_velocity, 0, 0, "Changing one slot mutated another slot's target history");

    StateRecorderImpl checkpoint;
    world.physics.SaveState(checkpoint);
    Hkx3JoltDriveTargetV5 second_sample{};
    second_sample.slot = 1;
    second_sample.target = 9 * degree;
    check(validate_drive_target(*second.GetPtr(), second_sample, 0.5f) == nullptr, "Second slot target rejected");
    set_drive_target(*second.GetPtr(), second_sample, 0.5f);
    world.step(4);
    const Vec3 expected = world.a->GetAngularVelocity();
    near(state(*second.GetPtr()).target_velocity, -2 * degree, 1e-7f, "Second slot lost its own previous target");
    checkpoint.Rewind();
    check(world.physics.RestoreState(checkpoint), "Could not restore drive checkpoint");
    near(state(*second.GetPtr()).target_velocity, 0, 0, "Drive checkpoint failed to restore its pending rate");
    set_drive_target(*second.GetPtr(), second_sample, 0.5f);
    world.step(4);
    near((expected - world.a->GetAngularVelocity()).Length(), 0, 1e-7f, "Replayed drive history changed the motion");
}

void check_ragdoll_axes() {
    Hkx3JoltJointV4 joint{};
    joint.kind = HKX3_JOLT_JOINT_RAGDOLL;
    const Quat b_frame = Quat::sRotation(Vec3(1, 2, 3).Normalized(), 0.3f);
    const Quat mixed = Quat::sRotation(Vec3(-2, 5, 1).Normalized(), 0.61f)
                     * Quat::sRotation(Vec3::sAxisX(), -0.44f);
    const Vec3 error_axis = Vec3(2, 1, 3).Normalized();
    const Quat target = Quat::sRotation(error_axis, 0.31f) * mixed;
    const Vec3 axes[] = {Vec3::sAxisX(), Vec3::sAxisY(), Vec3::sAxisZ()};
    for (unsigned index = 0; index < 3; ++index) {
        World world(0, b_frame * mixed, b_frame);
        const float cap = float(index + 1);
        auto input = drive(HKX3_JOLT_DRIVE_POSITION, HKX3_JOLT_DRIVE_RAGDOLL_TWIST + index, 0, -cap, cap);
        input.flags |= HKX3_JOLT_DRIVE_QUATERNION_TARGET;
        input.slot = input.axis = index;
        store_quaternion(target, input.target_rotation_xyzw);
        const auto row = world.add(input, joint);
        world.step();
        const Vec3 wanted = (b_frame * axes[index]) * (cap * dt / inertia);
        near((world.a->GetAngularVelocity() - wanted).Length(), 0, 1e-6f, "A mixed-swing ragdoll slot drove the wrong axis");
        near(state(*row.GetPtr()).applied_impulse, cap * dt, 1e-7f, "Ragdoll slot did not retain its independent cap");
    }

    World world;
    auto input = drive(HKX3_JOLT_DRIVE_VELOCITY_FROM_TARGETS, HKX3_JOLT_DRIVE_RAGDOLL_PLANE, 0, -150, 150);
    input.flags |= HKX3_JOLT_DRIVE_QUATERNION_TARGET;
    input.slot = input.axis = 1;
    store_quaternion(Quat::sRotation(Vec3::sAxisY(), 179 * degree), input.target_rotation_xyzw);
    const auto row = world.add(input, joint);
    Hkx3JoltDriveTargetV5 sample{};
    sample.slot = 1;
    store_quaternion(Quat::sRotation(Vec3::sAxisY(), -179 * degree), sample.target_rotation_xyzw);
    check(validate_drive_target(*row.GetPtr(), sample, 0.25f) == nullptr, "Valid quaternion target delta failed");
    set_drive_target(*row.GetPtr(), sample, 0.25f);
    world.step();
    near(world.a->GetAngularVelocity().GetY(), 8 * degree, 2e-6f, "Quaternion target took the long arc through a wrap");
}

} // namespace

int main() {
    RegisterDefaultAllocator();
    Factory::sInstance = new Factory();
    RegisterTypes();
    check_caps();
    check_friction_and_spring();
    check_recovery_and_stop();
    check_target_history();
    check_ragdoll_axes();
    UnregisterTypes();
    delete Factory::sInstance;
    Factory::sInstance = nullptr;
    std::puts("Verified signed Jolt drive effort, feedback, stops, per-slot history and mixed-swing axes.");
}
