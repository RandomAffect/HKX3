# SPDX-License-Identifier: GPL-3.0-only

"""Compile authored HKX contact eligibility for the detached Jolt world."""

from dataclasses import dataclass
from functools import lru_cache
from itertools import combinations, product

_USE_ROOT_FILTER = (1 << 32) - 1
_MAX_BODIES = 512
_MAX_LEAVES = 4096


@dataclass(frozen=True, slots=True)
class ContactPolicy:
    """! Symmetric row-major byte tables in body and enabled leaf order.

    The ground occupies the final row and column when supplied. An absent leaf
    table means each body's decision applies uniformly to all of its leaves.
    """

    body_pairs: bytes
    leaf_pairs: bytes | None


def _filter_word(value, source):
    if type(value) is not int or not 0 <= value <= _USE_ROOT_FILTER:
        raise ValueError(f"Invalid unsigned collision filter on {source}.")
    return value


def _filter_fields(word):
    return {"layer": word & 31, "systemGroup": word >> 16, "subsystemId": (word >> 5) & 31,
            "subsystemDontCollideWith": (word >> 10) & 31}


def _layer_masks(values):
    if (not isinstance(values, (list, tuple)) or len(values) != 32
            or any(type(mask) is not int or not 0 <= mask < 1 << 32 for mask in values)
            or any(bool(values[a] & (1 << b)) != bool(values[b] & (1 << a))
                   for a in range(32) for b in range(a + 1, 32))):
        raise ValueError("The stored collision layer table must have 32 symmetric unsigned masks.")
    return values


def _allows_group_contact(filter_a, filter_b, masks):
    """! Apply Havok's subsystem exclusions for a shared nonzero group, or its layer table."""
    if filter_a["systemGroup"] and filter_a["systemGroup"] == filter_b["systemGroup"]:
        return (filter_a["subsystemId"] != filter_b["subsystemDontCollideWith"]
                and filter_b["subsystemId"] != filter_a["subsystemDontCollideWith"])
    return bool(masks[filter_a["layer"]] & (1 << filter_b["layer"]))


def _leaf_filters(record, world_kind):
    root = 0
    if world_kind == "group":
        root = _filter_word(record.get("nativeCollisionFilterInfo"), f"body {record['objectId']}")
    chains = {}
    leaves = []
    for occurrence in record["shapeOccurrences"]:
        if not occurrence["enabled"]:
            continue
        path = occurrence["occurrencePath"]
        source = f"body {record['objectId']} at {path}"
        if occurrence["issue"] is not None:
            raise ValueError(f"Invalid collider on {source}. {occurrence['issue']}")
        if path == "$":
            chain = (root,)
        else:
            parent = path.removesuffix(".child") if path.endswith(".child") else path[:path.rfind("[")]
            if parent not in chains:
                raise ValueError(f"Missing enabled parent collider for {source}.")
            chain = chains[parent]
            if world_kind == "group" and occurrence["collisionFilterInfo"] is not None:
                word = _filter_word(occurrence["collisionFilterInfo"], source)
                word = root if word == _USE_ROOT_FILTER else word
                if word != chain[-1]:
                    chain = (*chain, word)
        if path in chains:
            raise ValueError(f"Duplicate collider occurrence on {source}.")
        chains[path] = chain
        if occurrence["kind"] == "leaf":
            leaves.append((path, chain))
    if not leaves:
        raise ValueError(f"Body {record['objectId']} at $ has no enabled collision geometry.")
    return leaves


def _allow_leaf(chains_a, chains_b, permits):
    """! Return the decision, or None if changing collection traversal order changes it."""
    if not permits(chains_a[-1], chains_b[-1]):
        return False

    # Havok first tests the root collidables, then each successive child against
    # the current opposite node. Its collision agent can expand either side first.
    # Search the legal expansion paths and reject decisions that depend on order.
    reached = [False] * len(chains_b)
    reached[0] = True
    all_allowed = True
    for filter_a in chains_a:
        for index, filter_b in enumerate(chains_b):
            allowed = permits(filter_a, filter_b)
            all_allowed &= allowed
            reached[index] = allowed and (reached[index] or (index > 0 and reached[index - 1]))
    if all_allowed:
        return True
    return None if reached[-1] else False


def _set_pair(table, dimension, a, b):
    table[a * dimension + b] = table[b * dimension + a] = 1


def compile_contact_policy(snapshot, ground):
    """! Resolve body and leaf contact decisions without allocating a native world."""
    world_filter = snapshot.get("collisionFilter")
    kind = world_filter.get("kind") if isinstance(world_filter, dict) else None
    if kind not in ("default", "group", "null"):
        native_type = world_filter.get("nativeType") if isinstance(world_filter, dict) else None
        raise ValueError(f"Unsupported HKX world collision filter {native_type or kind!r}.")
    masks = _layer_masks(world_filter.get("layerMasks")) if kind == "group" else None
    records = snapshot["bodies"]
    if not 1 <= len(records) <= _MAX_BODIES:
        raise ValueError(f"Jolt contact policy supports between 1 and {_MAX_BODIES} authored bodies.")

    @lru_cache(maxsize=4096)
    def permits(word_a, word_b):
        return _allows_group_contact(_filter_fields(word_a), _filter_fields(word_b), masks)

    leaf_groups = []
    eligible = []
    leaf_count = 0
    has_overrides = False
    for index, record in enumerate(records):
        material = record["material"]
        response = material.get("responseType")
        if response == "simpleContact":
            eligible.append(index)
        elif response != "none":
            native = material.get("nativeResponseType")
            raise ValueError(f"Body {record['objectId']} has unsupported contact response {response!r} ({native}).")
        leaves = _leaf_filters(record, kind)
        leaf_groups.append(tuple((leaf_count + offset, path, chain) for offset, (path, chain) in enumerate(leaves)))
        leaf_count += len(leaves)
        has_overrides |= any(len(chain) > 1 for _, chain in leaves)
    if leaf_count > _MAX_LEAVES:
        raise ValueError(f"Jolt contact policy supports at most {_MAX_LEAVES} enabled collider leaves.")

    has_ground = ground is not None
    body_dimension = len(records) + has_ground
    leaf_dimension = leaf_count + has_ground
    body_table = bytearray(body_dimension ** 2)
    leaf_table = bytearray(leaf_dimension ** 2) if has_overrides else None
    selective = False
    body_pairs = () if kind == "default" else combinations(eligible, 2)
    for a, b in body_pairs:
        leaves_a, leaves_b = leaf_groups[a], leaf_groups[b]
        if kind == "group" and not permits(leaves_a[0][2][0], leaves_b[0][2][0]):
            continue
        if leaf_table is None:
            _set_pair(body_table, body_dimension, a, b)
            continue
        allowed_count = 0
        for (leaf_a, path_a, chain_a), (leaf_b, path_b, chain_b) in product(leaves_a, leaves_b):
            allowed = _allow_leaf(chain_a, chain_b, permits)
            if allowed is None:
                raise ValueError(
                    f"Unsupported order-dependent compound collision filter for body {records[a]['objectId']} at {path_a} "
                    f"and body {records[b]['objectId']} at {path_b}."
                )
            if allowed:
                _set_pair(leaf_table, leaf_dimension, leaf_a, leaf_b)
                allowed_count += 1
        if allowed_count:
            _set_pair(body_table, body_dimension, a, b)
            selective |= allowed_count < len(leaves_a) * len(leaves_b)

    if has_ground:
        for index in eligible:
            _set_pair(body_table, body_dimension, index, len(records))
            if selective:
                for leaf, _, _ in leaf_groups[index]:
                    _set_pair(leaf_table, leaf_dimension, leaf, leaf_count)
    return ContactPolicy(bytes(body_table), bytes(leaf_table) if selective else None)
