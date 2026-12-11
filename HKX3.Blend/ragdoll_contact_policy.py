# SPDX-License-Identifier: GPL-3.0-only

"""Translate authored HKX contact eligibility into Blender groups and exclusions."""

from dataclasses import dataclass
from itertools import combinations

from .ragdoll_dynamics import UnsupportedDynamics


COLLISION_GROUPS = 20


@dataclass(frozen=True, slots=True)
class ContactPlan:
    """! Body masks plus pair exclusions for Blender's shared-bit collision test."""

    body_masks: dict[str, int]
    ground_mask: int
    allowed_pairs: frozenset[frozenset[str]]
    excluded_pairs: frozenset[frozenset[str]]
    warnings: tuple[str, ...]


def plan_contacts(physics, *, ground):
    """! Plan native contact eligibility before creating any Blender objects."""
    world_filter = physics.get("collisionFilter", {"kind": "default"})
    if not isinstance(world_filter, dict):
        raise UnsupportedDynamics("Invalid stored collision filter.")
    kind = world_filter.get("kind")
    if kind not in {"default", "group", "null"}:
        raise UnsupportedDynamics(f"Unsupported stored collision filter {world_filter.get('nativeType') or kind!r}.")
    bodies = physics["bodies"]
    eligible = []
    for body in bodies:
        response = body["responseType"]
        if response == "simpleContact":
            eligible.append(body)
        elif response != "none":
            raise UnsupportedDynamics(body.get("contactIssue") or
                                      f"The native body preview cannot apply response {response!r} "
                                      f"to body {body['objectId']!r}.")
    all_pairs = tuple(combinations((body["objectId"] for body in eligible), 2))
    if kind == "group":
        masks = _layer_masks(world_filter.get("layerMasks"))
        filters = {body["objectId"]: _body_filter(body) for body in eligible}
        allowed = tuple((a, b) for a, b in all_pairs if allows_group_contact(filters[a], filters[b], masks))
    else:
        allowed = all_pairs if kind == "null" else ()

    allowed_pairs = frozenset(frozenset(pair) for pair in allowed)
    required = {body["objectId"] for body in eligible} if ground else {body_id for pair in allowed for body_id in pair}
    body_ids = [body["objectId"] for body in bodies]
    masks = _body_masks(body_ids, required, allowed, allowed_pairs)
    excluded_pairs = frozenset(frozenset((a, b)) for a, b in all_pairs
                               if masks[a] & masks[b] and frozenset((a, b)) not in allowed_pairs)
    ground_mask = 0
    if ground:
        for mask in masks.values():
            ground_mask |= mask
    warnings = ("No stored world filter. The native preview suppresses same-ragdoll contacts.",) if (
        kind == "default" and all_pairs) else ()
    return ContactPlan(masks, ground_mask, allowed_pairs, excluded_pairs, warnings)


def _layer_masks(values):
    if (not isinstance(values, (list, tuple)) or len(values) != 32
            or any(type(mask) is not int or not 0 <= mask < 1 << 32 for mask in values)
            or any(bool(values[a] & (1 << b)) != bool(values[b] & (1 << a))
                   for a in range(32) for b in range(a + 1, 32))):
        raise UnsupportedDynamics("The stored collision layer table must have 32 symmetric unsigned masks.")
    return values


def _body_filter(body):
    limits = {"layer": 32, "systemGroup": 1 << 16, "subsystemId": 32, "subsystemDontCollideWith": 32}
    body_filter = body.get("filter")
    if not isinstance(body_filter, dict) or any(
        type(body_filter.get(field)) is not int or not 0 <= body_filter[field] < limit
        for field, limit in limits.items()
    ):
        raise UnsupportedDynamics(f"Invalid collision filter fields on body {body['objectId']!r}.")
    return body_filter


def allows_group_contact(filter_a, filter_b, masks):
    """! Apply Havok's group precedence and, when supplied, the layer table."""
    if filter_a["systemGroup"] and filter_a["systemGroup"] == filter_b["systemGroup"]:
        return (filter_a["subsystemId"] != filter_b["subsystemDontCollideWith"]
                and filter_b["subsystemId"] != filter_a["subsystemDontCollideWith"])
    return masks is None or bool(masks[filter_a["layer"]] & (1 << filter_b["layer"]))


def _body_masks(body_ids, required, allowed, allowed_pairs):
    # Keep mutually collidable bodies together, then cover remaining edges.
    groups = []
    primary = {}
    for body_id in body_ids:
        if body_id not in required:
            continue
        index = next((index for index, group in enumerate(groups)
                      if all(frozenset((body_id, other)) in allowed_pairs for other in group)), len(groups))
        if index == len(groups):
            groups.append([])
        groups[index].append(body_id)
        primary[body_id] = index
    groups.extend((a, b) for a, b in allowed if primary[a] != primary[b])
    # Reuse the finite native bits for surplus groups. Their false positives
    # become explicit pair exclusions. Every allowed pair still shares a bit.
    masks = dict.fromkeys(body_ids, 0)
    for index, group in enumerate(groups):
        bit = 1 << (index % COLLISION_GROUPS)
        for body_id in group:
            masks[body_id] |= bit
    return masks
