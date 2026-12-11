# SPDX-License-Identifier: GPL-3.0-only

"""Store and rebase the HKX source link in a Blender collection."""

from os import fsdecode
from os.path import dirname, isabs
from pathlib import Path

import bpy
from bpy.app.handlers import persistent


_SOURCE_PATH = "hkx_source_path"
_UNSAVED_BASE = "hkx_unsaved_source_directory"
_links_before_save = []


def blend_save_directory(context):
    """! Return the current project directory or Blender's initial Save As directory on Fedora."""
    if bpy.data.filepath:
        return dirname(bpy.data.filepath)

    # Blender 5.2 uses the newest recent file's directory before falling back to the home directory.
    if context.preferences.filepaths.recent_files:
        history = bpy.utils.user_resource("CONFIG", path="recent-files.txt")
        if history:
            try:
                with open(history, "rb") as recent_files:
                    for line in recent_files:
                        if entry := line.rstrip(b"\r\n"):
                            path = fsdecode(entry)
                            if isabs(path):
                                return dirname(path)
                            break
            except FileNotFoundError:
                pass
    return str(Path.home())


def store_source_path(collection, source_path, relative_to):
    """! Store an absolute link or relativize it against the supplied directory."""
    if relative_to is not None:
        source_path = bpy.path.relpath(source_path, start=relative_to)
        if not bpy.data.filepath:
            collection[_UNSAVED_BASE] = relative_to
    collection[_SOURCE_PATH] = source_path


def resolve_source_path(collection):
    """! Resolve one source link against the same base used when it was stored."""
    path = collection.get(_SOURCE_PATH)
    if not isinstance(path, str) or not path:
        raise ValueError("The HKX collection has no linked source file.")
    return bpy.path.abspath(path, start=collection.get(_UNSAVED_BASE))


@persistent
def _rebase_before_save(filepath):
    """! Rebase local HKX links before Blender writes the destination file."""
    if not filepath:
        return

    active_directory = dirname(bpy.data.filepath)
    destination_directory = dirname(filepath)
    for collection in bpy.data.collections:
        if collection.library is not None or not collection.is_editable or "hkx_snapshot_sha256" not in collection:
            continue
        path = collection.get(_SOURCE_PATH)
        if not isinstance(path, str) or not path.startswith("//"):
            continue
        unsaved_base = collection.get(_UNSAVED_BASE)
        base = unsaved_base or active_directory
        if not isinstance(base, str) or not isabs(base):
            continue
        if base == destination_directory and unsaved_base is None:
            continue

        rebased = bpy.path.relpath(bpy.path.abspath(path, start=base), start=destination_directory)
        _links_before_save.append((collection, path, unsaved_base))
        collection[_SOURCE_PATH] = rebased
        if unsaved_base is not None:
            del collection[_UNSAVED_BASE]


def _finish_save(keep_changes):
    """! Commit the rebased links or restore the active document's original links."""
    try:
        if not keep_changes:
            for collection, path, unsaved_base in _links_before_save:
                collection[_SOURCE_PATH] = path
                if unsaved_base is not None:
                    collection[_UNSAVED_BASE] = unsaved_base
    finally:
        _links_before_save.clear()


@persistent
def _after_save(filepath):
    # Save Copy writes the rebased links without making the destination the active file.
    _finish_save(bpy.data.filepath == filepath)


@persistent
def _after_failed_save(_filepath):
    _finish_save(False)


_SAVE_HANDLERS = (
    (bpy.app.handlers.save_pre, _rebase_before_save),
    (bpy.app.handlers.save_post, _after_save),
    (bpy.app.handlers.save_post_fail, _after_failed_save),
)


def register():
    for handlers, callback in _SAVE_HANDLERS:
        handlers.append(callback)


def unregister():
    for handlers, callback in _SAVE_HANDLERS:
        handlers.remove(callback)
