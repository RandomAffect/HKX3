# SPDX-License-Identifier: GPL-3.0-only

"""HKX3 Blender extension."""

import bpy

from .hkx3_bridge import load_bridge
from .import_skeleton import HKX3_OT_import_skeleton, draw_import_menu


def register():
    """Load the managed library and register the import operator."""
    load_bridge()
    bpy.utils.register_class(HKX3_OT_import_skeleton)
    try:
        bpy.types.TOPBAR_MT_file_import.append(draw_import_menu)
    except Exception:
        bpy.utils.unregister_class(HKX3_OT_import_skeleton)
        raise


def unregister():
    """Remove the importer and leave the process-wide .NET runtime available."""
    bpy.types.TOPBAR_MT_file_import.remove(draw_import_menu)
    bpy.utils.unregister_class(HKX3_OT_import_skeleton)
