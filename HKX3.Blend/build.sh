#!/usr/bin/env bash
set -euo pipefail

usage() {
    printf 'Usage: %s [--] [OUTPUT-DIRECTORY]\n' "$0"
    printf 'Build one Blender extension ZIP for Fedora 44 and Windows 10/11 x86-64.\n'
    printf 'Requires Blender 5.2, .NET 10, CMake, native C/C++ tools, MinGW-w64, and GNU binutils.\n'
    printf 'Build Jolt from the initialized Third-Part/JoltPhysics submodule.\n'
    printf 'The output directory defaults to dist/ in the repository root.\n'
    printf 'A successful build to dist/ increments the manifest patch version.\n'
    printf 'A different output directory uses the current manifest version.\n'
    printf 'Set HKX3_BLENDER to select a Blender executable. The default is blender on PATH.\n'
    printf 'Set HKX3_MINGW_TOOLCHAIN to override the Fedora MinGW-w64 CMake toolchain path.\n'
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

mingw_toolchain=${HKX3_MINGW_TOOLCHAIN:-/usr/share/mingw/toolchain-mingw64.cmake}
if [[ ! -f $mingw_toolchain ]]; then
    printf 'Windows x86-64 CMake toolchain not found: %s\n' "$mingw_toolchain" >&2
    exit 1
fi
mingw_toolchain=$(realpath -- "$mingw_toolchain")

extension_dir=$(cd -- "$(dirname -- "$0")" && pwd)
repository_dir=$(dirname -- "$extension_dir")
output_dir=${1-"$repository_dir/dist"}
mkdir -p -- "$output_dir"
output_dir=$(cd -- "$output_dir" && pwd -P)
# Give Blender a private output directory on the destination filesystem.
stage=$(mktemp -d "$output_dir/.hkx3-package.XXXXXXXX")
manifest_update=
trap 'rm -rf -- "$stage"; if [[ -n $manifest_update ]]; then rm -f -- "$manifest_update"; fi' EXIT
package_source="$stage/source"
managed_dir="$stage/managed"
jolt_source="$extension_dir/native/jolt"
jolt_linux="$stage/jolt-linux"
jolt_windows="$stage/jolt-windows"

cd -- "$repository_dir"
cmake -S "$jolt_source" -B "$jolt_windows" -DCMAKE_TOOLCHAIN_FILE="$mingw_toolchain" \
    -DCMAKE_BUILD_TYPE=Release -DBUILD_TESTING=OFF
cmake -S "$jolt_source" -B "$jolt_linux" -DCMAKE_BUILD_TYPE=Release -DBUILD_TESTING=OFF
cmake --build "$jolt_windows" --config Release --target hkx3_jolt
cmake --build "$jolt_linux" --config Release --target hkx3_jolt

stage_jolt() {
    local target=$1 build_dir=$2 library=$3 digest bundle
    digest=$(sha256sum < "$build_dir/$library")
    bundle="$package_source/native/$target/${digest%% *}"
    mkdir -p -- "$bundle"
    cp -- "$build_dir/$library" "$build_dir/jolt-build.txt" "$bundle/"
    if [[ $target == linux-x64 ]]; then
        LC_ALL=C readelf --wide --dynamic "$build_dir/$library" |
            sed -n 's/.*(NEEDED).*\[\([^]]*\)\].*/NEEDED=\1/p' >> "$bundle/jolt-build.txt"
    else
        LC_ALL=C objdump -p "$build_dir/$library" |
            sed -n 's/^[[:space:]]*DLL Name: /NEEDED=/p' >> "$bundle/jolt-build.txt"
        if grep -Eiq '^NEEDED=(libgcc_s|libstdc\+\+|libwinpthread|vcruntime|msvcp).*\.dll$' "$bundle/jolt-build.txt"; then
            printf 'Windows Jolt requires an external compiler runtime DLL. See %s.\n' "$bundle/jolt-build.txt" >&2
            return 1
        fi
    fi
}

stage_jolt linux-x64 "$jolt_linux" libhkx3_jolt.so
stage_jolt win-x64 "$jolt_windows" hkx3_jolt.dll
cp -- "$repository_dir/Third-Part/JoltPhysics/LICENSE" "$package_source/native/JOLT-LICENSE.txt"
runtime_notices="$package_source/native/WINDOWS-RUNTIME-LICENSES"
mkdir -p -- "$runtime_notices"
cp -- /usr/share/licenses/mingw64-libgcc/COPYING3 "$runtime_notices/GCC-GPLv3.txt"
cp -- /usr/share/licenses/mingw64-libgcc/COPYING.RUNTIME "$runtime_notices/GCC-Runtime-Library-Exception.txt"
cp -- /usr/share/licenses/mingw64-crt/COPYING "$runtime_notices/MinGW-w64-CRT.txt"
cp -- /usr/share/licenses/mingw64-crt/DISCLAIMER "$runtime_notices/MinGW-w64-CRT-Disclaimer.txt"
cp -- /usr/share/licenses/mingw64-crt/DISCLAIMER.PD "$runtime_notices/MinGW-w64-CRT-Public-Domain.txt"
cp -- /usr/share/licenses/mingw64-winpthreads/COPYING "$runtime_notices/MinGW-w64-winpthreads.txt"

dotnet publish "$extension_dir/Bridge/HKX3.Blend.csproj" --configuration Release --no-self-contained \
    --artifacts-path "$stage/dotnet" --output "$managed_dir" -p:DebugType=None

# .NET caches the component load context by the assembly's absolute path.
managed_digest=$(cd -- "$managed_dir" &&
    sha256sum -- HKX3.Blend.dll HKX3.Blend.deps.json HKX3.Blend.runtimeconfig.json HKX3.dll | sha256sum)
mkdir -p -- "$package_source/lib"
mv -T -- "$managed_dir" "$package_source/lib/${managed_digest%% *}"

cp -- "$extension_dir"/{__init__.py,bone_names.py,export_skeleton.py,hkx3_bridge.py,import_skeleton.py,jolt_contact_policy.py,jolt_joint_projection.py,jolt_projection.py,jolt_runtime.py,jolt_simulation.py,linked_skeleton.py,ragdoll_colliders.py,ragdoll_display.py,ragdoll_ground.py,ragdoll_physics.py,ragdoll_pose.py,ragdoll_preview.py,skeleton_projection.py,source_link.py} "$package_source/"
cp -- "$repository_dir"/{LICENSE.HKX3.txt,LICENSE.HKX2Library.txt} "$package_source/"

manifest="$extension_dir/blender_manifest.toml"
if [[ $output_dir -ef $repository_dir/dist ]]; then
    # Lock the directory so replacing the manifest cannot change the lock identity.
    exec {version_lock}<"$extension_dir"
    flock -x "$version_lock"
    version_assignment='^([[:blank:]]*version[[:blank:]]*=[[:blank:]]*)"([^"]+)"([[:blank:]]*(#.*)?)$'
    current_version=$(sed -nE "s/$version_assignment/\2/p" "$manifest")
    version_number='(0|[1-9][0-9]*)'
    if ! [[ $current_version =~ ^($version_number\.$version_number)\.$version_number$ ]]; then
        printf 'Expected a MAJOR.MINOR.PATCH version in %s.\n' "$manifest" >&2
        exit 1
    fi
    series=${BASH_REMATCH[1]}
    newest_patch=${BASH_REMATCH[4]}
    # An interrupted publication or a checkout can leave a newer ZIP in dist.
    for published in "$output_dir"/hkx3-"$series".*.zip; do
        published_patch=${published#"$output_dir/hkx3-$series."}
        published_patch=${published_patch%.zip}
        if [[ $published_patch =~ ^$version_number$ ]] && (( published_patch > newest_patch )); then
            newest_patch=$published_patch
        fi
    done
    next_version="$series.$((newest_patch + 1))"
    manifest_update=$(mktemp "$extension_dir/.hkx3-manifest.XXXXXXXX")
    sed -E "s/$version_assignment/\1\"$next_version\"\3/" "$manifest" > "$manifest_update"
    chmod --reference="$manifest" -- "$manifest_update"
    cp -- "$manifest_update" "$package_source/blender_manifest.toml"
else
    cp -- "$manifest" "$package_source/"
fi

ALSOFT_DRIVERS=null "$blender_bin" --factory-startup --offline-mode --command extension build \
    --source-dir "$package_source" --output-dir "$stage"

archives=("$stage"/*.zip)
if (( ${#archives[@]} != 1 )) || [[ ! -f ${archives[0]} ]]; then
    printf 'Expected one extension ZIP in %s\n' "$stage" >&2
    exit 1
fi
archive=${archives[0]}
destination="$output_dir/${archive##*/}"
if [[ -n $manifest_update ]]; then
    if [[ ${archive##*/} != "hkx3-$next_version.zip" ]]; then
        printf 'Expected Blender to build hkx3-%s.zip, got %s.\n' "$next_version" "${archive##*/}" >&2
        exit 1
    fi
    ln -T -- "$archive" "$destination"
    if ! mv -fT -- "$manifest_update" "$manifest"; then
        rm -- "$destination"
        exit 1
    fi
else
    mv -fT -- "$archive" "$destination"
fi
printf 'Built %s\n' "$destination"
