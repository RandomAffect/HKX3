/* SPDX-License-Identifier: GPL-3.0-only */

#include "hkx3_jolt.h"

#include <math.h>
#include <stdio.h>
#include <stdlib.h>
#include <string.h>

static char diagnostic[256];
static const Hkx3JoltGroundV2 ground = {{0, 0, -0.15f}, {0, 0, 0, 1}, {10, 10, 0.15f}, 0};
static const Hkx3JoltWorldConfigV1 gravity = {{0, 0, -9.81f}, 0.01f};
static const float sqrt_half = 0.70710678118654752f;

static void check(int condition, const char *expression, int line)
{
    if (!condition) {
        fprintf(stderr, "%s:%d: %s\n%s\n", __FILE__, line, expression, diagnostic);
        exit(1);
    }
}

#define CHECK(condition) check(!!(condition), #condition, __LINE__)

static void check_close(float actual, float expected, float tolerance, int line)
{
    if (!(fabsf(actual - expected) <= tolerance)) {
        fprintf(stderr, "%s:%d: expected %.8g, got %.8g (tolerance %.8g)\n", __FILE__, line,
                (double)expected, (double)actual, (double)tolerance);
        exit(1);
    }
}

#define CLOSE(actual, expected, tolerance) check_close(actual, expected, tolerance, __LINE__)

static Hkx3JoltBodyV2 body_at(float x, float y, float z, uint32_t leaf)
{
    return (Hkx3JoltBodyV2){.motion_type = HKX3_JOLT_DYNAMIC, .first_leaf = leaf, .leaf_count = 1,
                         .mass = 3.0f, .position = {x, y, z}, .rotation_xyzw = {0, 0, 0, 1},
                         .inertia = {1, 0, 0, 0, 1, 0, 0, 0, 1}, .gravity_factor = 1.0f};
}

static Hkx3JoltLeafV2 sphere(float radius)
{
    return (Hkx3JoltLeafV2){.kind = HKX3_JOLT_SPHERE, .radius = radius, .rotation_xyzw = {0, 0, 0, 1}};
}

static uint32_t create(const Hkx3JoltWorldConfigV1 *config, const Hkx3JoltBodyV2 *bodies, uint32_t body_count,
                       const Hkx3JoltLeafV2 *leaves, uint32_t leaf_count, const float *vertices, uint32_t vertex_count,
                       const Hkx3JoltGroundV2 *floor, Hkx3JoltWorld **world)
{
    enum { max_width = 5 };
    const uint32_t width = body_count + (floor != NULL);
    uint8_t pairs[max_width * max_width];
    CHECK(width <= max_width);
    for (uint32_t row = 0; row < width; row++) {
        for (uint32_t column = 0; column < width; column++) {
            pairs[row * width + column] = row != column;
        }
    }
    return hkx3_jolt_world_create_v5(config, sizeof(*config), bodies, sizeof(*bodies), body_count,
                                    leaves, sizeof(*leaves), leaf_count, vertices, vertex_count,
                                    floor, floor ? sizeof(*floor) : 0, pairs, width * width, NULL, 0,
                                    NULL, 0, 0, NULL, 0, 0, world, diagnostic, sizeof(diagnostic));
}

static void step(Hkx3JoltWorld *world, uint32_t count)
{
    CHECK(hkx3_jolt_world_step(world, count, diagnostic, sizeof(diagnostic)) == HKX3_JOLT_OK);
}

static void read_states(Hkx3JoltWorld *world, Hkx3JoltBodyStateV2 *states, uint32_t count)
{
    CHECK(hkx3_jolt_world_read_body_states_v2(world, states, sizeof(*states), count,
                                            diagnostic, sizeof(diagnostic)) == HKX3_JOLT_OK);
}

static void verify_body_state(void)
{
    const Hkx3JoltLeafV2 leaves[] = {sphere(0.2f), sphere(0.2f), sphere(0.2f)};
    Hkx3JoltBodyV2 bodies[] = {body_at(0, 0, 2, 0), body_at(3, 0, 1, 1), body_at(-3, 0, 3, 2)};
    const float tensor[] = {0.0025f, 0.0005f, 0, 0.0005f, 0.0025f, 0, 0, 0, 0.004f};
    memcpy(bodies[0].inertia, tensor, sizeof(tensor));
    bodies[0].mass = 7.0f;
    bodies[0].gravity_factor = 0.5f;
    bodies[0].angular_velocity[2] = 1.0f;
    bodies[0].center_of_mass[0] = 0.2f;
    bodies[1].motion_type = HKX3_JOLT_FIXED;
    bodies[1].linear_velocity[0] = 1.0f;
    bodies[2].motion_type = HKX3_JOLT_KEYFRAMED;
    bodies[2].linear_velocity[1] = 0.3f;
    Hkx3JoltWorld *world = NULL;
    Hkx3JoltBodyStateV2 states[3];
    CHECK(create(&gravity, bodies, 3, leaves, 3, NULL, 0, NULL, &world) == HKX3_JOLT_OK);
    memset(states, 0x5a, sizeof(states));
    CHECK(hkx3_jolt_world_read_body_states_v2(world, states, sizeof(*states), 2,
                                            diagnostic, sizeof(diagnostic)) == HKX3_JOLT_INVALID_INPUT);
    for (size_t index = 0; index < sizeof(states); index++) {
        CHECK(((const unsigned char *)states)[index] == 0x5a);
    }
    read_states(world, states, 3);
    CLOSE(states[0].mass, 7.0f, 1e-6f);
    CLOSE(states[0].center_of_mass[0], 0.2f, 1e-6f);
    CLOSE(states[0].pose.position[0], 0.0f, 1e-6f);
    for (int lane = 0; lane < 9; lane++) {
        CLOSE(states[0].inertia[lane], tensor[lane], 1e-8f);
    }
    CHECK(states[1].mass == 0 && states[2].mass == 0);
    CHECK(states[1].linear_velocity[0] == 0 && states[2].linear_velocity[1] == 0.3f);

    const Hkx3JoltTargetV3 target = {2, {-3, 0.075f, 3}, {0, 0, 0, 1}};
    CHECK(hkx3_jolt_world_step_targets_v3(world, 25, &target, sizeof(target), 1,
                                         diagnostic, sizeof(diagnostic)) == HKX3_JOLT_OK);
    read_states(world, states, 3);
    // The offset COM remains at the same horizontal point while the origin rotates around it.
    CLOSE(states[0].pose.position[0], 0.2f - 0.2f * cosf(0.25f), 0.0002f);
    CLOSE(states[0].pose.position[1], -0.2f * sinf(0.25f), 0.0002f);
    CLOSE(states[0].pose.position[2], 2.0f + 0.5f * gravity.gravity[2] * 0.0001f * 25 * 26 / 2, 2e-5f);
    CLOSE(states[1].pose.position[0], 3.0f, 1e-6f);
    CLOSE(states[1].pose.position[2], 1.0f, 1e-6f);
    CLOSE(states[2].pose.position[1], 0.075f, 1e-5f);
    CLOSE(states[2].pose.position[2], 3.0f, 1e-6f);
    hkx3_jolt_world_destroy(&world);
}

static void verify_authored_mass_contact(void)
{
    const Hkx3JoltWorldConfigV1 no_gravity = {{0, 0, 0}, 0.01f};
    const Hkx3JoltLeafV2 leaves[] = {sphere(0.125f), sphere(0.125f)};
    Hkx3JoltBodyV2 bodies[] = {body_at(-0.25f, 0, 0, 0), body_at(0.25f, 0, 0, 1)};
    bodies[0].mass = 2;
    bodies[1].mass = 6;
    bodies[0].linear_velocity[0] = 1;
    bodies[1].linear_velocity[0] = -1;
    Hkx3JoltWorld *world = NULL;
    Hkx3JoltBodyStateV2 states[2];
    CHECK(create(&no_gravity, bodies, 2, leaves, 2, NULL, 0, NULL, &world) == HKX3_JOLT_OK);
    step(world, 50);
    read_states(world, states, 2);
    const float inelastic_velocity = (2.0f - 6.0f) / (2.0f + 6.0f);
    CLOSE(states[0].linear_velocity[0], inelastic_velocity, 0.01f);
    CLOSE(states[1].linear_velocity[0], inelastic_velocity, 0.01f);
    hkx3_jolt_world_destroy(&world);
}

static void verify_motion_coefficients(void)
{
    const Hkx3JoltWorldConfigV1 no_gravity = {{0, 0, 0}, 0.01f};
    const Hkx3JoltLeafV2 leaf = sphere(0.2f);
    Hkx3JoltBodyV2 body = body_at(0, 0, 0, 0);
    body.linear_velocity[0] = 2.0f;
    body.angular_velocity[2] = 2.0f;
    body.max_linear_speed = 0.4f;
    body.max_angular_speed = 0.8f;
    body.linear_damping = 0.5f;
    body.angular_damping = 1.5f;
    Hkx3JoltWorld *world = NULL;
    Hkx3JoltBodyStateV2 state;
    CHECK(create(&no_gravity, &body, 1, &leaf, 1, NULL, 0, NULL, &world) == HKX3_JOLT_OK);
    read_states(world, &state, 1);
    CLOSE(state.linear_velocity[0], 2.0f, 1e-6f);
    CLOSE(state.angular_velocity[2], 2.0f, 1e-6f);
    step(world, 1);
    read_states(world, &state, 1);
    CLOSE(state.linear_velocity[0], 0.4f, 1e-5f);
    CLOSE(state.angular_velocity[2], 0.8f, 1e-5f);
    step(world, 20);
    read_states(world, &state, 1);
    CLOSE(state.linear_velocity[0], 0.4f * powf(0.995f, 20), 2e-6f);
    CLOSE(state.angular_velocity[2], 0.8f * powf(0.985f, 20), 2e-6f);
    hkx3_jolt_world_destroy(&world);
}

static void verify_primitives_and_ground(void)
{
    Hkx3JoltLeafV2 leaves[] = {sphere(0.22f), sphere(0.19f), sphere(0.12f), sphere(0)};
    leaves[0].translation[2] = 0.07f;
    leaves[1].kind = HKX3_JOLT_CAPSULE;
    leaves[1].point_a[2] = leaves[1].point_b[2] = 0.05f;
    leaves[2].kind = HKX3_JOLT_CAPSULE;
    leaves[2].point_a[0] = -0.3f;
    leaves[2].point_b[0] = 0.3f;
    leaves[2].translation[2] = 0.05f;
    leaves[2].rotation_xyzw[1] = leaves[2].rotation_xyzw[3] = sqrt_half;
    leaves[3].kind = HKX3_JOLT_BOX;
    leaves[3].half_extents[0] = 0.20f;
    leaves[3].half_extents[1] = 0.25f;
    leaves[3].half_extents[2] = 0.15f;
    leaves[3].rotation_xyzw[1] = leaves[3].rotation_xyzw[3] = sqrt_half;
    Hkx3JoltBodyV2 bodies[] = {body_at(-3, 0, 2, 0), body_at(-1, 0, 2, 1),
                             body_at(1, 0, 2, 2), body_at(3, 0, 2, 3)};
    Hkx3JoltWorld *world = NULL;
    Hkx3JoltBodyStateV2 states[4];
    for (int index = 0; index < 4; index++) {
        bodies[index].restitution = 1.0f;
    }
    CHECK(create(&gravity, bodies, 4, leaves, 4, NULL, 0, &ground, &world) == HKX3_JOLT_OK);
    step(world, 75);
    read_states(world, states, 4);
    CLOSE(states[0].pose.position[2], 0.22f - 0.07f, 0.024f);
    CLOSE(states[1].pose.position[2], 0.19f - 0.05f, 0.024f);
    CLOSE(states[2].pose.position[2], 0.30f + 0.12f - 0.05f, 0.024f);
    CLOSE(states[3].pose.position[2], 0.20f, 0.024f);
    for (int index = 0; index < 4; index++) {
        CLOSE(states[index].linear_velocity[2], 0.0f, 0.001f);
    }
    Hkx3JoltPoseV1 poses[4];
    CHECK(hkx3_jolt_world_read_poses(world, poses, sizeof(*poses), 4, NULL, 0) == HKX3_JOLT_OK);
    for (int index = 0; index < 4; index++) {
        CHECK(memcmp(&poses[index], &states[index].pose, sizeof(*poses)) == 0);
    }
    hkx3_jolt_world_destroy(&world);
}

static float short_capsule_floor_clearance(const Hkx3JoltBodyStateV2 *state, float half_length, float radius)
{
    const float *q = state->pose.rotation_xyzw;
    const float axis_z = 2 * (q[1] * q[2] + q[0] * q[3]);
    return state->pose.position[2] - half_length * fabsf(axis_z) - radius;
}

static void verify_short_capsule_end_contact(void)
{
    const float radius = 0.12269f;
    const float half_length = 0.00572f;
    Hkx3JoltLeafV2 leaf = sphere(radius);
    leaf.kind = HKX3_JOLT_CAPSULE;
    leaf.point_a[1] = -half_length;
    leaf.point_b[1] = half_length;

    // A 60-degree tilt makes contact on the hemisphere. The cylinder flank lies
    // 61 mm above that point, so a flank-only manifold misses most of the overlap.
    const float cos_half_angle = 0.8660254037844386f;
    Hkx3JoltBodyV2 body = body_at(0, 0, radius + half_length * cos_half_angle - 0.07f, 0);
    body.rotation_xyzw[0] = 0.5f;
    body.rotation_xyzw[3] = cos_half_angle;
    Hkx3JoltBodyStateV2 state;
    Hkx3JoltWorld *world = NULL;
    CHECK(create(&gravity, &body, 1, &leaf, 1, NULL, 0, &ground, &world) == HKX3_JOLT_OK);
    read_states(world, &state, 1);
    CLOSE(short_capsule_floor_clearance(&state, half_length, radius), -0.07f, 1e-6f);
    step(world, 24);
    read_states(world, &state, 1);
    CHECK(short_capsule_floor_clearance(&state, half_length, radius) > -0.025f);
    hkx3_jolt_world_destroy(&world);
}

static const float cube_vertices[] = {
    -0.22f, -0.23f, -0.19f, -0.22f, -0.23f, 0.19f, -0.22f, 0.23f, -0.19f, -0.22f, 0.23f, 0.19f,
    0.22f, -0.23f, -0.19f, 0.22f, -0.23f, 0.19f, 0.22f, 0.23f, -0.19f, 0.22f, 0.23f, 0.19f,
};

static void verify_compound_contact(void)
{
    Hkx3JoltLeafV2 leaves[] = {sphere(0), sphere(0), sphere(0.10f), sphere(0.10f), sphere(0.10f)};
    leaves[0].kind = HKX3_JOLT_BOX;
    leaves[0].half_extents[0] = 0.23f;
    leaves[0].half_extents[1] = 0.24f;
    leaves[0].half_extents[2] = 0.16f;
    leaves[0].translation[0] = 0.7f;
    leaves[0].rotation_xyzw[0] = leaves[0].rotation_xyzw[3] = sqrt_half;
    leaves[1].kind = HKX3_JOLT_HULL;
    leaves[1].vertex_count = 8;
    leaves[1].translation[0] = -0.7f;
    Hkx3JoltBodyV2 bodies[] = {body_at(2, 0, 1, 0), body_at(2, 0.7f, 2, 2),
                             body_at(2, -0.7f, 2, 3), body_at(2, 0, 2, 4)};
    bodies[0].motion_type = HKX3_JOLT_FIXED;
    bodies[0].leaf_count = 2;
    bodies[0].rotation_xyzw[2] = bodies[0].rotation_xyzw[3] = sqrt_half;
    bodies[0].center_of_mass[0] = 0.06f;
    bodies[0].center_of_mass[1] = 0.07f;
    bodies[0].center_of_mass[2] = 0.02f;
    Hkx3JoltWorld *world = NULL;
    Hkx3JoltBodyStateV2 states[4];
    CHECK(create(&gravity, bodies, 4, leaves, 5, cube_vertices, 8, &ground, &world) == HKX3_JOLT_OK);
    step(world, 150);
    read_states(world, states, 4);
    CLOSE(states[0].center_of_mass[1], 0.07f, 1e-6f);
    CLOSE(states[1].pose.position[2], 1.0f + 0.24f + 0.10f, 0.024f);
    CLOSE(states[2].pose.position[2], 1.0f + 0.19f + 0.10f, 0.024f);
    CLOSE(states[3].pose.position[2], 0.10f, 0.024f);
    hkx3_jolt_world_destroy(&world);
}

static void verify_off_center_inertia_response(void)
{
    const Hkx3JoltWorldConfigV1 no_gravity = {{0, 0, 0}, 1.0f / 240.0f};
    Hkx3JoltLeafV2 leaves[] = {sphere(0.2f), sphere(0.2f)};
    leaves[0].translation[0] = leaves[1].translation[0] = 0.3f;
    Hkx3JoltBodyV2 bodies[] = {body_at(-2, 0, 0.2f, 0), body_at(2, 0, 0.2f, 1)};
    const float angle = 0.7853981633974483f;
    for (int index = 0; index < 2; index++) {
        bodies[index].mass = 5.0f;
        bodies[index].linear_velocity[2] = -1.0f;
        bodies[index].inertia[0] = 0.10f;
        bodies[index].inertia[4] = 0.20f;
        bodies[index].inertia[8] = 0.25f;
    }
    bodies[1].rotation_xyzw[2] = sinf(angle * 0.5f);
    bodies[1].rotation_xyzw[3] = cosf(angle * 0.5f);
    Hkx3JoltWorld *world = NULL;
    Hkx3JoltBodyStateV2 states[2];
    CHECK(create(&no_gravity, bodies, 2, leaves, 2, NULL, 0, &ground, &world) == HKX3_JOLT_OK);
    step(world, 1);
    read_states(world, states, 2);
    for (int index = 0; index < 2; index++) {
        const float normal_impulse = 5.0f * (states[index].linear_velocity[2] - (-1.0f));
        CHECK(normal_impulse > 0.2f);
        CLOSE(states[index].linear_velocity[0], 0, 1e-6f);
        CLOSE(states[index].linear_velocity[1], 0, 1e-6f);
        // Delta omega = I_world^-1 (r cross J). Local r has X = .3 and J acts along +Z,
        // so the angular change is along the body's -Y principal axis, rotated into world space.
        const float local_omega_y = -0.3f * normal_impulse / 0.20f;
        const float world_angle = index == 0 ? 0 : angle;
        CLOSE(states[index].angular_velocity[0], -sinf(world_angle) * local_omega_y, 2e-4f);
        CLOSE(states[index].angular_velocity[1], cosf(world_angle) * local_omega_y, 2e-4f);
        CLOSE(states[index].angular_velocity[2], 0, 2e-4f);
    }
    hkx3_jolt_world_destroy(&world);
}

static void verify_rejections(void)
{
    Hkx3JoltBodyV2 body = body_at(0, 0, 0, 0);
    Hkx3JoltLeafV2 leaves[] = {sphere(0.2f), sphere(0.1f)};
    Hkx3JoltWorld *world = NULL;
    body.leaf_count = 2;
    body.inertia[8] = 10;
    CHECK(create(&gravity, &body, 1, leaves, 2, NULL, 0, NULL, &world) == HKX3_JOLT_INVALID_INPUT);
    CHECK(strstr(diagnostic, "Body 0: invalid mass or centered inertia tensor") != NULL);
    body.inertia[8] = 1;
    leaves[1].kind = HKX3_JOLT_BOX;
    leaves[1].half_extents[0] = leaves[1].half_extents[1] = leaves[1].half_extents[2] = 0.2f;
    CHECK(create(&gravity, &body, 1, leaves, 2, NULL, 0, NULL, &world) == HKX3_JOLT_INVALID_INPUT);
    CHECK(strstr(diagnostic, "Body 0 leaf 1: nonzero rounded box") != NULL);
    leaves[1].kind = HKX3_JOLT_HULL;
    leaves[1].vertex_count = 8;
    CHECK(create(&gravity, &body, 1, leaves, 2, cube_vertices, 8, NULL, &world) == HKX3_JOLT_INVALID_INPUT);
    CHECK(strstr(diagnostic, "Body 0 leaf 1: nonzero hull") != NULL);
    leaves[1].radius = 0;
    const float coplanar[] = {0, 0, 0, 1, 0, 0, 0, 1, 0, 1, 1, 0};
    leaves[1].vertex_count = 4;
    CHECK(create(&gravity, &body, 1, leaves, 2, coplanar, 4, NULL, &world) == HKX3_JOLT_INVALID_INPUT);
    CHECK(strstr(diagnostic, "Body 0 leaf 1:") != NULL);
    CHECK(world == NULL);
    hkx3_jolt_world_destroy(&world);
}

static uint32_t create_filtered(const Hkx3JoltWorldConfigV1 *config, const Hkx3JoltBodyV2 *bodies,
                                uint32_t body_count, const Hkx3JoltLeafV2 *leaves, uint32_t leaf_count,
                                const Hkx3JoltGroundV2 *floor, const uint8_t *body_pairs,
                                const uint8_t *leaf_pairs, Hkx3JoltWorld **world)
{
    const uint32_t body_width = body_count + (floor != NULL);
    const uint32_t leaf_width = leaf_count + (floor != NULL);
    return hkx3_jolt_world_create_v5(config, sizeof(*config), bodies, sizeof(*bodies), body_count,
                                    leaves, sizeof(*leaves), leaf_count, NULL, 0,
                                    floor, floor ? sizeof(*floor) : 0, body_pairs, body_width * body_width,
                                    leaf_pairs, leaf_pairs ? leaf_width * leaf_width : 0, NULL, 0, 0, NULL, 0, 0, world,
                                    diagnostic, sizeof(diagnostic));
}

static uint32_t step_targets(Hkx3JoltWorld *world, uint32_t count, const Hkx3JoltTargetV3 *targets, uint32_t target_count)
{
    return hkx3_jolt_world_step_targets_v3(world, count, targets, targets ? sizeof(*targets) : 0,
                                          target_count, diagnostic, sizeof(diagnostic));
}

static void allow_pair(uint8_t *matrix, uint32_t width, uint32_t first, uint32_t second)
{
    matrix[first * width + second] = matrix[second * width + first] = 1;
}

static void verify_ground_and_denied_body_contacts(void)
{
    enum { count = 25, width = count + 1 };
    uint8_t pairs[width * width] = {0};
    uint8_t leaf_pairs[width * width] = {0};
    Hkx3JoltBodyV2 bodies[count];
    Hkx3JoltLeafV2 leaves[count];
    Hkx3JoltGroundV2 rough_floor = ground;
    rough_floor.friction = 1;
    for (int index = 0; index < count; index++) {
        bodies[index] = body_at((float)index - 12.0f, 0, 1, index);
        leaves[index] = sphere(0.2f);
    }
    bodies[0].position[0] = -9.5f;
    bodies[24].position[0] = 9.5f;
    bodies[0].linear_velocity[1] = bodies[24].linear_velocity[1] = 0.8f;
    bodies[0].restitution = bodies[24].restitution = 1.0f;
    bodies[24].friction = 1.0f;
    bodies[24].inertia[0] = bodies[24].inertia[4] = bodies[24].inertia[8] = 0.048f;
    bodies[2].position[0] = bodies[3].position[0] - 0.10f;
    allow_pair(pairs, width, 0, count);
    allow_pair(pairs, width, 24, count);
    allow_pair(leaf_pairs, width, 0, count);
    allow_pair(leaf_pairs, width, 24, count);
    // Leaf permission alone cannot restore a body pair denied by an authored filter.
    allow_pair(leaf_pairs, width, 1, count);
    allow_pair(leaf_pairs, width, 2, 3);
    Hkx3JoltWorld *world = NULL;
    Hkx3JoltBodyStateV2 states[count];
    CHECK(create_filtered(&gravity, bodies, count, leaves, count, &rough_floor, pairs, leaf_pairs, &world) == HKX3_JOLT_OK);
    CHECK(step_targets(world, 57, NULL, 0) == HKX3_JOLT_OK);
    read_states(world, states, count);
    CLOSE(states[0].pose.position[2], 0.2f, 0.024f);
    CLOSE(states[0].linear_velocity[2], 0, 0.001f);
    CLOSE(states[0].linear_velocity[1], 0.8f, 1e-5f);
    CLOSE(states[24].pose.position[2], 0.2f, 0.024f);
    CHECK(states[24].linear_velocity[1] < 0.7f);
    CHECK(states[1].pose.position[2] < -0.5f);
    CLOSE(states[2].pose.position[0], bodies[2].position[0], 1e-6f);
    CLOSE(states[3].pose.position[0], bodies[3].position[0], 1e-6f);
    CLOSE(states[2].linear_velocity[0], 0, 1e-6f);
    CLOSE(states[3].linear_velocity[0], 0, 1e-6f);
    hkx3_jolt_world_destroy(&world);
}

static void verify_occurrence_contacts(void)
{
    // The same immutable geometry is used for two shoulders, with different permissions.
    Hkx3JoltLeafV2 leaves[] = {sphere(0.30f), sphere(0.30f), sphere(0.2f), sphere(0.2f)};
    leaves[0].translation[0] = -0.8f;
    leaves[1].translation[0] = 0.8f;
    leaves[2].translation[0] = leaves[3].translation[0] = 0.03f;
    Hkx3JoltBodyV2 bodies[] = {body_at(-0.83f, 0, 2, 2), body_at(0, 0, 1, 0), body_at(0.77f, 0, 2, 3)};
    bodies[1].motion_type = HKX3_JOLT_FIXED;
    bodies[1].leaf_count = 2;
    bodies[1].center_of_mass[0] = 0.07f;
    bodies[1].center_of_mass[2] = 0.04f;
    bodies[0].center_of_mass[0] = bodies[2].center_of_mass[0] = 0.03f;
    uint8_t body_pairs[16] = {0}, leaf_pairs[25] = {0};
    allow_pair(body_pairs, 4, 1, 0);
    allow_pair(body_pairs, 4, 1, 2);
    allow_pair(body_pairs, 4, 0, 3);
    allow_pair(body_pairs, 4, 2, 3);
    allow_pair(leaf_pairs, 5, 1, 3);
    allow_pair(leaf_pairs, 5, 2, 4);
    allow_pair(leaf_pairs, 5, 3, 4);
    Hkx3JoltWorld *world = NULL;
    Hkx3JoltBodyStateV2 states[3];
    CHECK(create_filtered(&gravity, bodies, 3, leaves, 4, &ground, body_pairs, leaf_pairs, &world) == HKX3_JOLT_OK);
    CHECK(step_targets(world, 100, NULL, 0) == HKX3_JOLT_OK);
    read_states(world, states, 3);
    CLOSE(states[0].pose.position[2], 0.2f, 0.024f);
    CLOSE(states[1].pose.position[2], 1.0f, 1e-6f);
    CLOSE(states[2].pose.position[2], 1.5f, 0.024f);
    hkx3_jolt_world_destroy(&world);
}

static void verify_invalid_matrix(void)
{
    Hkx3JoltWorld *world = NULL;
    Hkx3JoltBodyV2 bodies[] = {body_at(0, 0, 1, 0), body_at(1, 0, 1, 1)};
    const Hkx3JoltLeafV2 leaves[] = {sphere(0.2f), sphere(0.2f)};
    const uint8_t bad_pair[] = {0, 0, 1, 0};
    const uint8_t pairs[] = {0, 1, 1, 0};
    CHECK(create_filtered(&gravity, bodies, 2, leaves, 2, NULL, bad_pair, NULL, &world) == HKX3_JOLT_INVALID_INPUT);
    CHECK(strstr(diagnostic, "body pair matrix") != NULL);
    CHECK(create_filtered(&gravity, bodies, 2, leaves, 2, NULL, pairs, bad_pair, &world) == HKX3_JOLT_INVALID_INPUT);
    CHECK(strstr(diagnostic, "leaf pair matrix") != NULL);
    bodies[1].first_leaf = 0;
    CHECK(create_filtered(&gravity, bodies, 2, leaves, 2, NULL, pairs, NULL, &world) == HKX3_JOLT_INVALID_INPUT);
    CHECK(strstr(diagnostic, "Body 1 leaf 0:") != NULL);
    CHECK(world == NULL);
}

static Hkx3JoltTargetV3 animated_target(float fraction)
{
    const float half_angle = fraction * 0.7853981633974483f;
    return (Hkx3JoltTargetV3){0, {fraction, 2 * fraction, 3}, {0, 0, sinf(half_angle), cosf(half_angle)}};
}

static void verify_keyframed_pose(void)
{
    Hkx3JoltBodyV2 bodies[] = {body_at(0, 0, 3, 0), body_at(-4, 0, 1, 1)};
    const Hkx3JoltLeafV2 leaves[] = {sphere(0.2f), sphere(0.2f)};
    const uint8_t pairs[4] = {0};
    bodies[0].motion_type = bodies[1].motion_type = HKX3_JOLT_KEYFRAMED;
    bodies[0].center_of_mass[0] = 0.4f;
    bodies[1].linear_velocity[0] = 1.0f;
    Hkx3JoltTargetV3 targets[] = {{1, {-4, 0, 1}, {0, 0, 0, 1}}, animated_target(1)};
    Hkx3JoltWorld *world = NULL, *replay = NULL;
    Hkx3JoltBodyStateV2 states[2], before[2], replay_states[2];
    CHECK(create_filtered(&gravity, bodies, 2, leaves, 2, NULL, pairs, NULL, &world) == HKX3_JOLT_OK);
    read_states(world, before, 2);
    CHECK(hkx3_jolt_world_step(world, 1, diagnostic, sizeof(diagnostic)) == HKX3_JOLT_INVALID_INPUT);
    CHECK(step_targets(world, 1, targets, 1) == HKX3_JOLT_INVALID_INPUT);
    targets[1].body_index = 1;
    CHECK(step_targets(world, 1, targets, 2) == HKX3_JOLT_INVALID_INPUT);
    targets[1].body_index = 0;
    read_states(world, states, 2);
    CHECK(memcmp(before, states, sizeof(states)) == 0);
    CHECK(step_targets(world, 4, targets, 2) == HKX3_JOLT_OK);
    read_states(world, states, 2);
    CLOSE(states[0].pose.position[0], 1.0f, 1e-5f);
    CLOSE(states[0].pose.position[1], 2.0f, 1e-5f);
    CLOSE(states[0].pose.position[2], 3.0f, 1e-5f);
    CLOSE(states[0].pose.rotation_xyzw[2], sqrt_half, 1e-5f);
    CLOSE(states[0].pose.rotation_xyzw[3], sqrt_half, 1e-5f);
    const float previous_angle = 1.5707963267948966f * 0.75f;
    // Jolt's linear velocity at the COM is the chord linking the last two target COM positions.
    CLOSE(states[0].linear_velocity[0], (1.0f - (0.75f + 0.4f * cosf(previous_angle))) / 0.01f, 0.0005f);
    CLOSE(states[0].linear_velocity[1], (2.4f - (1.5f + 0.4f * sinf(previous_angle))) / 0.01f, 0.0005f);
    CLOSE(states[0].angular_velocity[2], 1.5707963267948966f / 0.04f, 0.0005f);
    CLOSE(states[1].pose.position[0], -4.0f, 1e-6f);
    CLOSE(states[1].linear_velocity[0], 0, 1e-6f);

    CHECK(create_filtered(&gravity, bodies, 2, leaves, 2, NULL, pairs, NULL, &replay) == HKX3_JOLT_OK);
    for (int index = 1; index <= 4; index++) {
        targets[1] = animated_target((float)index / 4);
        CHECK(step_targets(replay, 1, targets, 2) == HKX3_JOLT_OK);
    }
    read_states(replay, replay_states, 2);
    for (int lane = 0; lane < 3; lane++) {
        CLOSE(replay_states[0].pose.position[lane], states[0].pose.position[lane], 1e-5f);
        CLOSE(replay_states[0].linear_velocity[lane], states[0].linear_velocity[lane], 0.0005f);
    }
    for (int lane = 0; lane < 4; lane++) {
        CLOSE(replay_states[0].pose.rotation_xyzw[lane], states[0].pose.rotation_xyzw[lane], 1e-5f);
    }
    hkx3_jolt_world_destroy(&replay);
    hkx3_jolt_world_destroy(&world);
}

static void verify_kinematic_contacts(void)
{
    const Hkx3JoltWorldConfigV1 no_gravity = {{0, 0, 0}, 0.01f};
    Hkx3JoltBodyV2 bodies[] = {body_at(-0.5f, 0, 0, 0), body_at(0, 0, 0, 1)};
    const Hkx3JoltLeafV2 leaves[] = {sphere(0.2f), sphere(0.2f)};
    const Hkx3JoltTargetV3 target = {0, {0.1f, 0, 0}, {0, 0, 0, 1}};
    bodies[0].motion_type = HKX3_JOLT_KEYFRAMED;
    for (uint8_t permission = 0; permission < 2; permission++) {
        const uint8_t pairs[] = {0, permission, permission, 0};
        Hkx3JoltWorld *world = NULL;
        Hkx3JoltBodyStateV2 states[2];
        CHECK(create_filtered(&no_gravity, bodies, 2, leaves, 2, NULL, pairs, NULL, &world) == HKX3_JOLT_OK);
        const Hkx3JoltTargetV3 hold = {0, {-0.5f, 0, 0}, {0, 0, 0, 1}};
        CHECK(step_targets(world, 100, &hold, 1) == HKX3_JOLT_OK);
        CHECK(step_targets(world, 20, &target, 1) == HKX3_JOLT_OK);
        read_states(world, states, 2);
        CLOSE(states[0].pose.position[0], 0.1f, 1e-5f);
        if (permission) {
            CHECK(states[1].pose.position[0] > 0.3f);
            CHECK(states[1].linear_velocity[0] > 2.0f);
        }
        else {
            CLOSE(states[1].pose.position[0], 0, 1e-6f);
            CLOSE(states[1].linear_velocity[0], 0, 1e-6f);
        }
        hkx3_jolt_world_destroy(&world);
    }
}

static uint32_t create_joint_world(const Hkx3JoltBodyV2 *bodies, const Hkx3JoltJointV4 *joint,
                                   uint8_t contact, Hkx3JoltWorld **world)
{
    const Hkx3JoltWorldConfigV1 no_gravity = {{0, 0, 0}, 0.005f};
    const Hkx3JoltLeafV2 leaves[] = {sphere(0.1f), sphere(0.1f)};
    const uint8_t pairs[4] = {0, contact, contact, 0};
    return hkx3_jolt_world_create_v5(&no_gravity, sizeof(no_gravity), bodies, sizeof(*bodies), 2,
                                    leaves, sizeof(*leaves), 2, NULL, 0, NULL, 0, pairs, sizeof(pairs),
                                    NULL, 0, joint, sizeof(*joint), 1, NULL, 0, 0,
                                    world, diagnostic, sizeof(diagnostic));
}

static void set_z_rotation(float (*quaternion)[4], float angle)
{
    (*quaternion)[0] = (*quaternion)[1] = 0;
    (*quaternion)[2] = sinf(angle * 0.5f);
    (*quaternion)[3] = cosf(angle * 0.5f);
}

static float z_rotation(const float quaternion[4])
{
    return 2.0f * atan2f(quaternion[2], quaternion[3]);
}

static void world_pivot(const Hkx3JoltBodyStateV2 *state, const float local_com_frame[3], float result[3])
{
    const float *q = state->pose.rotation_xyzw;
    const float x = state->center_of_mass[0] + local_com_frame[0];
    const float y = state->center_of_mass[1] + local_com_frame[1];
    const float z = state->center_of_mass[2] + local_com_frame[2];
    const float tx = 2 * (q[1] * z - q[2] * y);
    const float ty = 2 * (q[2] * x - q[0] * z);
    const float tz = 2 * (q[0] * y - q[1] * x);
    result[0] = state->pose.position[0] + x + q[3] * tx + q[1] * tz - q[2] * ty;
    result[1] = state->pose.position[1] + y + q[3] * ty + q[2] * tx - q[0] * tz;
    result[2] = state->pose.position[2] + z + q[3] * tz + q[0] * ty - q[1] * tx;
}

static void verify_point_joint(void)
{
    Hkx3JoltBodyV2 bodies[] = {body_at(0.25f, -0.3f, 0.93f, 0), body_at(0.4f, -0.3f, 1, 1)};
    bodies[1].motion_type = HKX3_JOLT_FIXED;
    bodies[0].center_of_mass[0] = 0.1f;
    bodies[0].center_of_mass[1] = 0.2f;
    bodies[1].center_of_mass[0] = 0.1f;
    bodies[0].angular_velocity[2] = 3.0f;
    set_z_rotation(&bodies[1].rotation_xyzw, 1.57079632679f);
    Hkx3JoltJointV4 joint = {.kind = HKX3_JOLT_JOINT_POINT, .body_a = 0, .body_b = 1,
                             .position_a = {-0.1f, -0.2f, 0.1f}, .position_b = {-0.1f, 0.2f, 0}};
    Hkx3JoltWorld *world = NULL;
    Hkx3JoltBodyStateV2 states[2];
    joint.body_b = 0;
    CHECK(create_joint_world(bodies, &joint, 0, &world) == HKX3_JOLT_INVALID_INPUT);
    CHECK(strstr(diagnostic, "Joint 0:") != NULL && world == NULL);
    joint.body_b = 1;
    joint.kind = UINT32_MAX;
    CHECK(create_joint_world(bodies, &joint, 0, &world) == HKX3_JOLT_INVALID_INPUT);
    CHECK(strstr(diagnostic, "unsupported active joint kind") != NULL && world == NULL);
    joint.kind = HKX3_JOLT_JOINT_POINT;
    CHECK(create_joint_world(bodies, &joint, 0, &world) == HKX3_JOLT_OK);
    step(world, 80);
    read_states(world, states, 2);
    float a[3], b[3];
    world_pivot(&states[0], joint.position_a, a);
    world_pivot(&states[1], joint.position_b, b);
    for (int lane = 0; lane < 3; lane++) {
        CLOSE(a[lane], b[lane], 0.0015f);
    }
    CHECK(fabsf(states[0].pose.rotation_xyzw[2]) > 0.03f);
    hkx3_jolt_world_destroy(&world);
}

static void verify_joint_contact_policy(void)
{
    Hkx3JoltBodyV2 bodies[] = {body_at(0.125f, 0.05f, 0, 0), body_at(0, 0, 0, 1)};
    bodies[1].motion_type = HKX3_JOLT_FIXED;
    bodies[0].inertia[0] = bodies[0].inertia[4] = bodies[0].inertia[8] = 0.012f;
    const Hkx3JoltJointV4 joint = {.kind = HKX3_JOLT_JOINT_POINT, .body_a = 0, .body_b = 1,
                                   .position_a = {0.025f, -0.05f, 0}, .position_b = {0.15f, 0, 0}};
    for (uint8_t permission = 0; permission < 2; permission++) {
        Hkx3JoltWorld *world = NULL;
        Hkx3JoltBodyStateV2 states[2];
        CHECK(create_joint_world(bodies, &joint, permission, &world) == HKX3_JOLT_OK);
        step(world, 200);
        read_states(world, states, 2);
        float a[3], b[3];
        world_pivot(&states[0], joint.position_a, a);
        world_pivot(&states[1], joint.position_b, b);
        for (int lane = 0; lane < 3; lane++) {
            CLOSE(a[lane], b[lane], 0.0015f);
        }
        if (permission) {
            CHECK(hypotf(states[0].pose.position[0], states[0].pose.position[1]) > 0.17f);
        }
        else {
            CLOSE(states[0].pose.position[0], 0.125f, 1e-6f);
            CLOSE(states[0].pose.position[1], 0.05f, 1e-6f);
        }
        hkx3_jolt_world_destroy(&world);
    }
}

static float hinge_result(float minimum, float maximum, float start, float speed, int reverse)
{
    Hkx3JoltBodyV2 bodies[] = {body_at(0, 0, 0, 0), body_at(0, 0, 0, 1)};
    bodies[1].motion_type = HKX3_JOLT_FIXED;
    const float direction = reverse ? -1.0f : 1.0f;
    set_z_rotation(&bodies[0].rotation_xyzw, 0.9f + direction * start);
    set_z_rotation(&bodies[1].rotation_xyzw, 0.2f);
    bodies[0].angular_velocity[2] = direction * speed;
    Hkx3JoltJointV4 joint = {.kind = HKX3_JOLT_JOINT_HINGE, .body_a = reverse != 0, .body_b = reverse == 0,
                            .free_axis = 2, .angular = {{1, 2, 2, 0, 0, minimum, maximum, 0.8f}}};
    set_z_rotation(&joint.rotation_a_xyzw, reverse ? 0.4f : -0.3f);
    set_z_rotation(&joint.rotation_b_xyzw, reverse ? -0.3f : 0.4f);
    Hkx3JoltWorld *world = NULL;
    Hkx3JoltBodyStateV2 states[2];
    CHECK(create_joint_world(bodies, &joint, 0, &world) == HKX3_JOLT_OK);
    step(world, 200);
    read_states(world, states, 2);
    for (int lane = 0; lane < 3; lane++) {
        CLOSE(states[0].pose.position[lane], 0, 1e-6f);
    }
    CHECK(fabsf(states[0].pose.rotation_xyzw[0]) < 1e-5f && fabsf(states[0].pose.rotation_xyzw[1]) < 1e-5f);
    const float angle = direction * (z_rotation(states[0].pose.rotation_xyzw) -
                                     z_rotation(states[1].pose.rotation_xyzw) - 0.7f);
    hkx3_jolt_world_destroy(&world);
    return remainderf(angle, 6.283185307179586f);
}

static void verify_hinge_joints(void)
{
    CLOSE(hinge_result(-0.45f, 0.40f, 0, 2, 0), 0.40f, 0.015f);
    CLOSE(hinge_result(0.30f, 0.65f, 0.45f, -2, 1), 0.30f, 0.015f);
    const float radians = 0.017453292519943295f;
    CLOSE(hinge_result(170 * radians, 190 * radians, 175 * radians, 0, 0), 175 * radians, 1e-5f);
    CLOSE(hinge_result(170 * radians, 190 * radians, -175 * radians, 0, 1), -175 * radians, 1e-5f);
    CLOSE(hinge_result(170 * radians, 190 * radians, 175 * radians, 1, 0), -170 * radians, 0.015f);
    CLOSE(fabsf(hinge_result(170 * radians, 190 * radians, 0, 0, 0)), 170 * radians, 0.015f);
    CLOSE(hinge_result(0.50f, 0.50f, -0.2f, 0, 1), 0.50f, 0.0015f);
}

static void verify_slider(float minimum, float maximum, float start, float speed, float expected, int reverse)
{
    const float dynamic_travel = reverse ? -start : start;
    Hkx3JoltBodyV2 bodies[] = {body_at(-0.23f - dynamic_travel, 0.14f, -0.04f, 0), body_at(0, 0, 0, 1)};
    bodies[1].motion_type = HKX3_JOLT_FIXED;
    bodies[0].center_of_mass[0] = 0.02f;
    bodies[0].center_of_mass[1] = 0.04f;
    bodies[1].center_of_mass[0] = 0.07f;
    bodies[1].center_of_mass[1] = 0.02f;
    set_z_rotation(&bodies[0].rotation_xyzw, 1.57079632679f);
    set_z_rotation(&bodies[1].rotation_xyzw, 1.57079632679f);
    bodies[0].linear_velocity[0] = reverse ? speed : -speed;
    bodies[0].linear_velocity[2] = 0.5f;
    bodies[0].angular_velocity[2] = 0.8f;
    Hkx3JoltJointV4 joint = {.kind = HKX3_JOLT_JOINT_SLIDER, .body_a = reverse != 0, .body_b = reverse == 0,
                             .free_axis = 1, .rotation_a_xyzw = {0, 0, 0, 1}, .rotation_b_xyzw = {0, 0, 0, 1},
                             .slide_min = minimum, .slide_max = maximum};
    const float pivots[2][3] = {{0.07f, -0.10f, 0.11f}, {0.16f, 0.15f, 0.07f}};
    memcpy(joint.position_a, pivots[joint.body_a], sizeof(joint.position_a));
    memcpy(joint.position_b, pivots[joint.body_b], sizeof(joint.position_b));
    Hkx3JoltWorld *world = NULL;
    Hkx3JoltBodyStateV2 states[2];
    CHECK(create_joint_world(bodies, &joint, 0, &world) == HKX3_JOLT_OK);
    step(world, 200);
    read_states(world, states, 2);
    float a[3], b[3];
    world_pivot(&states[joint.body_a], joint.position_a, a);
    world_pivot(&states[joint.body_b], joint.position_b, b);
    CLOSE(b[0] - a[0], expected, 0.015f);
    CLOSE(a[1], b[1], 0.0015f);
    CLOSE(a[2], b[2], 0.0015f);
    CLOSE(z_rotation(states[0].pose.rotation_xyzw), z_rotation(states[1].pose.rotation_xyzw), 0.0015f);
    hkx3_jolt_world_destroy(&world);
}

static uint32_t create_drive_world(const Hkx3JoltBodyV2 *bodies, const Hkx3JoltJointV4 *joint,
                                   const Hkx3JoltDriveV5 *drives, uint32_t drive_count, Hkx3JoltWorld **world)
{
    const Hkx3JoltWorldConfigV1 no_gravity = {{0, 0, 0}, 1.0f / 120.0f};
    const Hkx3JoltLeafV2 leaves[] = {sphere(0.1f), sphere(0.1f)};
    const uint8_t pairs[4] = {0};
    return hkx3_jolt_world_create_v5(&no_gravity, sizeof(no_gravity), bodies, sizeof(*bodies), 2,
                                    leaves, sizeof(*leaves), 2, NULL, 0, NULL, 0, pairs, sizeof(pairs),
                                    NULL, 0, joint, sizeof(*joint), 1, drives, sizeof(*drives), drive_count,
                                    world, diagnostic, sizeof(diagnostic));
}

static void read_drives(Hkx3JoltWorld *world, Hkx3JoltDriveStateV5 *states, uint32_t count)
{
    CHECK(hkx3_jolt_world_read_drive_states_v5(world, states, sizeof(*states), count,
                                               diagnostic, sizeof(diagnostic)) == HKX3_JOLT_OK);
}

static Hkx3JoltJointV4 driven_joint(int linear, int reverse)
{
    return (Hkx3JoltJointV4){.kind = linear ? HKX3_JOLT_JOINT_SLIDER : HKX3_JOLT_JOINT_HINGE,
        .body_a = reverse != 0, .body_b = reverse == 0, .free_axis = 0,
        .rotation_a_xyzw = {0, 0, 0, 1}, .rotation_b_xyzw = {0, 0, 0, 1}, .slide_min = -2, .slide_max = 2};
}

static Hkx3JoltDriveV5 velocity_drive(int linear, uint32_t slot, float target, float lower, float upper)
{
    return (Hkx3JoltDriveV5){.slot = slot, .kind = HKX3_JOLT_DRIVE_VELOCITY,
        .coordinate = linear ? HKX3_JOLT_DRIVE_LINEAR : HKX3_JOLT_DRIVE_ANGULAR,
        .flags = HKX3_JOLT_DRIVE_ENABLED, .minimum_effort = lower, .maximum_effort = upper, .target = target, .tau = 1};
}

static void mass_and_moment_fixture(Hkx3JoltBodyV2 (*bodies)[2])
{
    (*bodies)[0] = body_at(0, 0, 0, 0);
    (*bodies)[0].mass = 2;
    (*bodies)[0].inertia[0] = (*bodies)[0].inertia[4] = (*bodies)[0].inertia[8] = 4;
    (*bodies)[1] = body_at(0, 0, 0, 1);
    (*bodies)[1].motion_type = HKX3_JOLT_FIXED;
}

static void verify_velocity_motor(int linear, int reverse, float target, float lower, float upper, float effort)
{
    Hkx3JoltBodyV2 bodies[2];
    mass_and_moment_fixture(&bodies);
    const Hkx3JoltJointV4 joint = driven_joint(linear, reverse);
    const Hkx3JoltDriveV5 drive = velocity_drive(linear, 7, target, lower, upper);
    Hkx3JoltWorld *world = NULL;
    CHECK(create_drive_world(bodies, &joint, &drive, 1, &world) == HKX3_JOLT_OK);
    step(world, 60);
    Hkx3JoltBodyStateV2 states[2];
    Hkx3JoltDriveStateV5 motor;
    read_states(world, states, 2);
    read_drives(world, &motor, 1);
    const float relative_speed = (reverse ? -1 : 1) *
        (linear ? states[0].linear_velocity[0] : states[0].angular_velocity[0]);
    const float effective_inertia = linear ? 2.0f : 4.0f;
    CLOSE(relative_speed, effort * 0.5f / effective_inertia, 1e-5f);
    CLOSE(motor.applied_impulse, effort / 120.0f, 1e-6f);
    CLOSE(motor.target_velocity, target, 1e-6f);
    CHECK(motor.joint_index == 0 && motor.slot == 7);
    hkx3_jolt_world_destroy(&world);
}

static void verify_rest_and_slow_drive(void)
{
    Hkx3JoltBodyV2 passive = body_at(0, 0, 0.2f, 0);
    passive.linear_velocity[0] = 0.002f;
    const Hkx3JoltLeafV2 leaf = sphere(0.2f);
    Hkx3JoltWorld *world = NULL;
    Hkx3JoltBodyStateV2 at_rest, held;
    CHECK(create(&gravity, &passive, 1, &leaf, 1, NULL, 0, &ground, &world) == HKX3_JOLT_OK);
    step(world, 150);
    read_states(world, &at_rest, 1);
    step(world, 100);
    read_states(world, &held, 1);
    CLOSE(held.linear_velocity[0], 0.0f, 0.0f);
    CHECK(memcmp(&at_rest.pose, &held.pose, sizeof(held.pose)) == 0);
    hkx3_jolt_world_destroy(&world);

    Hkx3JoltBodyV2 bodies[2];
    mass_and_moment_fixture(&bodies);
    const Hkx3JoltJointV4 joint = driven_joint(1, 0);
    const Hkx3JoltDriveV5 drive = velocity_drive(1, 7, 0.002f, -4.0f, 4.0f);
    Hkx3JoltBodyStateV2 states[2];
    CHECK(create_drive_world(bodies, &joint, &drive, 1, &world) == HKX3_JOLT_OK);
    step(world, 480);
    read_states(world, states, 2);
    CLOSE(states[0].pose.position[0], 0.008f, 2e-5f);
    CLOSE(states[0].linear_velocity[0], 0.002f, 1e-6f);
    hkx3_jolt_world_destroy(&world);
}

static void verify_dry_friction(int linear, float initial, float cap)
{
    Hkx3JoltBodyV2 bodies[2];
    mass_and_moment_fixture(&bodies);
    const Hkx3JoltJointV4 joint = driven_joint(linear, 0);
    Hkx3JoltDriveV5 friction = velocity_drive(linear, UINT32_C(0x80000000), 0, -cap, cap);
    friction.kind = HKX3_JOLT_DRIVE_FRICTION;
    if (linear) {
        bodies[0].linear_velocity[0] = initial;
    }
    else {
        bodies[0].angular_velocity[0] = initial;
    }
    Hkx3JoltWorld *world = NULL;
    Hkx3JoltBodyStateV2 states[2];
    Hkx3JoltDriveStateV5 result;
    CHECK(create_drive_world(bodies, &joint, &friction, 1, &world) == HKX3_JOLT_OK);
    step(world, 60);
    read_states(world, states, 2);
    read_drives(world, &result, 1);
    const float rate = linear ? states[0].linear_velocity[0] : states[0].angular_velocity[0];
    const float effort = initial > 0 ? -cap : cap;
    CLOSE(rate, initial + effort * 0.5f / (linear ? 2.0f : 4.0f), 1e-5f);
    CLOSE(result.applied_impulse, effort / 120.0f, 1e-6f);
    CLOSE(result.target_velocity, 0, 1e-6f);
    step(world, 240);
    read_states(world, states, 2);
    CLOSE(linear ? states[0].linear_velocity[0] : states[0].angular_velocity[0], 0, 1e-5f);
    hkx3_jolt_world_destroy(&world);
}

static void verify_simultaneous_friction_and_motor(void)
{
    Hkx3JoltBodyV2 bodies[2];
    mass_and_moment_fixture(&bodies);
    bodies[0].linear_velocity[0] = 0.8f;
    const Hkx3JoltJointV4 joint = driven_joint(1, 0);
    Hkx3JoltDriveV5 drives[] = {velocity_drive(1, UINT32_C(0x80000000), 0, -1, 1),
                               velocity_drive(1, 3, 5, -2, 2)};
    drives[0].kind = HKX3_JOLT_DRIVE_FRICTION;
    Hkx3JoltWorld *world = NULL;
    Hkx3JoltBodyStateV2 states[2];
    Hkx3JoltDriveStateV5 actuators[2];
    CHECK(create_drive_world(bodies, &joint, drives, 2, &world) == HKX3_JOLT_OK);
    step(world, 60);
    read_states(world, states, 2);
    read_drives(world, actuators, 2);
    // The enabled motor and distinct friction atom both contribute on the same native track.
    CLOSE(states[0].linear_velocity[0], 1.05f, 2e-5f);
    CLOSE(actuators[0].applied_impulse, -1.0f / 120.0f, 1e-6f);
    CLOSE(actuators[1].applied_impulse, 2.0f / 120.0f, 1e-6f);
    CHECK(actuators[0].slot == UINT32_C(0x80000000) && actuators[1].slot == 3);
    hkx3_jolt_world_destroy(&world);
}

static uint32_t update_targets(Hkx3JoltWorld *world, const Hkx3JoltDriveTargetV5 *targets, uint32_t count,
                               float interval)
{
    return hkx3_jolt_world_set_drive_targets_v5(world, targets, sizeof(*targets), count, interval,
                                                diagnostic, sizeof(diagnostic));
}

static void verify_drive_target_transaction(void)
{
    Hkx3JoltBodyV2 bodies[2];
    mass_and_moment_fixture(&bodies);
    const Hkx3JoltJointV4 joint = driven_joint(1, 0);
    Hkx3JoltDriveV5 drives[] = {velocity_drive(1, 19, 0, -2, 2), {.kind = UINT32_MAX, .slot = 2}};
    const Hkx3JoltDriveTargetV5 samples[] = {{.slot = 19, .target = 2}, {.slot = 19, .target = -2}};
    Hkx3JoltWorld *world = NULL;
    Hkx3JoltBodyStateV2 states[2];
    Hkx3JoltDriveStateV5 actuators[2];
    drives[1].flags = HKX3_JOLT_DRIVE_ENABLED;
    CHECK(create_drive_world(bodies, &joint, drives, 2, &world) == HKX3_JOLT_INVALID_INPUT);
    CHECK(strstr(diagnostic, "Joint 0 slot 2") != NULL && world == NULL);
    drives[1].flags = 0;
    drives[1].slot = 19;
    CHECK(create_drive_world(bodies, &joint, drives, 2, &world) == HKX3_JOLT_INVALID_INPUT);
    CHECK(strstr(diagnostic, "duplicate authored drive slot") != NULL && world == NULL);
    drives[1].slot = 2;
    CHECK(create_drive_world(bodies, &joint, drives, 2, &world) == HKX3_JOLT_OK);
    step(world, 60);
    CHECK(update_targets(world, samples, 2, 0.1f) == HKX3_JOLT_INVALID_INPUT);
    read_drives(world, actuators, 2);
    CLOSE(actuators[0].target_velocity, 0, 1e-6f);
    CLOSE(actuators[1].target_velocity, 0, 1e-6f);
    CLOSE(actuators[1].applied_impulse, 0, 1e-6f);
    CHECK(update_targets(world, samples, 1, 0.1f) == HKX3_JOLT_OK);
    step(world, 30);
    read_states(world, states, 2);
    read_drives(world, actuators, 2);
    CLOSE(states[0].linear_velocity[0], 0.25f, 1e-5f);
    CLOSE(actuators[0].target_velocity, 2, 1e-6f);
    hkx3_jolt_world_destroy(&world);
}

static void verify_target_history_and_hard_stop(void)
{
    Hkx3JoltBodyV2 bodies[2];
    mass_and_moment_fixture(&bodies);
    Hkx3JoltJointV4 joint = driven_joint(0, 0);
    const float degree = 0.017453292519943295f;
    Hkx3JoltDriveV5 drive = velocity_drive(0, 9, 175 * degree, -2, 2);
    drive.kind = HKX3_JOLT_DRIVE_VELOCITY_FROM_TARGETS;
    Hkx3JoltWorld *world = NULL;
    Hkx3JoltDriveStateV5 result;
    CHECK(create_drive_world(bodies, &joint, &drive, 1, &world) == HKX3_JOLT_OK);
    step(world, 1);
    read_drives(world, &result, 1);
    CLOSE(result.target_velocity, 0, 1e-6f);
    const Hkx3JoltDriveTargetV5 sample = {.slot = 9, .target = -175 * degree};
    CHECK(update_targets(world, &sample, 1, 0.1f) == HKX3_JOLT_OK);
    step(world, 1);
    read_drives(world, &result, 1);
    CLOSE(result.target_velocity, 100 * degree, 2e-5f);
    CLOSE(result.applied_impulse, 2.0f / 120.0f, 1e-6f);
    hkx3_jolt_world_destroy(&world);

    joint = driven_joint(1, 0);
    joint.slide_min = 0;
    joint.slide_max = 0.075f;
    drive = velocity_drive(1, 5, 0.5f, -2, 2);
    drive.kind = HKX3_JOLT_DRIVE_POSITION;
    drive.tau = 0.5f;
    drive.damping = 0.8f;
    drive.constant_recovery = 0.5f;
    drive.proportional_recovery = 1;
    bodies[0].position[0] = 0.04f;
    CHECK(create_drive_world(bodies, &joint, &drive, 1, &world) == HKX3_JOLT_OK);
    Hkx3JoltBodyStateV2 states[2];
    step(world, 240);
    read_drives(world, &result, 1);
    read_states(world, states, 2);
    CLOSE(states[0].pose.position[0], joint.slide_max, 0.002f);
    CLOSE(states[0].linear_velocity[0], 0.0f, 0.005f);
    CLOSE(result.applied_impulse, 2.0f / 120.0f, 1e-6f);
    hkx3_jolt_world_destroy(&world);
}

int main(void)
{
    verify_rejections();
    verify_body_state();
    verify_authored_mass_contact();
    verify_motion_coefficients();
    verify_primitives_and_ground();
    verify_short_capsule_end_contact();
    verify_compound_contact();
    verify_off_center_inertia_response();
    verify_invalid_matrix();
    verify_ground_and_denied_body_contacts();
    verify_occurrence_contacts();
    verify_keyframed_pose();
    verify_kinematic_contacts();
    verify_point_joint();
    verify_joint_contact_policy();
    verify_hinge_joints();
    verify_slider(-1.0f, 0.4f, 0, 2, 0.4f, 0);
    verify_slider(0.2f, 0.6f, 0.35f, 2, 0.6f, 0);
    verify_slider(-0.6f, -0.2f, -0.35f, -2, -0.6f, 1);
    verify_slider(0.23f, 0.23f, 0.45f, 0, 0.23f, 1);
    verify_velocity_motor(1, 0, -10, -3, 2, -3);
    verify_velocity_motor(1, 1, 10, -3, 2, 2);
    verify_velocity_motor(0, 0, 10, -3, 2, 2);
    verify_velocity_motor(0, 1, -10, -3, 2, -3);
    verify_velocity_motor(1, 0, -10, 1, 3, 1);
    verify_velocity_motor(0, 1, 10, -3, -1, -1);
    verify_rest_and_slow_drive();
    verify_dry_friction(1, -0.8f, 2.0f);
    verify_dry_friction(0, 0.6f, 1.6f);
    verify_simultaneous_friction_and_motor();
    verify_drive_target_transaction();
    verify_target_history_and_hard_stop();
    return 0;
}
