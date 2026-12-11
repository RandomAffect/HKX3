# SPDX-License-Identifier: GPL-3.0-only

"""Blender file browser and operator for HKX skeletons."""

from os.path import abspath

import bpy
from bpy.props import BoolProperty, EnumProperty, StringProperty
from bpy.types import Operator
from bpy_extras.io_utils import ImportHelper

from .hkx3_bridge import read_skeleton
from .skeleton_projection import project_skeleton
from .source_link import blend_save_directory


_CONTEXT_REQUIRED = "HKX import requires Object Mode and an editable scene."


class HKX3_OT_import_skeleton(Operator, ImportHelper):
    """Import a Skyrim Special Edition skeleton from binary HKX or HKX3 XML"""

    bl_idname = "import_scene.hkx3"
    bl_label = "Import HKX"
    bl_options = {"UNDO"}

    filename_ext = ".hkx"
    filepath: StringProperty(
        name="File Path",
        description="HKX skeleton file to import",
        maxlen=1024,
        subtype="FILE_PATH",
        options={"SKIP_PRESET", "HIDDEN", "PATH_SUPPORTS_BLEND_RELATIVE"},
    )
    filter_glob: StringProperty(default="*.hkx;*.xml", options={"HIDDEN", "SKIP_SAVE"})
    import_type: EnumProperty(
        name="Import Type",
        items=[("SKELETON", "Skeleton", "Import the animation skeleton and any ragdoll")],
        default="SKELETON",
    )
    use_absolute_path: BoolProperty(
        name="Use Absolute Path",
        description="Store the HKX source as an absolute path",
        default=False,
        options={"SKIP_SAVE"},
    )
    create_ground_plane: BoolProperty(
        name="Create Ground Plane",
        description="Add a floor beneath the imported ragdoll for simulation",
        default=False,
        options={"SKIP_SAVE"},
    )

    @classmethod
    def poll(cls, context):
        scene = context.scene
        if context.mode == "OBJECT" and scene is not None and scene.is_editable and context.view_layer is not None:
            return True
        cls.poll_message_set(_CONTEXT_REQUIRED)
        return False

    def draw(self, context):
        header, body = self.layout.panel("HKX3_import_type", default_closed=False)
        header.label(text="Import Type")
        if body is not None:
            body.prop_enum(self, "import_type", "SKELETON")

        header, body = self.layout.panel("HKX3_import_options", default_closed=False)
        header.label(text="Import Options")
        if body is not None:
            body.prop(self, "use_absolute_path")
            body.prop(self, "create_ground_plane")

    def execute(self, context):
        # The scene and mode can change while the file browser is open.
        if not self.poll(context):
            self.report({"ERROR"}, _CONTEXT_REQUIRED)
            return {"CANCELLED"}
        if not self.filepath:
            self.report({"ERROR"}, "Select an HKX skeleton file (.hkx or .xml).")
            return {"CANCELLED"}

        try:
            directory = None
            if not self.use_absolute_path or self.filepath.startswith("//"):
                directory = blend_save_directory(context)
            source_path = abspath(bpy.path.abspath(self.filepath, start=directory))
            snapshot = read_skeleton(source_path, include_ground=self.create_ground_plane)
            collection = project_skeleton(
                context, snapshot, relative_to=None if self.use_absolute_path else directory,
                report_warning=lambda message: self.report({"WARNING"}, message),
            )
        except (OSError, RuntimeError, ValueError) as error:
            self.report({"ERROR"}, str(error))
            return {"CANCELLED"}

        if warning := snapshot.get("groundWarning"):
            self.report({"WARNING"}, warning)
        self.report({"INFO"}, f"Imported HKX skeleton into {collection.name!r}.")
        return {"FINISHED"}


def draw_import_menu(menu, context):
    """Open the HKX file browser from Blender's File → Import menu."""
    menu.layout.operator_context = "INVOKE_DEFAULT"
    menu.layout.operator(HKX3_OT_import_skeleton.bl_idname, text="HKX (.hkx, .xml)")
