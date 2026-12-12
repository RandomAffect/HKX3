/* SPDX-License-Identifier: GPL-3.0-only */

#include "hkx3_jolt.h"

#include <math.h>
#include <stdio.h>
#include <stdlib.h>
#include <string.h>

static char diagnostic[256];
enum { dense_body_count = 220 };
static const Hkx3JoltLeafV2 sphere_leaf = {
    .kind = HKX3_JOLT_SPHERE, .radius = 0.125f, .rotation_xyzw = {0, 0, 0, 1},
};

static void check(int condition, const char *expression, int line)
{
    if (!condition) {
        fprintf(stderr, "%s:%d: %s\n%s\n", __FILE__, line, expression, diagnostic);
        exit(1);
    }
}

#define CHECK(condition) check(!!(condition), #condition, __LINE__)

static Hkx3JoltBodyV2 sphere(float x, float height, uint32_t leaf)
{
    // I = 2/5 * mass * radius^2 for a uniform sphere.
    const float moment = 0.4f * 3.0f * sphere_leaf.radius * sphere_leaf.radius;
    return (Hkx3JoltBodyV2){
        .motion_type = HKX3_JOLT_DYNAMIC,
        .first_leaf = leaf,
        .leaf_count = 1,
        .mass = 3.0f,
        .position = {x, 0.0f, height},
        .rotation_xyzw = {0.0f, 0.0f, 0.0f, 1.0f},
        .inertia = {moment, 0, 0, 0, moment, 0, 0, 0, moment},
        .gravity_factor = 1.0f,
    };
}

static uint32_t create_with_layout(const Hkx3JoltWorldConfigV1 *config, uint32_t config_size,
                                   const Hkx3JoltBodyV2 *bodies, uint32_t body_size, uint32_t count,
                                   const Hkx3JoltLeafV2 *leaf, Hkx3JoltWorld **world,
                                   char *error, uint32_t error_size)
{
    Hkx3JoltLeafV2 leaves[dense_body_count];
    uint8_t pairs[dense_body_count * dense_body_count];
    const uint32_t fixture_count = count <= dense_body_count ? count : 0;
    for (uint32_t row = 0; row < fixture_count; row++) {
        leaves[row] = *leaf;
        for (uint32_t column = 0; column < fixture_count; column++) {
            pairs[row * fixture_count + column] = row != column;
        }
    }
    return hkx3_jolt_world_create_v5(config, config_size, bodies, body_size, count,
                                    leaves, sizeof(*leaves), fixture_count, NULL, 0, NULL, 0,
                                    pairs, fixture_count * fixture_count, NULL, 0,
                                    NULL, 0, 0, NULL, 0, 0, world, error, error_size);
}

static uint32_t create(const Hkx3JoltWorldConfigV1 *config, const Hkx3JoltBodyV2 *bodies,
                       uint32_t count, Hkx3JoltWorld **world)
{
    return create_with_layout(config, sizeof(*config), bodies, sizeof(*bodies), count,
                              &sphere_leaf, world, diagnostic, sizeof(diagnostic));
}

static void verify_trajectory(Hkx3JoltPoseV1 *result)
{
    Hkx3JoltWorld *world = NULL;
    const Hkx3JoltWorldConfigV1 config = {{0.0f, 0.0f, -9.81f}, 0.01f};
    Hkx3JoltBodyV2 bodies[2] = {sphere(1.0f, 2.0f, 0), sphere(3.0f, 4.0f, 1)};
    bodies[0].linear_velocity[0] = 0.5f;
    bodies[1].linear_velocity[1] = -2.0f;
    bodies[1].angular_velocity[2] = 1.0f;
    bodies[1].rotation_xyzw[3] = 2.0f;
    CHECK(create(&config, bodies, 2, &world) == HKX3_JOLT_OK && world != NULL);
    CHECK(diagnostic[0] == '\0');
    CHECK(hkx3_jolt_world_read_poses(world, result, sizeof(*result), 2, diagnostic, sizeof(diagnostic)) == HKX3_JOLT_OK);
    CHECK(result[0].position[0] == 1.0f && result[1].position[0] == 3.0f);
    CHECK(result[1].rotation_xyzw[3] == 1.0f);

    Hkx3JoltPoseV1 keep[2];
    memcpy(keep, result, sizeof(keep));
    CHECK(hkx3_jolt_world_step(world, 0, diagnostic, sizeof(diagnostic)) == HKX3_JOLT_INVALID_INPUT);
    CHECK(hkx3_jolt_world_step(world, UINT32_MAX, diagnostic, sizeof(diagnostic)) == HKX3_JOLT_INVALID_INPUT);
    CHECK(hkx3_jolt_world_read_poses(world, result, sizeof(*result), 2, NULL, 0) == HKX3_JOLT_OK);
    CHECK(memcmp(result, keep, sizeof(keep)) == 0);
    CHECK(hkx3_jolt_world_read_poses(world, result, sizeof(*result) - 1, 2, diagnostic, sizeof(diagnostic))
          == HKX3_JOLT_INVALID_INPUT);
    CHECK(hkx3_jolt_world_read_poses(world, result, sizeof(*result), 1, diagnostic, sizeof(diagnostic))
          == HKX3_JOLT_INVALID_INPUT);
    CHECK(memcmp(result, keep, sizeof(keep)) == 0);

    const uint32_t steps = 20;
    const float time = steps * config.step_seconds;
    CHECK(hkx3_jolt_world_step(world, steps, diagnostic, sizeof(diagnostic)) == HKX3_JOLT_OK);
    CHECK(hkx3_jolt_world_read_poses(world, result, sizeof(*result), 2, diagnostic, sizeof(diagnostic)) == HKX3_JOLT_OK);
    // One semi-implicit velocity update per h. Sum k*h*g over positions k = 1..steps.
    const float drop = config.gravity[2] * config.step_seconds * config.step_seconds * steps * (steps + 1) / 2;
    CHECK(fabsf(result[0].position[2] - (2.0f + drop)) < 1e-5f);
    CHECK(fabsf(result[1].position[2] - (4.0f + drop)) < 1e-5f);
    CHECK(fabsf(result[0].position[0] - (1.0f + 0.5f * time)) < 1e-5f);
    CHECK(fabsf(result[1].position[1] - (-2.0f * time)) < 1e-5f);
    CHECK(fabsf(result[1].rotation_xyzw[2] - sinf(0.5f * time)) < 1e-4f);
    CHECK(fabsf(result[1].rotation_xyzw[3] - cosf(0.5f * time)) < 1e-4f);
    hkx3_jolt_world_destroy(&world);
    CHECK(world == NULL);
    hkx3_jolt_world_destroy(&world);
}

static void verify_invalid_creation(void)
{
    Hkx3JoltWorldConfigV1 config = {{0.0f, 0.0f, -9.81f}, 0.01f};
    Hkx3JoltBodyV2 bodies[2] = {sphere(0.0f, 0.0f, 0), sphere(1.0f, 1.0f, 1)};
    Hkx3JoltWorld *world = NULL;
    CHECK(create_with_layout(&config, sizeof(config) - 1, bodies, sizeof(*bodies), 2,
                             &sphere_leaf, &world, diagnostic, sizeof(diagnostic)) == HKX3_JOLT_INVALID_INPUT);
    CHECK(create_with_layout(&config, sizeof(config), bodies, sizeof(*bodies) + 1, 2,
                             &sphere_leaf, &world, diagnostic, sizeof(diagnostic)) == HKX3_JOLT_INVALID_INPUT);
    CHECK(create_with_layout(&config, sizeof(config), bodies, sizeof(*bodies), 2,
                             &sphere_leaf, &world, NULL, sizeof(diagnostic)) == HKX3_JOLT_INVALID_INPUT);
    CHECK(create(&config, bodies, 0, &world) == HKX3_JOLT_INVALID_INPUT);
    CHECK(create(&config, bodies, UINT32_MAX, &world) == HKX3_JOLT_INVALID_INPUT);
    config.gravity[2] = NAN;
    CHECK(create(&config, bodies, 1, &world) == HKX3_JOLT_INVALID_INPUT);
    CHECK(strstr(diagnostic, "Gravity") != NULL);
    config.gravity[2] = -9.81f;
    config.step_seconds = 0;
    CHECK(create(&config, bodies, 1, &world) == HKX3_JOLT_INVALID_INPUT);
    config.step_seconds = 0.01f;
    Hkx3JoltLeafV2 invalid_leaf = sphere_leaf;
    invalid_leaf.radius = INFINITY;
    CHECK(create_with_layout(&config, sizeof(config), bodies, sizeof(*bodies), 1,
                             &invalid_leaf, &world, diagnostic, sizeof(diagnostic)) == HKX3_JOLT_INVALID_INPUT);
    CHECK(strstr(diagnostic, "Body 0 leaf 0") != NULL);
    bodies[1].mass = -1;
    CHECK(create(&config, bodies, 2, &world) == HKX3_JOLT_INVALID_INPUT);
    bodies[1] = sphere(1, 1, 1);
    bodies[1].rotation_xyzw[3] = 0;
    CHECK(create(&config, bodies, 2, &world) == HKX3_JOLT_INVALID_INPUT);
    bodies[1] = sphere(1, 1, 1);
    bodies[1].angular_velocity[0] = NAN;
    CHECK(create(&config, bodies, 2, &world) == HKX3_JOLT_INVALID_INPUT);
    CHECK(world == NULL);

    CHECK(create(&config, bodies, 1, &world) == HKX3_JOLT_OK);
    Hkx3JoltWorld *owner = world;
    CHECK(create(&config, bodies, 1, &world) == HKX3_JOLT_INVALID_INPUT);
    CHECK(world == owner);
    hkx3_jolt_world_destroy(&world);
    hkx3_jolt_world_destroy(NULL);
}

static void verify_runtime_failure(void)
{
    const Hkx3JoltWorldConfigV1 config = {{0, 0, 0}, 0.01f};
    Hkx3JoltBodyV2 bodies[dense_body_count];
    Hkx3JoltPoseV1 poses[dense_body_count];
    Hkx3JoltWorld *world = NULL;
    for (uint32_t index = 0; index < dense_body_count; index++) {
        // Distinct but overlapping centers force more than the allocated pair capacity.
        bodies[index] = sphere((float)index * 0.0005f, 0, index);
    }
    CHECK(create(&config, bodies, dense_body_count, &world) == HKX3_JOLT_OK);
    const uint32_t step_status = hkx3_jolt_world_step(world, 1, diagnostic, sizeof(diagnostic));
    CHECK(step_status == HKX3_JOLT_RUNTIME_FAILURE);
    CHECK(strstr(diagnostic, "contact capacity") != NULL);
    CHECK(hkx3_jolt_world_step(world, 1, diagnostic, sizeof(diagnostic)) == HKX3_JOLT_RUNTIME_FAILURE);
    memset(poses, 0x5a, sizeof(poses));
    CHECK(hkx3_jolt_world_read_poses(world, poses, sizeof(*poses), dense_body_count, diagnostic, sizeof(diagnostic))
          == HKX3_JOLT_RUNTIME_FAILURE);
    for (size_t index = 0; index < sizeof(poses); index++) {
        CHECK(((const unsigned char *)poses)[index] == 0x5a);
    }
    hkx3_jolt_world_destroy(&world);
    CHECK(world == NULL);
}

static void verify_contact(void)
{
    const Hkx3JoltWorldConfigV1 config = {{0, 0, 0}, 0.01f};
    Hkx3JoltBodyV2 bodies[2] = {sphere(-0.25f, 0, 0), sphere(0.25f, 0, 1)};
    Hkx3JoltWorld *world = NULL;
    Hkx3JoltPoseV1 poses[2];
    bodies[0].linear_velocity[0] = 1.0f;
    bodies[1].linear_velocity[0] = -1.0f;
    CHECK(create(&config, bodies, 2, &world) == HKX3_JOLT_OK);
    CHECK(hkx3_jolt_world_step(world, 50, diagnostic, sizeof(diagnostic)) == HKX3_JOLT_OK);
    CHECK(hkx3_jolt_world_read_poses(world, poses, sizeof(*poses), 2, diagnostic, sizeof(diagnostic)) == HKX3_JOLT_OK);
    // Equal head-on spheres with zero restitution stay on their original sides at contact.
    CHECK(fabsf(poses[0].position[0] + 0.125f) < 0.02f);
    CHECK(fabsf(poses[1].position[0] - 0.125f) < 0.02f);
    hkx3_jolt_world_destroy(&world);
    CHECK(world == NULL);
}

int main(void)
{
    CHECK(hkx3_jolt_abi_version() == 6);
    CHECK(hkx3_jolt_world_step(NULL, 1, diagnostic, sizeof(diagnostic)) == HKX3_JOLT_INVALID_INPUT);
    verify_invalid_creation();
    verify_runtime_failure();
    verify_contact();
    Hkx3JoltPoseV1 expected[2];
    verify_trajectory(expected);
    for (int revision = 0; revision < 8; revision++) {
        Hkx3JoltPoseV1 current[2];
        verify_trajectory(current);
        CHECK(memcmp(current, expected, sizeof(current)) == 0);
    }
    return 0;
}
