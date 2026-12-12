# SPDX-License-Identifier: GPL-3.0-only

"""Build persistent viewport geometry from the generated ragdoll rig."""

import bpy

from .ragdoll_colliders import create_colliders


def owned_display_collections(collection):
    """! Return parent/child pairs within the ragdoll's locally owned collection tree."""
    collections = [(None, collection)]
    for _, parent in collections:
        collections.extend((parent, child) for child in parent.children if child.users - child.use_fake_user == 1)
    return collections


def bone_displays(collection, rig):
    """! Index generated spans and leaves by their stored endpoint UUIDs."""
    owned = {child for _, child in owned_display_collections(collection)}
    displays = {}
    for obj in collection.all_objects:
        if obj.get("hkx_ragdoll_link") is True:
            key = obj.get("hkx_parent_bone_object_id"), obj.get("hkx_child_bone_object_id")
        elif obj.get("hkx_ragdoll_leaf") is True:
            key = obj.get("hkx_bone_object_id"), None
        else:
            continue
        if (len(obj.users_collection) != 1 or obj.users_collection[0] not in owned or not obj.is_editable or not obj.constraints
                or obj.constraints[0].target != rig):
            raise ValueError(f"Ragdoll bone display {obj.name!r} does not belong exclusively to the imported rig.")
        if key in displays:
            raise ValueError(f"The imported ragdoll has duplicate displays for bone endpoints {key!r}.")
        displays[key] = obj
    return displays


def create_ragdoll_display(collection, rig, collider_records, metres_per_unit, rollback):
    """! Project bone links and collider surfaces into separate viewport collections."""
    bones = list(rig.data.bones)
    if bones:
        bone_display = _child_collection(collection, "Ragdoll Bones", rollback)
        segments = [bone for bone in bones if bone.parent is not None]
        parents = {bone.parent.name for bone in segments}
        if segments:
            mesh = _link_mesh(0.012 / metres_per_unit, rollback)
            for bone in segments:
                parent = bone.parent
                link = _display_object(bone_display, f"{parent.name} to {bone.name}", mesh, rollback)
                link["hkx_ragdoll_link"] = True
                link["hkx_parent_bone_object_id"] = parent["hkx_object_id"]
                link["hkx_child_bone_object_id"] = bone["hkx_object_id"]
                _target_bone(link, "COPY_LOCATION", rig, parent.name)
                stretch = _target_bone(link, "STRETCH_TO", rig, bone.name)
                stretch.rest_length = 1.0
                stretch.volume = "NO_VOLUME"
        for bone in bones:
            if bone.name not in parents:
                leaf = _display_object(bone_display, f"{bone.name} frame", None, rollback)
                leaf["hkx_ragdoll_leaf"] = True
                leaf["hkx_bone_object_id"] = bone["hkx_object_id"]
                leaf.empty_display_type = "ARROWS"
                leaf.empty_display_size = 0.05 / metres_per_unit
                _target_bone(leaf, "COPY_LOCATION", rig, bone.name)
                _target_bone(leaf, "COPY_ROTATION", rig, bone.name)
            rig.pose.bones[bone.name].hide = True

    names = {bone["hkx_object_id"]: bone.name for bone in bones}
    drawable = []
    warnings = []
    for record in collider_records:
        if record["boneObjectId"] in names:
            drawable.append(record)
        else:
            warnings.append(f"Collider {record['shapeObjectId']} has no projected ragdoll bone.")
    if drawable:
        collider_display = _child_collection(collection, "Ragdoll Colliders", rollback)
        objects, mesh_warnings = create_colliders(collider_display, drawable, metres_per_unit, rollback)
        for obj, bone_id in objects:
            # Rigid attachments consume position and rotation, independent of evaluated bone scale.
            _target_bone(obj, "COPY_LOCATION", rig, names[bone_id])
            _target_bone(obj, "COPY_ROTATION", rig, names[bone_id])
        warnings.extend(mesh_warnings)
    return warnings


def read_bone_transforms(rig, bone_name, metres_per_unit):
    """! Return authored parent-local and evaluated armature-space transform components."""
    bone = rig.pose.bones[bone_name]
    authored = tuple(bone.bone["hkx_reference_transform"])
    location, rotation, scale = bone.matrix.decompose()
    return ((authored[:3], authored[3:7], authored[7:]),
            (tuple(location * metres_per_unit), (rotation.x, rotation.y, rotation.z, rotation.w), tuple(scale)))


def _child_collection(parent, name, rollback):
    collection = bpy.data.collections.new(name)
    rollback.callback(bpy.data.collections.remove, collection)
    parent.children.link(collection)
    return collection


def _display_object(collection, name, data, rollback):
    obj = bpy.data.objects.new(name, data)
    rollback.callback(bpy.data.objects.remove, obj, do_unlink=True)
    obj.hide_select = True
    obj.hide_render = True
    obj.show_in_front = True
    collection.objects.link(obj)
    return obj


def _link_mesh(width, rollback):
    # The first and last vertices are the two head locations after Stretch To evaluates.
    mesh = bpy.data.meshes.new("HKX Ragdoll Link")
    rollback.callback(bpy.data.meshes.remove, mesh)
    vertices = ((0, 0, 0), (width, 0.2, 0), (0, 0.2, width), (-width, 0.2, 0),
                (0, 0.2, -width), (0, 1, 0))
    mesh.from_pydata(vertices, [], ((0, 1, 2), (0, 2, 3), (0, 3, 4), (0, 4, 1),
                                    (5, 2, 1), (5, 3, 2), (5, 4, 3), (5, 1, 4)))
    return mesh


def _target_bone(obj, kind, rig, name):
    constraint = obj.constraints.new(kind)
    constraint.target = rig
    constraint.subtarget = name
    constraint.owner_space = "WORLD"
    constraint.target_space = "WORLD"
    return constraint
