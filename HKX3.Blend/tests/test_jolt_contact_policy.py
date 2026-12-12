# SPDX-License-Identifier: GPL-3.0-only

"""! Qualify authored pair eligibility and observable contacts in installed Jolt worlds."""

from dataclasses import replace
from importlib import import_module
from itertools import combinations
from math import isclose


_INERTIA = (0.2, 0.0, 0.0, 0.0, 0.2, 0.0, 0.0, 0.0, 0.2)
_NO_GRAVITY = (0.0, 0.0, 0.0)


def _group_filter(*allowed_layers):
    masks = [0] * 32
    for a, b in allowed_layers:
        masks[a] |= 1 << b
        masks[b] |= 1 << a
    return {"kind": "group", "layerMasks": masks}


def _word(layer, *, group=0, subsystem=0, exclude=0):
    return (group << 16) | (exclude << 10) | (subsystem << 5) | layer


def _occurrence(path="$", *, kind="leaf", word=None, enabled=True):
    return {"occurrencePath": path, "kind": kind, "collisionFilterInfo": word,
            "enabled": enabled, "issue": None, "shapeObjectId": "shared-shape" if kind == "leaf" else None}


def _record(identifier, word=0, *, response="simpleContact", native=1, occurrences=None):
    return {"objectId": identifier, "nativeCollisionFilterInfo": word,
            "material": {"responseType": response, "nativeResponseType": native},
            "shapeOccurrences": (_occurrence(),) if occurrences is None else occurrences}


def _snapshot(records, world_filter):
    return {"schemaVersion": 1, "bodies": records, "collisionFilter": world_filter}


def _pairs(table, names):
    size = len(names)
    assert len(table) == size ** 2
    assert all(table[index * size + index] == 0 for index in range(size))
    result = set()
    for a, b in combinations(range(size), 2):
        assert table[a * size + b] == table[b * size + a] in (0, 1)
        if table[a * size + b]:
            result.add((names[a], names[b]))
    return result


def _expect_error(operation, *parts):
    try:
        operation()
    except (RuntimeError, ValueError) as error:
        assert all(part.casefold() in str(error).casefold() for part in parts), str(error)
    else:
        raise AssertionError(f"Expected a contact error containing {parts!r}.")


def _check_pair_tables(compile_policy):
    records = (
        _record("a", _word(31, subsystem=1, exclude=2)),
        _record("b", _word(30, subsystem=2, exclude=1)),
        _record("c", _word(28, group=17, subsystem=1)),
        _record("d", _word(27, group=17, subsystem=2)),
        _record("e", _word(26, group=17, subsystem=3, exclude=1)),
        _record("silent", _word(31), response="none", native=3),
    )
    names = tuple(record["objectId"] for record in records)
    contacts = _group_filter((31, 30))
    snapshot = _snapshot(records, contacts)
    group_policy = compile_policy(snapshot, None)
    assert group_policy.leaf_pairs is None
    assert _pairs(group_policy.body_pairs, names) == {("a", "b"), ("c", "d"), ("d", "e")}
    # Joint metadata neither introduces nor removes an eligible pair.
    assert compile_policy({**snapshot, "joints": [("c", "d"), ("c", "e")]}, None) == group_policy
    records = (*records[:2], _record("c", _word(28, group=17, subsystem=1, exclude=2)), *records[3:])
    new_policy = compile_policy(_snapshot(records, contacts), None)
    assert _pairs(new_policy.body_pairs, names) == {("a", "b"), ("d", "e")}

    fake_ground = object()
    floor_pairs = {(body_id, "floor") for body_id in names[:-1]}
    with_ground = compile_policy(_snapshot(records, {"kind": "default"}), fake_ground)
    assert with_ground.leaf_pairs is None
    assert _pairs(with_ground.body_pairs, (*names, "floor")) == floor_pairs
    with_ground = compile_policy(_snapshot(records, {"kind": "null"}), fake_ground)
    assert _pairs(with_ground.body_pairs, (*names, "floor")) == floor_pairs | set(combinations(names[:-1], 2))

    asymmetric = _group_filter()
    asymmetric["layerMasks"][31] = 1 << 30
    for invalid in (asymmetric, {"kind": "group", "layerMasks": [0] * 31}):
        _expect_error(lambda: compile_policy(_snapshot(records, invalid), None), "32", "symmetric")
    invalid = {"kind": "unsupported", "nativeType": "hkpConstrainedSystemFilter"}
    _expect_error(lambda: compile_policy(_snapshot(records, invalid), None), "hkpConstrainedSystemFilter")
    for response, native in (("reporting", 2), ("unsupported", 19)):
        body = _record("unhandled-body", response=response, native=native)
        _expect_error(lambda: compile_policy(_snapshot((body,), contacts), None), "unhandled-body", response, str(native))
    body = _record("bad-word", 1 << 32)
    _expect_error(lambda: compile_policy(_snapshot((body,), contacts), None), "bad-word", "unsigned")


def _check_leaf_tables(compile_policy):
    nested = _record("nested", 30, occurrences=(
        _occurrence(kind="list"), _occurrence("$[0]", kind="list", word=0),
        _occurrence("$[0][0]", word=(1 << 32) - 1),
        _occurrence("$[1]", kind="transform", word=(1 << 32) - 1), _occurrence("$[1].child"),
        _occurrence("$[2]", word=-1, enabled=False),
    ))
    probe = _record("probe", 31)
    world_filter = _group_filter((30, 31))
    snapshot = _snapshot((nested, probe), world_filter)
    policy = compile_policy(snapshot, object())
    assert _pairs(policy.body_pairs, ("nested", "probe", "floor")) == {
        ("nested", "probe"), ("nested", "floor"), ("probe", "floor"),
    }
    assert _pairs(policy.leaf_pairs, ("$[0][0]", "$[1].child", "probe.$", "floor")) == {
        ("$[1].child", "probe.$"), ("$[0][0]", "floor"), ("$[1].child", "floor"), ("probe.$", "floor"),
    }
    # A child layer cannot grant permission when the root pair is denied.
    root_denied = _snapshot((nested, probe), _group_filter((0, 31)))
    assert _pairs(compile_policy(root_denied, None).body_pairs, ("nested", "probe")) == set()
    assert compile_policy(_snapshot((nested, probe), {"kind": "null"}), None).leaf_pairs is None

    compound_a = _record("a-compound", 1, occurrences=(_occurrence(kind="list"), _occurrence("$[0]", word=3)))
    compound_b = _record("b-compound", 2, occurrences=(_occurrence(kind="list"), _occurrence("$[0]", word=4)))
    ambiguous = _snapshot((compound_a, compound_b), _group_filter((1, 2), (3, 2), (3, 4)))
    _expect_error(lambda: compile_policy(ambiguous, None), "order-dependent", "a-compound at $[0]", "b-compound at $[0]")
    invalid = _record("bad-child", 30, occurrences=(_occurrence(kind="list"), _occurrence("$[0]", word=-1)))
    _expect_error(lambda: compile_policy(_snapshot((invalid,), world_filter), None), "bad-child at $[0]", "unsigned")


def _sphere_body(runtime, identifier, position, *, fixed=False, velocity=_NO_GRAVITY, **properties):
    mass = {} if fixed else {"mass": 2.0, "inertia": _INERTIA}
    return runtime.Body(identifier, "fixed" if fixed else "dynamic", (runtime.Shape("$", "sphere", 0.4),),
                        position=position, linear_velocity=velocity, **mass, **properties)


def _open_world(runtime, compile_policy, bodies, records, world_filter, *, ground=None, gravity=_NO_GRAVITY):
    policy = compile_policy(_snapshot(records, world_filter), ground)
    return runtime.create_body_world(bodies, contact_policy=policy, ground=ground, gravity=gravity, step_seconds=1 / 120)


def _check_overlaps(runtime, compile_policy):
    # Use the last two bodies of a 24-body world to exercise indices beyond Blender's 20 bits.
    fillers = tuple(_sphere_body(runtime, f"filler-{index}", (0.0, 3.0 + index, 0.0), fixed=True) for index in range(22))
    bodies = (*fillers, _sphere_body(runtime, "obstacle", _NO_GRAVITY, fixed=True),
              _sphere_body(runtime, "probe", (0.55, 0.0, 0.0)))
    filler_records = tuple(_record(body.object_id, response="none") for body in fillers)
    obstacle, probe = _record("obstacle", 30), _record("probe", 31)
    grouped_obstacle = _record("obstacle", _word(30, group=17, subsystem=1))
    grouped_probe = _record("probe", _word(31, group=17, subsystem=2))
    excluding_obstacle = _record("obstacle", _word(30, group=17, subsystem=1, exclude=2))
    excluding_probe = _record("probe", _word(31, group=17, subsystem=2, exclude=1))
    cases = (
        (_group_filter((30, 31)), obstacle, probe, True),
        (_group_filter(), obstacle, probe, False),
        ({"kind": "null"}, obstacle, probe, True),
        ({"kind": "default"}, obstacle, probe, False),
        (_group_filter(), grouped_obstacle, grouped_probe, True),
        (_group_filter((30, 31)), excluding_obstacle, grouped_probe, False),
        (_group_filter((30, 31)), grouped_obstacle, excluding_probe, False),
    )
    for world_filter, obstacle_record, probe_record, expected in cases:
        records = (*filler_records, obstacle_record, probe_record)
        with _open_world(runtime, compile_policy, bodies, records, world_filter) as world:
            world.step(60)
            probe = world.body_states()[-1]
            if expected:
                assert probe.position[0] > 0.76, (world_filter, probe.position)
            else:
                assert isclose(probe.position[0], 0.55, abs_tol=1e-6), (world_filter, probe.position)
                assert probe.linear_velocity == _NO_GRAVITY


def _check_leaf_contacts(runtime, compile_policy):
    fixed = runtime.Body("compound", "fixed", (
        runtime.Shape("$[0].child", "sphere", 0.4, translation=(0.0, 1.5, 0.0)),
        runtime.Shape("$[1]", "sphere", 0.4, translation=(0.0, -1.5, 0.0)),
    ), center_of_mass=(0.0, 0.13, 0.04))
    fixed_record = _record("compound", 30, occurrences=(
        _occurrence(kind="list"), _occurrence("$[0]", kind="transform", word=29),
        _occurrence("$[0].child"), _occurrence("$[1]", word=0),
    ))
    probes = (
        _sphere_body(runtime, "collides", (1.8, 1.5, 0.0), velocity=(-2.0, 0.0, 0.0), restitution=0.8),
        _sphere_body(runtime, "passes", (1.8, -1.5, 0.0), velocity=(-2.0, 0.0, 0.0)),
    )
    world_filter = _group_filter((30, 31), (29, 31))
    for compound_probes in (False, True):
        incoming = probes
        occurrences = None
        if compound_probes:
            incoming = tuple(replace(probe, shapes=(
                runtime.Shape("$[0]", "sphere", 0.4),
                runtime.Shape("$[1]", "sphere", 0.4, translation=(0.0, 4 * direction, 0.0)),
            )) for probe, direction in zip(probes, (1, -1), strict=True))
            occurrences = (_occurrence(kind="list"), _occurrence("$[0]", word=(1 << 32) - 1),
                           _occurrence("$[1]", word=(1 << 32) - 1))
        bodies = (fixed, *incoming)
        records = (fixed_record, *(_record(probe.object_id, 31, occurrences=occurrences) for probe in incoming))
        for ordering in ((0, 1, 2), (2, 1, 0)):
            ordered = tuple(bodies[index] for index in ordering)
            configured = tuple(records[index] for index in ordering)
            with _open_world(runtime, compile_policy, ordered, configured, world_filter) as world:
                world.step(120)
                states = dict(zip((body.object_id for body in ordered), world.body_states(), strict=True))
                assert states["collides"].linear_velocity[0] > 1.4, states["collides"]
                assert isclose(states["passes"].position[0], -0.2, abs_tol=2e-4), states["passes"]
                assert isclose(states["passes"].linear_velocity[0], -2.0, abs_tol=1e-5), states["passes"]


def _check_ground(runtime, compile_policy):
    bodies = (
        _sphere_body(runtime, "firm", (0.0, 0.0, 0.8), velocity=(1.5, 0.0, 0.0), friction=0.8, restitution=0.95),
        _sphere_body(runtime, "smooth", (0.0, 2.0, 0.8), velocity=(1.5, 0.0, 0.0), friction=0.0, restitution=0.95),
        _sphere_body(runtime, "ghost", (0.0, 4.0, 0.8)),
    )
    records = (_record("firm"), _record("smooth"), _record("ghost", response="none"))
    floor = runtime.GroundBox((10.0, 10.0, 0.1), position=(0.0, 0.0, -0.1), friction=0.8)
    gravity = (0.0, 0.0, -9.81)
    cases = (
        (floor, 0.4, 0.4),
        (replace(floor, position=(0.0, 0.0, -0.4)), 0.1, 0.1),
        (replace(floor, half_extents=(10.0, 0.75, 0.1)), 0.4, None),
        (None, None, None),
    )
    for ground, firm_height, smooth_height in cases:
        with _open_world(runtime, compile_policy, bodies, records, {"kind": "default"},
                         ground=ground, gravity=gravity) as world:
            peak_upward_speed = 0.0
            for _ in range(120):
                world.step()
                firm, smooth, ghost = world.body_states()
                peak_upward_speed = max(peak_upward_speed, smooth.linear_velocity[2])
            assert ghost.position[2] < -3.0, ghost
            for state, height in ((firm, firm_height), (smooth, smooth_height)):
                if height is None:
                    assert state.position[2] < -3.0, state
                else:
                    assert isclose(state.position[2], height, abs_tol=0.025), state
            if smooth_height is not None:
                assert peak_upward_speed < 0.1, peak_upward_speed
            if firm_height is not None:
                assert firm.linear_velocity[0] < 1.3, firm
            assert isclose(smooth.linear_velocity[0], 1.5, abs_tol=1e-5), smooth


def run(module):
    """! Verify the packaged compiler and the packaged native contact pipeline."""
    runtime = import_module(f"{module}.jolt_runtime")
    compile_policy = import_module(f"{module}.jolt_contact_policy").compile_contact_policy
    _check_pair_tables(compile_policy)
    _check_leaf_tables(compile_policy)
    _check_overlaps(runtime, compile_policy)
    _check_leaf_contacts(runtime, compile_policy)
    _check_ground(runtime, compile_policy)
