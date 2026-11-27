#!/bin/sh
# Runs the E2E tests: whole mutation runs on Assets/UniMutationSample through the entry script, with the given Unity.
# UNIMUTATION_E2E_PROJECT runs them on another copy of this project; UNIMUTATION_E2E_NOGRAPHICS=1 adds --nographics.
# The Unity Editor must not have the project open.
# usage: test-e2e.sh <unity version or binary path> [dotnet test filter]
set -eu
if [ "$#" -lt 1 ]; then
    echo "usage: $0 <unity version or binary path> [dotnet test filter]" >&2
    exit 64
fi
script_dir=$(cd "$(dirname "$0")" && pwd)
UNIMUTATION_E2E_UNITY=$(sh "$script_dir/unity-path.sh" "$1") || exit 1
export UNIMUTATION_E2E_UNITY
shift
if [ "$#" -gt 0 ]; then
    exec dotnet test "$script_dir/../LauncherTests/UniMutation.E2E.Tests" --filter "$1"
fi
exec dotnet test "$script_dir/../LauncherTests/UniMutation.E2E.Tests"
