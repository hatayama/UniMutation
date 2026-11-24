#!/bin/sh
# Checks how watchdog.sh reacts to each way an Editor can end, with fake-unity.sh in place of Unity. Every case runs on
# a fresh fake project in a temporary folder.
# usage: test-watchdog.sh
set -u

here=$(cd "$(dirname "$0")" && pwd)
watchdog="$here/../Packages/src/Tools~/watchdog.sh"
fake_unity="$here/fake-unity.sh"
fake_worker="$here/fake-worker.sh"
work=$(mktemp -d)
trap 'rm -rf "$work"' EXIT
failures=0

check() {
    if [ "$2" != "$3" ]; then
        echo "FAIL $name: $1 is '$2', expected '$3'"
        failures=$((failures + 1))
    fi
}

# usage: run_case <name> <fake case> <stale seconds> <stop after prepare> <expected exit code> <expected last-exit>
#                 <expected launches>
run_case() {
    name=$1
    project="$work/$name/project"
    output="$work/$name/output"
    session="$project/Library/UniMutation/session"
    mkdir -p "$session"
    if [ "$2" = restore-conflict ]; then
        : > "$session/manifest.json"
        printf '%s\n%s\n' /bin/sh "$fake_worker" > "$session/worker-command.txt"
    fi

    FAKE_UNITY_CASE=$2 sh "$watchdog" "$fake_unity" "$project" "$output" "$3" 5 32 "$4" -- \
        -batchmode -projectPath "$project" 2> "$work/$name/watchdog.err"
    code=$?
    check "the exit code" "$code" "$5"
    check "last-exit" "$(cat "$session/last-exit" 2>/dev/null)" "$6"
    check "the number of launches" "$(cat "$session/fake-count" 2>/dev/null)" "$7"
    if [ "$2" = restore-conflict ]; then
        check "the manifest after a failed restore" "$(ls "$session/manifest.json" 2>/dev/null)" "$session/manifest.json"
    fi

    echo "ran $name"
}

run_case done-marker done-marker 3 0 0 "" 1
run_case prepared-relaunch prepared 3 0 0 "" 2
run_case prepare-only prepared 3 1 0 "" 1
run_case runner-error runner-error 3 0 4 "" 1
run_case stale-heartbeat stale 3 0 0 "code=137 reason=stale" 2
# The case writes its heartbeat once, so a short stale limit would fire before the memory check.
run_case memory-limit memory 60 0 0 "code=137 reason=memory" 2
run_case crash-after-heartbeat crash 3 0 0 "code=139 reason=exited" 2
run_case project-locked locked 3 0 0 "" 2
run_case project-locked-twice locked-twice 3 0 6 "" 2
run_case no-heartbeat no-heartbeat 3 0 6 "" 1
run_case startup-timeout startup-hang 3 0 6 "" 1
run_case no-progress-limit always-crash 3 0 2 "code=139 reason=exited" 3
run_case progress-keeps-relaunching progress-crash 3 0 0 "code=139 reason=exited" 13
run_case restore-conflict restore-conflict 3 0 7 "" 1

if [ "$failures" -ne 0 ]; then
    echo "$failures check(s) failed"
    exit 1
fi

echo "all watchdog cases passed"
