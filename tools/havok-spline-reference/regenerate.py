#!/usr/bin/env python3
"""Regenerate the HKX3 spline reference from an unmodified published crate."""

import argparse
import hashlib
import io
import json
import os
from pathlib import Path
import re
import shutil
import subprocess
import sys
import tarfile
import tempfile
import tomllib
from urllib.request import urlopen


CRATE = "havok-formats"
VERSION = "0.10.0"
SOURCE = f"{CRATE}-{VERSION}"
ARCHIVE_URL = f"https://static.crates.io/crates/{CRATE}/{SOURCE}.crate"
ARCHIVE_SHA256 = "17348be1d489c2cd2290f94c40a00722d91d8fa3374467f0571e5587779f066f"
REVISION = "fa2697877d204b7680907bedcb7854db03389b65"
SCRIPT_DIR = Path(__file__).resolve().parent
WORKSPACE = SCRIPT_DIR.parents[2]
DEFAULT_OUTPUT = WORKSPACE / "data/havok-spline-reference/reference.json"
PARITY_OUTPUT = WORKSPACE / "data/havok-spline-reference/parity-reference.json"


def workspace_path(path):
    resolved = path.resolve()
    if WORKSPACE not in resolved.parents:
        raise ValueError(f"Path must resolve inside {WORKSPACE}: {path}")
    return resolved


def atomic_write(path, content):
    path.parent.mkdir(parents=True, exist_ok=True)
    with tempfile.NamedTemporaryFile(dir=path.parent, delete=False) as staging:
        staged_path = Path(staging.name)
        try:
            staging.write(content)
            staging.close()
            staged_path.replace(path)
        finally:
            staged_path.unlink(missing_ok=True)


def ensure_archive(cache, offline):
    archive = workspace_path(cache / f"{SOURCE}.crate")
    if archive.is_file():
        archive_bytes = archive.read_bytes()
    elif offline:
        raise FileNotFoundError(f"Missing cached archive: {archive}")
    else:
        with urlopen(ARCHIVE_URL, timeout=60) as response:
            archive_bytes = response.read()
    if hashlib.sha256(archive_bytes).hexdigest() != ARCHIVE_SHA256:
        raise ValueError(f"SHA-256 mismatch for {archive}")
    if not archive.is_file():
        atomic_write(archive, archive_bytes)
    return archive_bytes


def prepare_harness(work, source):
    harness = work / "harness"
    rust_source = harness / "src"
    rust_source.mkdir(parents=True)
    for filename in ("main.rs", "snapshot.rs", "parity.rs"):
        shutil.copyfile(workspace_path(SCRIPT_DIR / filename), rust_source / filename)
    (rust_source / "pinned_fitter.rs").write_text(
        f'#[path = "../../{SOURCE}/src/spline_fit.rs"]\nmod spline_fit;\n', encoding="utf-8",
    )
    (rust_source / "pinned_oracle.rs").write_text(
        f'const WIN32_STATICS: &str = include_str!("../../{SOURCE}/tests/compress_anim/statics.txt");\n',
        encoding="utf-8",
    )
    manifest = harness / "Cargo.toml"
    manifest.write_text(
        '[package]\nname = "hkx3-spline-reference"\nversion = "0.1.0"\n'
        'edition = "2024"\npublish = false\n\n[dependencies]\n'
        f'{CRATE} = {{ path = "../{SOURCE}", version = "={VERSION}" }}\n'
        'serde_json = "=1.0.154"\n',
        encoding="utf-8",
    )
    shutil.copyfile(source / "Cargo.lock", harness / "Cargo.lock")
    return manifest


def registry_packages(lockfile):
    data = tomllib.loads(lockfile.read_text(encoding="utf-8"))
    return {
        (item["name"], item["version"], item["source"], item["checksum"])
        for item in data["package"]
        if "source" in item
    }


def package_licenses(metadata, release_packages, harness_packages):
    licenses = {
        (item["name"], item["version"], item["source"]): item["license"]
        for item in metadata["packages"]
    }
    entries = []
    for package in sorted(release_packages):
        name, version, registry, checksum = package
        license_expression = licenses.get((name, version, registry))
        if not license_expression:
            raise ValueError(f"No published license expression for {name} {version}")
        entries.append({
            "name": name,
            "version": version,
            "license": license_expression,
            "archive_url": f"https://static.crates.io/crates/{name}/{name}-{version}.crate",
            "manifest_path": "Cargo.toml",
            "registry": registry,
            "sha256": checksum,
            "lock_scope": "reference and upstream oracle" if package in harness_packages else "upstream oracle",
        })
    return entries


def run_reference(work, source, cache, offline, parity):
    env = os.environ.copy()
    env.update(
        CARGO_HOME=str(workspace_path(cache / "cargo-home")),
        # The oracle embeds the source directory in its test binary.
        CARGO_TARGET_DIR=str(work / "target"),
        RUSTFLAGS="",
        CARGO_ENCODED_RUSTFLAGS="",
        RUSTC_WRAPPER="",
        RUSTC_WORKSPACE_WRAPPER="",
    )
    for key in ("RUSTC", "CARGO_BUILD_TARGET", "CARGO_BUILD_RUSTC", "CARGO_BUILD_RUSTFLAGS"):
        env.pop(key, None)
    cargo = ["cargo", "--offline"] if offline else ["cargo"]
    upstream = subprocess.run(
        [*cargo, "test", "--manifest-path", source / "Cargo.toml", "--locked", "--release",
         "--test", "compress_anim"],
        check=False, cwd=work, env=env, stdout=subprocess.PIPE, text=True,
    )
    print(upstream.stdout, file=sys.stderr, end="")
    upstream.check_returncode()
    result = re.search(r"test result: ok\. (\d+) passed; (\d+) failed; (\d+) ignored", upstream.stdout)
    if result is None or result.groups() != ("2", "0", "1"):
        raise ValueError("Expected the two upstream oracle tests to pass and the input writer to be ignored")

    metadata = json.loads(subprocess.check_output(
        [*cargo, "metadata", "--format-version", "1", "--manifest-path", source / "Cargo.toml", "--locked"],
        cwd=work, env=env, text=True,
    ))
    manifest = prepare_harness(work, source)
    # Resolve the harness's smaller graph from the release lock and cached packages before compiling it.
    subprocess.run(
        ["cargo", "--offline", "metadata", "--format-version", "1", "--manifest-path", manifest],
        check=True, cwd=work, env=env, stdout=subprocess.DEVNULL,
    )
    release_packages = registry_packages(source / "Cargo.lock")
    harness_packages = registry_packages(manifest.with_name("Cargo.lock"))
    extra_packages = harness_packages - release_packages
    if extra_packages:
        raise ValueError(f"Harness selected packages absent from the upstream lock: {sorted(extra_packages)}")

    snapshot = subprocess.check_output(
        [*cargo, "run", "--manifest-path", manifest, "--locked", "--release", *(["--", "--parity"] if parity else [])],
        cwd=work, env=env, text=True,
    )
    return {
        "provenance": {
            "crate": CRATE,
            "version": VERSION,
            "license": "GPL-3.0-or-later",
            "source_revision": REVISION,
            "archive_url": ARCHIVE_URL,
            "archive_sha256": ARCHIVE_SHA256,
            "profile": "release",
            "rustc": subprocess.check_output(["rustc", "-vV"], cwd=work, env=env, text=True).splitlines(),
            "cargo": subprocess.check_output(["cargo", "--version"], cwd=work, env=env, text=True).strip(),
            "upstream_oracle": {"suite": "compress_anim", "passed": 2, "failed": 0, "ignored": 1},
            "dependencies": package_licenses(metadata, release_packages, harness_packages),
        },
        "reference": json.loads(snapshot),
    }


def main():
    parser = argparse.ArgumentParser(description=__doc__, epilog="Exit status is 0 on success, 1 on failure, 2 for invalid arguments.")
    parser.add_argument("-c", "--cache-dir", required=True, type=Path, help="temporary workspace directory for downloads and builds")
    parser.add_argument("-o", "--output", type=Path, help="override the reference destination inside the workspace")
    parser.add_argument("--offline", action="store_true", help="require the archive and Cargo packages to be cached")
    parser.add_argument("--check", action="store_true", help="compare the regenerated bytes with the destination without writing it")
    parser.add_argument("--parity", action="store_true", help="capture the full encoder parity fixtures")
    args = parser.parse_args()
    try:
        cache = workspace_path(args.cache_dir)
        output = workspace_path(args.output or (PARITY_OUTPUT if args.parity else DEFAULT_OUTPUT))
    except ValueError as error:
        parser.error(str(error))

    try:
        cache.mkdir(parents=True, exist_ok=True)
        archive = ensure_archive(cache, args.offline)
        with tempfile.TemporaryDirectory(prefix="capture-", dir=cache) as scratch:
            work = Path(scratch)
            with tarfile.open(fileobj=io.BytesIO(archive), mode="r:gz") as compressed:
                compressed.extractall(work, filter="data")
            source = work / SOURCE
            vcs = json.loads((source / ".cargo_vcs_info.json").read_bytes())
            if vcs["git"]["sha1"] != REVISION:
                raise ValueError("The published archive has an unexpected source revision")
            capture = run_reference(work, source, cache, args.offline, args.parity)
        content = (json.dumps(capture, indent=2, allow_nan=False) + "\n").encode("utf-8")
        if args.check:
            if output.read_bytes() != content:
                raise ValueError(f"Regenerated reference differs from {output}")
            print(f"Verified {output}")
        else:
            atomic_write(output, content)
            print(f"Wrote {output}")
    except (OSError, ValueError, tarfile.TarError, subprocess.CalledProcessError) as error:
        print(f"{parser.prog}: {error}", file=sys.stderr)
        return 1
    return 0


if __name__ == "__main__":
    sys.exit(main())
