# SPDX-License-Identifier: GPL-3.0-only

"""Smoke-test the packaged Blender extension with -- ZIP FIXTURE RUN_DIRECTORY."""

from hashlib import sha256
import json
from os.path import relpath
from pathlib import Path
from shutil import copyfile
import sys
import tomllib
from uuid import UUID
from xml.etree import ElementTree
from zipfile import ZipFile

import bpy


XML_ROOT_ID = "urn:uuid:6e053d85-e71b-4efb-95b9-1ad48720b9af"
XML_BONE_IDS = {
    "Base": "urn:uuid:02a81cde-aaa1-4375-929b-de578d27f001",
    "Joint": "urn:uuid:02a81cde-aaa1-4375-929b-de578d27f002",
}


def check_archive(path):
    with ZipFile(path) as package:
        members = package.namelist()
        libraries = [
            member for member in members
            if member.startswith("lib/") and member.count("/") == 2 and member.endswith("/HKX3.Blend.dll")
        ]
        assert len(libraries) == 1, f"Expected one packaged HKX3.Blend.dll: {libraries}"
        directory = libraries[0].rsplit("/", 1)[0]
        digest = directory.removeprefix("lib/")
        assert len(digest) == 64 and all(character in "0123456789abcdef" for character in digest), directory
        config_name = f"{directory}/HKX3.Blend.runtimeconfig.json"
        required = {
            "blender_manifest.toml", "LICENSE.HKX3.txt", "LICENSE.HKX2Library.txt",
            f"{directory}/HKX3.dll", f"{directory}/HKX3.Blend.deps.json", config_name,
        }
        missing = required.difference(members)
        assert not missing, f"Missing extension ZIP members: {sorted(missing)}"
        damaged = package.testzip()
        assert damaged is None, f"Corrupt extension ZIP member: {damaged}"

        manifest = tomllib.loads(package.read("blender_manifest.toml").decode("utf-8"))
        assert manifest["id"] == "hkx3" and manifest["type"] == "add-on"
        assert manifest["platforms"] == ["linux-x64"], manifest["platforms"]
        runtime = json.loads(package.read(config_name))["runtimeOptions"]
        assert runtime["tfm"] == "net10.0" and runtime["framework"]["name"] == "Microsoft.NETCore.App", runtime


def check_registration(module, enabled):
    assert (module in bpy.context.preferences.addons) == enabled
    assert ("hkx3" in dir(bpy.ops.import_scene)) == enabled
    draw = bpy.types.TOPBAR_MT_file_import.draw
    callbacks = getattr(draw, "_draw_funcs", ())
    owners = (callback.__module__ for callback in callbacks)
    assert sum(owner == module or owner.startswith(module + ".") for owner in owners) == int(enabled)


def import_fixture(path, **options):
    children = bpy.context.scene.collection.children
    before = set(children.keys())
    assert bpy.ops.import_scene.hkx3(filepath=str(path), **options) == {"FINISHED"}
    name, = set(children.keys()) - before
    return name


def read_linkage(name):
    collection = bpy.context.scene.collection.children[name]
    rig, = collection.objects
    assert rig.type == "ARMATURE"
    bones = {bone.name: bone["hkx_object_id"] for bone in rig.data.bones}
    assert bones.keys() == {"Base", "Joint"}, bones
    root = collection["hkx_root_object_id"]
    assert root == rig["hkx_object_id"]
    return collection["hkx_source_path"], collection["hkx_snapshot_sha256"], root, bones


def check_linkage(name, source, identity, relative_to=None):
    source_path, digest, root, bones = read_linkage(name)
    expected = str(source) if relative_to is None else "//" + relpath(source, relative_to)
    assert (source_path, digest, root, bones) == (expected, *identity)
    start = None if bpy.data.is_saved or relative_to is None else str(relative_to)
    assert Path(bpy.path.abspath(source_path, start=start)).resolve(strict=True) == source


def check_relative_linkages(linkages, save_directory=None):
    for name, (source, identity, initial_base) in linkages.items():
        check_linkage(name, source, identity, save_directory or initial_base)


def scene_objects():
    datablocks = (
        bpy.context.scene.collection.children, bpy.data.collections, bpy.data.objects, bpy.data.armatures, bpy.data.texts,
    )
    return tuple(set(group.keys()) for group in datablocks)


def check_rejected(path, *diagnostics):
    before = scene_objects()
    try:
        result = bpy.ops.import_scene.hkx3(filepath=str(path))
    except RuntimeError as error:
        message = str(error)
        assert all(diagnostic in message for diagnostic in diagnostics), message
    else:
        raise AssertionError(f"Expected an import error for {path.name}, got {result}")
    assert scene_objects() == before
    assert not path.with_name(path.name + ".ids.json").exists()


def import_xml_fixtures(run, source_bytes, home):
    digest = sha256(source_bytes).hexdigest()
    imported = {}
    for filename in ("import-fixture.XML", "import-fixture.hkx.xml"):
        path = run / filename
        path.write_bytes(source_bytes)
        name = import_fixture(path)
        assert name == f"HKX {filename}"
        identity = (digest, XML_ROOT_ID, XML_BONE_IDS)
        check_linkage(name, path, identity, home)
        assert path.read_bytes() == source_bytes
        assert not path.with_name(path.name + ".ids.json").exists()
        imported[name] = path, identity, home
    return imported


def check_xml_ids(run, source_bytes):
    document = ElementTree.fromstring(source_bytes)
    root, base, _ = document.iter("hkobject")
    for kind, record, other_id, location, invalid_message in (
        ("standalone", root, XML_BONE_IDS["Base"], "class 'hkaSkeleton'", "Invalid object UUID"),
        ("inline", base, XML_ROOT_ID, "inline field 'bones' at index 0", "Invalid inline object UUID"),
    ):
        original_id = record.attrib.pop("name")
        for case, value, diagnostic in (
            ("missing", None, "Missing required object UUID"),
            ("invalid", "#legacy", f"{invalid_message} '#legacy'"),
            ("duplicate", other_id, f"Duplicate UUID '{other_id}'"),
        ):
            if value is not None:
                record.set("name", value)
            path = run / f"{case}-{kind}.hkx.xml"
            malformed = ElementTree.tostring(document, encoding="utf-8", xml_declaration=True)
            path.write_bytes(malformed)
            check_rejected(path, path.name, "has invalid object IDs", diagnostic, location, "hkx-to-xml")
            assert path.read_bytes() == malformed
        record.set("name", original_id)


def main():
    arguments = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    if len(arguments) != 3:
        raise ValueError("Expected -- ZIP FIXTURE RUN_DIRECTORY")
    archive, fixture, run = (Path(argument).resolve(strict=True) for argument in arguments)
    assert bpy.app.background and not bpy.app.online_access
    check_archive(archive)

    prefs = bpy.context.preferences
    profile = run / "blender"
    config = Path(bpy.utils.user_resource("CONFIG")).resolve()
    repository = next(repo for repo in prefs.extensions.repos if repo.module == "user_default")
    for path in (repository.directory, config):
        assert Path(path).resolve().is_relative_to(profile), f"Expected an isolated Blender profile in {profile}, got {path}"

    module = f"bl_ext.{repository.module}.hkx3"
    check_registration(module, False)
    assert bpy.ops.extensions.package_install_files(
        filepath=str(archive), repo=repository.module, enable_on_install=True
    ) == {"FINISHED"}
    check_registration(module, True)
    properties = bpy.ops.import_scene.hkx3.get_rna_type().properties
    assert {"*.hkx", "*.xml"} <= set(properties["filter_glob"].default.split(";"))
    absolute_option = properties["use_absolute_path"]
    assert absolute_option.default is False and absolute_option.is_skip_save

    history = config / "recent-files.txt"
    home = Path.home()
    assert not bpy.data.is_saved and not history.exists()

    source = run / "import-fixture.HkX"
    sidecar = source.with_name(source.name + ".ids.json")
    assert not source.exists() and not sidecar.exists()
    copyfile(fixture, source)
    source_bytes = source.read_bytes()
    first = import_fixture(source)
    _, digest, root, bones = read_linkage(first)
    linkage = (digest, root, bones)
    assert digest == sha256(source_bytes).hexdigest()
    check_linkage(first, source, linkage, home)
    sidecar_bytes = sidecar.read_bytes()
    identity = json.loads(sidecar_bytes)
    assert identity["version"] == 3 and identity["hkxSha256"] == digest
    imported_ids = {UUID(root)} | {UUID(value) for value in bones.values()}
    assert len(imported_ids) == 3 and imported_ids <= {UUID(entry["id"]) for entry in identity["objects"]}
    # Valid extra whitespace reveals a rewrite even if the generated IDs are unchanged.
    sidecar_bytes += b"\n"
    sidecar.write_bytes(sidecar_bytes)

    absolute = import_fixture(source, use_absolute_path=True)
    check_linkage(absolute, source, linkage)

    xml_bytes = (run / "skeleton.xml").read_bytes()
    relative_linkages = import_xml_fixtures(run, xml_bytes, home)
    relative_linkages[first] = source, linkage, home
    check_xml_ids(run, xml_bytes)

    recent_directory = run / "history" / "recent"
    recent_directory.mkdir(parents=True)
    config.mkdir(parents=True, exist_ok=True)
    history.write_text(f"\n{recent_directory / 'previous.blend'}\n", encoding="utf-8")
    recent = import_fixture(source)
    check_linkage(recent, source, linkage, recent_directory)
    relative_linkages[recent] = source, linkage, recent_directory
    history.unlink()

    invalid = run / "invalid.hkx"
    invalid.write_text("<not-hkx/>", encoding="utf-8")
    check_rejected(invalid, "Unsupported XML root")
    missing = run / "missing.hkx"
    check_rejected(missing, missing.name)

    prefs.filepaths.file_preview_type = "NONE"
    project = run / "project"
    project.mkdir()
    bad_destination = project / "directory.blend"
    bad_destination.mkdir()
    try:
        bpy.ops.wm.save_as_mainfile(filepath=str(bad_destination), check_existing=False)
    except RuntimeError as error:
        assert "is a directory" in str(error), str(error)
    else:
        raise AssertionError("Expected saving to a directory to fail")
    assert not bpy.data.is_saved
    check_relative_linkages(relative_linkages)
    check_linkage(absolute, source, linkage)

    blend = project / "imported.blend"
    assert bpy.ops.wm.save_as_mainfile(filepath=str(blend)) == {"FINISHED"}
    check_relative_linkages(relative_linkages, blend.parent)
    check_linkage(absolute, source, linkage)

    copied = recent_directory / "copied.blend"
    assert bpy.ops.wm.save_as_mainfile(filepath=str(copied), copy=True) == {"FINISHED"}
    assert bpy.data.filepath == str(blend)
    check_relative_linkages(relative_linkages, blend.parent)
    check_linkage(absolute, source, linkage)

    assert bpy.ops.preferences.addon_disable(module=module) == {"FINISHED"}
    check_registration(module, False)
    for saved in (copied, blend):
        assert bpy.ops.wm.open_mainfile(filepath=str(saved)) == {"FINISHED"}
        check_registration(module, False)
        check_relative_linkages(relative_linkages, saved.parent)
        check_linkage(absolute, source, linkage)

    assert bpy.ops.preferences.addon_enable(module=module) == {"FINISHED"}
    check_registration(module, True)
    second = import_fixture("//../import-fixture.HkX")
    assert second != first and read_linkage(second) == read_linkage(first)
    check_linkage(second, source, linkage, blend.parent)
    relative_linkages[second] = source, linkage, blend.parent

    relocated = recent_directory / "relocated.blend"
    assert bpy.ops.wm.save_as_mainfile(filepath=str(relocated)) == {"FINISHED"}
    assert bpy.ops.wm.open_mainfile(filepath=str(relocated)) == {"FINISHED"}
    check_relative_linkages(relative_linkages, relocated.parent)
    check_linkage(absolute, source, linkage)
    assert source.read_bytes() == source_bytes and sidecar.read_bytes() == sidecar_bytes
    print(f"HKX3 installed extension smoke test passed on Blender {bpy.app.version_string}.", flush=True)


if __name__ == "__main__":
    main()
