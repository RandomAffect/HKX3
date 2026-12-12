# SPDX-License-Identifier: GPL-3.0-only

"""Load and call the .NET HKX3 bridge in the Blender process."""

import ctypes
import json
import os
import platform
import sys
from pathlib import Path
from threading import Lock


# Values declared by the .NET SDK's hostfxr.h and coreclr_delegates.h.
_LOAD_ASSEMBLY_AND_GET_FUNCTION_POINTER = 5
_UNMANAGED_CALLERS_ONLY = ctypes.c_void_p(-1)
_BRIDGE_TYPE = "HKX3.Blend.Bridge, HKX3.Blend"
_RESPONSE_POINTER = ctypes.POINTER(ctypes.c_void_p)
_RESPONSE_LENGTH = ctypes.POINTER(ctypes.c_int)
_HOSTFXR_TEXT = ctypes.c_wchar_p if sys.platform == "win32" else ctypes.c_char_p
_LOAD_ASSEMBLY = (ctypes.WINFUNCTYPE if sys.platform == "win32" else ctypes.CFUNCTYPE)(
    ctypes.c_int,
    _HOSTFXR_TEXT,
    _HOSTFXR_TEXT,
    _HOSTFXR_TEXT,
    ctypes.c_void_p,
    ctypes.c_void_p,
    ctypes.POINTER(ctypes.c_void_p),
)
_READ_SKELETON = ctypes.CFUNCTYPE(
    ctypes.c_int, ctypes.c_char_p, ctypes.c_int, _RESPONSE_POINTER, _RESPONSE_LENGTH
)

_bridge = None
_bridge_lock = Lock()


def _path_bytes(path):
    """Return the native path bytes if they are valid UTF-8 for .NET."""
    try:
        encoded = os.fsencode(path)
        encoded.decode("utf-8")
    except UnicodeError as error:
        raise ValueError("The path must be representable as UTF-8.") from error
    if not encoded or b"\0" in encoded:
        raise ValueError("The path must be nonempty and cannot contain a NUL byte.")
    return encoded


def _hostfxr_text(value):
    """! Marshal hostfxr strings as UTF-16 on Windows and UTF-8 on Linux."""
    return os.fspath(value) if sys.platform == "win32" else _path_bytes(value)


def _find_hostfxr():
    if platform.machine().lower() not in ("x86_64", "amd64") or ctypes.sizeof(ctypes.c_void_p) != 8:
        raise RuntimeError("The HKX3 bridge requires Blender x86-64.")
    if sys.platform == "win32":
        program_files = Path(os.environ.get("ProgramFiles", r"C:\Program Files"))
        default_root = program_files / "dotnet"
        library_name = "hostfxr.dll"
        install_hint = "Install the .NET 10 x64 Runtime"
    elif sys.platform == "linux":
        default_root = Path("/usr/lib64/dotnet")
        library_name = "libhostfxr.so"
        install_hint = "Install Fedora's dotnet-runtime-10.0 package"
    else:
        raise RuntimeError("The HKX3 bridge supports Windows and Linux.")

    dotnet_root = Path(os.environ.get("DOTNET_ROOT_X64") or os.environ.get("DOTNET_ROOT") or default_root).resolve()
    hostfxr_directory = dotnet_root / "host" / "fxr"
    versions = []
    for library in hostfxr_directory.glob(f"10.0.*/{library_name}"):
        version = library.parent.name.split(".")
        if len(version) == 3 and version[2].isascii() and version[2].isdecimal() and library.is_file():
            versions.append((int(version[2]), library))
    if not versions:
        raise RuntimeError(
            f"Could not find .NET 10 hostfxr under {hostfxr_directory}. "
            f"{install_hint} or set DOTNET_ROOT_X64."
        )
    return max(versions)[1]


def _runtime_error(operation, status):
    return RuntimeError(f"{operation} failed with status 0x{status & 0xffffffff:08x}.")


def _load_runtime_delegate(hostfxr, config):
    initialize = hostfxr.hostfxr_initialize_for_runtime_config
    initialize.argtypes = (_HOSTFXR_TEXT, ctypes.c_void_p, ctypes.POINTER(ctypes.c_void_p))
    initialize.restype = ctypes.c_int

    get_delegate = hostfxr.hostfxr_get_runtime_delegate
    get_delegate.argtypes = (ctypes.c_void_p, ctypes.c_int, ctypes.POINTER(ctypes.c_void_p))
    get_delegate.restype = ctypes.c_int

    close = hostfxr.hostfxr_close
    close.argtypes = (ctypes.c_void_p,)
    close.restype = ctypes.c_int

    context = ctypes.c_void_p()
    status = initialize(_hostfxr_text(config), None, ctypes.byref(context))
    if status not in (0, 1, 2) or not context.value:
        if context.value:
            close(context)
        raise _runtime_error(f"Initializing .NET from {config}", status)

    delegate = ctypes.c_void_p()
    try:
        status = get_delegate(context, _LOAD_ASSEMBLY_AND_GET_FUNCTION_POINTER, ctypes.byref(delegate))
    finally:
        close_status = close(context)
    if status != 0 or not delegate.value:
        raise _runtime_error("Obtaining the .NET assembly loading delegate", status)
    if close_status != 0:
        raise _runtime_error("Closing the .NET host context", close_status)
    return _LOAD_ASSEMBLY(delegate.value)


def _get_bridge_method(load_assembly, assembly, name, signature):
    pointer = ctypes.c_void_p()
    status = load_assembly(
        assembly, _hostfxr_text(_BRIDGE_TYPE), _hostfxr_text(name),
        _UNMANAGED_CALLERS_ONLY, None, ctypes.byref(pointer)
    )
    if status != 0 or not pointer.value:
        raise _runtime_error(f"Loading HKX3 bridge method {name}", status)
    return signature(pointer.value)


class _Bridge:
    """Own the native host and the callable entry points for this process."""

    def __init__(self):
        lib_root = Path(__file__).resolve().parent / "lib"
        # .NET caches loaded assemblies by pathname for the lifetime of Blender.
        assemblies = sorted(path for path in lib_root.glob("*/HKX3.Blend.dll") if path.is_file())
        if not assemblies:
            raise RuntimeError(
                f"The HKX3 extension package is missing HKX3.Blend.dll in a subdirectory of {lib_root}."
            )
        if len(assemblies) > 1:
            directories = ", ".join(path.parent.name for path in assemblies)
            raise RuntimeError(
                f"The HKX3 extension package contains multiple managed bundles under {lib_root} ({directories})."
            )

        assembly = assemblies[0]
        lib = assembly.parent
        config = lib / "HKX3.Blend.runtimeconfig.json"
        for required in (config, lib / "HKX3.Blend.deps.json", lib / "HKX3.dll"):
            if not required.is_file():
                raise RuntimeError(f"The HKX3 extension package is missing {required}.")

        self._hostfxr = ctypes.CDLL(os.fspath(_find_hostfxr()))
        load_assembly = _load_runtime_delegate(self._hostfxr, config)
        assembly_path = _hostfxr_text(assembly)
        initialize = _get_bridge_method(
            load_assembly,
            assembly_path,
            "Initialize",
            ctypes.CFUNCTYPE(ctypes.c_int, _RESPONSE_POINTER, _RESPONSE_LENGTH),
        )
        self._read_binary = _get_bridge_method(
            load_assembly, assembly_path, "ReadBinarySkeleton", _READ_SKELETON
        )
        self._read = _get_bridge_method(load_assembly, assembly_path, "ReadSkeleton", _READ_SKELETON)
        self._read_with_ground = _get_bridge_method(load_assembly, assembly_path, "ReadSkeletonWithGround", _READ_SKELETON)
        self._read_simulation = _get_bridge_method(load_assembly, assembly_path, "ReadRagdollSimulation", _READ_SKELETON)
        self._read_linked_physics = _get_bridge_method(load_assembly, assembly_path, "ReadLinkedPhysics", _READ_SKELETON)
        self._read_edited_simulation = _get_bridge_method(load_assembly, assembly_path, "ReadEditedRagdollSimulation", _READ_SKELETON)
        self._export_skeleton = _get_bridge_method(load_assembly, assembly_path, "ExportSkeleton", _READ_SKELETON)
        self._free = _get_bridge_method(
            load_assembly, assembly_path, "FreeResponse", ctypes.CFUNCTYPE(None, ctypes.c_void_p)
        )
        if self._call("Initializing the HKX3 bridge", initialize) is not None:
            raise RuntimeError("The HKX3 bridge returned an unexpected initialization response.")

    def read_binary_skeleton(self, path):
        """Read the skeleton and any ragdoll from a binary HKX file."""
        return self._read_snapshot(path, self._read_binary, "binary HKX")

    def read_skeleton(self, path, *, include_ground=False):
        """Read binary HKX or HKX3 XML by content, retaining binary UUIDs in a sidecar."""
        entry_point = self._read_with_ground if include_ground else self._read
        return self._read_snapshot(path, entry_point, "HKX skeleton")

    def read_ragdoll_simulation(self, path):
        """! Read authored bodies and joint data together from an HKX source."""
        return self._read_snapshot(path, self._read_simulation, "HKX ragdoll simulation input")

    def read_linked_physics(self, link):
        return self._request("Reading linked HKX physics", self._read_linked_physics, link)

    def read_edited_ragdoll_simulation(self, link, patches):
        """! Read verified linked bodies and joint limits with staged edits applied."""
        return self._request("Reading edited HKX simulation input", self._read_edited_simulation,
                             {"link": link, "patches": patches})

    def export_skeleton(self, link, patches, destination, sidecar):
        return self._request("Exporting HKX skeleton", self._export_skeleton, {
            "link": link, "patches": patches, "destinationPath": destination, "writeSidecar": sidecar,
        })

    def _request(self, operation, entry_point, payload):
        encoded = json.dumps(payload, allow_nan=False).encode("utf-8")
        result = self._call(operation, entry_point, encoded, len(encoded))
        if result is None:
            raise RuntimeError(f"{operation} returned no result.")
        return result

    def _read_snapshot(self, path, entry_point, source_kind):
        encoded = _path_bytes(path)
        operation = f"Reading {source_kind} {os.fsdecode(encoded)!r}"
        result = self._call(operation, entry_point, encoded, len(encoded))
        if result is None:
            raise RuntimeError(f"{operation} returned no skeleton data.")
        return result

    def _call(self, operation, entry_point, *arguments):
        response = ctypes.c_void_p()
        length = ctypes.c_int()
        try:
            status = entry_point(*arguments, ctypes.byref(response), ctypes.byref(length))
            if status == 0 and not response.value and length.value == 0:
                return None
            if status not in (0, 1) or not response.value or length.value <= 0:
                raise _runtime_error(operation, status)
            content = ctypes.string_at(response, length.value)
        finally:
            if response.value:
                self._free(response)

        try:
            result = json.loads(content.decode("utf-8"))
        except (UnicodeError, json.JSONDecodeError) as error:
            raise RuntimeError("The HKX3 bridge returned malformed UTF-8 JSON.") from error
        if not isinstance(result, dict):
            raise RuntimeError("The HKX3 bridge returned a JSON value other than an object.")
        if status == 1:
            message = result.get("error")
            if not isinstance(message, str):
                raise RuntimeError("The HKX3 bridge returned an invalid error response.")
            error = RuntimeError(f"{operation} failed. {message}")
            details = result.get("details")
            if isinstance(details, str) and details and details != message:
                error.add_note(details)
            raise error
        return result


def load_bridge():
    """Load HKX3 into this process once and return its bridge."""
    global _bridge
    with _bridge_lock:
        if _bridge is None:
            _bridge = _Bridge()
        return _bridge


def read_binary_skeleton(path):
    """Return the HKX3 bridge's decoded binary skeleton response."""
    return load_bridge().read_binary_skeleton(path)


def read_skeleton(path, *, include_ground=False):
    """! Return the skeleton and optionally calculate its reference collision footprint."""
    return load_bridge().read_skeleton(path, include_ground=include_ground)


def read_ragdoll_simulation(path):
    """! Return the detached body and joint records from a skeleton file."""
    return load_bridge().read_ragdoll_simulation(path)


def read_edited_ragdoll_simulation(link, patches):
    """! Return the verified linked body and joint snapshot for a Jolt run."""
    return load_bridge().read_edited_ragdoll_simulation(link, patches)


def read_linked_physics(link):
    """! Read authored physics from a verified linked file without modifying it."""
    return load_bridge().read_linked_physics(link)


def export_skeleton(link, patches, destination, *, sidecar=False):
    """! Apply staged Blender edits and publish the requested HKX output."""
    return load_bridge().export_skeleton(link, patches, destination, sidecar)
