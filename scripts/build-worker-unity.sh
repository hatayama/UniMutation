#!/bin/sh
# Builds the worker with the C# compiler bundled in one Unity Editor, the same way the editor will build it,
# to catch code that the dotnet SDK accepts but the bundled Roslyn or runtime does not. On success <outDir> also
# gets the runtime config and roslyn-dir.txt, so the printed host runs the worker as the editor will.
# usage: build-worker-unity.sh <unity version or binary path> <outDir>
# Exits with the compiler's exit code. <outDir> should be outside the repository.
set -eu

if [ "$#" -ne 2 ]; then
    echo "usage: $0 <unity version or binary path> <outDir>" >&2
    exit 64
fi

script_dir=$(cd "$(dirname "$0")" && pwd)
unity=$(sh "$script_dir/unity-path.sh" "$1")
# macOS keeps the Editor's files in the app bundle's Contents; Windows and Linux in Data next to the binary.
case $unity in
    */Contents/MacOS/Unity) contents=${unity%/MacOS/Unity} ;;
    *) contents="$(dirname "$unity")/Data" ;;
esac
out_dir=$2
source_dir="$script_dir/../Packages/src/Tools~/Worker"
framework_name=Microsoft.NETCore.App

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

root=
compiler_dir=
for candidate_root in "$contents" "$contents/Resources/Scripting"; do
    compiler_dir=$(find_compiler_dir "$candidate_root")
    if [ -n "$compiler_dir" ]; then
        root=$candidate_root
        break
    fi
done
if [ -z "$compiler_dir" ]; then
    echo "no csc.dll under $contents" >&2
    exit 1
fi

required_version=$(sed -n 's/.*"version": *"\([0-9][0-9.]*\)".*/\1/p' "$compiler_dir/csc.runtimeconfig.json" | head -n 1)
required_major=${required_version%%.*}
if [ -z "$required_major" ]; then
    echo "cannot read the framework version from $compiler_dir/csc.runtimeconfig.json" >&2
    exit 1
fi

# Prints the dotnet host in the folder $1 (dotnet, or dotnet.exe on Windows), or nothing.
find_host() {
    if [ -f "$1/dotnet" ]; then
        echo "$1/dotnet"
    elif [ -f "$1/dotnet.exe" ]; then
        echo "$1/dotnet.exe"
    fi
}

# Prefer the runtime Unity ships for itself; fall back to the SDK's own host when it lacks the major csc needs.
host=
shared_dir=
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
    echo "no host with a $framework_name $required_major.x shared framework under $root" >&2
    exit 1
fi

mkdir -p "$out_dir"
# A response file keeps the long reference and source lists off the command line.
rsp="$out_dir/build.rsp"
{
    echo "-nologo"
    echo "-nostdlib+"
    echo "-target:exe"
    echo "-langversion:10"
    echo "-nullable:enable"
    echo "-optimize+"
    echo "-out:\"$out_dir/UniMutation.Worker.dll\""
    for dll in "$shared_dir"/*.dll; do
        echo "-r:\"$dll\""
    done
    echo "-r:\"$compiler_dir/Microsoft.CodeAnalysis.dll\""
    echo "-r:\"$compiler_dir/Microsoft.CodeAnalysis.CSharp.dll\""
    # The HTML report inlines the viewer from this resource, so a report loads no code from the network.
    echo "-resource:\"$source_dir/Reporting/Viewer/mutation-test-elements.js\",UniMutation.Worker.Viewer.js"
    # Every HTML report carries the viewer's third-party notices, so they travel with each copy of the viewer.
    echo "-resource:\"$source_dir/Reporting/Viewer/THIRD-PARTY-NOTICES.txt\",UniMutation.Worker.ThirdPartyNotices.txt"
    find "$source_dir" -name '*.cs' | sort | sed 's/.*/"&"/'
} > "$rsp"

echo "compiler: $compiler_dir"
echo "runtime: $shared_dir"
set +e
# -noconfig only takes effect on the command line; inside a response file csc ignores it (CS2023)
# and would load its default csc.rsp references.
"$host" "$compiler_dir/csc.dll" -noconfig "@$rsp"
status=$?
set -e
if [ "$status" -ne 0 ]; then
    exit "$status"
fi

# The worker targets the same runtime as csc, and finds Roslyn through roslyn-dir.txt at run time.
cp "$compiler_dir/csc.runtimeconfig.json" "$out_dir/UniMutation.Worker.runtimeconfig.json"
printf '%s\n' "$compiler_dir" > "$out_dir/roslyn-dir.txt"
echo "host: $host"
