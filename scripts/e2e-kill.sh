#!/bin/sh
# Kills a mutation run on the sample with SIGKILL in the middle, the shell entry point, the watchdog and the Editor at
# once, as a power cut would, and checks that restore puts the sample's files back. The Unity Editor must not have the
# project open.
# usage: e2e-kill.sh <unity version> <project path>
set -u

if [ "$#" -ne 2 ]; then
    echo "usage: $0 <unity version> <project path>" >&2
    exit 64
fi

here=$(cd "$(dirname "$0")" && pwd)
version=$1
project=$(cd "$2" && pwd)
unity=$(sh "$here/unity-path.sh" "$version") || exit 1
entry="$project/Packages/src/Tools~/uni-mutation.sh"
sample="$project/Assets/UniMutationSample"
session="$project/Library/UniMutation/session"
out="$project/Library/UniMutation/dev/e2e-kill-$version"
work=$(mktemp -d)
failures=0

# A failed check must not leave the sample mutated for whatever runs next.
cleanup() {
    if [ -f "$session/manifest.json" ]; then
        sh "$entry" restore --project "$project" > /dev/null 2>&1
    fi

    rm -rf "$work"
}
trap cleanup EXIT

fail() {
    echo "FAIL: $*"
    failures=$((failures + 1))
}

checksums() {
    (cd "$project" && find Assets/UniMutationSample -type f \( -name '*.cs' -o -name '*.asmdef' \) -exec shasum {} + | LC_ALL=C sort -k 2)
}

next_index() {
    value=$(sed -n 's/.*"nextIndex":\([0-9]*\).*/\1/p' "$session/state.json" 2>/dev/null)
    echo "${value:--1}"
}

rm -rf "$out"
checksums > "$work/before"
sh "$entry" run --unity "$unity" --project "$project" \
    --target UniMutation.Sample.Target --tests UniMutation.Sample.Tests --output "$out" \
    --guard-seconds 1 --run-seconds 10 --log-limit 1000 --stale-seconds 20 > "$work/run.log" 2>&1 &
run_pid=$!

waited=0
while [ "$(next_index)" -lt 3 ] && [ "$waited" -lt 300 ] && kill -0 "$run_pid" 2>/dev/null; do
    sleep 2
    waited=$((waited + 2))
done

if [ "$(next_index)" -lt 3 ]; then
    fail "the run did not get past three mutants in ${waited}s"
    cat "$work/run.log"
fi

watchdog_pids=$(ps -A -o pid= -o ppid= | awk -v parent="$run_pid" '$2 == parent { print $1 }')
kill -9 "$run_pid" $watchdog_pids 2>/dev/null
# Only the Editor this run started has the project on its command line. The pattern ends at a space or the end, so a
# project whose path merely starts with this one is left alone.
pkill -9 -f -- "-projectPath $project( |\$)"
sleep 3

checksums > "$work/killed"
if diff -q "$work/before" "$work/killed" > /dev/null; then
    fail "the sample was not mutated when the run was killed"
fi

sh "$entry" restore --project "$project"
code=$?
if [ "$code" -ne 0 ]; then
    fail "restore exited $code"
fi

checksums > "$work/after"
if ! diff "$work/before" "$work/after"; then
    fail "the sample's sources were not restored"
fi

switch="$sample/Target/UniMutation.MutantSwitch.g.cs"
if [ -e "$switch" ] || [ -e "$switch.meta" ]; then
    fail "the mutant switch is still in the sample"
fi

if [ -e "$session" ]; then
    fail "$session is still there after restore"
fi

if [ "$failures" -ne 0 ]; then
    echo "$failures check(s) failed"
    exit 1
fi

echo "e2e-kill passed on Unity $version"
