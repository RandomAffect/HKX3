# SPDX-License-Identifier: GPL-3.0-only

"""Blender file browser and operator for HKX animation skeletons."""

import bpy
from bpy.props import EnumProperty, StringProperty
from bpy.types import Operator
from bpy_extras.io_utils import ImportHelper

from .hkx3_bridge import read_skeleton
from .skeleton_projection import project_animation_skeleton


_CONTEXT_REQUIRED = "HKX import requires Object Mode and an editable scene."


class HKX3_OT_import_skeleton(Operator, ImportHelper):
    """Import a Skyrim Special Edition animation skeleton from binary HKX or HKX3 XML"""

    bl_idname = "import_scene.hkx3"
    bl_label = "Import HKX"
    bl_options = {"UNDO"}

    filename_ext = ".hkx"
    filter_glob: StringProperty(default="*.hkx;*.xml", options={"HIDDEN", "SKIP_SAVE"})
    import_type: EnumProperty(
        name="Import Type",
        items=[("SKELETON", "Skeleton", "Import the animation skeleton as an armature")],
        default="SKELETON",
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
            body.prop(self, "import_type", expand=True, text="")

    def execute(self, context):
        # The scene and mode can change while the file browser is open.
        if not self.poll(context):
            self.report({"ERROR"}, _CONTEXT_REQUIRED)
            return {"CANCELLED"}
        if not self.filepath:
            self.report({"ERROR"}, "Select an HKX skeleton file (.hkx or .xml).")
            return {"CANCELLED"}

        try:
            snapshot = read_skeleton(bpy.path.abspath(self.filepath))
            collection = project_animation_skeleton(context, snapshot)
        except (OSError, RuntimeError, ValueError) as error:
            self.report({"ERROR"}, str(error))
            return {"CANCELLED"}

        self.report({"INFO"}, f"Imported HKX animation skeleton into {collection.name!r}.")
        return {"FINISHED"}


def draw_import_menu(menu, context):
    """Open the HKX file browser from Blender's File → Import menu."""
    menu.layout.operator_context = "INVOKE_DEFAULT"
    menu.layout.operator(HKX3_OT_import_skeleton.bl_idname, text="HKX (.hkx, .xml)")
