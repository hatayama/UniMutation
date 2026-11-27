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

# A failed check must not leave the sample mutated for whatever runs next. By the time a check fails, restore may have
# removed the session, so the copy taken at the start is what puts the sample back.
cleanup() {
    if [ -f "$session/manifest.json" ]; then
        sh "$entry" restore --unity "$unity" --project "$project" > /dev/null 2>&1
    fi

    if [ -d "$work/sample" ] && ! checksums | diff -q "$work/before" - > /dev/null; then
        rsync -a --delete "$work/sample/" "$sample/"
        rm -rf "$session"
        echo "cleanup: put the sample back from the copy taken at the start"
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

# Prints the ids of every process descended from the given one, the same way the watchdog finds the Editor's children.
descendants() {
    ps -A -o pid= -o ppid= | awk -v root="$1" '
        { parent[$1] = $2 }
        END {
            found[root] = 1
            changed = 1
            while (changed) {
                changed = 0
                for (child in parent) {
                    if (!(child in found) && (parent[child] in found)) {
                        found[child] = 1
                        changed = 1
                    }
                }
            }
            for (id in found) {
                if (id != root) {
                    print id
                }
            }
        }'
}

next_index() {
    value=$(sed -n 's/.*"nextIndex":\([0-9]*\).*/\1/p' "$session/state.json" 2>/dev/null)
    echo "${value:--1}"
}

rm -rf "$out"
checksums > "$work/before"
cp -R "$sample" "$work/sample"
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

# The entry point, the watchdog and the Editor it launched are all descendants of the run, so the process tree picks out
# exactly this run's Editor; matching command lines could also hit an Editor of another project. They are stopped first
# so none of them starts a new process between the listing and the kill.
tree="$run_pid $(descendants "$run_pid")"
for pid in $tree; do
    kill -s STOP "$pid" 2>/dev/null
done
tree="$run_pid $(descendants "$run_pid")"
for pid in $tree; do
    kill -s KILL "$pid" 2>/dev/null
done
wait "$run_pid" 2>/dev/null

alive=""
waited=0
while [ "$waited" -lt 30 ]; do
    alive=""
    for pid in $tree; do
        if kill -0 "$pid" 2>/dev/null; then
            alive="$alive $pid"
        fi
    done
    if [ -z "$alive" ]; then
        break
    fi
    sleep 1
    waited=$((waited + 1))
done

if [ -n "$alive" ]; then
    # Restoring while the Editor still runs would race with it.
    fail "processes of the run are still alive after SIGKILL:$alive"
    exit 1
fi

checksums > "$work/killed"
if diff -q "$work/before" "$work/killed" > /dev/null; then
    fail "the sample was not mutated when the run was killed"
fi

sh "$entry" restore --unity "$unity" --project "$project"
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
