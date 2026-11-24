#!/bin/sh
# Checks how watchdog.sh reacts to each way an Editor can end, with fake-unity.sh in place of Unity and fake-worker.sh
# in place of the worker. Every case runs on a fresh fake project in a temporary folder, with a manifest in its session
# as if the target were mutated.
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
#                 <expected launches> <expected restores>
run_case() {
    name=$1
    project="$work/$name/project"
    output="$work/$name/output"
    session="$project/Library/UniMutation/session"
    mkdir -p "$session"
    : > "$session/manifest.json"
    printf '%s\n%s\n' /bin/sh "$fake_worker" > "$session/worker-command.txt"
    worker_result=""
    case $name in
        restore-conflict) worker_result=conflict ;;
        restore-without-command) rm "$session/worker-command.txt" ;;
    esac

    FAKE_UNITY_CASE=$2 FAKE_WORKER_RESULT=$worker_result sh "$watchdog" "$fake_unity" "$project" "$output" "$3" 5 32 "$4" -- \
        -batchmode -projectPath "$project" 2> "$work/$name/watchdog.err"
    code=$?
    check "the exit code" "$code" "$5"
    check "last-exit" "$(cat "$session/last-exit" 2>/dev/null)" "$6"
    check "the number of launches" "$(cat "$session/fake-count" 2>/dev/null)" "$7"
    check "the number of restores" "$(grep -c restored "$session/fake-restored" 2>/dev/null || echo 0)" "$8"
    if [ "$5" -eq 7 ]; then
        check "the manifest after a failed restore" "$(ls "$session/manifest.json" 2>/dev/null)" "$session/manifest.json"
    fi

    if [ -f "$session/child-pid" ] && kill -0 "$(cat "$session/child-pid")" 2>/dev/null; then
        check "the process the Editor started" "running" "stopped with the Editor"
        kill "$(cat "$session/child-pid")" 2>/dev/null
    fi

    echo "ran $name"
}

# The Editor restores the files itself before it writes done, and stops before it is relaunched, so the watchdog
# restores only on the ways out that give up.
run_case done-marker done-marker 3 0 0 "" 1 0
run_case prepared-relaunch prepared 3 0 0 "" 2 0
run_case prepare-only prepared 3 1 0 "" 1 0
run_case runner-error runner-error 3 0 4 "" 1 1
run_case stale-heartbeat stale 3 0 0 "code=137 reason=stale" 2 0
# The case writes its heartbeat once, so a short stale limit would fire before the memory check.
run_case memory-limit memory 60 0 0 "code=137 reason=memory" 2 0
run_case crash-after-heartbeat crash 3 0 0 "code=139 reason=exited" 2 0
run_case project-locked locked 3 0 0 "" 2 0
run_case project-locked-twice locked-twice 3 0 6 "" 2 1
run_case no-heartbeat no-heartbeat 3 0 6 "" 1 1
run_case startup-timeout startup-hang 3 0 6 "" 1 1
run_case no-progress-limit always-crash 3 0 2 "code=139 reason=exited" 3 1
run_case progress-keeps-relaunching progress-crash 3 0 0 "code=139 reason=exited" 13 0
run_case restore-conflict runner-error 3 0 7 "" 1 0
run_case restore-without-command runner-error 3 0 7 "" 1 0

if [ "$failures" -ne 0 ]; then
    echo "$failures check(s) failed"
    exit 1
fi

echo "all watchdog cases passed"
