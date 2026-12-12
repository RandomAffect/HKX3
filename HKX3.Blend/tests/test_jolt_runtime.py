# SPDX-License-Identifier: GPL-3.0-only

"""! Check the Jolt ABI and packaged runtime through the installed extension."""

from contextlib import contextmanager
from hashlib import sha256
from importlib import import_module
from math import isclose, sqrt
from os import environ
from pathlib import Path
from re import match
from struct import unpack_from
from subprocess import run as run_command
import sys
from types import SimpleNamespace
from unittest.mock import patch


JOLT_COMMIT = "cf16769bb0ede9c45d57d06068ff0689e9702f5c"
JOLT_LICENSE_SHA256 = "800abe35d64ad9defd636ff1ee8c961e06f0ebca3ef8d10083e8aa0e8ef86ac3"
PLATFORMS = {
    "linux-x64": ("libhkx3_jolt.so", "linux-x86-64", "libc.so.6"),
    "win-x64": ("hkx3_jolt.dll", "windows-x86-64", "kernel32.dll"),
}
WINDOWS_RUNTIME_NOTICES = (
    "GCC-GPLv3.txt", "GCC-Runtime-Library-Exception.txt", "MinGW-w64-CRT.txt",
    "MinGW-w64-CRT-Disclaimer.txt", "MinGW-w64-CRT-Public-Domain.txt", "MinGW-w64-winpthreads.txt",
)
WINDOWS_UNBUNDLED_RUNTIME_DLLS = {"libstdc++-6.dll", "libgcc_s_seh-1.dll", "libwinpthread-1.dll"}
ABI_VERSION = 6
ABI_EXPORTS = {
    "hkx3_jolt_abi_version",
    "hkx3_jolt_world_create_v5",
    "hkx3_jolt_world_step",
    "hkx3_jolt_world_step_targets_v3",
    "hkx3_jolt_world_read_poses",
    "hkx3_jolt_world_read_body_states_v2",
    "hkx3_jolt_world_set_drive_targets_v5",
    "hkx3_jolt_world_read_drive_states_v5",
    "hkx3_jolt_world_destroy",
}
SUPERSEDED_MODULES = {
    "ragdoll_contact_policy.py", "ragdoll_contacts.py", "ragdoll_dynamics.py", "ragdoll_inertia.py", "ragdoll_solver.py",
}


def current_platform():
    return {"linux": "linux-x64", "win32": "win-x64"}[sys.platform]


def check_image(binary, platform, library):
    if platform == "linux-x64":
        assert len(binary) >= 64 and binary[:7] == b"\x7fELF\x02\x01\x01", library
        assert unpack_from("<HH", binary, 16) == (3, 62), library  # ET_DYN, EM_X86_64
    else:
        assert len(binary) >= 64 and binary[:2] == b"MZ", library
        (pe_offset,) = unpack_from("<I", binary, 0x3C)
        assert 64 <= pe_offset <= len(binary) - 26 and binary[pe_offset:pe_offset + 4] == b"PE\0\0", library
        (machine,) = unpack_from("<H", binary, pe_offset + 4)
        options_size, characteristics, magic = unpack_from("<HHH", binary, pe_offset + 20)
        assert machine == 0x8664 and characteristics & 0x2000 and magic == 0x20B, library  # AMD64, DLL, PE32+
        assert options_size >= 112 and pe_offset + 24 + options_size <= len(binary), library


def _binary_string(binary, offset):
    return binary[offset:binary.index(b"\0", offset)].decode("ascii")


def _elf_exports(binary):
    # Inspect defined, externally visible ELF64 symbols in .dynsym.
    table, = unpack_from("<Q", binary, 40)
    section_size, section_count = unpack_from("<HH", binary, 58)
    sections = tuple(unpack_from("<IIQQQQIIQQ", binary, table + row * section_size) for row in range(section_count))
    symbols, = [section for section in sections if section[1] == 11]  # SHT_DYNSYM
    offset, size, strings, entry_size = symbols[4], symbols[5], sections[symbols[6]][4], symbols[9]
    names = set()
    for row in range(offset, offset + size, entry_size):
        name, info, other, defined = unpack_from("<IBBH", binary, row)
        if name and defined and (info >> 4) != 0 and (other & 3) in (0, 3):
            names.add(_binary_string(binary, strings + name))
    return names


def _pe_exports(binary):
    # Map the PE32+ export-directory and name table RVAs back to section data.
    pe, = unpack_from("<I", binary, 0x3C)
    count, = unpack_from("<H", binary, pe + 6)
    options_size, = unpack_from("<H", binary, pe + 20)
    sections = tuple(unpack_from("<IIII", binary, pe + 24 + options_size + row * 40 + 8) for row in range(count))

    def offset(address):
        for _, base, size, pointer in sections:
            if base <= address < base + size:
                return pointer + (address - base)
        raise AssertionError(f"PE export address {address:#x} lies outside section data.")

    directory, = unpack_from("<I", binary, pe + 24 + 112)
    functions, names = unpack_from("<II", binary, offset(directory) + 20)
    assert functions == names, (functions, names)
    name_table, = unpack_from("<I", binary, offset(directory) + 32)
    start = offset(name_table)
    exports = set()
    for row in range(names):
        address, = unpack_from("<I", binary, start + row * 4)
        exports.add(_binary_string(binary, offset(address)))
    return exports


def check_jolt_archive(package):
    members = package.namelist()
    libraries = [member for member in members if member.startswith("native/") and member.endswith((".so", ".dll"))]
    assert len(libraries) == len(PLATFORMS), libraries
    platform_libraries = {}
    for library in libraries:
        prefix, platform, digest, name = library.split("/")
        assert prefix == "native" and platform not in platform_libraries, library
        expected_name, expected_platform, required_dependency = PLATFORMS[platform]
        assert name == expected_name, library
        binary = package.read(library)
        check_image(binary, platform, library)
        exports = _elf_exports(binary) if platform == "linux-x64" else _pe_exports(binary)
        assert exports == ABI_EXPORTS, (library, sorted(exports ^ ABI_EXPORTS))
        assert sha256(binary).hexdigest() == digest, library
        metadata_name = f"native/{platform}/{digest}/jolt-build.txt"
        assert members.count(metadata_name) == 1, metadata_name
        metadata = package.read(metadata_name).decode("utf-8").splitlines()
        fields = dict(line.split("=", 1) for line in metadata if "=" in line)
        assert fields["jolt_version"] == "5.7.0" and fields["jolt_commit"] == JOLT_COMMIT, fields
        assert fields["cpu_baseline"] == "SSE2" and fields["platform"] == expected_platform, fields
        assert all(fields[key].strip() for key in ("compiler", "configuration", "configured_cxx_flags", "cpu_flags")), fields
        needed = [line.removeprefix("NEEDED=").lower() for line in metadata if line.startswith("NEEDED=")]
        assert required_dependency in needed, needed
        assert all(name and "/" not in name and "\\" not in name and "jolt" not in name for name in needed), needed
        if platform == "win-x64":
            assert not WINDOWS_UNBUNDLED_RUNTIME_DLLS.intersection(needed), needed
            assert not any(match(r"(?:vcruntime|msvcp|msvcr|concrt|vcomp|mfc)\d", dll) for dll in needed), needed
        platform_libraries[platform] = library
    assert all(members.count(name) == 1 for name in (
        "jolt_contact_policy.py", "jolt_joint_projection.py", "jolt_runtime.py", "jolt_projection.py", "jolt_simulation.py",
    ))
    assert not SUPERSEDED_MODULES.intersection(members), SUPERSEDED_MODULES.intersection(members)
    assert members.count("native/JOLT-LICENSE.txt") == 1
    assert sha256(package.read("native/JOLT-LICENSE.txt")).hexdigest() == JOLT_LICENSE_SHA256
    for notice in WINDOWS_RUNTIME_NOTICES:
        member = f"native/WINDOWS-RUNTIME-LICENSES/{notice}"
        assert members.count(member) == 1 and package.read(member).strip(), member
    return platform_libraries


@contextmanager
def without_library(library):
    backup = library.with_name(f"{library.name}.test-hidden")
    assert not backup.exists(), backup
    library.rename(backup)
    try:
        yield
    finally:
        backup.rename(library)


def expect_failure(runtime, operation, *parts):
    try:
        operation()
    except runtime.JoltRuntimeError as error:
        message = str(error)
        assert all(part in message for part in parts), message
    else:
        raise AssertionError(f"Expected a Jolt runtime error containing {parts!r}.")


def _sphere(runtime, identity, radius, mass, **state):
    moment = 0.4 * mass * radius ** 2
    inertia = (moment, 0, 0, 0, moment, 0, 0, 0, moment)
    return runtime.Body(identity, "dynamic", (runtime.Shape("$", "sphere", radius),),
                        mass=mass, inertia=inertia, **state)


def _open_test_world(runtime, bodies, **settings):
    pairs = bytes(left != right for left in range(len(bodies)) for right in range(len(bodies)))
    return runtime.create_body_world(bodies, contact_policy=SimpleNamespace(body_pairs=pairs, leaf_pairs=None), **settings)


def check_missing_library(module, library):
    runtime = import_module(f"{module}.jolt_runtime")
    expect_failure(runtime, lambda: _open_test_world(runtime, (_sphere(runtime, "test", 0.2, 2.0),)),
                   "missing", library.name, str(library.parents[1]))


def check_platform_discovery(runtime, libraries):
    for system, architecture, name in (("linux", "x86_64", "linux-x64"), ("win32", "AMD64", "win-x64")):
        with (
            patch.object(runtime, "sys", SimpleNamespace(platform=system)),
            patch.object(runtime, "platform", SimpleNamespace(machine=lambda: architecture)),
        ):
            assert runtime._find_library() == libraries[name], name
    with (
        patch.object(runtime, "sys", SimpleNamespace(platform="linux")),
        patch.object(runtime, "platform", SimpleNamespace(machine=lambda: "aarch64")),
    ):
        expect_failure(runtime, runtime._find_library, "64-bit x86 Windows or Linux", "aarch64")


@contextmanager
def incorrect_library(real_library, binary):
    directory = real_library.parents[1] / sha256(binary).hexdigest()
    directory.mkdir()
    library = directory / real_library.name
    try:
        library.write_bytes(binary)
        yield library
    finally:
        library.unlink(missing_ok=True)
        directory.rmdir()


def compile_wrong_abi(run_directory):
    if sys.platform == "win32":
        source = run_directory / "jolt-wrong-abi.c"
        source.write_text("__declspec(dllexport) unsigned int hkx3_jolt_abi_version(void) { return 0; }\n",
                          encoding="ascii")
        library = run_directory / "jolt-wrong-abi.dll"
        run_command(["cl.exe", "/nologo", "/LD", f"/Fe{library}", str(source)], cwd=run_directory, check=True)
    else:
        library = run_directory / "jolt-wrong-abi.so"
        run_command(["cc", "-shared", "-fPIC", "-x", "c", "-o", str(library), "-"], check=True,
                    text=True, input="unsigned int hkx3_jolt_abi_version(void) { return 0; }\n")
    return library.read_bytes()

def check_wrong_abi(runtime, library):
    expect_failure(runtime, lambda: _open_test_world(runtime, (_sphere(runtime, "test", 0.2, 2.0),)),
                   "Incompatible", "ABI", f"Expected {ABI_VERSION}", "found 0", str(library))


def check_incompatible_libraries(runtime, library, run_directory, reject_simulation):
    with without_library(library):
        with incorrect_library(library, b"not a shared library\n") as incompatible:
            reject_simulation("Could not load", str(incompatible))
        # A Windows-loaded DLL can stay locked until the process exits.
        with incorrect_library(library, compile_wrong_abi(run_directory)) as incompatible:
            if sys.platform == "win32":
                import bpy

                run_command([bpy.app.binary_path, "--background", "--factory-startup", "--offline-mode",
                             "--disable-autoexec", "--python-exit-code", "1", "--python", __file__, "--",
                             str(Path(runtime.__file__).parent), str(incompatible)],
                            env={**environ, "BLENDER_USER_RESOURCES": str(run_directory / "jolt-abi-blender")}, check=True)
            else:
                check_wrong_abi(runtime, incompatible)
                reject_simulation("Incompatible", "ABI", f"Expected {ABI_VERSION}", str(incompatible))


def check_vector(actual, expected, tolerance):
    assert len(actual) == len(expected)
    assert all(isclose(a, b, abs_tol=tolerance, rel_tol=0.0) for a, b in zip(actual, expected)), (actual, expected)


def check_worlds(runtime):
    half_rotation = sqrt(0.5)
    bodies = (
        _sphere(runtime, "first", 0.2, 2.0, position=(-3.0, 1.0, 10.0), linear_velocity=(0.25, -0.5, 1.0)),
        _sphere(runtime, "second", 0.35, 7.0, position=(4.0, 2.0, 11.0), rotation_xyzw=(0.0, 0.0, half_rotation, half_rotation),
               linear_velocity=(-0.75, 0.25, 0.0)),
    )
    gravity = (0.0, 0.0, -9.81)
    for dt, steps in ((1 / 60, 15), (1 / 120, 30), (1 / 120, 30)):
        with _open_test_world(runtime, bodies, step_seconds=dt) as falling:
            with _open_test_world(runtime, bodies, gravity=(0.0, 0.0, 0.0), step_seconds=dt) as coasting:
                initial = falling.body_poses()
                assert isinstance(initial, tuple) and len(initial) == len(bodies)
                for (position, rotation), body in zip(initial, bodies):
                    check_vector(position, body.position, 1e-6)
                    check_vector(rotation, body.rotation_xyzw, 1e-6)
                falling.step(steps)
                falling_poses = falling.body_poses()
                assert coasting.body_poses() == initial
                for _ in range(steps):
                    coasting.step()
                for poses, acceleration in ((falling_poses, gravity), (coasting.body_poses(), (0.0, 0.0, 0.0))):
                    assert isinstance(poses, tuple) and len(poses) == len(bodies)
                    for (position, rotation), body in zip(poses, bodies):
                        expected = tuple(p + v * dt * steps + g * dt**2 * steps * (steps + 1) / 2
                                         for p, v, g in zip(body.position, body.linear_velocity, acceleration))
                        check_vector(position, expected, 3e-5)
                        check_vector(rotation, body.rotation_xyzw, 1e-6)
            coasting.close()
            expect_failure(runtime, coasting.body_poses, "closed")
            assert falling.body_poses() == falling_poses
        falling.close()
        expect_failure(runtime, falling.step, "closed")


def run(module, libraries, run_directory, reject_simulation):
    runtime = import_module(f"{module}.jolt_runtime")
    check_platform_discovery(runtime, libraries)
    check_incompatible_libraries(runtime, libraries[current_platform()], run_directory, reject_simulation)
    check_worlds(runtime)


if __name__ == "__main__":
    module_dir, library_path = sys.argv[sys.argv.index("--") + 1:]
    sys.path.insert(0, module_dir)
    check_wrong_abi(import_module("jolt_runtime"), Path(library_path))
