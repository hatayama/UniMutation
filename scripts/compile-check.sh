#!/bin/sh
# Opens a project in batchmode once and fails when Unity exits non-zero or reports a script compile error.
# usage: compile-check.sh <version> <projectPath>
set -eu
if [ "$#" -ne 2 ]; then
    echo "usage: $0 <version> <projectPath>" >&2
    exit 64
fi
script_dir=$(cd "$(dirname "$0")" && pwd)
unity=$(sh "$script_dir/unity-path.sh" "$1")
project=$2
log_dir="$project/Library/UniMutation/dev"
log="$log_dir/compile.log"
mkdir -p "$log_dir"

code=0
"$unity" -batchmode -quit -projectPath "$project" -logFile "$log" || code=$?
if [ "$code" -ne 0 ]; then
    echo "Unity exited with $code. See $log" >&2
    exit "$code"
fi
if grep -q "error CS" "$log"; then
    grep "error CS" "$log" | head -20 >&2
    exit 1
fi
