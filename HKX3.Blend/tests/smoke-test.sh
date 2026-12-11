#!/usr/bin/env bash
# SPDX-License-Identifier: GPL-3.0-only
set -euo pipefail

usage() {
    printf 'Usage: %s [--native-inertia] [--] [PACKAGE-ZIP]\n' "$0"
    printf 'Validate and test the HKX3 extension in an isolated Blender profile.\n'
    printf 'Without PACKAGE-ZIP, build a fresh archive for the test.\n'
    printf 'Set HKX3_BLENDER to select a Blender executable. The default is blender on PATH.\n'
    printf 'Use --native-inertia to require and test the patched native inertia API.\n'
    printf 'Exit status: 0 on success, 2 for invalid arguments, or the failing command status.\n'
}

native_inertia=false
if [[ ${1-} == --native-inertia ]]; then
    native_inertia=true
    shift
fi

case ${1-} in
    -h|--help) usage; exit 0 ;;
    --) shift ;;
    -*) usage >&2; exit 2 ;;
esac
if (( $# > 1 )); then
    usage >&2
    exit 2
fi

archive=""
if (( $# == 1 )); then
    if [[ ! -f $1 ]]; then
        printf 'Package archive is not a file: %s\n' "$1" >&2
        exit 2
    fi
    archive=$(realpath -- "$1")
fi

blender_name=${HKX3_BLENDER:-blender}
if ! blender_bin=$(type -P -- "$blender_name") || [[ ! -f $blender_bin || ! -x $blender_bin ]]; then
    printf 'Blender executable not found or not executable: %s\n' "$blender_name" >&2
    exit 2
fi
blender_bin=$(realpath -- "$blender_bin")

test_dir=$(cd -- "$(dirname -- "$0")" && pwd -P)
extension_dir=$(dirname -- "$test_dir")
repository_dir=$(dirname -- "$extension_dir")
mkdir -p -- "$extension_dir/bin"
run_dir=$(mktemp -d "$extension_dir/bin/package-smoke.XXXXXXXX")
trap 'rm -rf -- "$run_dir"' EXIT

unset BLENDER_USER_CONFIG BLENDER_USER_SCRIPTS BLENDER_USER_EXTENSIONS BLENDER_USER_DATAFILES
export BLENDER_USER_RESOURCES="$run_dir/blender"
export ALSOFT_DRIVERS=null

cd -- "$repository_dir"
if "$native_inertia"; then
    "$blender_bin" --background --factory-startup --offline-mode --disable-autoexec --python-exit-code 1 \
        --python "$test_dir/test_native_inertia.py"
fi

if [[ -z $archive ]]; then
    HKX3_BLENDER="$blender_bin" "$extension_dir/build.sh" "$run_dir/package"
    archives=("$run_dir/package"/*.zip)
    archive=${archives[0]}
fi
"$blender_bin" --factory-startup --offline-mode --command extension validate "$archive"

cp -- "$repository_dir/HKX3.Tests/Fixtures/skeleton.xml" "$run_dir/skeleton.xml"
dotnet run --project "$repository_dir/HKX3.Tools/xml-to-hkx" --configuration Release \
    --no-launch-profile --artifacts-path "$run_dir/converter" -- --sidecar "$run_dir/skeleton.xml"
dotnet run --project "$repository_dir/HKX3.Tools/hkx-to-xml" --configuration Release \
    --no-launch-profile --artifacts-path "$run_dir/converter" -- --sidecar "$run_dir/skeleton.hkx"
cp -- "$test_dir/ragdoll.xml" "$run_dir/ragdoll.xml"
dotnet run --project "$repository_dir/HKX3.Tools/xml-to-hkx" --configuration Release \
    --no-launch-profile --artifacts-path "$run_dir/converter" -- --sidecar "$run_dir/ragdoll.xml"

"$blender_bin" --background --factory-startup --offline-mode --disable-autoexec --python-exit-code 1 \
    --python "$test_dir/test_installed_extension.py" -- "$archive" "$run_dir/skeleton.hkx" "$run_dir"
