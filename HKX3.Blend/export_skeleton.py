# SPDX-License-Identifier: GPL-3.0-only

"""Export the authored HKX skeleton with a verified collection's physics edits."""

from contextlib import ExitStack
from os.path import abspath, basename

import bpy
from bpy.props import BoolProperty, EnumProperty, StringProperty
from bpy_extras.io_utils import ExportHelper

from .hkx3_bridge import export_skeleton, read_linked_physics
from .linked_skeleton import imported_armature, linked_skeleton_request, ragdoll_child, selected_hkx_collection
from .ragdoll_physics import adopt_physics, authored_physics, needs_physics_layout, physics_patches, upgrade_physics
from .source_link import blend_save_directory, store_source_path


def _export_path(path, export_format):
    extension = ".hkx" if export_format == "BINARY" else ".hkx.xml"
    if path.lower().endswith(extension):
        return path
    for suffix in (".hkx.xml", ".hkx", ".xml"):
        if path.lower().endswith(suffix):
            return path[:-len(suffix)] + extension
    return path + extension


def _adopt_export(collection, ragdoll, result, relative_to):
    if ragdoll is not None and authored_physics(ragdoll) is not None:
        adopt_physics(ragdoll, result["physics"])
    store_source_path(collection, result["sourcePath"], relative_to)
    collection["hkx_snapshot_sha256"] = result["persistedSnapshotSha256"]


class HKX3_OT_export_skeleton(bpy.types.Operator, ExportHelper):
    """! Write the selected HKX import with its authored physics edits."""

    bl_idname = "export_scene.hkx3"
    bl_label = "Export HKX"
    filename_ext = ".hkx"
    check_extension = False

    filter_glob: StringProperty(default="*.hkx;*.hkx.xml", options={"HIDDEN", "SKIP_SAVE"})
    collection_name: StringProperty(options={"HIDDEN", "SKIP_SAVE"})
    export_format: EnumProperty(
        name="Export Format",
        items=[("BINARY", "Binary HKX", "Write Skyrim SE binary HKX"),
               ("XML", "HKX XML", "Write resumable HKX3 XML")],
        default="BINARY",
    )
    write_sidecar: BoolProperty(
        name="Write UUID Sidecar",
        description="Write a matching binary sidecar and adopt the export as the working source",
        default=False,
    )

    @classmethod
    def poll(cls, context):
        collection = selected_hkx_collection(context)
        return collection is not None and collection.is_editable

    def invoke(self, context, event):
        self.collection_name = selected_hkx_collection(context).name
        return super().invoke(context, event)

    def check(self, _context):
        if not basename(self.filepath):
            return False
        pathname = _export_path(self.filepath, self.export_format)
        if pathname == self.filepath:
            return False
        self.filepath = pathname
        return True

    def draw(self, _context):
        header, body = self.layout.panel("HKX3_export_format", default_closed=False)
        header.label(text="Export Format")
        if body is not None:
            body.prop_enum(self, "export_format", "BINARY")
            body.prop_enum(self, "export_format", "XML")
            if self.export_format == "BINARY":
                body.prop(self, "write_sidecar")

    def execute(self, context):
        collection = (bpy.data.collections.get(self.collection_name) if self.collection_name
                      else selected_hkx_collection(context))
        if collection is None or not collection.is_editable or collection not in context.scene.collection.children_recursive:
            self.report({"ERROR"}, "Select an editable HKX collection to export.")
            return {"CANCELLED"}
        if not basename(self.filepath):
            self.report({"ERROR"}, "Choose a destination for the HKX export.")
            return {"CANCELLED"}

        try:
            ragdoll = ragdoll_child(collection)
            link = linked_skeleton_request(collection, ragdoll)
            patches = physics_patches(ragdoll) if ragdoll is not None else []
            destination = abspath(bpy.path.abspath(_export_path(self.filepath, self.export_format)))
            sidecar = self.export_format == "BINARY" and self.write_sidecar
            resumable = self.export_format == "XML" or sidecar
            relative_to = (blend_save_directory(context) if resumable and collection["hkx_source_path"].startswith("//")
                           else None)
            result = export_skeleton(link, patches, destination, sidecar=sidecar)
        except (OSError, RuntimeError, ValueError) as error:
            self.report({"ERROR"}, str(error))
            return {"CANCELLED"}

        if result.get("schemaVersion") != 1 or result.get("resumable") != resumable:
            self.report({"ERROR"}, "The HKX bridge returned an unsupported export result.")
            return {"CANCELLED"}
        if resumable:
            try:
                _adopt_export(collection, ragdoll, result, relative_to)
            except (OSError, RuntimeError, ValueError) as error:
                self.report({"ERROR"}, f"Wrote {destination!r}, but could not adopt it as the working source. {error}")
                return {"CANCELLED"}
        self.report({"INFO"}, f"Exported HKX skeleton to {destination!r}.")
        return {"FINISHED"}


class HKX3_OT_load_physics(bpy.types.Operator):
    """! Load or upgrade the authored physics inspector on a linked ragdoll import."""

    bl_idname = "hkx3.load_physics"
    bl_label = "Load Physics Properties"
    bl_options = {"UNDO"}

    @classmethod
    def poll(cls, context):
        collection = selected_hkx_collection(context)
        if collection is None or not collection.is_editable or context.mode != "OBJECT":
            return False
        try:
            ragdoll = ragdoll_child(collection)
            return ragdoll is not None and needs_physics_layout(ragdoll)
        except ValueError:
            return False

    def execute(self, context):
        collection = selected_hkx_collection(context)
        try:
            ragdoll = ragdoll_child(collection)
            result = read_linked_physics(linked_skeleton_request(collection, ragdoll))
            if result.get("schemaVersion") != 1 or not result.get("physics"):
                raise ValueError("The linked HKX has no authored ragdoll physics records.")
            rig = imported_armature(ragdoll)
            with ExitStack() as rollback:
                warnings = upgrade_physics(ragdoll, rig, result["physics"], context.scene.unit_settings.scale_length, rollback)
                rollback.pop_all()
        except (OSError, RuntimeError, ValueError) as error:
            self.report({"ERROR"}, str(error))
            return {"CANCELLED"}
        if warnings:
            self.report({"WARNING"}, "\n".join(warnings))
        return {"FINISHED"}


def _draw_export_menu(menu, context):
    menu.layout.operator_context = "INVOKE_DEFAULT"
    menu.layout.operator(HKX3_OT_export_skeleton.bl_idname, text="HKX (.hkx, .hkx.xml)")


def register():
    """! Register the export menu and the legacy physics-loader operator."""
    bpy.utils.register_class(HKX3_OT_export_skeleton)
    bpy.utils.register_class(HKX3_OT_load_physics)
    bpy.types.TOPBAR_MT_file_export.append(_draw_export_menu)


def unregister():
    """! Remove the Blender export and linked-physics controls."""
    bpy.types.TOPBAR_MT_file_export.remove(_draw_export_menu)
    bpy.utils.unregister_class(HKX3_OT_load_physics)
    bpy.utils.unregister_class(HKX3_OT_export_skeleton)
