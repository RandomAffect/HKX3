# SPDX-License-Identifier: GPL-3.0-only

"""! Exercise verified HKX body inputs through the installed Jolt ABI."""

from importlib import import_module
from itertools import product
from math import cos, isclose, pi, sin, sqrt
from shutil import copyfile
from struct import pack
from types import SimpleNamespace
from xml.etree import ElementTree

import bpy


SCALE = 69.99125
TENSOR = (2.0, 0.0, 0.0, 0.0, 3.0, 0.0, 0.0, 0.0, 4.0)


def check_vector(actual, expected, tolerance=2e-5):
    assert all(isclose(a, b, abs_tol=tolerance, rel_tol=0.0) for a, b in zip(actual, expected, strict=True)), (
        actual, expected
    )


def expect_error(operation, *parts):
    try:
        operation()
    except (RuntimeError, ValueError) as error:
        assert all(part.casefold() in str(error).casefold() for part in parts), str(error)
    else:
        raise AssertionError(f"Expected a projection error containing {parts!r}.")


def check_ground_and_shape_contact(runtime):
    quarter_turn = (0.0, sqrt(0.5), 0.0, sqrt(0.5))
    cases = (
        (runtime.Shape("$", "sphere", 0.25, translation=(0.0, 0.0, 0.15)), 0.10),
        (runtime.Shape("$", "capsule", 0.15, point_a=(0.0, 0.0, 0.10), point_b=(0.0, 0.0, 0.10)), 0.05),
        (runtime.Shape("$", "capsule", 0.15, translation=(0.0, 0.0, 0.15), rotation_xyzw=quarter_turn,
                       point_a=(-0.4, 0.0, 0.0), point_b=(0.4, 0.0, 0.0)), 0.40),
        (runtime.Shape("$", "box", 0.0, half_extents=(0.40, 0.50, 0.30)), 0.30),
        (runtime.Shape("$", "hull", 0.0, vertices=tuple(product((-0.40, 0.40), (-0.50, 0.50), (-0.30, 0.30)))), 0.30),
    )
    bodies = tuple(runtime.Body(f"drop-{index}", "dynamic", (shape,), position=(index * 3.0, 0.0, 2.0),
                                center_of_mass=(0.0, 0.0, 0.08), mass=3.0, inertia=TENSOR,
                                restitution=0.8) for index, (shape, _) in enumerate(cases))
    ground = runtime.GroundBox((20.0, 20.0, 0.1), position=(0.0, 0.0, -0.1), friction=0.0)
    floor_index = len(bodies)
    floor_pairs = bytes(int(left != right and floor_index in (left, right))
                        for left in range(floor_index + 1) for right in range(floor_index + 1))
    floor_policy = SimpleNamespace(body_pairs=floor_pairs, leaf_pairs=None)
    with runtime.create_body_world(bodies, ground=ground, contact_policy=floor_policy, step_seconds=1 / 240) as world:
        world.step(720)
        states = world.body_states()
        assert len(states) == len(cases)
        for state, (shape, expected) in zip(states, cases, strict=True):
            assert isclose(state.position[2], expected, abs_tol=0.022), (shape.kind, state.position, expected)
            check_vector(state.linear_velocity, (0.0, 0.0, 0.0), tolerance=0.025)
    invalid = runtime.Body("invalid-tensor", "dynamic", (cases[0][0],), mass=1.0,
                           inertia=(1.0, 0.0, 0.0, 0.0, 2.0, 0.0, 0.0, 0.0, 4.0))
    isolated = SimpleNamespace(body_pairs=b"\0", leaf_pairs=None)
    expect_error(lambda: runtime.create_body_world((invalid,), contact_policy=isolated), "invalid-tensor", "inertia")
    rounded = (
        runtime.Shape("$[4].child", "box", 0.1, half_extents=(0.3, 0.4, 0.4)),
        runtime.Shape("$[5]", "hull", 0.1, vertices=cases[-1][0].vertices),
    )
    for shape in rounded:
        invalid = runtime.Body("rounded-shape", "dynamic", (shape,), mass=1.0, inertia=TENSOR)
        expect_error(lambda: runtime.create_body_world((invalid,), contact_policy=isolated), "rounded-shape", shape.path, "radius")


def check_tilted_floor_contact(runtime):
    # At 45 degrees, the lowest edge lies (half_x - half_z) / sqrt(2) metres
    # along X from the center. A floor impulse at that edge applies Y torque.
    half_x, half_z = 1.0, 0.2
    lever = (half_x - half_z) / sqrt(2)
    height = (half_x + half_z) / sqrt(2)
    box = runtime.Shape("$", "box", 0.0, half_extents=(half_x, 0.5, half_z))
    body = runtime.Body("tilted-box", "dynamic", (box,), position=(0, 0, height),
                        rotation_xyzw=(0, sin(pi / 8), 0, cos(pi / 8)), linear_velocity=(0, 0, -1),
                        mass=2, inertia=TENSOR)
    floor = runtime.GroundBox((3, 3, 0.1), position=(0, 0, -0.1), friction=0)
    floor_policy = SimpleNamespace(body_pairs=bytes((0, 1, 1, 0)), leaf_pairs=None)
    impulse = 1 / (1 / 2 + lever ** 2 / 3)
    with runtime.create_body_world((body,), ground=floor, contact_policy=floor_policy,
                                   gravity=(0, 0, 0), step_seconds=1 / 120) as world:
        world.step()
        state, = world.body_states()
        check_vector(state.linear_velocity, (0, 0, -1 + impulse / 2), tolerance=0.002)
        check_vector(state.angular_velocity, (0, -impulse * lever / 3, 0), tolerance=0.002)


def _link(name):
    collection = bpy.context.scene.collection.children[name]
    ragdoll, = collection.children
    return collection, ragdoll


def _real_lanes(path, object_id, field):
    node = next(element for element in ElementTree.parse(path).iter("hkobject") if element.get("name") == object_id)
    raw = node.find(f".//hkparam[@name='{field}']").text
    return tuple(map(float, raw.replace("(", " ").replace(")", " ").split()))


def _world(projection, linked, *, ground=None, gravity=(0, 0, -9.81), saved_dynamic_ids=()):
    snapshot = projection.read_linked_simulation(*linked)
    # Fixture tests exercise body response in isolation from joint constraints.
    bodies = projection.project_bodies(snapshot, saved_dynamic_ids=saved_dynamic_ids)
    return projection.create_projected_world({**snapshot, "joints": ()}, bodies, ground=ground,
                                             gravity=gravity, step_seconds=1 / 60), tuple(body.object_id for body in bodies)


def check_linked_body(module, run, source, import_fixture, ragdoll_id):
    projection = import_module(f"{module}.jolt_projection")
    bridge = import_module(f"{module}.hkx3_bridge")
    inspector = import_module(f"{module}.ragdoll_physics")
    ground_module = import_module(f"{module}.ragdoll_ground")
    body_id = ragdoll_id(6)
    # Exercise the authored rounded input separately, then qualify a sharp box in the same compound.
    rounded_name = import_fixture(source, use_absolute_path=True)
    expect_error(lambda: _world(projection, _link(rounded_name)), body_id, "$[3].child", "radius")
    document = ElementTree.parse(source)
    box = document.find(f".//hkobject[@name='{ragdoll_id(38)}']")
    box.find("hkparam[@name='radius']").text = "0"
    source = run / "jolt-compound.xml"
    document.write(source, encoding="utf-8", xml_declaration=True)
    source_bytes = source.read_bytes()
    name = import_fixture(source, use_absolute_path=True, create_ground_plane=True)
    collection, ragdoll = _link(name)
    ground = ground_module.capture_ground(ragdoll, bpy.context.evaluated_depsgraph_get(),
                                         bpy.context.scene.unit_settings.scale_length)
    assert ground is not None
    with_ground, identifiers = _world(projection, (collection, ragdoll), ground=ground)
    with with_ground:
        assert identifiers == (body_id,)
        original, = with_ground.body_states()
        check_vector(original.position, (70 / SCALE, 140 / SCALE, 0), tolerance=1e-5)
        check_vector(original.rotation_xyzw, (0, 0, sqrt(0.5), sqrt(0.5)))
        check_vector(original.center_of_mass, (0, 0, 7 / SCALE))
        check_vector(original.inertia, (0.41, 0.0, 0.0, 0.0, 0.52, 0.0, 0.0, 0.0, 0.61))
        assert isclose(original.mass, 3.0, abs_tol=1e-6)

    physics = inspector.physics_collection(ragdoll)
    live_mass, = [value for value in physics.hkx3_physics_values
                  if value.object_id == body_id and value.field_key == "massKg"]
    live_mass.value = 5.0
    edited, identifiers = _world(projection, (collection, ragdoll), gravity=(0.0, 0.0, 0.0))
    with edited:
        assert identifiers == (body_id,)
        observed, = edited.body_states()
        assert isclose(observed.mass, 5.0, abs_tol=1e-6)
        assert observed.inertia == original.inertia and observed.center_of_mass == original.center_of_mass
    assert source.read_bytes() == source_bytes

    try:
        source.write_bytes(source_bytes + b"\n")
        expect_error(lambda: _world(projection, (collection, ragdoll)), "digest")
    finally:
        source.write_bytes(source_bytes)
    assert live_mass.value == 5.0

    bpy.context.view_layer.objects.active = next(obj for obj in collection.objects if obj.type == "ARMATURE")
    bpy.context.view_layer.objects.active.select_set(True)
    xml = run / "jolt-edited.hkx.xml"
    binary = run / "jolt-edited.hkx"
    assert bpy.ops.export_scene.hkx3(filepath=str(xml), export_format="XML") == {"FINISHED"}
    assert bpy.ops.export_scene.hkx3(filepath=str(binary), export_format="BINARY", write_sidecar=True) == {"FINISHED"}
    before = _real_lanes(source, body_id, "inertiaAndMassInv")
    after = _real_lanes(xml, body_id, "inertiaAndMassInv")
    assert pack("<3f", *before[:3]) == pack("<3f", *after[:3]) and isclose(after[3], 0.2, abs_tol=1e-6)
    binary_snapshot = bridge.read_ragdoll_simulation(binary)
    assert projection.project_bodies(bridge.read_ragdoll_simulation(xml)) == projection.project_bodies(binary_snapshot)
    binary_name = import_fixture(binary, use_absolute_path=True)
    binary_world, binary_ids = _world(projection, _link(binary_name))
    with binary_world:
        assert binary_ids == (body_id,) and binary_world.body_states() == (observed,)


def check_authored_saved_motion(module, source, import_fixture, body_id):
    projection = import_module(f"{module}.jolt_projection")
    bridge = import_module(f"{module}.hkx3_bridge")
    inspector = import_module(f"{module}.ragdoll_physics")
    snapshot = bridge.read_ragdoll_simulation(source)
    assert {body.motion_type for body in projection.project_bodies(snapshot)} == {"keyframed", "fixed"}
    name = import_fixture(source, use_absolute_path=True)
    linked = _link(name)
    keyframed, ids = _world(projection, linked)
    with keyframed:
        before = keyframed.body_poses()
        body_index = ids.index(body_id)
        keyframed.step(10, targets=((body_index, *before[body_index]),))
        assert keyframed.body_poses() == before
    dynamic, saved_ids = _world(projection, linked, saved_dynamic_ids=(body_id,))
    with dynamic:
        assert ids == saved_ids
        state = dynamic.body_states()[body_index]
        assert isclose(state.mass, 5.0, abs_tol=1e-5)
        check_vector(state.inertia, TENSOR)
        dynamic.step(10)
        assert dynamic.body_poses()[body_index][0][2] < before[body_index][0][2] - 0.1
    physics = inspector.physics_collection(linked[1])
    saved_mass, = [entry for entry in physics.hkx3_physics_values
                   if entry.object_id == body_id and entry.field_key == "savedMassKg"]
    saved_mass.value = 7.0
    edited, _ = _world(projection, linked, saved_dynamic_ids=(body_id,))
    with edited:
        actual = edited.body_states()[body_index]
        assert isclose(actual.mass, 7.0, abs_tol=1e-5)
        check_vector(actual.inertia, state.inertia)


def run(module, run_directory, saved_source, import_fixture, ragdoll_id, fixture_helpers):
    runtime = import_module(f"{module}.jolt_runtime")
    check_ground_and_shape_contact(runtime)
    check_tilted_floor_contact(runtime)
    fixture_dir = run_directory / "jolt-bodies"
    fixture_dir.mkdir()
    copyfile(run_directory / "ragdoll.xml", fixture_dir / "ragdoll.xml")
    compound = fixture_helpers["write_compound"](fixture_dir, ragdoll_id)
    check_linked_body(module, fixture_dir, compound, import_fixture, ragdoll_id)
    check_authored_saved_motion(module, saved_source, import_fixture, ragdoll_id(6))
