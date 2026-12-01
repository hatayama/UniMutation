#!/bin/sh
# Runs the dev-only launcher tests: the watchdog cases and the commands, against a fake Editor and a fake worker.
set -eu
script_dir=$(cd "$(dirname "$0")" && pwd)
exec dotnet test "$script_dir/../LauncherTests/UniMutation.Launcher.Tests" "$@"
