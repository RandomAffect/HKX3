// SPDX-License-Identifier: GPL-3.0-only

#include <Jolt/Jolt.h>
#include <Jolt/Core/Factory.h>
#include <Jolt/Core/JobSystemSingleThreaded.h>
#include <Jolt/Core/TempAllocator.h>
#include <Jolt/Physics/Body/BodyCreationSettings.h>
#include <Jolt/Physics/Body/BodyLock.h>
#include <Jolt/Physics/Body/BodyLockMulti.h>
#include <Jolt/Physics/Collision/BroadPhase/BroadPhaseLayerInterfaceTable.h>
#include <Jolt/Physics/Collision/BroadPhase/ObjectVsBroadPhaseLayerFilterTable.h>
#include <Jolt/Physics/Collision/GroupFilterTable.h>
#include <Jolt/Physics/Collision/ObjectLayerPairFilterTable.h>
#include <Jolt/Physics/Collision/SimShapeFilter.h>
#include <Jolt/Physics/Collision/Shape/BoxShape.h>
#include <Jolt/Physics/Collision/Shape/CapsuleShape.h>
#include <Jolt/Physics/Collision/Shape/ConvexHullShape.h>
#include <Jolt/Physics/Collision/Shape/OffsetCenterOfMassShape.h>
#include <Jolt/Physics/Collision/Shape/RotatedTranslatedShape.h>
#include <Jolt/Physics/Collision/Shape/SphereShape.h>
#include <Jolt/Physics/Collision/Shape/StaticCompoundShape.h>
#include <Jolt/Physics/Collision/Shape/TaperedCapsuleShape.h>
#include <Jolt/Physics/Constraints/FixedConstraint.h>
#include <Jolt/Physics/Constraints/HingeConstraint.h>
#include <Jolt/Physics/Constraints/PointConstraint.h>
#include <Jolt/Physics/Constraints/SliderConstraint.h>
#include <Jolt/Physics/PhysicsSettings.h>
#include <Jolt/Physics/PhysicsSystem.h>
#include <Jolt/RegisterTypes.h>

#include "hkx3_jolt.h"
#include "hkx3_jolt_angular.h"
#include "hkx3_jolt_motor.h"

#include <algorithm>
#include <array>
#include <atomic>
#include <cmath>
#include <cstdio>
#include <cstdlib>
#include <cstring>
#include <limits>
#include <map>
#include <memory>
#include <new>
#include <numeric>
#include <string>
#include <utility>
#include <vector>
#if defined(_WIN32)
#include <malloc.h>
#endif

static_assert(JPH_VERSION_MAJOR == 5 && JPH_VERSION_MINOR == 7 && JPH_VERSION_PATCH == 0);
static_assert(sizeof(float) == 4 && std::numeric_limits<float>::is_iec559);
static_assert(sizeof(Hkx3JoltWorldConfigV1) == 16 && alignof(Hkx3JoltWorldConfigV1) == 4);
static_assert(sizeof(Hkx3JoltPoseV1) == 28 && alignof(Hkx3JoltPoseV1) == 4);
static_assert(sizeof(Hkx3JoltBodyV2) == 144 && alignof(Hkx3JoltBodyV2) == 4);
static_assert(sizeof(Hkx3JoltLeafV2) == 80 && alignof(Hkx3JoltLeafV2) == 4);
static_assert(sizeof(Hkx3JoltGroundV2) == 44 && alignof(Hkx3JoltGroundV2) == 4);
static_assert(sizeof(Hkx3JoltBodyStateV2) == 104 && alignof(Hkx3JoltBodyStateV2) == 4);
static_assert(sizeof(Hkx3JoltTargetV3) == 32 && alignof(Hkx3JoltTargetV3) == 4);
static_assert(sizeof(Hkx3JoltAngularLimitV4) == 32 && alignof(Hkx3JoltAngularLimitV4) == 4);
static_assert(sizeof(Hkx3JoltJointV4) == 176 && alignof(Hkx3JoltJointV4) == 4);
static_assert(sizeof(Hkx3JoltDriveV5) == 72 && alignof(Hkx3JoltDriveV5) == 4);
static_assert(sizeof(Hkx3JoltDriveTargetV5) == 28 && alignof(Hkx3JoltDriveTargetV5) == 4);
static_assert(sizeof(Hkx3JoltDriveStateV5) == 16 && alignof(Hkx3JoltDriveStateV5) == 4);

namespace {

constexpr uint32_t max_bodies = 512;
constexpr uint32_t max_steps_per_call = 65'536;
constexpr uint32_t max_active_pairs = 16'384;
constexpr uint32_t max_leaves = 4096;
constexpr uint32_t max_joints = 4096;
constexpr uint32_t max_drives = 32768;
constexpr uint32_t max_vertices = max_leaves * JPH::ConvexHullShape::cMaxPointsInHull;
constexpr uint64_t ground_tag = 1;
constexpr JPH::CollisionGroup::GroupID preview_group = 0;
// Keep squares of positions, speeds, and collision dimensions in binary32 range.
constexpr float component_limit = 1.0e18f;
// Keep authored dimensions of the compound's density-derived intermediate tensor finite.
constexpr float shape_limit = 1.0e5f;

bool diagnostic_valid(char *error, uint32_t error_size) noexcept
{
    return (error != nullptr) == (error_size != 0);
}

uint32_t report(char *error, uint32_t error_size, uint32_t status, const char *message) noexcept
{
    if (error != nullptr && error_size != 0) {
        std::snprintf(error, error_size, "%s", message);
    }
    return status;
}

uint32_t report_body(char *error, uint32_t error_size, uint32_t status,
                     uint32_t body_index, const char *issue, uint32_t leaf_index = UINT32_MAX) noexcept
{
    if (error != nullptr) {
        if (leaf_index == UINT32_MAX) {
            std::snprintf(error, error_size, "Body %u: %s.", body_index, issue);
        }
        else {
            std::snprintf(error, error_size, "Body %u leaf %u: %s.", body_index, leaf_index, issue);
        }
    }
    return status;
}

uint32_t report_joint(char *error, uint32_t error_size, uint32_t status,
                      uint32_t joint_index, const char *issue) noexcept
{
    if (error != nullptr) {
        std::snprintf(error, error_size, "Joint %u: %s.", joint_index, issue);
    }
    return status;
}

uint32_t report_drive(char *error, uint32_t error_size, uint32_t status,
                      uint32_t joint_index, uint32_t slot, const char *issue) noexcept
{
    if (error != nullptr) {
        std::snprintf(error, error_size, "Joint %u slot %u: %s.", joint_index, slot, issue);
    }
    return status;
}

void *check_allocation(void *allocation)
{
    if (allocation == nullptr) {
        throw std::bad_alloc();
    }
    return allocation;
}

void *allocate(size_t bytes)
{
    return check_allocation(std::malloc(bytes));
}

void *reallocate(void *previous, size_t, size_t bytes)
{
    return check_allocation(std::realloc(previous, bytes));
}

void *allocate_aligned(size_t bytes, size_t alignment)
{
#if defined(_WIN32)
    return check_allocation(_aligned_malloc(bytes, alignment));
#else
    void *memory = nullptr;
    if (posix_memalign(&memory, alignment, bytes) != 0) {
        throw std::bad_alloc();
    }
    return memory;
#endif
}

void release_aligned(void *memory) noexcept
{
#if defined(_WIN32)
    _aligned_free(memory);
#else
    std::free(memory);
#endif
}

/** \brief Keep registration private to the adapter's statically linked Jolt core. */
class Runtime {
public:
    Runtime()
    {
        JPH::RegisterDefaultAllocator();
        JPH::Allocate = allocate;
        JPH::Reallocate = reallocate;
        JPH::AlignedAllocate = allocate_aligned;
        JPH::AlignedFree = release_aligned;

        factory_ = std::make_unique<JPH::Factory>();
        JPH::Factory::sInstance = factory_.get();
        try {
            JPH::RegisterTypes();
        }
        catch (...) {
            JPH::UnregisterTypes();
            JPH::Factory::sInstance = nullptr;
            throw;
        }
    }

    ~Runtime()
    {
        JPH::UnregisterTypes();
        JPH::Factory::sInstance = nullptr;
    }

private:
    std::unique_ptr<JPH::Factory> factory_;
};

const Runtime &get_runtime()
{
    static const Runtime runtime;
    return runtime;
}

/** \brief Retain ownership of outstanding temporary blocks on a failed update. */
class StepMemory final : public JPH::TempAllocator {
public:
    void *Allocate(JPH::uint bytes) override
    {
        if (bytes == 0) {
            return nullptr;
        }
        std::unique_ptr<void, decltype(&release_aligned)> block(
            allocate_aligned(bytes, JPH_RVECTOR_ALIGNMENT), release_aligned);
        blocks_.push_back(block.get());
        return block.release();
    }

    void Free(void *block, JPH::uint) override
    {
        if (block != nullptr) {
            // The TempAllocator interface guarantees reverse allocation order.
            blocks_.pop_back();
            release_aligned(block);
        }
    }

    ~StepMemory() override
    {
        for (void *block : blocks_) {
            release_aligned(block);
        }
    }

private:
    std::vector<void *> blocks_;
};

bool vector_valid(const float *value, float limit = component_limit) noexcept
{
    return std::all_of(value, value + 3,
        [limit](float lane) { return std::isfinite(lane) && std::abs(lane) <= limit; });
}

double rotation_length_squared(const float (&value)[4]) noexcept
{
    double length_squared = 0;
    for (double lane : value) {
        length_squared += lane * lane;
    }
    return length_squared;
}

bool rotation_valid(const float (&value)[4]) noexcept
{
    const double squared_length = rotation_length_squared(value);
    return std::isfinite(squared_length) && squared_length > 0;
}

bool dynamics_value_valid(double value) noexcept
{
    constexpr double max_value = std::numeric_limits<float>::max();
    constexpr double min_value = std::numeric_limits<float>::min();
    // This also keeps the inverse finite and representable as a normal float.
    return std::isfinite(value) && value >= min_value && value <= 1.0 / min_value && value <= max_value;
}

JPH::Vec3 vector3(const float *value) noexcept
{
    return JPH::Vec3(value[0], value[1], value[2]);
}

void store_vector(float (&destination)[3], JPH::Vec3Arg vector) noexcept
{
    destination[0] = vector.GetX();
    destination[1] = vector.GetY();
    destination[2] = vector.GetZ();
}

JPH::Quat quaternion(const float (&value)[4]) noexcept
{
    const double inverse_length = 1.0 / std::sqrt(rotation_length_squared(value));
    return JPH::Quat(float(value[0] * inverse_length), float(value[1] * inverse_length),
                     float(value[2] * inverse_length), float(value[3] * inverse_length));
}

bool nonnegative(float value) noexcept
{
    return std::isfinite(value) && value >= 0 && value <= component_limit;
}

bool geometry_length(float value) noexcept
{
    return std::isnormal(value) && value > 0 && value <= shape_limit;
}

bool extents_valid(const float (&value)[3]) noexcept
{
    return std::all_of(value, value + 3, geometry_length);
}

bool slice_valid(uint32_t start, uint32_t count, uint32_t length) noexcept
{
    return start <= length && count <= length - start;
}

bool config_valid(const Hkx3JoltWorldConfigV1 &config) noexcept
{
    return vector_valid(config.gravity) && std::isnormal(config.step_seconds) &&
           config.step_seconds > 0 && config.step_seconds <= 1;
}

/** \brief Decompose in normalized units to avoid a shape-derived fallback for very small tensors. */
bool authored_mass(const Hkx3JoltBodyV2 &body, JPH::MassProperties &mass,
                   JPH::Vec3 &inverse_moments, JPH::Quat &axes) noexcept
{
    if (!dynamics_value_valid(body.mass) ||
        !std::all_of(body.inertia, body.inertia + 9, [](float value) { return std::isfinite(value); }))
    {
        return false;
    }
    const float scale = std::max({body.inertia[0], body.inertia[4], body.inertia[8]});
    if (!dynamics_value_valid(scale) || body.inertia[0] <= 0 || body.inertia[4] <= 0 || body.inertia[8] <= 0 ||
        body.inertia[1] != body.inertia[3] || body.inertia[2] != body.inertia[6] || body.inertia[5] != body.inertia[7] ||
        std::abs(body.inertia[1]) > scale || std::abs(body.inertia[2]) > scale || std::abs(body.inertia[5]) > scale)
    {
        return false;
    }
    mass.mMass = body.mass;
    mass.mInertia = JPH::Mat44::sIdentity();
    JPH::MassProperties normalized;
    normalized.mInertia = JPH::Mat44::sIdentity();
    for (int row = 0; row < 3; row++) {
        for (int column = 0; column < 3; column++) {
            const float value = body.inertia[row * 3 + column];
            mass.mInertia(row, column) = value;
            normalized.mInertia(row, column) = value / scale;
        }
    }
    JPH::Mat44 basis;
    JPH::Vec3 moments;
    if (!normalized.DecomposePrincipalMomentsOfInertia(basis, moments)) {
        return false;
    }
    if (moments.GetX() > moments.GetY() + moments.GetZ() + 2.0e-6f) {
        return false;
    }
    for (int axis = 0; axis < 3; axis++) {
        const double moment = double(moments[axis]) * scale;
        if (!dynamics_value_valid(moment)) {
            return false;
        }
        inverse_moments.SetComponent(axis, float(1.0 / moment));
    }
    axes = basis.GetQuaternion().Normalized();
    return true;
}

const char *authored_body_issue(const Hkx3JoltBodyV2 &body, uint32_t leaf_count) noexcept
{
    if (body.motion_type > HKX3_JOLT_DYNAMIC) {
        return "unsupported motion type";
    }
    if (body.leaf_count == 0 || !slice_valid(body.first_leaf, body.leaf_count, leaf_count)) {
        return "collider occurrence range is empty or out of bounds";
    }
    if (!vector_valid(body.position) || !rotation_valid(body.rotation_xyzw) ||
        !vector_valid(body.linear_velocity) || !vector_valid(body.angular_velocity) ||
        !vector_valid(body.center_of_mass, shape_limit))
    {
        return "body pose, velocity, or center of mass is outside the supported range";
    }
    if (!nonnegative(body.friction) || !nonnegative(body.restitution) || body.restitution > 1 ||
        !nonnegative(body.linear_damping) || !nonnegative(body.angular_damping) ||
        !std::isfinite(body.gravity_factor) || std::abs(body.gravity_factor) > component_limit ||
        !nonnegative(body.max_linear_speed) || !nonnegative(body.max_angular_speed))
    {
        return "material or motion coefficient is outside the supported range";
    }
    return nullptr;
}

const char *leaf_issue(const Hkx3JoltLeafV2 &leaf, const float *vertices, uint32_t vertex_count) noexcept
{
    if (!vector_valid(leaf.translation, shape_limit) || !rotation_valid(leaf.rotation_xyzw)) {
        return "invalid collider frame";
    }
    if (leaf.kind != HKX3_JOLT_HULL && leaf.vertex_count != 0) {
        return "only hulls reference vertices";
    }
    if ((leaf.kind == HKX3_JOLT_BOX || leaf.kind == HKX3_JOLT_HULL) &&
        (!nonnegative(leaf.radius) || leaf.radius > shape_limit))
    {
        return "invalid convex radius";
    }
    switch (leaf.kind) {
    case HKX3_JOLT_SPHERE:
        return geometry_length(leaf.radius) ? nullptr : "invalid sphere radius";
    case HKX3_JOLT_CAPSULE:
        if (!geometry_length(leaf.radius) || !vector_valid(leaf.point_a, shape_limit) ||
            !vector_valid(leaf.point_b, shape_limit))
        {
            return "invalid capsule radius or end centers";
        }
        return nullptr;
    case HKX3_JOLT_BOX:
        if (!extents_valid(leaf.half_extents)) {
            return "invalid box half extents";
        }
        // Jolt uses a sharp outer box for some queries and deep contacts.
        return leaf.radius == 0 ? nullptr : "nonzero rounded box convex radius has no exact Jolt contact path";
    case HKX3_JOLT_HULL:
        if (leaf.radius != 0) {
            return "nonzero hull convex radius has no exact Jolt contact path";
        }
        if (leaf.vertex_count < 4 || leaf.vertex_count > JPH::ConvexHullShape::cMaxPointsInHull ||
            !slice_valid(leaf.first_vertex, leaf.vertex_count, vertex_count))
        {
            return "hull vertex range is out of bounds or exceeds the exact Jolt hull limit";
        }
        for (uint32_t index = 0; index < leaf.vertex_count; index++) {
            if (!vector_valid(vertices + 3 * (leaf.first_vertex + index), shape_limit)) {
                return "hull vertex is outside the supported range";
            }
        }
        return nullptr;
    default:
        return "unsupported collider kind";
    }
}

JPH::RefConst<JPH::Shape> create_hull(const Hkx3JoltLeafV2 &leaf, const float *vertices, std::string &issue)
{
    JPH::ConvexHullShapeSettings hull;
    hull.mMaxConvexRadius = 0;
    hull.mPoints.reserve(leaf.vertex_count);
    JPH::AABox bounds;
    for (uint32_t index = 0; index < leaf.vertex_count; index++) {
        const JPH::Vec3 point = vector3(vertices + 3 * (leaf.first_vertex + index));
        bounds.Encapsulate(point);
        hull.mPoints.push_back(point);
    }
    hull.mHullTolerance = bounds.GetExtent().ReduceMax() * 1.0e-6f;
    const auto result = hull.Create();
    if (result.HasError()) {
        issue = result.GetError().c_str();
        return nullptr;
    }
    return result.Get().GetPtr();
}

using ShapeKey = std::array<uint32_t, 4>;
using LeafShapes = std::map<ShapeKey, JPH::RefConst<JPH::Shape>>;

uint32_t float_bits(float value) noexcept
{
    uint32_t bits;
    std::memcpy(&bits, &value, sizeof(bits));
    return bits;
}

/** \brief Share immutable geometry while preserving an independent pose for every occurrence. */
JPH::RefConst<JPH::Shape> create_leaf_shape(const Hkx3JoltLeafV2 &leaf, const float *vertices,
                                          LeafShapes &shapes, JPH::Vec3 &translation, JPH::Quat &rotation,
                                          std::string &issue)
{
    translation = vector3(leaf.translation);
    rotation = quaternion(leaf.rotation_xyzw);
    float half_length = 0;
    if (leaf.kind == HKX3_JOLT_CAPSULE) {
        const JPH::Vec3 a = vector3(leaf.point_a);
        const JPH::Vec3 b = vector3(leaf.point_b);
        translation += rotation * ((a + b) * 0.5f);
        const JPH::Vec3 delta = b - a;
        if (delta != JPH::Vec3::sZero()) {
            const double length = std::hypot(delta.GetX(), delta.GetY(), delta.GetZ());
            half_length = float(0.5 * length);
            if (!std::isnormal(half_length)) {
                issue = "capsule end-center distance is too small for Jolt";
                return nullptr;
            }
            const JPH::Vec3 direction(float(delta.GetX() / length), float(delta.GetY() / length),
                                      float(delta.GetZ() / length));
            rotation = (rotation * JPH::Quat::sFromTo(JPH::Vec3::sAxisY(), direction)).Normalized();
        }
    }
    ShapeKey key;
    if (leaf.kind == HKX3_JOLT_BOX) {
        key = {HKX3_JOLT_BOX, float_bits(leaf.half_extents[0]), float_bits(leaf.half_extents[1]),
               float_bits(leaf.half_extents[2])};
    }
    else if (leaf.kind == HKX3_JOLT_HULL) {
        key = {HKX3_JOLT_HULL, leaf.first_vertex, leaf.vertex_count, 0};
    }
    else {
        const uint32_t kind = half_length == 0 ? HKX3_JOLT_SPHERE : HKX3_JOLT_CAPSULE;
        key = {kind, float_bits(leaf.radius), float_bits(half_length), 0};
    }
    const auto found = shapes.find(key);
    if (found != shapes.end()) {
        return found->second;
    }
    JPH::RefConst<JPH::Shape> shape;
    switch (key[0]) {
    case HKX3_JOLT_BOX:
        shape = new JPH::BoxShape(vector3(leaf.half_extents), 0.0f);
        break;
    case HKX3_JOLT_HULL:
        shape = create_hull(leaf, vertices, issue);
        break;
    case HKX3_JOLT_CAPSULE: {
        if (2.0f * half_length <= JPH::cCapsuleProjectionSlop) {
            // A short capsule can report a cylinder flank as its supporting face even for
            // near-axial contact. Equal radii preserve the capsule while the tapered shape's
            // supporting face uses the full contact direction. Settings::Create would
            // fold equal radii back into the ordinary capsule.
            JPH::Shape::ShapeResult result;
            const JPH::TaperedCapsuleShapeSettings settings(half_length, leaf.radius, leaf.radius);
            shape = new JPH::TaperedCapsuleShape(settings, result);
            if (result.HasError()) {
                issue = result.GetError().c_str();
                return nullptr;
            }
        }
        else {
            shape = new JPH::CapsuleShape(half_length, leaf.radius);
        }
        break;
    }
    default:
        shape = new JPH::SphereShape(leaf.radius);
        break;
    }
    if (shape == nullptr) {
        return nullptr;
    }
    const float volume = shape->GetVolume();
    if (!std::isnormal(volume) || volume <= 0) {
        issue = "collider must enclose a positive finite volume";
        return nullptr;
    }
    return shapes.emplace(key, shape).first->second;
}

JPH::RefConst<JPH::Shape> create_authored_shape(const Hkx3JoltBodyV2 &body, const Hkx3JoltLeafV2 *leaves,
                                              const float *vertices, LeafShapes &shapes,
                                              uint32_t &leaf_index, std::string &issue)
{
    JPH::RefConst<JPH::Shape> shape;
    JPH::StaticCompoundShapeSettings compound;
    for (leaf_index = 0; leaf_index < body.leaf_count; leaf_index++) {
        JPH::Vec3 translation;
        JPH::Quat rotation;
        auto child = create_leaf_shape(leaves[body.first_leaf + leaf_index], vertices, shapes,
                                       translation, rotation, issue);
        if (child == nullptr) {
            return nullptr;
        }
        if (body.leaf_count > 1) {
            compound.AddShape(translation, rotation, child.GetPtr(), leaf_index);
        }
        else if (translation != JPH::Vec3::sZero() || rotation != JPH::Quat::sIdentity()) {
            shape = new JPH::RotatedTranslatedShape(translation, rotation, child.GetPtr());
        }
        else {
            shape = child;
        }
    }
    if (body.leaf_count > 1) {
        const auto result = compound.Create();
        if (result.HasError()) {
            issue = result.GetError().c_str();
            return nullptr;
        }
        shape = result.Get().GetPtr();
    }
    const JPH::Vec3 com_offset = vector3(body.center_of_mass) - shape->GetCenterOfMass();
    if (com_offset != JPH::Vec3::sZero()) {
        shape = new JPH::OffsetCenterOfMassShape(shape.GetPtr(), com_offset);
    }
    return shape;
}

bool pair_matrix_valid(const uint8_t *matrix, uint32_t count, uint32_t width) noexcept
{
    if (matrix == nullptr || count != width * width) {
        return false;
    }
    for (uint32_t row = 0; row < width; row++) {
        if (matrix[row * width + row] != 0) {
            return false;
        }
        for (uint32_t column = 0; column < row; column++) {
            const uint8_t permission = matrix[row * width + column];
            if (permission > 1 || permission != matrix[column * width + row]) {
                return false;
            }
        }
    }
    return true;
}

/** \brief Evaluate permissions only after Jolt has resolved both authored leaf occurrences. */
class OccurrenceFilter final : public JPH::SimShapeFilter {
public:
    OccurrenceFilter(const Hkx3JoltBodyV2 *bodies, uint32_t body_count, uint32_t leaf_count,
                     bool has_ground, const uint8_t *permissions)
        : width_(leaf_count + uint32_t(has_ground)), permissions_(permissions, permissions + width_ * width_)
    {
        ranges_.reserve(body_count + uint32_t(has_ground));
        for (uint32_t index = 0; index < body_count; index++) {
            ranges_.push_back({bodies[index].first_leaf, bodies[index].leaf_count});
        }
        if (has_ground) {
            ranges_.push_back({leaf_count, 1});
        }
    }

    bool ShouldCollide(const JPH::Body &a, const JPH::Shape *a_shape, const JPH::SubShapeID &a_id,
                       const JPH::Body &b, const JPH::Shape *b_shape, const JPH::SubShapeID &b_id) const override
    {
        // The dispatcher visits the root and wrapper levels before reaching a primitive.
        if (a_shape->GetType() != JPH::EShapeType::Convex || b_shape->GetType() != JPH::EShapeType::Convex) {
            return true;
        }
        const uint32_t a_leaf = leaf_index(a, a_id);
        const uint32_t b_leaf = leaf_index(b, b_id);
        if (a_leaf >= width_ || b_leaf >= width_) {
            invalid_path_.store(true, std::memory_order_relaxed);
            return false;
        }
        return permissions_[a_leaf * width_ + b_leaf] != 0;
    }

    bool invalid_path() const noexcept
    {
        return invalid_path_.load(std::memory_order_relaxed);
    }

private:
    struct Range {
        uint32_t first, count;
    };

    uint32_t leaf_index(const JPH::Body &body, const JPH::SubShapeID &sub_id) const
    {
        const uint32_t body_index = body.GetCollisionGroup().GetSubGroupID();
        if (body_index >= ranges_.size()) {
            return width_;
        }
        const auto &range = ranges_[body_index];
        if (range.count == 1) {
            return range.first;
        }

        const JPH::Shape *root = body.GetShape();
        if (root->GetSubType() == JPH::EShapeSubType::OffsetCenterOfMass) {
            root = static_cast<const JPH::OffsetCenterOfMassShape *>(root)->GetInnerShape();
        }
        if (root->GetSubType() != JPH::EShapeSubType::StaticCompound) {
            return width_;
        }
        const auto &compound = *static_cast<const JPH::StaticCompoundShape *>(root);
        JPH::SubShapeID remainder;
        // The last child can have an all-ones ID, so it cannot be tested for emptiness here.
        const uint32_t child_index = compound.GetSubShapeIndexFromID(sub_id, remainder);
        if (!remainder.IsEmpty() || child_index >= compound.GetNumSubShapes()) {
            return width_;
        }
        const uint32_t occurrence = compound.GetSubShape(child_index).mUserData;
        return occurrence < range.count ? range.first + occurrence : width_;
    }

    const uint32_t width_;
    const std::vector<uint8_t> permissions_;
    std::vector<Range> ranges_;
    mutable std::atomic<bool> invalid_path_{false};
};

struct KinematicTarget {
    JPH::Vec3 start_position, end_position;
    JPH::Quat start_rotation, end_rotation;
};

bool pivotless(const Hkx3JoltJointV4 &joint) noexcept
{
    return joint.kind == HKX3_JOLT_JOINT_PIVOTLESS_HINGE || joint.kind == HKX3_JOLT_JOINT_PIVOTLESS_RAGDOLL;
}

const char *joint_issue(const Hkx3JoltJointV4 &joint, uint32_t body_count) noexcept
{
    if (joint.kind > HKX3_JOLT_JOINT_PIVOTLESS_RAGDOLL) {
        return "unsupported active joint kind";
    }
    if (joint.body_a >= body_count || joint.body_b >= body_count || joint.body_a == joint.body_b) {
        return "joint endpoints must be two distinct authored bodies";
    }
    if (!pivotless(joint) && (!vector_valid(joint.position_a) || !vector_valid(joint.position_b))) {
        return "invalid COM-local pivot";
    }
    if (joint.kind != HKX3_JOLT_JOINT_POINT &&
        (!rotation_valid(joint.rotation_a_xyzw) || !rotation_valid(joint.rotation_b_xyzw)))
    {
        return "invalid endpoint orientation";
    }

    const bool hinge = joint.kind == HKX3_JOLT_JOINT_HINGE || joint.kind == HKX3_JOLT_JOINT_PIVOTLESS_HINGE;
    const bool ragdoll = joint.kind == HKX3_JOLT_JOINT_RAGDOLL || joint.kind == HKX3_JOLT_JOINT_PIVOTLESS_RAGDOLL;
    if ((hinge || joint.kind == HKX3_JOLT_JOINT_SLIDER) && joint.free_axis >= 3) {
        return "free axis is not an authored endpoint axis";
    }
    if (joint.kind == HKX3_JOLT_JOINT_SLIDER &&
        (!std::isfinite(joint.slide_min) || !std::isfinite(joint.slide_max) || joint.slide_min > joint.slide_max))
    {
        return "invalid slider travel interval";
    }
    for (uint32_t slot = 0; slot < 3; slot++) {
        const auto &limit = joint.angular[slot];
        if (limit.enabled == 0) {
            continue;
        }
        if (limit.enabled != 1 || (!ragdoll && (!hinge || slot != 0))) {
            return "unsupported active angular atom or enable code";
        }
        if (limit.axis_a >= 3 || limit.axis_b >= 3 || !std::isfinite(limit.minimum) ||
            !std::isfinite(limit.maximum) || limit.minimum > limit.maximum ||
            !std::isfinite(limit.tau) || limit.tau < 0 || limit.tau > 1)
        {
            return "invalid angular atom axes, bounds, or tau";
        }
        if (slot == 0 && (limit.mode != HKX3_JOLT_ANGLE_ALIGNED || limit.reference_axis >= 3 ||
                          limit.reference_axis == limit.axis_a || limit.reference_axis == limit.axis_b))
        {
            return "invalid signed angular reference axis or measurement mode";
        }
        if (slot != 0 && limit.mode > HKX3_JOLT_ANGLE_PERPENDICULAR) {
            return "unsupported cone or plane measurement mode";
        }
    }
    return nullptr;
}

bool drive_enabled(const Hkx3JoltDriveV5 &drive) noexcept
{
    return (drive.flags & HKX3_JOLT_DRIVE_ENABLED) != 0;
}

const char *drive_issue(const Hkx3JoltDriveV5 &drive, const Hkx3JoltJointV4 *joints, uint32_t joint_count) noexcept
{
    if (drive.joint_index >= joint_count) {
        return "drive refers to an unknown authored joint";
    }
    if (!drive_enabled(drive)) {
        return nullptr;
    }
    constexpr uint32_t flags = HKX3_JOLT_DRIVE_ENABLED | HKX3_JOLT_DRIVE_SWITCH_BODIES |
                               HKX3_JOLT_DRIVE_QUATERNION_TARGET;
    if ((drive.flags & ~flags) != 0 || drive.kind > HKX3_JOLT_DRIVE_VELOCITY_FROM_TARGETS ||
        drive.coordinate > HKX3_JOLT_DRIVE_RAGDOLL_CONE)
    {
        return "unsupported active motor or friction mode";
    }
    const auto &joint = joints[drive.joint_index];
    const bool ragdoll = joint.kind == HKX3_JOLT_JOINT_RAGDOLL || joint.kind == HKX3_JOLT_JOINT_PIVOTLESS_RAGDOLL;
    if (drive.axis >= 3 || joint.kind == HKX3_JOLT_JOINT_POINT ||
        (drive.coordinate == HKX3_JOLT_DRIVE_LINEAR) != (joint.kind == HKX3_JOLT_JOINT_SLIDER) ||
        (drive.coordinate >= HKX3_JOLT_DRIVE_RAGDOLL_TWIST && !ragdoll))
    {
        return "drive coordinate or axis is unsupported for this joint kind";
    }
    if (!std::isfinite(drive.minimum_effort) || !std::isfinite(drive.maximum_effort) ||
        drive.minimum_effort > drive.maximum_effort)
    {
        return "invalid signed drive effort bounds";
    }
    if (drive.kind == HKX3_JOLT_DRIVE_FRICTION &&
        (drive.minimum_effort != -drive.maximum_effort || drive.maximum_effort < 0))
    {
        return "dry friction requires a symmetric effort cap";
    }
    if (!std::isfinite(drive.target) || std::abs(drive.target) > component_limit ||
        !nonnegative(drive.tau) || drive.tau > 1 || !nonnegative(drive.damping) ||
        !nonnegative(drive.stiffness) || !nonnegative(drive.proportional_recovery) ||
        !nonnegative(drive.constant_recovery))
    {
        return "invalid drive target or coefficients";
    }
    if ((drive.flags & HKX3_JOLT_DRIVE_QUATERNION_TARGET) != 0 &&
        (drive.coordinate < HKX3_JOLT_DRIVE_RAGDOLL_TWIST || drive.kind == HKX3_JOLT_DRIVE_FRICTION ||
         drive.kind == HKX3_JOLT_DRIVE_VELOCITY || !rotation_valid(drive.target_rotation_xyzw)))
    {
        return "invalid quaternion drive target or coordinate";
    }
    return nullptr;
}

struct DriveBinding {
    Hkx3JoltDriveV5 source;
    JPH::Ref<JPH::TwoBodyConstraint> constraint;
    float native_target_rate = 0;
};

using DriveKey = std::pair<uint32_t, uint32_t>;

DriveKey drive_key(const Hkx3JoltDriveV5 &drive) noexcept
{
    return {drive.joint_index, drive.slot};
}

bool drives_native_axis(const Hkx3JoltJointV4 &joint, const Hkx3JoltDriveV5 &drive) noexcept
{
    // The stock hinge motor would use B's instantaneous axis. Its authored drive acts on A's.
    return joint.kind == HKX3_JOLT_JOINT_SLIDER && drive.coordinate == HKX3_JOLT_DRIVE_LINEAR &&
           drive_enabled(drive) && drive.axis == joint.free_axis;
}

void bind_native_drive(DriveBinding &binding, JPH::SliderConstraint &slider)
{
    const auto &drive = binding.source;
    binding.constraint = &slider;
    if (drive.kind == HKX3_JOLT_DRIVE_FRICTION) {
        slider.SetMaxFrictionForce(drive.maximum_effort);
        return;
    }
    slider.GetMotorSettings().SetForceLimits(drive.minimum_effort, drive.maximum_effort);
    slider.SetMotorState(JPH::EMotorState::Velocity);
    binding.native_target_rate = drive.target;
    slider.SetTargetVelocity(drive.target);
}

using JointConstraints = std::vector<JPH::Ref<JPH::TwoBodyConstraint>>;

void add_point(JPH::Body &a, JPH::Body &b, JPH::Mat44Arg frame_a, JPH::Mat44Arg frame_b,
               JointConstraints &constraints)
{
    JPH::PointConstraintSettings settings;
    settings.mSpace = JPH::EConstraintSpace::LocalToBodyCOM;
    settings.mPoint1 = frame_b.GetTranslation();
    settings.mPoint2 = frame_a.GetTranslation();
    constraints.emplace_back(settings.Create(b, a));
}

void add_fixed(JPH::Body &a, JPH::Body &b, JPH::Mat44Arg frame_a, JPH::Mat44Arg frame_b,
               JointConstraints &constraints)
{
    JPH::FixedConstraintSettings settings;
    settings.mSpace = JPH::EConstraintSpace::LocalToBodyCOM;
    settings.mAutoDetectPoint = false;
    settings.mPoint1 = frame_b.GetTranslation();
    settings.mAxisX1 = frame_b.GetAxisX();
    settings.mAxisY1 = frame_b.GetAxisY();
    settings.mPoint2 = frame_a.GetTranslation();
    settings.mAxisX2 = frame_a.GetAxisX();
    settings.mAxisY2 = frame_a.GetAxisY();
    constraints.emplace_back(settings.Create(b, a));
}

const char *add_hinge(JPH::Body &a, JPH::Body &b, JPH::Mat44Arg frame_a, JPH::Mat44Arg frame_b,
                      const Hkx3JoltJointV4 &joint, JointConstraints &constraints)
{
    constexpr double full_turn = 6.2831853071795864769;
    const uint32_t axis = joint.free_axis;
    const auto &limit = joint.angular[0];
    const bool has_limit = limit.enabled != 0;
    const bool indexed = has_limit && (limit.axis_a != axis || limit.axis_b != axis);
    const bool matched = has_limit && !indexed;
    const uint32_t reference = matched ? limit.reference_axis : (axis + 1) % 3;
    const JPH::Vec3 axis_b = frame_b.GetColumn3(axis);
    JPH::HingeConstraintSettings settings;
    settings.mSpace = JPH::EConstraintSpace::LocalToBodyCOM;
    settings.mPoint1 = frame_b.GetTranslation();
    settings.mHingeAxis1 = axis_b;
    settings.mNormalAxis1 = frame_b.GetColumn3(reference);
    settings.mPoint2 = frame_a.GetTranslation();
    settings.mHingeAxis2 = frame_a.GetColumn3(axis);
    settings.mNormalAxis2 = frame_a.GetColumn3(reference);

    const double width = matched ? double(limit.maximum) - limit.minimum : full_turn;
    if (matched && width < full_turn) {
        const double center = std::remainder(0.5 * (double(limit.minimum) + limit.maximum), full_turn);
        const JPH::Quat offset = JPH::Quat::sRotation(axis_b, float(center));
        if (width == 0) {
            auto locked_frame = JPH::Mat44::sRotation(offset) * frame_b;
            locked_frame.SetTranslation(frame_b.GetTranslation());
            add_fixed(a, b, frame_a, locked_frame, constraints);
            return nullptr;
        }
        if (limit.minimum >= -JPH::JPH_PI && limit.minimum <= 0 &&
            limit.maximum >= 0 && limit.maximum <= JPH::JPH_PI)
        {
            settings.mLimitsMin = limit.minimum;
            settings.mLimitsMax = limit.maximum;
        }
        else {
            const float half_width = float(0.5 * width);
            if (half_width == 0 || half_width >= JPH::JPH_PI) {
                return "hinge arc is outside the representable native limit resolution";
            }
            settings.mNormalAxis1 = offset * settings.mNormalAxis1;
            settings.mLimitsMin = -half_width;
            settings.mLimitsMax = half_width;
        }
    }
    constraints.emplace_back(settings.Create(b, a));
    return indexed ? create_angular_joint(a, b, frame_a, frame_b, joint, constraints) : nullptr;
}

const char *add_slider(JPH::Body &a, JPH::Body &b, JPH::Mat44Arg frame_a, JPH::Mat44Arg frame_b,
                       const Hkx3JoltJointV4 &joint, JointConstraints &constraints)
{
    const uint32_t axis = joint.free_axis;
    const uint32_t reference = (axis + 1) % 3;
    double center = 0;
    if (joint.slide_min > 0 || joint.slide_max < 0) {
        center = 0.5 * (double(joint.slide_min) + joint.slide_max);
        if (joint.slide_max == std::numeric_limits<float>::max()) {
            center = joint.slide_min;
        }
        else if (joint.slide_min == -std::numeric_limits<float>::max()) {
            center = joint.slide_max;
        }
    }
    if (std::abs(center) > component_limit) {
        return "slider recentering is outside the supported pivot range";
    }
    const JPH::Vec3 axis_b = frame_b.GetColumn3(axis);
    const JPH::Vec3 shifted_pivot_b = frame_b.GetTranslation() + axis_b * float(center);
    if (joint.slide_min == joint.slide_max) {
        auto locked_frame = frame_b;
        locked_frame.SetTranslation(shifted_pivot_b);
        add_fixed(a, b, frame_a, locked_frame, constraints);
        return nullptr;
    }
    JPH::SliderConstraintSettings settings;
    settings.mSpace = JPH::EConstraintSpace::LocalToBodyCOM;
    settings.mAutoDetectPoint = false;
    settings.mPoint1 = shifted_pivot_b;
    settings.mSliderAxis1 = axis_b;
    settings.mNormalAxis1 = frame_b.GetColumn3(reference);
    settings.mPoint2 = frame_a.GetTranslation();
    settings.mSliderAxis2 = frame_a.GetColumn3(axis);
    settings.mNormalAxis2 = frame_a.GetColumn3(reference);
    settings.mLimitsMin = float(joint.slide_min - center);
    settings.mLimitsMax = float(joint.slide_max - center);
    constraints.emplace_back(settings.Create(b, a));
    return nullptr;
}

} // namespace

struct Hkx3JoltWorld {
    Hkx3JoltWorld(float step, uint32_t body_count, bool add_ground,
                  const uint8_t *permissions, uint32_t leaf_count)
        : step_seconds(step), states(body_count)
    {
        // Body-pair capacity remains bounded even in dense worlds.
        const uint32_t capacity = body_count + uint32_t(add_ground);
        const uint32_t contact_capacity = leaf_count + uint32_t(add_ground);
        for (JPH::ObjectLayer layer = 0; layer < layer_count; layer++) {
            broadphase_layers.MapObjectToBroadPhaseLayer(layer, JPH::BroadPhaseLayer(JPH::BroadPhaseLayer::Type(layer)));
            object_layers.EnableCollision(HKX3_JOLT_DYNAMIC, layer);
        }
        broadphase_filter = std::make_unique<JPH::ObjectVsBroadPhaseLayerFilterTable>(
            broadphase_layers, layer_count, object_layers, layer_count);
        group_filter = new JPH::GroupFilterTable(capacity);
        for (uint32_t row = 0; row < capacity; row++) {
            for (uint32_t column = 0; column < row; column++) {
                if (permissions[row * capacity + column] == 0) {
                    group_filter->DisableCollision(row, column);
                }
            }
        }
        const uint32_t pairs = std::clamp(capacity * (capacity - 1) / 2,
                                          uint32_t(16), max_active_pairs);
        const uint32_t contacts = std::clamp(contact_capacity * (contact_capacity - 1) / 2,
                                            uint32_t(16), max_active_pairs);
        physics.Init(capacity, 1, pairs, contacts, broadphase_layers, *broadphase_filter, object_layers);
        JPH::PhysicsSettings settings = physics.GetPhysicsSettings();
        settings.mPenetrationSlop = 0.005f;
        // Resolve the coupled joint and floor contacts before Jolt checks the island for rest.
        settings.mNumVelocitySteps = 17;
        settings.mNumPositionSteps = 6;
        physics.SetPhysicsSettings(settings);
        body_ids.reserve(body_count);
    }

    /** \brief Record immutable physical state from the Jolt body in ABI order before activation. */
    bool add_body(JPH::Body &body, const Hkx3JoltBodyV2 &authored)
    {
        auto &state = states[body_ids.size()];
        store_vector(state.center_of_mass, body.GetShape()->GetCenterOfMass());
        if (!vector_valid(state.center_of_mass)) {
            return false;
        }
        const JPH::Vec3 authored_com = vector3(authored.center_of_mass);
        if (std::sqrt(double((vector3(state.center_of_mass) - authored_com).LengthSq())) >
            2.0e-6 * (1.0 + authored_com.Length()))
        {
            return false;
        }
        if (body.IsDynamic()) {
            const auto &motion = *body.GetMotionProperties();
            state.mass = 1.0f / motion.GetInverseMass();
            constexpr double relative_tolerance = 2.0e-5;
            const double tensor_scale = std::max({authored.inertia[0], authored.inertia[4], authored.inertia[8]});
            if (!std::isfinite(state.mass) ||
                std::abs(double(state.mass) - authored.mass) > authored.mass * relative_tolerance)
            {
                return false;
            }
            const auto basis = JPH::Mat44::sRotation(motion.GetInertiaRotation());
            const auto inertia = basis * JPH::Mat44::sScale(motion.GetInverseInertiaDiagonal().Reciprocal()) *
                                 basis.Transposed();
            for (int row = 0; row < 3; row++) {
                for (int column = 0; column < 3; column++) {
                    const int lane = row * 3 + column;
                    const float value = inertia(row, column);
                    if (!std::isfinite(value) ||
                        std::abs(double(value) - authored.inertia[lane]) > tensor_scale * relative_tolerance)
                    {
                        return false;
                    }
                    state.inertia[lane] = value;
                }
            }
        }
        if (body.IsKinematic()) {
            keyframed_indices.push_back(uint32_t(body_ids.size()));
        }
        body_ids.push_back(body.GetID());
        physics.GetBodyInterface().AddBody(body.GetID(), body.IsStatic() ? JPH::EActivation::DontActivate : JPH::EActivation::Activate);
        return true;
    }

    const char *add_authored_body(const Hkx3JoltBodyV2 &input, const JPH::Shape *shape)
    {
        constexpr JPH::EMotionType motion_types[] = {JPH::EMotionType::Static, JPH::EMotionType::Kinematic,
                                                    JPH::EMotionType::Dynamic};
        JPH::BodyCreationSettings settings(shape, vector3(input.position), quaternion(input.rotation_xyzw),
                                           motion_types[input.motion_type], JPH::ObjectLayer(input.motion_type));
        settings.mCollisionGroup = JPH::CollisionGroup(group_filter.GetPtr(), preview_group, uint32_t(body_ids.size()));
        settings.mFriction = input.friction;
        settings.mRestitution = input.restitution;
        settings.mLinearDamping = input.linear_damping;
        settings.mAngularDamping = input.angular_damping;
        settings.mGravityFactor = input.gravity_factor;
        settings.mLinearVelocity = vector3(input.linear_velocity);
        settings.mAngularVelocity = vector3(input.angular_velocity);
        if (input.max_linear_speed != 0) {
            settings.mMaxLinearVelocity = input.max_linear_speed;
        }
        if (input.max_angular_speed != 0) {
            settings.mMaxAngularVelocity = input.max_angular_speed;
        }
        JPH::Vec3 inverse_moments;
        JPH::Quat axes;
        if (input.motion_type != HKX3_JOLT_FIXED) {
            settings.mOverrideMassProperties = JPH::EOverrideMassProperties::MassAndInertiaProvided;
            if (input.motion_type == HKX3_JOLT_DYNAMIC) {
                if (!authored_mass(input, settings.mMassPropertiesOverride, inverse_moments, axes)) {
                    return "invalid mass or centered inertia tensor";
                }
            }
            else {
                settings.mMassPropertiesOverride.mMass = 1.0f;
                settings.mMassPropertiesOverride.mInertia = JPH::Mat44::sIdentity();
            }
        }
        auto *body = physics.GetBodyInterface().CreateBody(settings);
        if (body == nullptr) {
            return "Jolt could not allocate the body";
        }
        if (body->IsDynamic()) {
            body->GetMotionProperties()->SetInverseInertia(inverse_moments, axes);
        }
        return add_body(*body, input) ? nullptr : "Jolt could not reproduce the authored COM or centered mass properties";
    }

    bool add_ground(const Hkx3JoltGroundV2 &input)
    {
        JPH::RefConst<JPH::Shape> shape = new JPH::BoxShape(vector3(input.half_extents), 0.0f);
        JPH::BodyCreationSettings settings(shape, vector3(input.position), quaternion(input.rotation_xyzw),
                                           JPH::EMotionType::Static, 0);
        settings.mFriction = input.friction;
        settings.mUserData = ground_tag;
        settings.mCollisionGroup = JPH::CollisionGroup(group_filter.GetPtr(), preview_group, uint32_t(body_ids.size()));
        const JPH::BodyID ground = physics.GetBodyInterface().CreateAndAddBody(settings, JPH::EActivation::DontActivate);
        physics.SetCombineRestitution([](const JPH::Body &a, const JPH::SubShapeID &,
                                         const JPH::Body &b, const JPH::SubShapeID &) {
            return a.GetUserData() == ground_tag || b.GetUserData() == ground_tag ? 0.0f :
                   std::max(a.GetRestitution(), b.GetRestitution());
        });
        return !ground.IsInvalid();
    }

    const char *add_drives(JPH::Body &a, JPH::Body &b, JPH::Mat44Arg frame_a, JPH::Mat44Arg frame_b,
                           const Hkx3JoltJointV4 &joint, JointConstraints &constraints,
                           uint32_t first, uint32_t end, uint32_t &failed_drive)
    {
        if (first == end) {
            return nullptr;
        }
        auto *native = constraints.empty() ? nullptr : constraints.front().GetPtr();
        const bool native_available = native != nullptr && native->GetSubType() == JPH::EConstraintSubType::Slider;
        const bool motor_on_axis = std::any_of(drive_lookup.begin() + first, drive_lookup.begin() + end,
            [&](uint32_t index) {
                const auto &drive = drives[index].source;
                return drives_native_axis(joint, drive) && drive.kind != HKX3_JOLT_DRIVE_FRICTION;
            });
        bool used_native = false;
        for (uint32_t offset = first; offset < end; offset++) {
            const uint32_t index = drive_lookup[offset];
            auto &binding = drives[index];
            const auto &drive = binding.source;
            if (!drive_enabled(drive)) {
                continue;
            }
            if (drive.kind != HKX3_JOLT_DRIVE_FRICTION) {
                // A motor can still drive a body below Jolt's sleep threshold.
                if (a.IsDynamic()) {
                    a.SetAllowSleeping(false);
                }
                if (b.IsDynamic()) {
                    b.SetAllowSleeping(false);
                }
            }
            if (native_available && !used_native && drives_native_axis(joint, drive) &&
                drive.flags == HKX3_JOLT_DRIVE_ENABLED &&
                ((drive.kind == HKX3_JOLT_DRIVE_VELOCITY && drive.tau == 1.0f) ||
                 (drive.kind == HKX3_JOLT_DRIVE_FRICTION && !motor_on_axis)))
            {
                bind_native_drive(binding, static_cast<JPH::SliderConstraint &>(*native));
                used_native = true;
                continue;
            }
            if (const char *issue = create_drive_row(a, b, frame_a, frame_b, joint, drive, binding.constraint)) {
                failed_drive = index;
                return issue;
            }
            if (binding.constraint == nullptr) {
                failed_drive = index;
                return "could not create an active drive row";
            }
            constraints.push_back(binding.constraint);
        }
        return nullptr;
    }

    const char *add_joint(const Hkx3JoltJointV4 &joint, uint32_t index,
                          uint32_t first_drive, uint32_t end_drive, uint32_t &failed_drive)
    {
        const JPH::BodyID endpoints[] = {body_ids[joint.body_a], body_ids[joint.body_b]};
        JPH::BodyLockMultiWrite lock(physics.GetBodyLockInterface(), endpoints, 2);
        auto *a = lock.GetBody(0);
        auto *b = lock.GetBody(1);
        if (a == nullptr || b == nullptr) {
            return "could not access both authored joint endpoints";
        }
        JointConstraints constraints;
        if (joint.kind == HKX3_JOLT_JOINT_POINT) {
            add_point(*a, *b, JPH::Mat44::sTranslation(vector3(joint.position_a)),
                      JPH::Mat44::sTranslation(vector3(joint.position_b)), constraints);
        }
        else {
            const bool angular_only = pivotless(joint);
            const auto frame_a = JPH::Mat44::sRotationTranslation(quaternion(joint.rotation_a_xyzw),
                angular_only ? JPH::Vec3::sZero() : vector3(joint.position_a));
            const auto frame_b = JPH::Mat44::sRotationTranslation(quaternion(joint.rotation_b_xyzw),
                angular_only ? JPH::Vec3::sZero() : vector3(joint.position_b));
            const char *issue;
            switch (joint.kind) {
            case HKX3_JOLT_JOINT_HINGE:
                issue = add_hinge(*a, *b, frame_a, frame_b, joint, constraints);
                break;
            case HKX3_JOLT_JOINT_SLIDER:
                issue = add_slider(*a, *b, frame_a, frame_b, joint, constraints);
                break;
            case HKX3_JOLT_JOINT_RAGDOLL:
                add_point(*a, *b, frame_a, frame_b, constraints);
                [[fallthrough]];
            default:
                issue = create_angular_joint(*a, *b, frame_a, frame_b, joint, constraints);
                break;
            }
            if (issue != nullptr) {
                return issue;
            }
            if (const char *drive_error = add_drives(*a, *b, frame_a, frame_b, joint, constraints,
                                                    first_drive, end_drive, failed_drive))
            {
                return drive_error;
            }
        }
        lock.ReleaseLocks();
        for (auto &constraint : constraints) {
            if (constraint->GetSubType() == JPH::EConstraintSubType::User1) {
                angular_checks.push_back({index, constraint});
            }
            physics.AddConstraint(constraint.GetPtr());
        }
        return nullptr;
    }

    bool capture_states()
    {
        for (size_t index = 0; index < body_ids.size(); index++) {
            const JPH::BodyLockRead lock(physics.GetBodyLockInterface(), body_ids[index]);
            if (!lock.Succeeded()) {
                return false;
            }
            const JPH::Body &body = lock.GetBody();
            const auto position = body.GetPosition();
            const auto rotation = body.GetRotation();
            auto &state = states[index];
            auto &pose = state.pose;
            pose = {{position.GetX(), position.GetY(), position.GetZ()},
                    {rotation.GetX(), rotation.GetY(), rotation.GetZ(), rotation.GetW()}};
            store_vector(state.linear_velocity, body.GetLinearVelocity());
            store_vector(state.angular_velocity, body.GetAngularVelocity());
            if (!vector_valid(pose.position) || !rotation_valid(pose.rotation_xyzw) ||
                !vector_valid(state.linear_velocity, 2 * component_limit) ||
                !vector_valid(state.angular_velocity, 2 * component_limit))
            {
                return false;
            }
        }
        return true;
    }

    const float step_seconds;
    bool failed = false;
    std::vector<Hkx3JoltBodyStateV2> states;
    static constexpr uint32_t layer_count = HKX3_JOLT_DYNAMIC + 1;
    JPH::BroadPhaseLayerInterfaceTable broadphase_layers{layer_count, layer_count};
    JPH::ObjectLayerPairFilterTable object_layers{layer_count};
    std::unique_ptr<JPH::ObjectVsBroadPhaseLayerFilterTable> broadphase_filter;
    JPH::Ref<JPH::GroupFilterTable> group_filter;
    std::unique_ptr<OccurrenceFilter> occurrences;
    JPH::PhysicsSystem physics;
    JPH::JobSystemSingleThreaded jobs{JPH::cMaxPhysicsJobs};
    StepMemory memory;
    std::vector<JPH::BodyID> body_ids;
    std::vector<uint32_t> keyframed_indices;
    struct AngularCheck {
        uint32_t joint_index;
        JPH::Ref<JPH::TwoBodyConstraint> constraint;
    };
    std::vector<AngularCheck> angular_checks;
    std::vector<DriveBinding> drives;
    std::vector<uint32_t> drive_lookup;
};

uint32_t hkx3_jolt_abi_version(void) noexcept
{
    return 6;
}

uint32_t hkx3_jolt_world_create_v5(const Hkx3JoltWorldConfigV1 *config, uint32_t config_size,
                                     const Hkx3JoltBodyV2 *bodies, uint32_t body_size, uint32_t body_count,
                                     const Hkx3JoltLeafV2 *leaves, uint32_t leaf_size, uint32_t leaf_count,
                                     const float *vertices, uint32_t vertex_count,
                                     const Hkx3JoltGroundV2 *ground, uint32_t ground_size,
                                     const uint8_t *body_pairs, uint32_t body_pair_count,
                                     const uint8_t *leaf_pairs, uint32_t leaf_pair_count,
                                     const Hkx3JoltJointV4 *joints, uint32_t joint_size, uint32_t joint_count,
                                     const Hkx3JoltDriveV5 *drive_records, uint32_t drive_size, uint32_t drive_count,
                                     Hkx3JoltWorld **world, char *error, uint32_t error_size) noexcept
{
    if (!diagnostic_valid(error, error_size)) {
        return HKX3_JOLT_INVALID_INPUT;
    }
    if (world == nullptr || *world != nullptr) {
        return report(error, error_size, HKX3_JOLT_INVALID_INPUT, "Supply an initially null world handle slot.");
    }
    if (config == nullptr || config_size != sizeof(*config) || bodies == nullptr || body_size != sizeof(*bodies) ||
        leaves == nullptr || leaf_size != sizeof(*leaves) || ground_size != (ground == nullptr ? 0 : sizeof(*ground)) ||
        (vertex_count != 0 && vertices == nullptr))
    {
        return report(error, error_size, HKX3_JOLT_INVALID_INPUT, "Invalid authored world configuration, collider, or ground buffer layout.");
    }
    if (body_count == 0 || body_count > max_bodies || leaf_count == 0 || leaf_count > max_leaves || vertex_count > max_vertices) {
        return report(error, error_size, HKX3_JOLT_INVALID_INPUT, "Body, leaf, or vertex count is outside the supported range.");
    }
    if (joint_count > max_joints || (joint_count == 0 && (joint_size != 0 || joints != nullptr)) ||
        (joint_count != 0 && (joint_size != sizeof(*joints) || joints == nullptr)))
    {
        return report(error, error_size, HKX3_JOLT_INVALID_INPUT, "Invalid joint buffer layout or count.");
    }
    if (drive_count > max_drives || (drive_count == 0 && (drive_size != 0 || drive_records != nullptr)) ||
        (drive_count != 0 && (drive_size != sizeof(*drive_records) || drive_records == nullptr)))
    {
        return report(error, error_size, HKX3_JOLT_INVALID_INPUT, "Invalid drive buffer layout or count.");
    }
    if (!config_valid(*config)) {
        return report(error, error_size, HKX3_JOLT_INVALID_INPUT, "Gravity must be finite and the fixed step must be positive and at most one second.");
    }
    if (ground != nullptr && (!vector_valid(ground->position) || !rotation_valid(ground->rotation_xyzw) ||
                              !extents_valid(ground->half_extents) || !nonnegative(ground->friction)))
    {
        return report(error, error_size, HKX3_JOLT_INVALID_INPUT, "Invalid ground pose, half extents, or friction.");
    }
    if (!pair_matrix_valid(body_pairs, body_pair_count, body_count + uint32_t(ground != nullptr))) {
        return report(error, error_size, HKX3_JOLT_INVALID_INPUT, "Invalid body pair matrix; provide symmetric byte permissions with a zero diagonal.");
    }
    if ((leaf_pairs != nullptr || leaf_pair_count != 0) &&
        !pair_matrix_valid(leaf_pairs, leaf_pair_count, leaf_count + uint32_t(ground != nullptr)))
    {
        return report(error, error_size, HKX3_JOLT_INVALID_INPUT, "Invalid leaf pair matrix; provide symmetric byte permissions with a zero diagonal.");
    }
    std::array<bool, max_leaves> assigned_leaves{};
    uint32_t assigned_count = 0;
    for (uint32_t index = 0; index < body_count; index++) {
        const auto &body = bodies[index];
        if (const char *issue = authored_body_issue(body, leaf_count)) {
            return report_body(error, error_size, HKX3_JOLT_INVALID_INPUT, index, issue);
        }
        if (body.motion_type == HKX3_JOLT_DYNAMIC) {
            JPH::MassProperties mass;
            JPH::Vec3 inverse_moments;
            JPH::Quat axes;
            if (!authored_mass(body, mass, inverse_moments, axes)) {
                return report_body(error, error_size, HKX3_JOLT_INVALID_INPUT, index, "invalid mass or centered inertia tensor");
            }
        }
        for (uint32_t leaf = 0; leaf < body.leaf_count; leaf++) {
            const uint32_t leaf_index = body.first_leaf + leaf;
            if (assigned_leaves[leaf_index]) {
                return report_body(error, error_size, HKX3_JOLT_INVALID_INPUT, index,
                                   "occurrence is already assigned to another body", leaf);
            }
            assigned_leaves[leaf_index] = true;
            assigned_count++;
            if (const char *issue = leaf_issue(leaves[leaf_index], vertices, vertex_count)) {
                return report_body(error, error_size, HKX3_JOLT_INVALID_INPUT, index, issue, leaf);
            }
        }
    }
    if (assigned_count != leaf_count) {
        return report(error, error_size, HKX3_JOLT_INVALID_INPUT, "Every occurrence must belong to exactly one body.");
    }
    for (uint32_t index = 0; index < joint_count; index++) {
        if (const char *issue = joint_issue(joints[index], body_count)) {
            return report_joint(error, error_size, HKX3_JOLT_INVALID_INPUT, index, issue);
        }
    }
    for (uint32_t index = 0; index < drive_count; index++) {
        const auto &drive = drive_records[index];
        if (const char *issue = drive_issue(drive, joints, joint_count)) {
            return report_drive(error, error_size, HKX3_JOLT_INVALID_INPUT, drive.joint_index, drive.slot, issue);
        }
    }

    try {
        std::vector<uint32_t> drive_lookup(drive_count);
        std::iota(drive_lookup.begin(), drive_lookup.end(), uint32_t(0));
        std::sort(drive_lookup.begin(), drive_lookup.end(), [&](uint32_t a, uint32_t b) {
            return drive_key(drive_records[a]) < drive_key(drive_records[b]);
        });
        for (uint32_t index = 1; index < drive_count; index++) {
            const auto &drive = drive_records[drive_lookup[index]];
            if (drive_key(drive) == drive_key(drive_records[drive_lookup[index - 1]])) {
                return report_drive(error, error_size, HKX3_JOLT_INVALID_INPUT, drive.joint_index, drive.slot,
                                    "duplicate authored drive slot");
            }
        }
        get_runtime();
        auto initial = std::make_unique<Hkx3JoltWorld>(config->step_seconds, body_count, ground != nullptr,
                                                       body_pairs, leaf_count);
        initial->drive_lookup = std::move(drive_lookup);
        initial->drives.reserve(drive_count);
        for (uint32_t index = 0; index < drive_count; index++) {
            initial->drives.push_back({drive_records[index], nullptr, 0});
        }
        initial->physics.SetGravity(vector3(config->gravity));
        if (leaf_pairs != nullptr) {
            initial->occurrences = std::make_unique<OccurrenceFilter>(bodies, body_count, leaf_count,
                                                                     ground != nullptr, leaf_pairs);
            initial->physics.SetSimShapeFilter(initial->occurrences.get());
        }
        LeafShapes shapes;
        for (uint32_t index = 0; index < body_count; index++) {
            const auto &body = bodies[index];
            uint32_t leaf_index;
            std::string issue;
            auto shape = create_authored_shape(body, leaves, vertices, shapes, leaf_index, issue);
            if (shape == nullptr) {
                return report_body(error, error_size, HKX3_JOLT_INVALID_INPUT, index, issue.c_str(),
                                   leaf_index < body.leaf_count ? leaf_index : UINT32_MAX);
            }
            if (const char *failure = initial->add_authored_body(body, shape.GetPtr())) {
                return report_body(error, error_size, HKX3_JOLT_RUNTIME_FAILURE, index, failure);
            }
        }
        if (ground != nullptr && !initial->add_ground(*ground)) {
            return report(error, error_size, HKX3_JOLT_RUNTIME_FAILURE, "Jolt could not create the ground body.");
        }
        uint32_t first_drive = 0;
        for (uint32_t index = 0; index < joint_count; index++) {
            uint32_t end_drive = first_drive;
            while (end_drive < drive_count &&
                   drive_records[initial->drive_lookup[end_drive]].joint_index == index)
            {
                end_drive++;
            }
            uint32_t failed_drive = UINT32_MAX;
            if (const char *issue = initial->add_joint(joints[index], index, first_drive, end_drive, failed_drive)) {
                return failed_drive == UINT32_MAX
                    ? report_joint(error, error_size, HKX3_JOLT_INVALID_INPUT, index, issue)
                    : report_drive(error, error_size, HKX3_JOLT_INVALID_INPUT, index, drive_records[failed_drive].slot, issue);
            }
            first_drive = end_drive;
        }
        initial->physics.OptimizeBroadPhase();
        if (!initial->capture_states()) {
            return report(error, error_size, HKX3_JOLT_RUNTIME_FAILURE, "Jolt produced an invalid initial pose or velocity.");
        }
        *world = initial.release();
        return report(error, error_size, HKX3_JOLT_OK, "");
    }
    catch (const std::bad_alloc &) {
        return report(error, error_size, HKX3_JOLT_RUNTIME_FAILURE, "Insufficient memory for the Jolt world.");
    }
    catch (...) {
        return report(error, error_size, HKX3_JOLT_RUNTIME_FAILURE, "Jolt world initialization failed.");
    }
}

static uint32_t drive_index(const Hkx3JoltWorld &world, DriveKey key) noexcept
{
    const auto match = std::lower_bound(world.drive_lookup.begin(), world.drive_lookup.end(), key,
        [&](uint32_t index, DriveKey value) { return drive_key(world.drives[index].source) < value; });
    return match != world.drive_lookup.end() && drive_key(world.drives[*match].source) == key ? *match : UINT32_MAX;
}

uint32_t hkx3_jolt_world_set_drive_targets_v5(Hkx3JoltWorld *world, const Hkx3JoltDriveTargetV5 *targets,
                                             uint32_t target_size, uint32_t target_count, float interval_seconds,
                                             char *error, uint32_t error_size) noexcept
{
    if (!diagnostic_valid(error, error_size)) {
        return HKX3_JOLT_INVALID_INPUT;
    }
    if (world == nullptr || target_count > world->drives.size() ||
        (target_count == 0 && (targets != nullptr || target_size != 0)) ||
        (target_count != 0 && (targets == nullptr || target_size != sizeof(*targets))) ||
        !std::isnormal(interval_seconds) || interval_seconds <= 0)
    {
        return report(error, error_size, HKX3_JOLT_INVALID_INPUT, "Invalid drive sample layout, count, or interval.");
    }
    if (world->failed) {
        return report(error, error_size, HKX3_JOLT_RUNTIME_FAILURE, "The failed Jolt world cannot accept drive samples.");
    }

    std::array<bool, max_drives> updated{};
    for (uint32_t index = 0; index < target_count; index++) {
        const auto &target = targets[index];
        const uint32_t binding_index = drive_index(*world, {target.joint_index, target.slot});
        if (binding_index == UINT32_MAX || updated[binding_index]) {
            return report_drive(error, error_size, HKX3_JOLT_INVALID_INPUT, target.joint_index, target.slot,
                                "unknown or duplicate target sample slot");
        }
        auto &binding = world->drives[binding_index];
        updated[binding_index] = true;
        if (binding.constraint == nullptr || binding.source.kind == HKX3_JOLT_DRIVE_FRICTION) {
            return report_drive(error, error_size, HKX3_JOLT_INVALID_INPUT, target.joint_index, target.slot,
                                "target updates require an enabled motor");
        }
        if (binding.constraint->GetSubType() == JPH::EConstraintSubType::User2) {
            if (const char *issue = validate_drive_target(*binding.constraint, target, interval_seconds)) {
                return report_drive(error, error_size, HKX3_JOLT_INVALID_INPUT, target.joint_index, target.slot, issue);
            }
        }
        else if (!std::isfinite(target.target) || std::abs(target.target) > component_limit) {
            return report_drive(error, error_size, HKX3_JOLT_INVALID_INPUT, target.joint_index, target.slot,
                                "invalid target speed");
        }
    }

    for (uint32_t index = 0; index < target_count; index++) {
        const auto &target = targets[index];
        auto &binding = world->drives[drive_index(*world, {target.joint_index, target.slot})];
        if (binding.constraint->GetSubType() == JPH::EConstraintSubType::User2) {
            set_drive_target(*binding.constraint, target, interval_seconds);
        }
        else {
            binding.native_target_rate = target.target;
            static_cast<JPH::SliderConstraint &>(*binding.constraint).SetTargetVelocity(target.target);
        }
        world->physics.GetBodyInterface().ActivateConstraint(binding.constraint.GetPtr());
    }
    return report(error, error_size, HKX3_JOLT_OK, "");
}

uint32_t hkx3_jolt_world_read_drive_states_v5(const Hkx3JoltWorld *world, Hkx3JoltDriveStateV5 *states,
                                             uint32_t state_size, uint32_t state_count,
                                             char *error, uint32_t error_size) noexcept
{
    if (!diagnostic_valid(error, error_size)) {
        return HKX3_JOLT_INVALID_INPUT;
    }
    if (world == nullptr || state_count != world->drives.size() ||
        (state_count == 0 && (states != nullptr || state_size != 0)) ||
        (state_count != 0 && (states == nullptr || state_size != sizeof(*states))))
    {
        return report(error, error_size, HKX3_JOLT_INVALID_INPUT, "Invalid drive state buffer layout or count.");
    }
    if (world->failed) {
        return report(error, error_size, HKX3_JOLT_RUNTIME_FAILURE, "The failed Jolt world has no readable result.");
    }
    for (uint32_t index = 0; index < state_count; index++) {
        const auto &binding = world->drives[index];
        auto &state = states[index];
        state = {binding.source.joint_index, binding.source.slot, 0, binding.native_target_rate};
        if (binding.constraint == nullptr) {
            continue;
        }
        switch (binding.constraint->GetSubType()) {
        case JPH::EConstraintSubType::Slider:
            state.applied_impulse = static_cast<const JPH::SliderConstraint &>(*binding.constraint).GetTotalLambdaMotor();
            break;
        default:
            read_drive_state(*binding.constraint, state);
            break;
        }
    }
    return report(error, error_size, HKX3_JOLT_OK, "");
}

static uint32_t step_world(Hkx3JoltWorld *world, uint32_t step_count, const KinematicTarget *targets,
                           char *error, uint32_t error_size) noexcept
{
    try {
        for (uint32_t index = 0; index < step_count; index++) {
            if (targets != nullptr) {
                const float fraction = float(index + 1) / float(step_count);
                for (uint32_t body_index : world->keyframed_indices) {
                    const auto &target = targets[body_index];
                    const JPH::Vec3 position = target.start_position * (1.0f - fraction) + target.end_position * fraction;
                    const JPH::Quat rotation = target.start_rotation.SLERP(target.end_rotation, fraction).Normalized();
                    world->physics.GetBodyInterface().MoveKinematic(world->body_ids[body_index], position,
                                                                   rotation, world->step_seconds);
                }
            }
            const JPH::EPhysicsUpdateError status = world->physics.Update(
                world->step_seconds, 1, &world->memory, &world->jobs);
            if (world->occurrences != nullptr && world->occurrences->invalid_path()) {
                world->failed = true;
                return report(error, error_size, HKX3_JOLT_RUNTIME_FAILURE, "Jolt reported an unresolved collider occurrence during contact filtering.");
            }
            if (status != JPH::EPhysicsUpdateError::None) {
                world->failed = true;
                if (error != nullptr) {
                    std::snprintf(error, error_size, "Jolt contact capacity exceeded during step %u (flags %u).",
                                  index + 1, static_cast<uint32_t>(status));
                }
                return HKX3_JOLT_RUNTIME_FAILURE;
            }
            for (const auto &check : world->angular_checks) {
                if (const char *issue = angular_joint_issue(*check.constraint)) {
                    world->failed = true;
                    return report_joint(error, error_size, HKX3_JOLT_RUNTIME_FAILURE, check.joint_index, issue);
                }
            }
            if (!world->capture_states()) {
                world->failed = true;
                return report(error, error_size, HKX3_JOLT_RUNTIME_FAILURE, "Jolt produced an invalid simulated pose.");
            }
        }
        return report(error, error_size, HKX3_JOLT_OK, "");
    }
    catch (...) {
        world->failed = true;
        return report(error, error_size, HKX3_JOLT_RUNTIME_FAILURE, "Jolt could not complete a fixed step.");
    }
}

uint32_t hkx3_jolt_world_step(Hkx3JoltWorld *world, uint32_t step_count,
                             char *error, uint32_t error_size) noexcept
{
    if (!diagnostic_valid(error, error_size)) {
        return HKX3_JOLT_INVALID_INPUT;
    }
    if (world == nullptr || step_count == 0 || step_count > max_steps_per_call) {
        return report(error, error_size, HKX3_JOLT_INVALID_INPUT, "Supply a live world and between 1 and 65536 fixed steps.");
    }
    if (world->failed) {
        return report(error, error_size, HKX3_JOLT_RUNTIME_FAILURE, "The Jolt world has failed. Destroy it before retrying.");
    }
    if (!world->keyframed_indices.empty()) {
        return report(error, error_size, HKX3_JOLT_INVALID_INPUT, "Keyframed bodies require explicit step targets.");
    }
    return step_world(world, step_count, nullptr, error, error_size);
}

uint32_t hkx3_jolt_world_step_targets_v3(Hkx3JoltWorld *world, uint32_t step_count,
                                        const Hkx3JoltTargetV3 *targets, uint32_t target_size,
                                        uint32_t target_count, char *error, uint32_t error_size) noexcept
{
    if (!diagnostic_valid(error, error_size)) {
        return HKX3_JOLT_INVALID_INPUT;
    }
    if (world == nullptr || step_count == 0 || step_count > max_steps_per_call) {
        return report(error, error_size, HKX3_JOLT_INVALID_INPUT, "Supply a live world and between 1 and 65536 fixed steps.");
    }
    if (world->failed) {
        return report(error, error_size, HKX3_JOLT_RUNTIME_FAILURE, "The Jolt world has failed. Destroy it before retrying.");
    }
    if (target_count != world->keyframed_indices.size() ||
        (target_count == 0 && (targets != nullptr || target_size != 0)) ||
        (target_count != 0 && (targets == nullptr || target_size != sizeof(*targets))))
    {
        return report(error, error_size, HKX3_JOLT_INVALID_INPUT, "Supply exactly one well-formed target per keyframed body.");
    }
    if (target_count == 0) {
        return step_world(world, step_count, nullptr, error, error_size);
    }

    std::array<bool, max_bodies> assigned{};
    std::array<KinematicTarget, max_bodies> prepared;
    const double duration = double(world->step_seconds) * step_count;
    for (uint32_t index = 0; index < target_count; index++) {
        const auto &input = targets[index];
        const uint32_t body = input.body_index;
        if (!std::binary_search(world->keyframed_indices.begin(), world->keyframed_indices.end(), body)) {
            return report_body(error, error_size, HKX3_JOLT_INVALID_INPUT, body, "target does not reference a keyframed body");
        }
        if (assigned[body] || !vector_valid(input.position) || !rotation_valid(input.rotation_xyzw)) {
            return report_body(error, error_size, HKX3_JOLT_INVALID_INPUT, body, "duplicate target or invalid target pose");
        }
        assigned[body] = true;
        const auto &state = world->states[body];
        auto &target = prepared[body];
        target = {vector3(state.pose.position), vector3(input.position), quaternion(state.pose.rotation_xyzw),
                  quaternion(input.rotation_xyzw)};

        const JPH::Quat rotation_delta = target.end_rotation * target.start_rotation.Conjugated();
        const double angle = 2 * std::atan2(double(rotation_delta.GetXYZ().Length()),
                                           std::abs(double(rotation_delta.GetW())));
        const double distance = (target.end_position - target.start_position).Length() +
                                angle * vector3(state.center_of_mass).Length();
        if (angle / duration > component_limit || distance / duration > component_limit) {
            return report_body(error, error_size, HKX3_JOLT_INVALID_INPUT, body, "target requires a velocity outside the supported range");
        }
    }
    return step_world(world, step_count, prepared.data(), error, error_size);
}

uint32_t hkx3_jolt_world_read_poses(const Hkx3JoltWorld *world, Hkx3JoltPoseV1 *poses, uint32_t pose_size,
                                   uint32_t pose_count, char *error, uint32_t error_size) noexcept
{
    if (!diagnostic_valid(error, error_size)) {
        return HKX3_JOLT_INVALID_INPUT;
    }
    if (world == nullptr || poses == nullptr || pose_size != sizeof(Hkx3JoltPoseV1) ||
        pose_count != world->states.size())
    {
        return report(error, error_size, HKX3_JOLT_INVALID_INPUT, "Invalid pose buffer layout or count.");
    }
    if (world->failed) {
        return report(error, error_size, HKX3_JOLT_RUNTIME_FAILURE, "The failed Jolt world has no readable result.");
    }
    for (uint32_t index = 0; index < pose_count; index++) {
        poses[index] = world->states[index].pose;
    }
    return report(error, error_size, HKX3_JOLT_OK, "");
}

uint32_t hkx3_jolt_world_read_body_states_v2(const Hkx3JoltWorld *world, Hkx3JoltBodyStateV2 *states,
                                            uint32_t state_size, uint32_t state_count,
                                            char *error, uint32_t error_size) noexcept
{
    if (!diagnostic_valid(error, error_size)) {
        return HKX3_JOLT_INVALID_INPUT;
    }
    if (world == nullptr || states == nullptr || state_size != sizeof(*states) || state_count != world->states.size()) {
        return report(error, error_size, HKX3_JOLT_INVALID_INPUT, "Invalid body state buffer layout or count.");
    }
    if (world->failed) {
        return report(error, error_size, HKX3_JOLT_RUNTIME_FAILURE, "The failed Jolt world has no readable result.");
    }
    std::memcpy(states, world->states.data(), sizeof(*states) * state_count);
    return report(error, error_size, HKX3_JOLT_OK, "");
}

void hkx3_jolt_world_destroy(Hkx3JoltWorld **world) noexcept
{
    if (world != nullptr) {
        Hkx3JoltWorld *owned = *world;
        *world = nullptr;
        delete owned;
    }
}
