# SPDX-License-Identifier: GPL-3.0-only

"""Resolve a Blender import and describe its identity to the managed bridge."""

import json

from .ragdoll_physics import authored_physics, physics_editable_ids
from .source_link import resolve_source_path


def selected_hkx_collection(context):
    """! Return the HKX import selected by its active object or view-layer collection."""
    if context.scene is None:
        return None
    active_object = context.object
    active_collection = context.collection
    owners = []
    selected = None
    for collection in context.scene.collection.children_recursive:
        if "hkx_snapshot_sha256" not in collection:
            continue
        if active_object is not None and collection.all_objects.get(active_object.name) == active_object:
            owners.append(collection)
        if active_collection is not None and (active_collection == collection
                or active_collection in collection.children_recursive):
            selected = collection
    return owners[0] if len(owners) == 1 else selected


def ragdoll_child(collection):
    """! Return the direct ragdoll instance collection when present."""
    if collection is None:
        return None
    children = [child for child in collection.children if "hkx_ragdoll_metadata" in child]
    if len(children) > 1:
        raise ValueError("The HKX collection contains multiple ragdoll instances.")
    return children[0] if children else None


def imported_armature(collection):
    """! Resolve the unique UUID-bearing armature owned directly by a collection."""
    rigs = [obj for obj in collection.objects if obj.type == "ARMATURE" and "hkx_object_id" in obj]
    if len(rigs) != 1:
        raise ValueError(f"HKX collection {collection.name!r} must contain one imported armature.")
    return rigs[0]


def _armature_ids(rig):
    indices = [bone.get("hkx_source_index") for bone in rig.data.bones]
    if sorted(index for index in indices if type(index) is int) != list(range(len(indices))):
        raise ValueError(f"Armature {rig.name!r} has missing or duplicate source bone indices.")
    bones = sorted(rig.data.bones, key=lambda bone: bone["hkx_source_index"])
    return [rig.get("hkx_object_id"), *(bone.get("hkx_object_id") for bone in bones)]


def linked_skeleton_request(collection, ragdoll):
    """! Describe the accepted snapshot and UUID correspondence independently of pose."""
    ids = _armature_ids(imported_armature(collection))
    if ragdoll is not None:
        ids.append(ragdoll.get("hkx_object_id"))
        ids.extend(_armature_ids(imported_armature(ragdoll)))
        try:
            ids.extend(dict.fromkeys(json.loads(ragdoll["hkx_ragdoll_metadata"])["bodyObjectIds"]))
        except (KeyError, TypeError, ValueError) as error:
            raise ValueError("The imported HKX ragdoll body UUID records are invalid.") from error
    physics = authored_physics(ragdoll) if ragdoll is not None else None
    return {
        "sourcePath": resolve_source_path(collection),
        "persistedSnapshotSha256": collection.get("hkx_snapshot_sha256"),
        "rootObjectId": collection.get("hkx_root_object_id"),
        "rigObjectIds": ids,
        "editableObjectIds": physics_editable_ids(ragdoll) if physics is not None else None,
        "physicsIdentitySha256": physics.get("identitySha256") if physics is not None else None,
    }
