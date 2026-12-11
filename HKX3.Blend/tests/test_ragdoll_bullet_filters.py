# SPDX-License-Identifier: GPL-3.0-only

"""Exercise HKX contact eligibility through the installed native Bullet preview."""

from contextlib import closing
from importlib import import_module
from math import isclose

import bpy
from mathutils import Matrix


FPS = 60
RELEASE = 10
END = RELEASE + 100
RADIUS = 0.2
BLOCK_TOP = 2.0
DROP_HEIGHT = 3.2


def body(name, layer, *, group=0, subsystem=0, excludes=0, response="simpleContact", box=False, fixed=False):
    shape = ({"kind": "box", "halfExtentsMetres": (0.4, 0.4, 0.2), "convexRadiusMetres": 0.0}
             if box else {"kind": "sphere", "radiusMetres": RADIUS})
    frame = {"translationMetres": (0, 0, 0), "rotationXyzw": (0, 0, 0, 1)}
    inertia = ((2, 0, 0), (0, 2, 0), (0, 0, 3.2)) if box else ((0.016, 0, 0), (0, 0.016, 0), (0, 0, 0.016))
    return {
        "objectId": name, "name": name, "motionType": "fixed" if fixed else "dynamic",
        "massKilograms": None if fixed else (30.0 if box else 1.0), "centerOfMassMetres": (0, 0, 0),
        "linearDamping": 0.0, "angularDamping": 0.0, "friction": 0.0, "restitution": 0.0,
        "gravityMultiplier": 1.0, "timeFactor": 1.0,
        "inertiaAtCenterOfMassKgM2": None if fixed else inertia,
        "shape": shape, "contactLeaves": [{"shapeObjectId": f"{name} shape", "occurrencePath": "$",
                                           "frame": frame, "shape": shape}],
        "responseType": response,
        "filter": {"layer": layer, "systemGroup": group, "subsystemId": subsystem,
                   "subsystemDontCollideWith": excludes},
    }


def start(solver, fixtures, collision_filter, ground, *, joints=()):
    physics = {"schemaVersion": 1, "bodies": [record for record, _ in fixtures], "joints": joints,
               "warnings": [], "collisionFilter": collision_filter}
    targets = {record["objectId"]: Matrix.Translation(position) for record, position in fixtures}
    return solver.create_simulation(bpy.context, physics, {RELEASE: targets}, RELEASE, FPS,
                                    ground=ground, native_bodies=True)


def check_height(poses, name, expected):
    actual = poses[name].translation.z
    assert isclose(actual, expected, abs_tol=0.009), (name, actual, expected)


def check_filter_variants(solver, ground):
    cases = [
        ("high layer allowed", body("high layer allowed", 31), body("high allowed box", 7, box=True, fixed=True)),
        ("layer denied", body("layer denied", 31), body("layer denied box", 8, box=True, fixed=True)),
        ("group allowed", body("group allowed", 31, group=17, subsystem=1),
         body("group allowed box", 8, group=17, subsystem=2, box=True, fixed=True)),
        ("group denied", body("group denied", 31, group=21, subsystem=4),
         body("group denied box", 7, group=21, subsystem=5, excludes=4, box=True, fixed=True)),
        ("no response", body("no response", 31, response="none"), body("no response box", 7, box=True, fixed=True)),
    ]
    fixtures = []
    for index, (_, probe, blocker) in enumerate(cases):
        x = 2.0 * index
        fixtures.extend(((probe, (x, 0, DROP_HEIGHT)), (blocker, (x, 0, BLOCK_TOP - 0.2))))

    # Use the same geometry for all policies so the contacts alone can change the result.
    masks = [0] * 32
    masks[7], masks[31] = 1 << 31, 1 << 7
    group_support = {"high layer allowed", "group allowed"}
    null_support = {name for name, _, _ in cases[:-1]}
    for collision_filter, supported in (({"kind": "group", "layerMasks": masks}, group_support),
                                        ({"kind": "null"}, null_support), ({"kind": "default"}, set())):
        with closing(start(solver, fixtures, collision_filter, ground)) as session:
            assert session.backend == "Blender rigid bodies"
            poses = session.body_poses(END)
            for name, _, _ in cases[:-1]:
                check_height(poses, name, BLOCK_TOP + RADIUS if name in supported else RADIUS)
            # It has finite mass and falls through both solids, including the synthetic ground.
            assert poses["no response"].translation.z < -5, collision_filter


def check_linked_pair(solver):
    probe = body("jointed probe", 31)
    blocker = body("jointed blocker", 7, box=True, fixed=True)
    fixtures = [(probe, (0, 0, 2)), (blocker, (0, 0, 2))]
    frame = probe["contactLeaves"][0]["frame"]
    joint = {"objectId": "joint", "name": "Jointed pair", "kind": "point",
             "bodyAObjectId": probe["objectId"], "bodyBObjectId": blocker["objectId"], "frameA": frame, "frameB": frame}
    for kind, disabled in (("null", False), ("default", True)):
        with closing(start(solver, fixtures, {"kind": kind}, None, joints=(joint,))):
            constraint = bpy.data.objects[joint["name"]].rigid_body_constraint
            assert constraint.enabled and constraint.disable_collisions == disabled, kind


def check_large_pair_graph(solver, ground):
    # Contacts are allowed across this bipartite graph only. Each mask bit can encode at most
    # one edge without also admitting a forbidden pair, so Blender's 20 bits cannot encode it.
    left_size, right_size = 10, 11
    body_count = left_size + right_size
    masks = [0] * 32
    fixtures = []
    for index in range(left_size):
        masks[index] = sum(1 << layer for layer in range(left_size, body_count))
        x = (index - 4) * 0.03 if index < left_size - 1 else 1.2
        fixtures.append((body(f"probe {index}", index), (x, 0, DROP_HEIGHT)))
    for index in range(right_size):
        layer = left_size + index
        masks[layer] = (1 << left_size) - 1
        # All right-side bodies are dynamic, including the box supporting the overlapping probes.
        fixtures.append((body(f"platform {index}", layer, box=True), (3.0 * index, 0, 0.2)))

    # The isolated probe has no physical overlap beyond the floor and supplies a free-flight control.
    control_name = f"probe {left_size - 1}"
    with closing(start(solver, fixtures, {"kind": "group", "layerMasks": masks}, ground)) as session:
        world, = [scene.rigidbody_world for scene in bpy.data.scenes if scene.name.startswith("HKX Ragdoll Preview")]
        exclusions = [obj.rigid_body_constraint for obj in world.constraints.objects]
        assert exclusions and all(item.type == "GENERIC" and item.disable_collisions and not item.enabled
                                  for item in exclusions)
        assert any(item.object1.name.startswith("probe ") and item.object2.name.startswith("probe ")
                   for item in exclusions)
        for frame in range(RELEASE + 1, RELEASE + 30):
            poses = session.body_poses(frame)
            control_z = poses[control_name].translation.z
            for probe, (x, _, _) in fixtures[:left_size - 1]:
                position = poses[probe["objectId"]].translation
                assert abs(position.z - control_z) < 2e-5 and abs(position.x - x) < 2e-5 and abs(position.y) < 2e-5, (
                    frame, probe["objectId"], tuple(position), control_z)
        poses = session.body_poses(END)
        for probe, _ in fixtures[:left_size - 1]:
            check_height(poses, probe["objectId"], 0.4 + RADIUS)
        check_height(poses, control_name, RADIUS)
        for platform, _ in fixtures[left_size:]:
            check_height(poses, platform["objectId"], 0.2)


def scene_state():
    scene = bpy.context.scene
    return (scene, scene.frame_current, scene.rigidbody_world,
            *(tuple(group.keys()) for group in (bpy.data.scenes, bpy.data.collections, bpy.data.objects,
                                                bpy.data.actions, bpy.data.meshes)))


def check_rejected_filters(solver, ground):
    fixtures = [(body("drop", 31), (0, 0, DROP_HEIGHT))]
    before = scene_state()
    asymmetric = [0] * 32
    asymmetric[31] = 1 << 7
    for invalid, diagnostic in (({"kind": "group", "layerMasks": [0] * 31}, "32"),
                                ({"kind": "group", "layerMasks": asymmetric}, "symmetric"),
                                ({"kind": "unsupported", "nativeType": "hkpCollisionFilterList"}, "hkpCollisionFilterList")):
        try:
            session = start(solver, fixtures, invalid, ground)
        except (RuntimeError, ValueError) as error:
            assert diagnostic.lower() in str(error).lower(), error
        else:
            session.close()
            raise AssertionError(f"Accepted an unsupported collision filter {invalid!r}")
        assert scene_state() == before, invalid


def run(module):
    if not bpy.types.RigidBodyObject.bl_rna.functions.get("set_inertia_override_v1"):
        return
    solver = import_module(f"{module}.ragdoll_solver")
    ground_type = import_module(f"{module}.ragdoll_ground").Ground
    ground_frame = tuple(tuple(row) for row in Matrix.Translation((0, 0, -0.1)))
    ground = ground_type((50.0, 5.0, 0.1), ground_frame)
    scene = bpy.context.scene
    frame_end = scene.frame_end
    scene.frame_end = max(END, frame_end)
    try:
        before = scene_state()
        check_filter_variants(solver, ground)
        check_linked_pair(solver)
        check_large_pair_graph(solver, ground)
        check_rejected_filters(solver, ground)
        assert scene_state() == before
    finally:
        scene.frame_end = frame_end
