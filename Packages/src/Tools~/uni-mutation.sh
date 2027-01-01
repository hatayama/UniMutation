#!/bin/sh
# Runs UniMutation on macOS and Linux. It builds the launcher in Tools~/Launcher with the C# compiler of the Unity
# Editor given by --unity, or of the project's version as Unity Hub installs it, keeps the build in <project>/Library/UniMutation/launcher, and runs it with the same
# arguments. With --help it shows help.txt, which explains the commands and options.
# Exit codes: 3 when the launcher cannot be built; otherwise the launcher's own exit code.
set -u
here=$(cd "$(dirname "$0")" && pwd)
package=$(cd "$here/.." && pwd)
version=$(sed -n 's/.*"version": *"\([^"]*\)".*/\1/p' "$package/package.json" | head -n 1)

help=""
case ${1:-} in
    help | -h) help=yes ;;
esac
unity=""
unity_named=""
project=""
previous=""
for argument in "$@"; do
    if [ "$argument" = --help ]; then
        help=yes
    fi
    case $previous in
        --unity)
            unity=$argument
            unity_named=yes
            ;;
        --project) project=$argument ;;
    esac
    previous=$argument
done
if [ -n "$help" ]; then
    echo "UniMutation $version"
    echo
    cat "$here/help.txt"
    exit 0
fi
if { [ -n "$unity_named" ] && [ -z "$unity" ]; } || [ -z "$project" ] || [ ! -d "$project" ]; then
    echo "usage: $0 <run|resume|dry-run|check|restore> --project <project folder> [--unity <Unity binary>] [options]" >&2
    echo "This is UniMutation $version. What the commands and options mean: sh \"$0\" --help" >&2
    exit 64
fi
project=$(cd "$project" && pwd)

if [ -z "$unity" ]; then
    version_file="$project/ProjectSettings/ProjectVersion.txt"
    unity_version=$(sed -n 's/^m_EditorVersion: *//p' "$version_file" 2>/dev/null | tr -d '\r')
    if [ -z "$unity_version" ]; then
        echo "uni-mutation: $version_file names no Unity version; is this the project folder? Otherwise name the Unity binary with --unity" >&2
        exit 64
    fi
    case $(uname -s) in
        Darwin)
            editors=/Applications/Unity/Hub/Editor
            hub="$HOME/Library/Application Support/UnityHub"
            binary=Unity.app/Contents/MacOS/Unity
            ;;
        *)
            editors="$HOME/Unity/Hub/Editor"
            hub="${XDG_CONFIG_HOME:-$HOME/.config}/UnityHub"
            binary=Editor/Unity
            ;;
    esac
    # A JSON string, empty unless another folder for the Editors is set in the Hub.
    other_editors=$(sed -n 's/^"\(.*\)"$/\1/p' "$hub/secondaryInstallPath.json" 2>/dev/null)
    for folder in "$editors" "$other_editors"; do
        if [ -n "$folder" ] && [ -f "$folder/$unity_version/$binary" ]; then
            unity="$folder/$unity_version/$binary"
            break
        fi
    done
    if [ -z "$unity" ]; then
        echo "uni-mutation: Unity $unity_version, the version of the project, is not at $editors/$unity_version/$binary; name the Unity binary with --unity" >&2
        exit 64
    fi
    echo "uni-mutation: Unity: $unity"
    # Right after the command, so that it cannot pass for the value of an option that lacks its own.
    if [ "$#" -gt 0 ]; then
        command=$1
        shift
        set -- "$command" --unity "$unity" "$@"
    fi
fi

# macOS keeps the Editor's files in the app bundle's Contents; Windows and Linux in Data next to the binary.
case $unity in
    */Contents/MacOS/Unity) contents=${unity%/MacOS/Unity} ;;
    *) contents="$(dirname "$unity")/Data" ;;
esac
framework_name=Microsoft.NETCore.App

# The search below follows scripts/build-worker-unity.sh. Keep in step with WorkerLayout.cs and uni-mutation.ps1.

# Prints the highest version directory under $1 whose major is $2, or nothing.
highest_with_major() {
    [ -d "$1" ] || return 0
    ls "$1" | grep "^$2\." | sort -t. -k1,1n -k2,2n -k3,3n | tail -n 1
}

# Prints the csc folder under the root $1, or nothing. Older editors keep it in DotNetSdkRoslyn; newer ones
# inside the newest DotNetSdk/sdk/<version>.
find_compiler_dir() {
    if [ -f "$1/DotNetSdkRoslyn/csc.dll" ]; then
        echo "$1/DotNetSdkRoslyn"
        return 0
    fi

    [ -d "$1/DotNetSdk/sdk" ] || return 0
    sdk_version=$(ls "$1/DotNetSdk/sdk" | grep '^[0-9]' | sort -t. -k1,1n -k2,2n -k3,3n | tail -n 1)
    if [ -n "$sdk_version" ] && [ -f "$1/DotNetSdk/sdk/$sdk_version/Roslyn/bincore/csc.dll" ]; then
        echo "$1/DotNetSdk/sdk/$sdk_version/Roslyn/bincore"
    fi
}

# Prints the dotnet host in the folder $1 (dotnet, or dotnet.exe on Windows), or nothing.
find_host() {
    if [ -f "$1/dotnet" ]; then
        echo "$1/dotnet"
    elif [ -f "$1/dotnet.exe" ]; then
        echo "$1/dotnet.exe"
    fi
}

root=""
compiler_dir=""
for candidate_root in "$contents" "$contents/Resources/Scripting"; do
    compiler_dir=$(find_compiler_dir "$candidate_root")
    if [ -n "$compiler_dir" ]; then
        root=$candidate_root
        break
    fi
done
if [ -z "$compiler_dir" ]; then
    echo "uni-mutation: no csc.dll under $contents" >&2
    exit 3
fi

required_version=$(sed -n 's/.*"version": *"\([0-9][0-9.]*\)".*/\1/p' "$compiler_dir/csc.runtimeconfig.json" 2>/dev/null | head -n 1)
required_major=${required_version%%.*}
if [ -z "$required_major" ]; then
    echo "uni-mutation: no framework version in $compiler_dir/csc.runtimeconfig.json" >&2
    exit 3
fi

# Prefer the runtime Unity ships for itself; fall back to the SDK's own host when it lacks the major csc needs.
netcore_version=$(highest_with_major "$root/NetCoreRuntime/shared/$framework_name" "$required_major")
sdk_version=$(highest_with_major "$root/DotNetSdk/shared/$framework_name" "$required_major")
netcore_host=$(find_host "$root/NetCoreRuntime")
sdk_host=$(find_host "$root/DotNetSdk")
if [ -n "$netcore_host" ] && [ -n "$netcore_version" ]; then
    host=$netcore_host
    shared_dir="$root/NetCoreRuntime/shared/$framework_name/$netcore_version"
elif [ -n "$sdk_host" ] && [ -n "$sdk_version" ]; then
    host=$sdk_host
    shared_dir="$root/DotNetSdk/shared/$framework_name/$sdk_version"
else
    echo "uni-mutation: no host with a $framework_name $required_major.x shared framework under $root" >&2
    exit 3
fi

# The key changes with the compiler and every launcher source, so an updated package builds again.
key=$( {
    printf '%s\n' "$compiler_dir"
    (cd "$here/Launcher" && find . -name '*.cs' | LC_ALL=C sort) | while read -r file; do
        printf '%s\n' "$file"
        cat "$here/Launcher/$file"
    done
} | cksum | cut -d ' ' -f 1)
out="$project/Library/UniMutation/launcher/$key"
if [ ! -f "$out/UniMutation.Launcher.dll" ]; then
    tmp="$out.tmp-$$"
    rm -rf "$tmp"
    mkdir -p "$tmp"
    # A response file keeps the long reference and source lists off the command line.
    {
        echo "-nologo"
        echo "-nostdlib+"
        echo "-target:exe"
        echo "-langversion:10"
        echo "-nullable:enable"
        echo "-optimize+"
        echo "-out:\"$tmp/UniMutation.Launcher.dll\""
        for dll in "$shared_dir"/*.dll; do
            echo "-r:\"$dll\""
        done
        find "$here/Launcher" -name '*.cs' | LC_ALL=C sort | sed 's/.*/"&"/'
    } > "$tmp/build.rsp"
    # -noconfig only takes effect on the command line; inside a response file csc ignores it (CS2023).
    if ! "$host" "$compiler_dir/csc.dll" -noconfig "@$tmp/build.rsp" > "$tmp/csc.log" 2>&1; then
        cat "$tmp/csc.log" >&2
        rm -rf "$tmp"
        echo "uni-mutation: the launcher did not build" >&2
        exit 3
    fi
    # The launcher targets the same runtime as csc.
    cp "$compiler_dir/csc.runtimeconfig.json" "$tmp/UniMutation.Launcher.runtimeconfig.json"
    # Another run may have finished the same build first; its result is the same.
    if [ -d "$out" ]; then
        rm -rf "$tmp"
    else
        mv "$tmp" "$out"
    fi
fi

# A plain assignment before exec is not reliably exported, so it is exported on its own line.
UNIMUTATION_ENTRY="sh \"$0\""
export UNIMUTATION_ENTRY
UNIMUTATION_PACKAGE=$package
export UNIMUTATION_PACKAGE
exec "$host" "$out/UniMutation.Launcher.dll" "$@"
