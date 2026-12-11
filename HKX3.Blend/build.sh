#!/usr/bin/env bash
set -euo pipefail

usage() {
    printf 'Usage: %s [--] [OUTPUT-DIRECTORY]\n' "$0"
    printf 'Build the Fedora 44 Blender extension ZIP using Blender 5.2 and the .NET 10 SDK.\n'
    printf 'The output directory defaults to dist/ in the repository root.\n'
    printf 'Set HKX3_BLENDER to select a Blender executable. The default is blender on PATH.\n'
    printf 'Exit status: 0 on success, 2 for invalid arguments, or the failing command status.\n'
}

case ${1-} in
    -h|--help) usage; exit 0 ;;
    --) shift ;;
    -*) usage >&2; exit 2 ;;
esac
if (( $# > 1 )); then
    usage >&2
    exit 2
fi

blender_name=${HKX3_BLENDER:-blender}
if ! blender_bin=$(type -P -- "$blender_name") || [[ ! -f $blender_bin || ! -x $blender_bin ]]; then
    printf 'Blender executable not found or not executable: %s\n' "$blender_name" >&2
    exit 2
fi
blender_bin=$(realpath -- "$blender_bin")

extension_dir=$(cd -- "$(dirname -- "$0")" && pwd)
repository_dir=$(dirname -- "$extension_dir")
output_dir=${1-"$repository_dir/dist"}
mkdir -p -- "$output_dir"
output_dir=$(cd -- "$output_dir" && pwd -P)
# Give Blender a private output directory on the destination filesystem.
stage=$(mktemp -d "$output_dir/.hkx3-package.XXXXXXXX")
trap 'rm -rf -- "$stage"' EXIT
package_source="$stage/source"
managed_dir="$stage/managed"

cd -- "$repository_dir"
dotnet publish "$extension_dir/Bridge/HKX3.Blend.csproj" --configuration Release --no-self-contained \
    --artifacts-path "$stage/dotnet" --output "$managed_dir" -p:DebugType=None

# .NET caches the component load context by the assembly's absolute path.
managed_digest=$(cd -- "$managed_dir" &&
    sha256sum -- HKX3.Blend.dll HKX3.Blend.deps.json HKX3.Blend.runtimeconfig.json HKX3.dll | sha256sum)
mkdir -p -- "$package_source/lib"
mv -T -- "$managed_dir" "$package_source/lib/${managed_digest%% *}"

cp -- "$extension_dir"/{__init__.py,blender_manifest.toml,bone_names.py,export_skeleton.py,hkx3_bridge.py,import_skeleton.py,linked_skeleton.py,ragdoll_colliders.py,ragdoll_contact_policy.py,ragdoll_contacts.py,ragdoll_display.py,ragdoll_dynamics.py,ragdoll_ground.py,ragdoll_inertia.py,ragdoll_physics.py,ragdoll_pose.py,ragdoll_preview.py,ragdoll_solver.py,skeleton_projection.py,source_link.py} "$package_source/"
cp -- "$repository_dir"/{LICENSE.HKX3.txt,LICENSE.HKX2Library.txt} "$package_source/"
ALSOFT_DRIVERS=null "$blender_bin" --factory-startup --offline-mode --command extension build \
    --source-dir "$package_source" --output-dir "$stage"

archives=("$stage"/*.zip)
if (( ${#archives[@]} != 1 )) || [[ ! -f ${archives[0]} ]]; then
    printf 'Expected one extension ZIP in %s\n' "$stage" >&2
    exit 1
fi
archive=${archives[0]}
destination="$output_dir/${archive##*/}"
mv -fT -- "$archive" "$destination"
printf 'Built %s\n' "$destination"
