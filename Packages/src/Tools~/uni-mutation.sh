#!/bin/sh
# Runs mutation testing on a Unity project from a terminal or CI, with the Unity Editor in batchmode.
#
#   uni-mutation.sh run     --unity <bin> --project <dir> --target <asm> --tests <a,b> [--output <dir>]
#                           [--guard-seconds N] [--run-seconds N] [--log-limit N] [--stale-seconds N]
#                           [--memory-limit-mb N] [--startup-seconds N] [--prepare-only]
#   uni-mutation.sh resume  --unity <bin> --project <dir> [--stale-seconds N] [--memory-limit-mb N] [--startup-seconds N]
#   uni-mutation.sh dry-run --unity <bin> --project <dir> --target <asm> --tests <a,b> [--output <dir>]
#   uni-mutation.sh restore --project <dir>
#
# run mutates the target, runs its tests against every mutant and writes the reports into the output folder, which
# defaults to <project>/Library/UniMutation/reports/<YYYYMMDD-HHMMSS>. With --prepare-only it stops once the target is
# mutated, and resume runs the mutants later. dry-run lists the mutants without changing the project. restore puts back
# the files of a session that ended without restoring them.
#
# Exit codes:
#   0  finished (or prepared with --prepare-only, or nothing to restore)
#   2  the Editor made no progress in three launches in a row; the project's files were restored
#   4  a fatal error stopped the session, or the dry run failed; the project's files were restored
#   6  the Editor did not start the runner; the project's files were restored
#   7  the project's files could not be restored; Library/UniMutation/session is kept, and restore retries
#   8  run found a session that is already there, or resume found none
#   64 wrong arguments, or the output folder is not empty
set -u

here=$(cd "$(dirname "$0")" && pwd)
execute_method="UniMutation.Editor.UniMutationCommand.Run"

usage() {
    sed -n '2,9p' "$0" | sed 's/^# \{0,1\}//' >&2
    exit 64
}

fail() {
    echo "uni-mutation: $1" >&2
    exit "$2"
}

if [ "$#" -lt 1 ]; then
    usage
fi

command=$1
shift

unity=""
project=""
target=""
tests=""
output=""
guard_seconds=""
run_seconds=""
log_limit=""
stale_seconds=45
memory_limit_mb=8192
startup_seconds=600
prepare_only=0

while [ "$#" -gt 0 ]; do
    option=$1
    if [ "$option" = "--prepare-only" ]; then
        prepare_only=1
        shift
        continue
    fi

    if [ "$#" -lt 2 ]; then
        fail "$option needs a value" 64
    fi

    value=$2
    case $option in
        --unity) unity=$value ;;
        --project) project=$value ;;
        --target) target=$value ;;
        --tests) tests=$value ;;
        --output) output=$value ;;
        --guard-seconds) guard_seconds=$value ;;
        --run-seconds) run_seconds=$value ;;
        --log-limit) log_limit=$value ;;
        --stale-seconds) stale_seconds=$value ;;
        --memory-limit-mb) memory_limit_mb=$value ;;
        --startup-seconds) startup_seconds=$value ;;
        *) fail "unknown option $option" 64 ;;
    esac
    shift 2
done

require() {
    if [ -z "$2" ]; then
        fail "$command needs $1" 64
    fi
}

require --project "$project"
if [ ! -d "$project" ]; then
    fail "no project folder at $project" 64
fi

project=$(cd "$project" && pwd)
session="$project/Library/UniMutation/session"

default_output() {
    echo "$project/Library/UniMutation/reports/$(date +%Y%m%d-%H%M%S)"
}

# Makes the output folder absolute and refuses one that already holds files, so reports are never mixed or overwritten.
prepare_output() {
    if [ -z "$output" ]; then
        output=$(default_output)
    fi

    case $output in
        /*) ;;
        *) output="$PWD/$output" ;;
    esac

    if [ -d "$output" ] && [ -n "$(ls -A "$output")" ]; then
        fail "the output folder is not empty: $output" 64
    fi

    mkdir -p "$output"
}

restore_session() {
    manifest="$session/manifest.json"
    if [ ! -f "$manifest" ]; then
        echo "uni-mutation: nothing to restore"
        rm -rf "$session"
        exit 0
    fi

    worker_command="$session/worker-command.txt"
    if [ ! -f "$worker_command" ]; then
        fail "$manifest is there but $worker_command is not; restore the files by hand from $session/backup" 7
    fi

    host=$(sed -n 1p "$worker_command")
    dll=$(sed -n 2p "$worker_command")
    "$host" "$dll" restore "$manifest"
    code=$?
    if [ "$code" -ne 0 ]; then
        fail "restore exited $code; the session is kept in $session" 7
    fi

    rm -rf "$session"
    echo "uni-mutation: restored the project's files"
    exit 0
}

# Moves the session into the output folder once the watchdog is done with it, unless it is still needed.
after_watchdog() {
    code=$1
    if [ "$code" -eq 0 ] && [ ! -f "$session/done" ]; then
        echo "uni-mutation: prepared; run the mutants with: $0 resume --unity <bin> --project $project"
        exit 0
    fi

    case $code in
        0 | 2 | 4 | 6)
            # The watchdog returns these only once the project's files are back, so the session is history now.
            if [ -d "$session" ]; then
                mv "$session" "$output/session"
            fi
            ;;
        7)
            echo "uni-mutation: the project's files were not restored; fix the conflict and run: $0 restore --project $project" >&2
            ;;
    esac

    echo "uni-mutation: output: $output"
    if [ -f "$output/summary.md" ]; then
        echo "uni-mutation: summary: $output/summary.md"
    fi

    exit "$code"
}

case $command in
    run)
        require --unity "$unity"
        require --target "$target"
        require --tests "$tests"
        if [ -e "$session" ]; then
            fail "a session is already in $session; resume it, or restore it with: $0 restore --project $project" 8
        fi

        prepare_output
        set -- -batchmode -projectPath "$project" -executeMethod "$execute_method" \
            -uniMutationTarget "$target" -uniMutationTests "$tests" -uniMutationOutput "$output"
        if [ -n "$guard_seconds" ]; then set -- "$@" -uniMutationGuardSeconds "$guard_seconds"; fi
        if [ -n "$run_seconds" ]; then set -- "$@" -uniMutationRunSeconds "$run_seconds"; fi
        if [ -n "$log_limit" ]; then set -- "$@" -uniMutationLogLimit "$log_limit"; fi
        sh "$here/watchdog.sh" "$unity" "$project" "$output" "$stale_seconds" "$startup_seconds" "$memory_limit_mb" "$prepare_only" -- "$@"
        after_watchdog $?
        ;;
    resume)
        require --unity "$unity"
        if [ ! -d "$session" ]; then
            fail "no session in $session to resume" 8
        fi

        output=$(sed -n 's/.*"outputDirectory":"\([^"]*\)".*/\1/p' "$session/state.json" 2>/dev/null)
        if [ -z "$output" ]; then
            # Without a state the Editor restores the files and stops; its logs still need a folder.
            output=$(default_output)
            echo "uni-mutation: $session has no state; the Editor will restore the files and stop" >&2
        fi

        mkdir -p "$output"
        sh "$here/watchdog.sh" "$unity" "$project" "$output" "$stale_seconds" "$startup_seconds" "$memory_limit_mb" 0 -- \
            -batchmode -projectPath "$project" -executeMethod "$execute_method"
        after_watchdog $?
        ;;
    dry-run)
        require --unity "$unity"
        require --target "$target"
        require --tests "$tests"
        prepare_output
        "$unity" -batchmode -projectPath "$project" -executeMethod "$execute_method" -uniMutationDryRun \
            -uniMutationTarget "$target" -uniMutationTests "$tests" -uniMutationOutput "$output" \
            -logFile "$output/unity-dry-run.log"
        code=$?
        echo "uni-mutation: output: $output"
        exit "$code"
        ;;
    restore)
        restore_session
        ;;
    *)
        usage
        ;;
esac
