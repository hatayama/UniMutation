#!/bin/sh
# Runs the dev-only worker tests (UniMutation's own tests and the ported Stryker.NET tests).
set -eu
script_dir=$(cd "$(dirname "$0")" && pwd)
exec dotnet test "$script_dir/../WorkerTests/UniMutation.Worker.Tests" "$@"
