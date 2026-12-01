#!/bin/sh
# Runs EditMode tests of the given assemblies in batchmode and fails unless at least one test ran and none failed.
# usage: run-editmode-tests.sh <unity version or binary path> <projectPath> <assemblyNames> <resultsXml>
# UNITY_EXTRA_ARGS holds extra Unity arguments separated by spaces, such as -nographics on a Linux runner.
set -eu
if [ "$#" -ne 4 ]; then
    echo "usage: $0 <unity version or binary path> <projectPath> <assemblyNames> <resultsXml>" >&2
    exit 64
fi
script_dir=$(cd "$(dirname "$0")" && pwd)
unity=$(sh "$script_dir/unity-path.sh" "$1")
project=$2
names=$3
xml=$4
mkdir -p "$(dirname "$xml")"
rm -f "$xml"

code=0
"$unity" -batchmode ${UNITY_EXTRA_ARGS:-} -projectPath "$project" -runTests -testPlatform EditMode -assemblyNames "$names" \
    -testResults "$xml" -logFile "${xml%.xml}.log" || code=$?
if [ ! -f "$xml" ]; then
    echo "No test results were written (Unity exit $code). See ${xml%.xml}.log" >&2
    if [ "$code" -ne 0 ]; then
        exit "$code"
    fi
    exit 1
fi

run_line=$(grep -m 1 "<test-run" "$xml")
total=$(echo "$run_line" | sed -n 's/.* total="\([0-9]*\)".*/\1/p')
failed=$(echo "$run_line" | sed -n 's/.* failed="\([0-9]*\)".*/\1/p')
echo "total=$total failed=$failed"
if [ "$code" -ne 0 ]; then
    exit "$code"
fi
if [ -z "$total" ] || [ "$total" -eq 0 ] || [ "$failed" != "0" ]; then
    exit 1
fi
