# SPDX-License-Identifier: GPL-3.0-only

"""Project and edit authored physics records on ragdoll spans and markers."""

import json
import math
import struct
from contextlib import ExitStack

import bpy
from mathutils import Matrix, Quaternion, Vector

from .ragdoll_display import _child_collection, _target_bone, bone_displays, owned_display_collections


_COLLECTION_ROLE = "hkx_ragdoll_physics"
_AUTHORED = "hkx_authored_physics"
_BODY_LAYOUT = "hkx_physics_body_layout"
_BODY_DATA = "hkx_physics_body"
_MARKER = "hkx_physics_marker"
_RECORD_ID = "hkx_physics_object_id"
_JOINT_ID = "hkx_physics_joint_id"
_ENDPOINT = "hkx_physics_endpoint"
_SLOT = "hkx_physics_motor_slot"
_COLORS = {
    "mass": (0.16, 0.82, 0.42, 1.0),
    "jointA": (1.0, 0.57, 0.12, 1.0),
    "jointB": (0.84, 0.25, 0.08, 1.0),
    "motor": (0.67, 0.36, 1.0, 1.0),
}
_OCTAHEDRON = ((4, 0, 2), (4, 2, 1), (4, 1, 3), (4, 3, 0),
               (5, 2, 0), (5, 1, 2), (5, 3, 1), (5, 0, 3))


def physics_collection(ragdoll_collection):
    """! Return the canonical physics editor collection for an imported ragdoll."""
    collections = [child for child in ragdoll_collection.children if child.get(_COLLECTION_ROLE) is True]
    if len(collections) > 1:
        raise ValueError("The imported ragdoll has more than one physics editor collection.")
    return collections[0] if collections else None


def physics_owner(scene, marker):
    """! Resolve a physics span or marker within exactly one imported ragdoll."""
    if marker is None or _MARKER not in marker:
        return None
    owners = [child for child in scene.collection.children_recursive
              if "hkx_ragdoll_metadata" in child and child.all_objects.get(marker.name) == marker]
    if len(owners) != 1:
        raise ValueError("The selected physics marker does not have one imported ragdoll owner.")
    return owners[0]


def _body_rows(physics):
    """! Pair each body projection with its canonical authored fields by UUID."""
    try:
        records = {row["objectId"]: row for row in physics["records"] if row["kind"] == "body"}
        bodies = {row["objectId"]: row for row in physics["bodies"]}
        body_record_count = sum(row["kind"] == "body" for row in physics["records"])
    except (KeyError, TypeError) as error:
        raise ValueError("The imported ragdoll has malformed authored body records.") from error
    if (len(bodies) != len(physics["bodies"]) or len(records) != body_record_count
            or records.keys() != bodies.keys() or any(not isinstance(identity, str) or not identity for identity in bodies)):
        raise ValueError("The imported ragdoll has inconsistent authored body UUIDs.")
    return {identity: {"body": body, "record": records[identity]} for identity, body in bodies.items()}


def _body_owners(ragdoll_collection):
    owners = {}
    for obj in ragdoll_collection.all_objects:
        if _BODY_DATA not in obj:
            continue
        identity = obj.get(_RECORD_ID)
        if obj.get(_MARKER) not in {"body", "mass"} or not isinstance(identity, str) or identity in owners:
            raise ValueError("The imported ragdoll has inconsistent physics body owners.")
        owners[identity] = obj
    return owners


def _read_authored(collection, ragdoll_collection):
    text = collection.get(_AUTHORED)
    if not isinstance(text, bpy.types.Text):
        raise ValueError("The imported ragdoll is missing its authored physics records.")
    try:
        data = json.loads(text.as_string())
    except (ValueError, TypeError) as error:
        raise ValueError("The imported ragdoll has malformed authored physics records.") from error
    if not isinstance(data, dict) or any(not isinstance(data.get(key), list) for key in ("records", "bodies", "joints")):
        raise ValueError("The imported ragdoll has malformed authored physics records.")
    version = collection.get(_BODY_LAYOUT)
    if version is None:
        return data
    if version != 1:
        raise ValueError("The imported ragdoll uses an unsupported physics body layout.")
    owners = _body_owners(ragdoll_collection)
    try:
        bodies = data["bodies"]
        if len(owners) != len(bodies) or owners.keys() != set(bodies):
            raise ValueError("The stored body owners do not match the authored physics UUIDs.")
        rows = {identity: json.loads(obj[_BODY_DATA]) for identity, obj in owners.items()}
        for identity, row in rows.items():
            if row["body"]["objectId"] != identity or row["record"]["objectId"] != identity or row["record"]["kind"] != "body":
                raise ValueError(f"The stored body record on {owners[identity].name!r} has broken UUID correspondence.")
        data["bodies"] = [rows[identity]["body"] for identity in bodies]
        data["records"] = [rows[row]["record"] if isinstance(row, str) else row for row in data["records"]]
    except (KeyError, TypeError) as error:
        raise ValueError("The imported ragdoll has malformed authored body records.") from error
    _body_rows(data)
    return data


def authored_physics(ragdoll_collection):
    """! Return the imported authored physics snapshot when the editor is present."""
    collection = physics_collection(ragdoll_collection)
    return _read_authored(collection, ragdoll_collection) if collection is not None else None


def needs_physics_layout(ragdoll_collection):
    """! Report whether an imported ragdoll can load or upgrade its physics layout."""
    collection = physics_collection(ragdoll_collection)
    return collection is None or _BODY_LAYOUT not in collection


def _editable_fields(physics):
    fields = {}
    record_ids = set()
    try:
        for record in physics["records"]:
            identity = record["objectId"]
            if not isinstance(identity, str) or not identity or identity in record_ids:
                raise ValueError(f"Invalid or duplicate authored physics record {identity!r}.")
            record_ids.add(identity)
            for field in record["fields"]:
                if not field["editable"]:
                    continue
                name, value = field["key"], field["value"]
                if not isinstance(name, str) or not name or (identity, name) in fields or not math.isfinite(value):
                    raise ValueError(f"Invalid editable physics field {name!r} on {identity}.")
                fields[identity, name] = value
    except (TypeError, KeyError) as error:
        raise ValueError("The imported ragdoll has malformed editable physics fields.") from error
    return fields


def _entries(collection):
    entries = {}
    for entry in collection.hkx3_physics_values:
        key = entry.object_id, entry.field_key
        if key in entries:
            raise ValueError(f"Duplicate editable physics field {entry.field_key!r} on {entry.object_id}.")
        entries[key] = entry
    return entries


def physics_editable_ids(ragdoll_collection):
    """! Return the canonical UUIDs that export must verify, including unchanged records."""
    physics = authored_physics(ragdoll_collection)
    return sorted({identity for identity, _ in _editable_fields(physics)}) if physics is not None else []


def _float32(value):
    return struct.unpack("=f", struct.pack("=f", value))[0]


def physics_patches(ragdoll_collection):
    """! Collect only changed editable authored values, keyed by their record UUID."""
    collection = physics_collection(ragdoll_collection)
    if collection is None:
        return []
    expected = _editable_fields(_read_authored(collection, ragdoll_collection))
    entries = _entries(collection)
    if entries.keys() != expected.keys():
        raise ValueError("The stored ragdoll physics fields do not match their authored records.")
    changes = {}
    for (identity, field), original in expected.items():
        value = entries[identity, field].value
        if value != _float32(original):
            changes.setdefault(identity, {})[field] = value
    return [{"objectId": identity, "values": values} for identity, values in changes.items()]


def adopt_physics(ragdoll_collection, physics):
    """! Advance the editor baseline to a verified export with the same editable identities."""
    collection = physics_collection(ragdoll_collection)
    if collection is None:
        return
    expected = _editable_fields(physics)
    entries = _entries(collection)
    if entries.keys() != expected.keys():
        raise ValueError("The exported ragdoll physics fields do not match the editor.")
    with ExitStack() as rollback:
        if _BODY_LAYOUT in collection:
            _store_body_layout(collection, physics, _body_owners(ragdoll_collection), rollback)
        else:
            _write_text(collection[_AUTHORED], json.dumps(physics, allow_nan=False))
        rollback.pop_all()
    for key, value in expected.items():
        entries[key].value = value


def _tag_edited_value(entry, _context):
    # Drivers reading this collection need a dependency graph tag on scalar edits.
    entry.id_data.update_tag()


class HKX3_PhysicsValue(bpy.types.PropertyGroup):
    """! Persist one typed editable field for its canonical authored record."""

    object_id: bpy.props.StringProperty(options=set())
    field_key: bpy.props.StringProperty(options=set())
    value: bpy.props.FloatProperty(precision=6, options=set(), update=_tag_edited_value)


def _frame_matrix(frame, metres_per_unit):
    x, y, z, w = frame["rotationXyzw"]
    return Matrix.LocRotScale(Vector(frame["translationMetres"]) / metres_per_unit, Quaternion((w, x, y, z)), None)


def _body_frames(collection, rig, bodies, metres_per_unit, rollback):
    bones = {bone["hkx_object_id"]: bone.name for bone in rig.data.bones if "hkx_object_id" in bone}
    frames = {}
    for body in bodies:
        identity = body["objectId"]
        bone_name = bones.get(body.get("boneObjectId"))
        model_frame = body.get("modelFrame")
        if bone_name is None and model_frame is None:
            continue
        obj = bpy.data.objects.new(f"HKX Body Frame {body.get('name') or identity}", None)
        rollback.callback(bpy.data.objects.remove, obj, do_unlink=True)
        obj.hide_select = True
        obj.hide_render = True
        obj.empty_display_size = 0.0
        collection.objects.link(obj)
        if bone_name is None:
            obj.matrix_basis = _frame_matrix(model_frame, metres_per_unit)
        else:
            _target_bone(obj, "COPY_LOCATION", rig, bone_name)
            _target_bone(obj, "COPY_ROTATION", rig, bone_name)
        frames[identity] = obj
    return frames


def _octahedron(radius):
    return [(radius, 0, 0), (-radius, 0, 0), (0, radius, 0),
            (0, -radius, 0), (0, 0, radius), (0, 0, -radius)]


def _arrow(axis, start, end, radius):
    vertices = [(start, radius, radius), (start, -radius, radius), (start, -radius, -radius),
                (start, radius, -radius), (end, 0, 0)]
    shift = (3 - axis) % 3
    return [point[shift:] + point[:shift] for point in vertices]


def _glyph_geometry(kind, axis):
    if kind == "mass" or kind == "motor" and axis is None:
        return _octahedron(0.025 if kind == "mass" else 0.018), _OCTAHEDRON
    arrows = list(range(3)) if kind.startswith("joint") else [axis]
    start, end, width = (0.055, 0.115, 0.012) if kind == "motor" else (0, 0.05, 0.006)
    if kind == "jointB":
        end = -end
    vertices = []
    faces = []
    glyph_faces = ((3, 2, 1, 0), (1, 4, 0), (2, 4, 1), (3, 4, 2), (0, 4, 3))
    if end < start:
        glyph_faces = [tuple(reversed(face)) for face in glyph_faces]
    for direction in arrows:
        base = len(vertices)
        vertices.extend(_arrow(direction, start, end, width))
        faces.extend(tuple(base + index for index in face) for face in glyph_faces)
    return vertices, faces


def _marker_mesh(kind, axis, metres_per_unit, rollback):
    mesh = bpy.data.meshes.new(f"HKX Physics {kind} Marker")
    rollback.callback(bpy.data.meshes.remove, mesh)
    vertices, faces = _glyph_geometry(kind, axis)
    mesh.from_pydata([Vector(point) / metres_per_unit for point in vertices], [], faces)
    material = bpy.data.materials.new(f"HKX Physics {kind} Display")
    rollback.callback(bpy.data.materials.remove, material)
    material.diffuse_color = _COLORS[kind]
    mesh.materials.append(material)
    return mesh


def _marker(collection, mesh, name, kind, parent, identity, rollback):
    obj = bpy.data.objects.new(name, mesh)
    rollback.callback(bpy.data.objects.remove, obj, do_unlink=True)
    obj.show_in_front = True
    obj.hide_render = True
    obj.color = _COLORS[kind]
    obj.lock_location = obj.lock_rotation = obj.lock_scale = (True, True, True)
    obj.rotation_mode = "QUATERNION"
    obj.parent = parent
    obj[_MARKER] = "joint" if kind.startswith("joint") else kind
    obj[_RECORD_ID] = identity
    collection.objects.link(obj)
    return obj


def _edited_value_driver(obj, path, axis, collection, entry, expression):
    driver = obj.driver_add(path, axis).driver
    driver.type = "SCRIPTED"
    variable = driver.variables.new()
    variable.name = "edited"
    variable.type = "SINGLE_PROP"
    target, = variable.targets
    target.id_type = "COLLECTION"
    target.id = collection
    target.data_path = entry.path_from_id("value")
    driver.expression = expression


def _frame_drivers(obj, collection, entries, identity, endpoint, metres_per_unit):
    for path, components, labels, factor in (
        ("location", "XYZ", "position", metres_per_unit),
        ("rotation_quaternion", "WXYZ", "rotation", 1.0),
    ):
        for axis, component in enumerate(components):
            entry = entries.get((identity, f"frame{endpoint}.{labels}{component}"))
            if entry is not None:
                expression = f"edited / {factor!r}" if factor != 1.0 else "edited"
                _edited_value_driver(obj, path, axis, collection, entry, expression)


def _restore_property(owner, key, prior):
    if prior is None:
        del owner[key]
    else:
        owner[key] = prior


def _set_property(owner, key, value, rollback):
    prior = owner.get(key)
    owner[key] = value
    rollback.callback(_restore_property, owner, key, prior)


def _write_text(text, payload):
    text.clear()
    text.write(payload)


def _store_body_layout(collection, physics, owners, rollback):
    rows = _body_rows(physics)
    if rows.keys() != owners.keys():
        raise ValueError("The imported ragdoll does not have one physics owner per authored body.")
    records = [record["objectId"] if record["kind"] == "body" else record for record in physics["records"]]
    payload = json.dumps({**physics, "records": records, "bodies": list(rows)}, allow_nan=False)
    serialized_rows = {identity: json.dumps(row, allow_nan=False) for identity, row in rows.items()}
    for identity, obj in owners.items():
        _set_property(obj, _BODY_DATA, serialized_rows[identity], rollback)
    text = collection[_AUTHORED]
    rollback.callback(_write_text, text, text.as_string())
    _write_text(text, payload)
    _set_property(collection, _BODY_LAYOUT, 1, rollback)


def _body_span_plan(ragdoll_collection, rig, physics):
    """! Resolve aliases and canonical owners in source bone and child order."""
    displays = bone_displays(ragdoll_collection, rig)
    indexed_bones = {bone.get("hkx_source_index"): bone for bone in rig.data.bones}
    if len(indexed_bones) != len(rig.data.bones) or indexed_bones.keys() != set(range(len(indexed_bones))):
        raise ValueError("The imported ragdoll has missing or duplicate source bone indices.")
    bones = [indexed_bones[index] for index in range(len(indexed_bones))]
    bindings = {bone["hkx_object_id"]: bone.get("hkx_body_object_id") for bone in bones}
    rows = _body_rows(physics)
    if len(bindings) != len(bones) or any(identity not in rows for identity in bindings.values() if identity is not None):
        raise ValueError("The imported ragdoll has inconsistent bone-to-body UUID bindings.")
    for row in rows.values():
        body = row["body"]
        bone = body.get("boneObjectId")
        if bone is not None and bindings.get(bone) != body["objectId"]:
            raise ValueError(f"The imported bone-to-body binding does not match body {body['objectId']}.")

    children = {bone["hkx_object_id"]: [] for bone in bones}
    for bone in bones:
        if bone.parent is not None:
            children[bone.parent["hkx_object_id"]].append(bone["hkx_object_id"])
    expected = {(bone, child) for bone, descendants in children.items() for child in descendants or (None,)}
    if not displays.keys() <= expected:
        raise ValueError("The imported ragdoll has stale span or leaf endpoint UUIDs.")
    candidates = {}
    aliases = {}
    for bone, descendants in children.items():
        identity = bindings[bone]
        if identity is None:
            continue
        endpoints = descendants or (None,)
        candidates.setdefault(identity, displays.get((bone, endpoints[0])))
        for child in endpoints:
            if (obj := displays.get((bone, child))) is not None:
                aliases[obj] = identity
    return {identity: obj for identity, obj in candidates.items() if obj is not None}, aliases


def _enable_body_spans(aliases, rollback):
    for obj, identity in aliases.items():
        _set_property(obj, _MARKER, "body", rollback)
        _set_property(obj, _RECORD_ID, identity, rollback)
        for prop, value in (("hide_select", False), ("lock_location", (True, True, True)),
                            ("lock_rotation", (True, True, True)), ("lock_scale", (True, True, True))):
            prior = tuple(getattr(obj, prop)) if isinstance(value, tuple) else getattr(obj, prop)
            setattr(obj, prop, value)
            rollback.callback(setattr, obj, prop, prior)


def _mass_marker(collection, body, record, frames, mesh, metres_per_unit, rollback, warnings):
    identity = body["objectId"]
    name = record["name"] or identity
    parent = frames.get(identity)
    obj = _marker(collection, mesh, f"Mass {name}", "mass", parent, identity, rollback)
    center = body.get("centerOfMassMetres")
    if parent is not None and center is not None:
        obj.location = Vector(center) / metres_per_unit
    if parent is None or center is None:
        warnings.append(f"The authored location of mass marker {name!r} is unavailable.")
    return obj


def _add_entry(collection, key, value, rollback):
    index = len(collection.hkx3_physics_values)
    entry = collection.hkx3_physics_values.add()
    rollback.callback(collection.hkx3_physics_values.remove, index)
    entry.object_id, entry.field_key = key
    entry.value = value


def project_physics(ragdoll_collection, rig, physics, metres_per_unit, rollback):
    """! Store canonical body records on spans and create pose-following markers."""
    if physics is None or not physics["records"]:
        return []
    if physics_collection(ragdoll_collection) is not None:
        raise ValueError("The imported ragdoll already has a physics editor.")
    expected = _editable_fields(physics)
    owners, aliases = _body_span_plan(ragdoll_collection, rig, physics)
    collection = _child_collection(ragdoll_collection, "Ragdoll Physics", rollback)
    collection[_COLLECTION_ROLE] = True
    text = bpy.data.texts.new(f"{collection.name} Records")
    rollback.callback(bpy.data.texts.remove, text)
    collection[_AUTHORED] = text
    for key, value in expected.items():
        _add_entry(collection, key, value, rollback)

    entries = _entries(collection)
    records = {record["objectId"]: record for record in physics["records"]}
    frames = _body_frames(collection, rig, physics["bodies"], metres_per_unit, rollback)
    warnings = []
    meshes = {}

    def marker(name, kind, frame, identity, axis=None):
        key = kind, axis
        if key not in meshes:
            meshes[key] = _marker_mesh(kind, axis, metres_per_unit, rollback)
        return _marker(collection, meshes[key], name, kind, frame, identity, rollback)

    for body in physics["bodies"]:
        identity = body["objectId"]
        if identity not in owners:
            if ("mass", None) not in meshes:
                meshes["mass", None] = _marker_mesh("mass", None, metres_per_unit, rollback)
            owners[identity] = _mass_marker(collection, body, records[identity], frames, meshes["mass", None],
                                            metres_per_unit, rollback, warnings)

    for joint in physics["joints"]:
        identity = joint["definitionObjectId"]
        name = joint.get("name") or records[identity].get("name") or records[identity]["typeName"]
        endpoints = {}
        for endpoint in ("A", "B"):
            frame = joint.get(f"frame{endpoint}")
            parent = frames.get(joint[f"body{endpoint}ObjectId"])
            if frame is None or parent is None:
                warnings.append(f"Endpoint {endpoint} marker unavailable for joint {name!r}.")
                continue
            endpoints[endpoint] = parent, frame
            obj = marker(f"{name} {joint['variant']} {endpoint}", f"joint{endpoint}", parent, identity)
            obj[_JOINT_ID] = joint["objectId"]
            obj[_ENDPOINT] = endpoint
            obj.matrix_basis = _frame_matrix(frame, metres_per_unit)
            _frame_drivers(obj, collection, entries, identity, endpoint, metres_per_unit)

        for slot in joint["motorSlots"]:
            motor = slot.get("motorObjectId")
            if motor is None:
                continue
            endpoint = "B" if slot.get("switchBodies") else "A"
            if endpoint not in endpoints:
                warnings.append(f"Motor slot {slot['index']} marker unavailable for joint {name!r}.")
                continue
            parent, frame = endpoints[endpoint]
            axis = slot.get("axisIndex") if slot.get("coordinate") != "unspecified" else None
            axis = axis if axis in (0, 1, 2) else None
            obj = marker(f"{name} {joint['variant']} Motor {slot['index']}", "motor", parent, motor, axis)
            obj[_JOINT_ID] = joint["objectId"]
            obj[_SLOT] = slot["index"]
            obj.matrix_basis = _frame_matrix(frame, metres_per_unit)
            _frame_drivers(obj, collection, entries, identity, endpoint, metres_per_unit)
    _enable_body_spans(aliases, rollback)
    _store_body_layout(collection, physics, owners, rollback)
    return warnings


def _verify_legacy_records(legacy, verified):
    if (legacy.get("identitySha256") != verified.get("identitySha256") or legacy["joints"] != verified["joints"]
            or any(verified.get(key) != value for key, value in legacy.items() if key not in {"records", "bodies"})):
        raise ValueError("The stored physics snapshot does not match the verified source.")
    source_bodies = {identity: row["body"] for identity, row in _body_rows(verified).items()}
    legacy_bodies = _body_rows(legacy)
    if source_bodies.keys() != legacy_bodies.keys() or any(
            source_bodies[identity].get(key) != value for identity, row in legacy_bodies.items()
            for key, value in row["body"].items()):
        raise ValueError("The stored body records do not match the verified source.")
    try:
        source_records = {record["objectId"]: record for record in verified["records"]}
        if source_records.keys() != {record["objectId"] for record in legacy["records"]}:
            raise ValueError("The stored physics records do not match the verified source UUIDs.")
        for record in legacy["records"]:
            source = source_records[record["objectId"]]
            fields = {field["key"]: field for field in source["fields"]}
            if (any(source.get(key) != value for key, value in record.items() if key != "fields")
                    or any(fields.get(field["key"]) != field for field in record["fields"])):
                raise ValueError(f"The stored physics record {record['objectId']} does not match the verified source.")
    except (KeyError, TypeError) as error:
        raise ValueError("The stored ragdoll has malformed legacy physics records.") from error


def _remove_retired_inertia(ragdoll_collection, rollback):
    # Follow exclusively owned links, leaving any objects linked elsewhere available there.
    for parent, collection in reversed(owned_display_collections(ragdoll_collection)):
        for obj in list(collection.objects):
            if obj.get("hkx_inertia_box") is True and _MARKER not in obj:
                collection.objects.unlink(obj)
                rollback.callback(collection.objects.link, obj)
        if (parent is not None and collection.get("hkx_ragdoll_inertia") is True
                and not collection.objects and not collection.children):
            parent.children.unlink(collection)
            rollback.callback(parent.children.link, collection)


def upgrade_physics(ragdoll_collection, rig, verified, metres_per_unit, rollback):
    """! Install the verified body layout while preserving the existing staged registry."""
    if not needs_physics_layout(ragdoll_collection):
        return []
    collection = physics_collection(ragdoll_collection)
    if collection is None:
        warnings = project_physics(ragdoll_collection, rig, verified, metres_per_unit, rollback)
        _remove_retired_inertia(ragdoll_collection, rollback)
        return warnings
    legacy = _read_authored(collection, ragdoll_collection)
    _verify_legacy_records(legacy, verified)
    previous = _editable_fields(legacy)
    expected = _editable_fields(verified)
    entries = _entries(collection)
    if (entries.keys() != previous.keys() or not previous.keys() <= expected.keys()
            or any(not math.isfinite(entry.value) for entry in entries.values())):
        raise ValueError("The staged fields do not match the verified authored physics records.")
    text = collection[_AUTHORED]
    if (not collection.is_editable or collection.users - collection.use_fake_user != 1
            or text.users - text.use_fake_user != 1):
        raise ValueError("The imported legacy physics editor does not belong exclusively to this ragdoll.")

    owners, aliases = _body_span_plan(ragdoll_collection, rig, verified)
    body_rows = _body_rows(verified)
    mass_markers = {}
    for obj in collection.objects:
        if obj.get(_MARKER) != "mass":
            continue
        identity = obj.get(_RECORD_ID)
        if identity not in body_rows or identity in mass_markers or len(obj.users_collection) != 1 or not obj.is_editable:
            raise ValueError("The imported legacy mass markers have inconsistent body ownership.")
        mass_markers[identity] = obj

    for key in expected.keys() - previous.keys():
        _add_entry(collection, key, expected[key], rollback)

    warnings = []
    missing = body_rows.keys() - owners.keys() - mass_markers.keys()
    if missing:
        frames = _body_frames(collection, rig, [row["body"] for identity, row in body_rows.items() if identity in missing],
                              metres_per_unit, rollback)
        mesh = _marker_mesh("mass", None, metres_per_unit, rollback)
        for identity, row in body_rows.items():
            if identity in missing:
                mass_markers[identity] = _mass_marker(collection, row["body"], row["record"], frames, mesh,
                                                       metres_per_unit, rollback, warnings)
    for identity, obj in mass_markers.items():
        if identity in owners:
            # Retire the old inspector binding while preserving the existing marker data.
            for key in (_MARKER, _RECORD_ID):
                rollback.callback(obj.__setitem__, key, obj[key])
                del obj[key]
            for prop in ("hide_select", "hide_viewport"):
                rollback.callback(setattr, obj, prop, getattr(obj, prop))
                setattr(obj, prop, True)
        else:
            owners[identity] = obj
    _enable_body_spans(aliases, rollback)
    _store_body_layout(collection, verified, owners, rollback)
    _remove_retired_inertia(ragdoll_collection, rollback)
    return warnings


def _readout(layout, label, value):
    row = layout.split(factor=0.67)
    row.label(text=label)
    if isinstance(value, bool):
        text = "Yes" if value else "No"
    elif isinstance(value, (int, float)):
        text = f"{value:.6g}"
    else:
        text = "Unavailable" if value is None else str(value)
    row.label(text=text)


class HKX3_PT_ragdoll_physics(bpy.types.Panel):
    """! Inspect the authored body, joint, or motor associated with the active marker."""

    bl_label = "Ragdoll Physics"
    bl_space_type = "VIEW_3D"
    bl_region_type = "UI"
    bl_category = "HKX3"

    @classmethod
    def poll(cls, context):
        return context.object is not None and _MARKER in context.object

    def draw(self, context):
        marker = context.object
        layout = self.layout
        try:
            ragdoll = physics_owner(context.scene, marker)
            collection = physics_collection(ragdoll)
            if collection is None:
                raise ValueError("The imported ragdoll has no physics editor.")
            physics = _read_authored(collection, ragdoll)
            entries = _entries(collection)
        except ValueError as error:
            layout.label(text=str(error), icon="ERROR")
            return
        identity = marker[_RECORD_ID]
        record = next((row for row in physics["records"] if row["objectId"] == identity), None)
        if record is None:
            layout.label(text="The selected marker has no authored physics record.", icon="ERROR")
            return
        if record.get("name"):
            layout.label(text=record["name"])
        layout.label(text=record["typeName"])
        if marker[_MARKER] in {"joint", "motor"}:
            joint = next((row for row in physics["joints"] if row["objectId"] == marker.get(_JOINT_ID)), None)
            if joint is not None:
                layout.label(text=f"{joint['variant'].capitalize()} joint")
                if marker[_MARKER] == "joint":
                    layout.label(text=f"Endpoint {marker[_ENDPOINT]}")
                    uses = sum(row["definitionObjectId"] == identity for row in physics["joints"])
                    if uses > 1:
                        layout.label(text=f"Shared by {uses} joint instances")
                    for slot in joint["motorSlots"]:
                        if slot.get("motorObjectId") is None:
                            _readout(layout, f"Motor slot {slot['index']}", "Unassigned")
                else:
                    slot = next((row for row in joint["motorSlots"] if row["index"] == marker[_SLOT]), None)
                    _readout(layout, "Motor slot", marker[_SLOT])
                    if slot is not None:
                        for key, label in (("coordinate", "Coordinate"), ("axisIndex", "Axis index"),
                                           ("enabled", "Enabled"), ("targetAngleDegrees", "Target angle (°)"),
                                           ("targetPositionMetres", "Target position (m)"),
                                           ("chainLinkIndex", "Chain link"), ("switchBodies", "Switch bodies")):
                            if slot.get(key) is not None:
                                _readout(layout, label, slot[key])
                        if orientation := slot.get("targetOrientation"):
                            layout.label(text="Target orientation")
                            for index in range(0, len(orientation), 3):
                                layout.label(text="  ".join(f"{value:.5g}" if isinstance(value, (int, float)) else str(value)
                                                           for value in orientation[index:index + 3]))
                    uses = sum(row.get("motorObjectId") == identity
                               for instance in physics["joints"] for row in instance["motorSlots"])
                    if uses > 1:
                        layout.label(text=f"Shared by {uses} motor slots")
        for field in record["fields"]:
            entry = entries.get((identity, field["key"])) if field["editable"] else None
            if entry is not None:
                layout.prop(entry, "value", text=field["label"])
            else:
                _readout(layout, field["label"], field.get("value"))


def register():
    """! Register the persisted physics values and the marker inspector."""
    bpy.utils.register_class(HKX3_PhysicsValue)
    bpy.types.Collection.hkx3_physics_values = bpy.props.CollectionProperty(type=HKX3_PhysicsValue, options=set())
    bpy.utils.register_class(HKX3_PT_ragdoll_physics)


def unregister():
    """! Remove editor RNA without discarding stored values in the blend file."""
    bpy.utils.unregister_class(HKX3_PT_ragdoll_physics)
    del bpy.types.Collection.hkx3_physics_values
    bpy.utils.unregister_class(HKX3_PhysicsValue)
