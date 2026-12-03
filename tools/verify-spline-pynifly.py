#!/usr/bin/env python3
"""Check the exported Stage 4 motion fixture with PyNifly's Skyrim decoder."""

import argparse
import hashlib
import math
from pathlib import Path
import struct
import subprocess
import sys


WORKSPACE = Path(__file__).resolve().parents[2]
FRAME_COUNT = 33
BLOCK_CAPACITY = 17


def expected_transform(frame):
    """Continuous source motion used by the synthetic fixture."""
    t = frame / (FRAME_COUNT - 1)
    half_angle = (2.9 + 0.5 * t) / 2
    return (
        (0.1 + 0.0625 * t + 0.125 * t**2, -0.125 + 0.0625 * t**3, 0.25 - 0.125 * t),
        (0, math.sin(half_angle), 0, math.cos(half_angle)),
        (1 + 0.125 * t + 0.03125 * t**2, 0.875 + 0.125 * t**2, 1.125 + 0.0625 * t**3),
    )


def angular_error(decoded, expected):
    norm_product = math.hypot(*decoded) * math.hypot(*expected)
    if not math.isfinite(norm_product) or norm_product <= 0:
        raise ValueError("decoded rotation is nonfinite or zero")
    dot = abs(sum(a * b for a, b in zip(decoded, expected))) / norm_product
    return math.degrees(2 * math.acos(min(1, dot)))


def verify(fixture, pynifly):
    with fixture.open("rb") as stream:
        header = stream.read(0x40)
        if (header[:8] != bytes.fromhex("57e0e05710c0c010") or header[0x10:0x12] != b"\x08\x01"
                or header[0x28:0x38].split(b"\0", 1)[0] != b"hk_2010.2.0-r1"):
            raise ValueError("expected a little-endian, 64-bit Skyrim SE HKX packfile")
        stream.seek(0)
        digest = hashlib.file_digest(stream, "sha256").hexdigest()

    module_dir = (pynifly / "io_scene_nifly/hkx").resolve()
    for name in ("anim_skyrim.py", "anim_fo4.py"):
        module = (module_dir / name).resolve()
        if not module.is_relative_to(pynifly) or not module.is_file():
            raise ValueError(f"decoder module {name} must resolve to a file inside the PyNifly checkout")

    sys.dont_write_bytecode = True
    sys.path.insert(0, str(module_dir))
    from anim_skyrim import load_skyrim_animation

    revision = subprocess.run(["git", "-C", str(pynifly), "rev-parse", "HEAD"],
                              check=True, capture_output=True, text=True).stdout.strip()
    anim = load_skyrim_animation(fixture)
    layout = (anim.num_tracks, anim.num_frames, anim.num_blocks, anim.max_frames_per_block,
              anim.duration, anim.frame_duration, anim.block_duration)
    if layout != (1, FRAME_COUNT, 2, BLOCK_CAPACITY, 1, 1 / 32, 0.5):
        raise ValueError("decoded header disagrees with the synthetic fixture's layout")
    if (anim.bone_names != ["analytic-motion"] or anim.track_to_bone_indices != [0]
            or anim.original_skeleton_name != "motion-acceptance"
            or [(event.time, event.text) for event in anim.annotations] != [(0.5, "seam")]):
        raise ValueError("decoded binding or annotations disagree with the synthetic fixture")

    if len(anim.tracks) != 1:
        raise ValueError("expected one decoded transform track")
    track = anim.tracks[0]
    maxima = [0.0, 0.0, 0.0]
    samples = zip(track.translations, track.rotations, track.scales, range(FRAME_COUNT), strict=True)
    for translation, rotation, scale, frame in samples:
        position_ref, rotation_ref, scale_ref = expected_transform(frame)
        errors = (math.dist(translation, position_ref), angular_error(rotation, rotation_ref), math.dist(scale, scale_ref))
        if not all(map(math.isfinite, errors)):
            raise ValueError(f"decoded frame {frame} produced nonfinite error")
        maxima = [max(worst, error) for worst, error in zip(maxima, errors)]

    for label, maximum, limit in zip(("translation", "rotation", "scale"), maxima, (0.0015, 0.15, 0.0015)):
        if maximum > limit:
            raise ValueError(f"decoded {label} error {maximum:.9g} exceeds {limit:g}")

    print(f"PyNifly {revision}")
    print(f"Fixture SHA-256 {digest}")
    print(f"Checked {FRAME_COUNT} source frames (the loader returns one value at the shared frame)")
    print(f"Maximum errors: translation {maxima[0]:.9g} clip units, scale {maxima[2]:.9g} scale units, rotation {maxima[1]:.9g} degrees")


def main():
    parser = argparse.ArgumentParser(description=__doc__, epilog="Exit status is 0 on success, 1 on verification failure, and 2 for invalid arguments.")
    parser.add_argument("fixture", type=Path, help="synthetic motion HKX exported under the workspace data directory")
    parser.add_argument("-p", "--pynifly", type=Path, default=WORKSPACE / "PyNifly",
                        help="PyNifly checkout inside the workspace (default: %(default)s)")
    args = parser.parse_args()

    try:
        fixture = args.fixture.resolve()
        pynifly = args.pynifly.resolve()
        if not fixture.is_relative_to(WORKSPACE / "data"):
            parser.error("fixture must resolve inside the workspace data directory")
        if not pynifly.is_relative_to(WORKSPACE):
            parser.error("PyNifly must resolve inside the workspace")
        verify(fixture, pynifly)
    except (OSError, ValueError, ImportError, IndexError, struct.error, subprocess.CalledProcessError) as error:
        print(f"{parser.prog}: {error}", file=sys.stderr)
        return 1
    return 0


if __name__ == "__main__":
    sys.exit(main())
