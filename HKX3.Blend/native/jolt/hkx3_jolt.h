/* SPDX-License-Identifier: GPL-3.0-only */

/** \file
 * \brief Fixed-width, metric C ABI for the private Jolt preview runtime.
 */

#ifndef HKX3_JOLT_H
#define HKX3_JOLT_H

#include <stdint.h>

#ifdef __cplusplus
extern "C" {
#define HKX3_JOLT_NOEXCEPT noexcept
#else
#define HKX3_JOLT_NOEXCEPT
#endif

#if defined(_WIN32) && defined(HKX3_JOLT_BUILD)
#define HKX3_JOLT_API __declspec(dllexport)
#elif defined(_WIN32)
#define HKX3_JOLT_API __declspec(dllimport)
#else
#define HKX3_JOLT_API __attribute__((visibility("default")))
#endif

typedef struct Hkx3JoltWorld Hkx3JoltWorld;

typedef struct Hkx3JoltWorldConfigV1 {
    float gravity[3];
    float step_seconds;
} Hkx3JoltWorldConfigV1;

typedef struct Hkx3JoltPoseV1 {
    float position[3];
    float rotation_xyzw[4];
} Hkx3JoltPoseV1;

enum {
    HKX3_JOLT_FIXED = 0,
    HKX3_JOLT_KEYFRAMED = 1,
    HKX3_JOLT_DYNAMIC = 2
};

enum {
    HKX3_JOLT_SPHERE = 0,
    HKX3_JOLT_CAPSULE = 1,
    HKX3_JOLT_BOX = 2,
    HKX3_JOLT_HULL = 3
};

/** A body-origin pose, world velocities at the COM, and body-local mass properties. */
typedef struct Hkx3JoltBodyV2 {
    uint32_t motion_type, first_leaf, leaf_count;
    float mass;
    float position[3], rotation_xyzw[4];
    float linear_velocity[3], angular_velocity[3];
    float center_of_mass[3], inertia[9];
    float friction, restitution, linear_damping, angular_damping, gravity_factor;
    float max_linear_speed, max_angular_speed;
} Hkx3JoltBodyV2;

/** Collider occurrence in body-local metres, with capsule endpoints or hull points in the leaf frame. */
typedef struct Hkx3JoltLeafV2 {
    uint32_t kind, first_vertex, vertex_count;
    float radius;
    float translation[3], rotation_xyzw[4];
    float point_a[3], point_b[3], half_extents[3];
} Hkx3JoltLeafV2;

/** Optional static box, with its origin at the center of the slab and zero convex radius. */
typedef struct Hkx3JoltGroundV2 {
    float position[3], rotation_xyzw[4], half_extents[3], friction;
} Hkx3JoltGroundV2;

/** State read directly from the Jolt body, with zero mass and inertia for nondynamic bodies. */
typedef struct Hkx3JoltBodyStateV2 {
    Hkx3JoltPoseV1 pose;
    float linear_velocity[3], angular_velocity[3], center_of_mass[3], mass, inertia[9];
} Hkx3JoltBodyStateV2;

/** One body-origin target at the end of the requested fixed steps. */
typedef struct Hkx3JoltTargetV3 {
    uint32_t body_index;
    float position[3], rotation_xyzw[4];
} Hkx3JoltTargetV3;

enum {
    HKX3_JOLT_JOINT_POINT = 0,
    HKX3_JOLT_JOINT_HINGE = 1,
    HKX3_JOLT_JOINT_SLIDER = 2,
    HKX3_JOLT_JOINT_PIVOTLESS_HINGE = 3,
    HKX3_JOLT_JOINT_RAGDOLL = 4,
    HKX3_JOLT_JOINT_PIVOTLESS_RAGDOLL = 5
};

enum {
    HKX3_JOLT_ANGLE_ALIGNED = 0,
    HKX3_JOLT_ANGLE_PERPENDICULAR = 1
};

/**
 * An enabled atom selects its authored endpoint axes by their original zero-based indices.
 * The authored tau is retained as input metadata. The stops use Jolt's solver response.
 */
typedef struct Hkx3JoltAngularLimitV4 {
    uint32_t enabled, axis_a, axis_b, reference_axis, mode;
    float minimum, maximum, tau;
} Hkx3JoltAngularLimitV4;

/**
 * Body indices identify distinct authored endpoints in order A, B. Pivots are in each body's
 * COM-local metres and endpoint rotations keep the authored axes (XYZW quaternion layout).
 * The signed hinge/twist atom is slot zero. Ragdoll cone and plane atoms are slots one and two.
 * Angles are supplied in radians and travel bounds in metres, with ordered minimum and maximum.
 */
typedef struct Hkx3JoltJointV4 {
    uint32_t kind, body_a, body_b, free_axis;
    float position_a[3], rotation_a_xyzw[4], position_b[3], rotation_b_xyzw[4];
    float slide_min, slide_max;
    Hkx3JoltAngularLimitV4 angular[3];
} Hkx3JoltJointV4;

enum {
    HKX3_JOLT_DRIVE_FRICTION = 0,
    HKX3_JOLT_DRIVE_VELOCITY = 1,
    HKX3_JOLT_DRIVE_POSITION = 2,
    HKX3_JOLT_DRIVE_SPRING_DAMPER = 3,
    HKX3_JOLT_DRIVE_VELOCITY_FROM_TARGETS = 4
};

enum {
    HKX3_JOLT_DRIVE_LINEAR = 0,
    HKX3_JOLT_DRIVE_ANGULAR = 1,
    HKX3_JOLT_DRIVE_RAGDOLL_TWIST = 2,
    HKX3_JOLT_DRIVE_RAGDOLL_PLANE = 3,
    HKX3_JOLT_DRIVE_RAGDOLL_CONE = 4
};

enum {
    HKX3_JOLT_DRIVE_ENABLED = 1,
    HKX3_JOLT_DRIVE_SWITCH_BODIES = 2,
    HKX3_JOLT_DRIVE_QUATERNION_TARGET = 4
};

/**
 * A drive occupies one constraint-owned slot by (joint index, slot). Linear coordinates use
 * metres and newtons. Angular coordinates use radians and newton-metres. For a fixed velocity
 * drive, target is a rate per second. A friction row uses a symmetric signed effort interval.
 * Use separate stable slot IDs for friction rows and authored motor slots.
 */
typedef struct Hkx3JoltDriveV5 {
    uint32_t joint_index, slot, kind, coordinate, axis, flags;
    float minimum_effort, maximum_effort, target, tau, damping, stiffness;
    float proportional_recovery, constant_recovery, target_rotation_xyzw[4];
} Hkx3JoltDriveV5;

/** Target sample for an already-enabled motor. Target interpretation comes from its drive record. */
typedef struct Hkx3JoltDriveTargetV5 {
    uint32_t joint_index, slot;
    float target, target_rotation_xyzw[4];
} Hkx3JoltDriveTargetV5;

/** Last simulated impulse in slot order, with the active target rate. */
typedef struct Hkx3JoltDriveStateV5 {
    uint32_t joint_index, slot;
    float applied_impulse, target_velocity;
} Hkx3JoltDriveStateV5;

/** Status values are 0 for success, 1 for invalid input, and 2 for runtime failure. */
enum {
    HKX3_JOLT_OK = 0,
    HKX3_JOLT_INVALID_INPUT = 1,
    HKX3_JOLT_RUNTIME_FAILURE = 2
};

HKX3_JOLT_API uint32_t hkx3_jolt_abi_version(void) HKX3_JOLT_NOEXCEPT;

/**
 * Construct ordered authored bodies and an optional ground box. Lengths use metres, mass uses kg,
 * time uses seconds, velocity uses m/s and rad/s, and rotations use XYZW. A body inertia is its
 * symmetric, centered, row-major tensor in kg m^2. It is applied to dynamic bodies. A zero speed
 * cap uses the Jolt default. Vertex count counts XYZ triplets. Non-hulls have a zero vertex count.
 * Pass (null, 0) for absent ground.
 *
 * The body pair matrix uses input body order with optional ground last. The optional leaf pair
 * matrix uses flat leaf order with a final leaf for ground. Matrix sizes count cells. Both
 * matrices must be symmetric, with permissions of 0 or 1 and a zero diagonal. Body denial also
 * denies its leaves. Every leaf belongs to exactly one body. Pass (null, 0) for the leaf matrix
 * when all leaves follow their body permission.
 *
 * Supply at most 512 bodies, 4096 leaves, 4096 joints, and 32768 drives. Pass (null, 0, 0)
 * for absent joints or drives. The caller owns the provided buffers and initializes the output
 * handle to null. Invalid input and construction failure leave the handle unchanged.
 *
 * Diagnostic buffers must be writable and disjoint from other inputs and outputs. Pass (null, 0)
 * to omit a diagnostic. A supplied diagnostic is always NUL terminated. Operations on a given
 * live handle must be serialized by its owner.
 */
HKX3_JOLT_API uint32_t hkx3_jolt_world_create_v5(const Hkx3JoltWorldConfigV1 *config,
                                               uint32_t config_size,
                                               const Hkx3JoltBodyV2 *bodies,
                                               uint32_t body_size,
                                               uint32_t body_count,
                                               const Hkx3JoltLeafV2 *leaves,
                                               uint32_t leaf_size,
                                               uint32_t leaf_count,
                                               const float *vertices_xyz,
                                               uint32_t vertex_count,
                                               const Hkx3JoltGroundV2 *ground,
                                               uint32_t ground_size,
                                               const uint8_t *body_pairs,
                                               uint32_t body_pair_count,
                                               const uint8_t *leaf_pairs,
                                               uint32_t leaf_pair_count,
                                               const Hkx3JoltJointV4 *joints,
                                               uint32_t joint_size,
                                               uint32_t joint_count,
                                               const Hkx3JoltDriveV5 *drives,
                                               uint32_t drive_size,
                                               uint32_t drive_count,
                                               Hkx3JoltWorld **world,
                                               char *error,
                                               uint32_t error_size) HKX3_JOLT_NOEXCEPT;

/** Update distinct enabled motor targets atomically. Interval is the time between authored target samples. */
HKX3_JOLT_API uint32_t hkx3_jolt_world_set_drive_targets_v5(Hkx3JoltWorld *world,
                                                          const Hkx3JoltDriveTargetV5 *targets,
                                                          uint32_t target_size,
                                                          uint32_t target_count,
                                                          float interval_seconds,
                                                          char *error,
                                                          uint32_t error_size) HKX3_JOLT_NOEXCEPT;

/** Report one state per submitted drive in input order. Disabled drives report zero impulse and rate. */
HKX3_JOLT_API uint32_t hkx3_jolt_world_read_drive_states_v5(const Hkx3JoltWorld *world,
                                                          Hkx3JoltDriveStateV5 *states,
                                                          uint32_t state_size,
                                                          uint32_t state_count,
                                                          char *error,
                                                          uint32_t error_size) HKX3_JOLT_NOEXCEPT;

/** Advance fixed steps. Worlds with keyframed bodies require the target step function. */
HKX3_JOLT_API uint32_t hkx3_jolt_world_step(Hkx3JoltWorld *world,
                                          uint32_t step_count,
                                          char *error,
                                          uint32_t error_size) HKX3_JOLT_NOEXCEPT;

/**
 * Advance a world with exactly one target per keyframed body, in any order. The body origin
 * interpolates linearly while its orientation follows the shortest arc. Jolt computes the COM
 * velocity for each substep. Pass (null, 0, 0) for targets if there are no keyframed bodies.
 * Invalid input leaves the world unchanged. A runtime failure invalidates it for further use.
 */
HKX3_JOLT_API uint32_t hkx3_jolt_world_step_targets_v3(Hkx3JoltWorld *world,
                                                     uint32_t step_count,
                                                     const Hkx3JoltTargetV3 *targets,
                                                     uint32_t target_size,
                                                     uint32_t target_count,
                                                     char *error,
                                                     uint32_t error_size) HKX3_JOLT_NOEXCEPT;

/** Write exactly one body-origin pose per input body. The optional ground is not included. */
HKX3_JOLT_API uint32_t hkx3_jolt_world_read_poses(const Hkx3JoltWorld *world,
                                                 Hkx3JoltPoseV1 *poses,
                                                 uint32_t pose_size,
                                                 uint32_t pose_count,
                                                 char *error,
                                                 uint32_t error_size) HKX3_JOLT_NOEXCEPT;

/** Write exactly one body state per input body. Failure leaves the state buffer unchanged. */
HKX3_JOLT_API uint32_t hkx3_jolt_world_read_body_states_v2(const Hkx3JoltWorld *world,
                                                          Hkx3JoltBodyStateV2 *states,
                                                          uint32_t state_size,
                                                          uint32_t state_count,
                                                          char *error,
                                                          uint32_t error_size) HKX3_JOLT_NOEXCEPT;

/** Dispose of the owned handle and clear its slot, including after a step fails. A null slot or handle is a no-op. */
HKX3_JOLT_API void hkx3_jolt_world_destroy(Hkx3JoltWorld **world) HKX3_JOLT_NOEXCEPT;

#ifdef __cplusplus
}
#endif

#undef HKX3_JOLT_NOEXCEPT
#undef HKX3_JOLT_API

#endif
