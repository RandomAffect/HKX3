# SPDX-License-Identifier: GPL-3.0-only

"""Project and edit the authored physics records behind ragdoll markers."""

import json
import math
import struct

import bpy
from mathutils import Matrix, Quaternion, Vector

from .ragdoll_display import _child_collection, _target_bone
from .ragdoll_ground import box_vertices
from .ragdoll_inertia import fit_inertia


_COLLECTION_ROLE = "hkx_ragdoll_physics"
_AUTHORED = "hkx_authored_physics"
_MARKER = "hkx_physics_marker"
_RECORD_ID = "hkx_physics_object_id"
_JOINT_ID = "hkx_physics_joint_id"
_ENDPOINT = "hkx_physics_endpoint"
_SLOT = "hkx_physics_motor_slot"
_DYNAMIC_MOTION_TYPES = {"Dynamic", "SphereInertia", "BoxInertia", "ThinBoxInertia"}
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


def _marker_collection(marker):
    if marker is None or _MARKER not in marker:
        return None
    collections = [collection for collection in marker.users_collection if collection.get(_COLLECTION_ROLE) is True]
    if len(collections) != 1:
        raise ValueError("The physics marker must belong to exactly one physics editor collection.")
    return collections[0]


def physics_owner(scene, marker):
    """! Resolve the owning ragdoll collection of a selected physics marker."""
    collection = _marker_collection(marker)
    if collection is None:
        return None
    owners = [child for child in scene.collection.children_recursive
              if "hkx_ragdoll_metadata" in child and child.children.get(collection.name) == collection]
    if len(owners) != 1:
        raise ValueError("The selected physics marker does not have one imported ragdoll owner.")
    return owners[0]


def _read_authored(collection):
    text = collection.get(_AUTHORED)
    if not isinstance(text, bpy.types.Text):
        raise ValueError("The imported ragdoll is missing its authored physics records.")
    try:
        data = json.loads(text.as_string())
    except (ValueError, TypeError) as error:
        raise ValueError("The imported ragdoll has malformed authored physics records.") from error
    if not isinstance(data, dict) or any(not isinstance(data.get(key), list) for key in ("records", "bodies", "joints")):
        raise ValueError("The imported ragdoll has malformed authored physics records.")
    return data


def authored_physics(ragdoll_collection):
    """! Return the imported authored physics snapshot when the editor is present."""
    collection = physics_collection(ragdoll_collection)
    return _read_authored(collection) if collection is not None else None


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
    expected = _editable_fields(_read_authored(collection))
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
    payload = json.dumps(physics, allow_nan=False)
    text = collection[_AUTHORED]
    text.clear()
    text.write(payload)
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


def _record_inertia(record, mass_entry):
    fields = {field["key"]: field.get("value") for field in record["fields"]}
    if fields.get("motionType") not in _DYNAMIC_MOTION_TYPES:
        return None
    mass = mass_entry.value if mass_entry is not None else fields.get("massKg")
    return fit_inertia(mass, tuple(fields.get(key) for key in ("inertiaXX", "inertiaYY", "inertiaZZ")))


def _inertia_boxes(collection, bodies, frames, records, entries, metres_per_unit, rollback, warnings):
    """! Draw derived inertia boxes on ragdoll bones in a hidden, non-physics collection."""
    display = None
    for body in bodies:
        if body.get("boneObjectId") is None:
            continue
        identity = body["objectId"]
        record = records[identity]
        mass_entry = entries.get((identity, "massKg"))
        try:
            fitted = _record_inertia(record, mass_entry)
        except ValueError as error:
            warnings.append(f"Inertia box unavailable for body {identity}. {error}")
            continue
        if fitted is None:
            continue
        mode, half_extents = fitted
        if mode == "PRINCIPAL":
            warnings.append(f"Inertia box unavailable for body {identity}. The limiting fit uses principal moments.")
            continue
        center = body.get("centerOfMassMetres")
        if identity not in frames or center is None:
            warnings.append(f"Inertia box unavailable for body {identity}. The center of mass or bone frame is missing.")
            continue

        if display is None:
            display = _child_collection(collection, "Ragdoll Inertia", rollback)
            display["hkx_ragdoll_inertia"] = True
            display.hide_viewport = True
            mesh = bpy.data.meshes.new("HKX Inertia Box")
            rollback.callback(bpy.data.meshes.remove, mesh)
            edges = [(index, index | bit) for index in range(8) for bit in (1, 2, 4) if not index & bit]
            mesh.from_pydata(box_vertices((1, 1, 1)), edges, [])
        name = record["name"] or identity
        obj = bpy.data.objects.new(f"Inertia {name}", mesh)
        rollback.callback(bpy.data.objects.remove, obj, do_unlink=True)
        obj["hkx_inertia_box"] = True
        obj["hkx_body_object_id"] = identity
        obj.display_type = "WIRE"
        obj.hide_select = True
        obj.hide_render = True
        obj.lock_location = obj.lock_rotation = obj.lock_scale = (True, True, True)
        display.objects.link(obj)
        obj.parent = frames[identity]
        obj.location = Vector(center) / metres_per_unit
        obj.scale = tuple(extent / metres_per_unit for extent in half_extents)
        if mass_entry is not None:
            for axis, extent in enumerate(obj.scale):
                # At fixed inertia each length is proportional to the inverse square root of mass.
                factor = extent * math.sqrt(mass_entry.value)
                expression = f"{factor!r} / sqrt(edited) if edited > 0.0 else 0.0"
                _edited_value_driver(obj, "scale", axis, collection, mass_entry, expression)


def project_physics(ragdoll_collection, rig, physics, metres_per_unit, rollback):
    """! Store canonical authored records and create selectable pose-following markers."""
    if physics is None or not physics["records"]:
        return []
    if physics_collection(ragdoll_collection) is not None:
        raise ValueError("The imported ragdoll already has a physics editor.")
    payload = json.dumps(physics, allow_nan=False)
    expected = _editable_fields(physics)
    collection = _child_collection(ragdoll_collection, "Ragdoll Physics", rollback)
    collection[_COLLECTION_ROLE] = True
    text = bpy.data.texts.new(f"{collection.name} Records")
    rollback.callback(bpy.data.texts.remove, text)
    text.write(payload)
    collection[_AUTHORED] = text
    for (identity, field), value in expected.items():
        entry = collection.hkx3_physics_values.add()
        entry.object_id = identity
        entry.field_key = field
        entry.value = value

    entries = _entries(collection)
    records = {record["objectId"]: record for record in physics["records"]}
    frames = _body_frames(collection, rig, physics["bodies"], metres_per_unit, rollback)
    warnings = []
    meshes = {}
    _inertia_boxes(collection, physics["bodies"], frames, records, entries, metres_per_unit, rollback, warnings)

    def marker(name, kind, frame, identity, axis=None):
        key = kind, axis
        if key not in meshes:
            meshes[key] = _marker_mesh(kind, axis, metres_per_unit, rollback)
        return _marker(collection, meshes[key], name, kind, frame, identity, rollback)

    for body in physics["bodies"]:
        identity = body["objectId"]
        name = records[identity]["name"] or identity
        if identity not in frames or body.get("centerOfMassMetres") is None:
            warnings.append(f"Mass marker unavailable for {name!r}.")
            continue
        obj = marker(f"Mass {name}", "mass", frames[identity], identity)
        obj.location = Vector(body["centerOfMassMetres"]) / metres_per_unit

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
            collection = _marker_collection(marker)
            physics = _read_authored(collection)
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
        if marker[_MARKER] == "mass" and any(body["objectId"] == identity and body.get("boneObjectId")
                                            for body in physics["bodies"]):
            try:
                fitted = _record_inertia(record, entries.get((identity, "massKg")))
            except ValueError as error:
                _readout(layout, "Inertia box", "Unavailable")
                layout.label(text=str(error))
            else:
                if fitted is not None:
                    mode, values = fitted
                    label = " × ".join(f"{2 * value:.6g}" for value in values) if mode == "BOX" else "Principal moments"
                    _readout(layout, "Inertia box dimensions (m)" if mode == "BOX" else "Inertia source", label)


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
