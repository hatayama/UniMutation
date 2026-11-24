#!/bin/sh
# Launches the Unity Editor for a mutation session and relaunches it until the runner writes its done marker. It kills
# only the process it launched: when the runner's heartbeat goes stale, when the Editor uses more memory than the
# limit, or when the runner never starts. Before each relaunch it writes how the Editor ended to the session's
# last-exit file, which the next Editor reads to record the mutant that was running.
#
# usage: watchdog.sh <unity> <project> <outputDir> <staleSeconds> <graceSeconds> <memoryLimitMb> <stopAfterPrepare 0|1>
#                    -- <Unity arguments>
#
# A kill stops the Editor together with every process it started, such as the worker.
#
# Exit codes:
#   0  the runner wrote its done marker, or the target was prepared and stopAfterPrepare is 1
#   2  three launches in a row made no progress; the project's files were restored
#   4  the runner stopped with a fatal error; the project's files were restored
#   6  the Editor did not start the runner; the project's files were restored
#   7  the project's files could not be restored; the session folder keeps what is needed to retry
#   64 wrong arguments
#
# macOS only for now: it reads file times with BSD stat.
set -u

usage() {
    echo "usage: $0 <unity> <project> <outputDir> <staleSeconds> <graceSeconds> <memoryLimitMb> <stopAfterPrepare 0|1> -- <Unity arguments>" >&2
    exit 64
}

if [ "$#" -lt 8 ] || [ "$8" != "--" ]; then
    usage
fi

unity=$1
project=$2
output=$3
stale=$4
grace=$5
memory_limit_mb=$6
stop_after_prepare=$7
shift 8

session="$project/Library/UniMutation/session"
done_file="$session/done"
heartbeat_file="$session/heartbeat"
last_exit_file="$session/last-exit"
state_file="$session/state.json"
manifest_file="$session/manifest.json"
worker_command_file="$session/worker-command.txt"
log_file="$output/watchdog.log"

# Three launches without progress means the same failure repeats; relaunching again would loop forever.
no_progress_limit=3

mkdir -p "$output"

log() {
    line="$(date -u +%Y-%m-%dT%H:%M:%SZ) $*"
    echo "$line" >> "$log_file"
    echo "watchdog: $*" >&2
}

heartbeat_mtime() {
    if [ -f "$heartbeat_file" ]; then
        stat -f %m "$heartbeat_file"
    else
        echo 0
    fi
}

# The position of the next mutant in the plan, or -1 when there is no state yet.
next_index() {
    value=""
    if [ -f "$state_file" ]; then
        value=$(sed -n 's/.*"nextIndex":\([0-9]*\).*/\1/p' "$state_file" 2>/dev/null)
    fi

    if [ -n "$value" ]; then
        echo "$value"
    else
        echo -1
    fi
}

rss_mb() {
    rss=$(ps -o rss= -p "$1" 2>/dev/null | tr -d ' ')
    if [ -z "$rss" ]; then
        echo 0
    else
        echo $((rss / 1024))
    fi
}

# Prints the ids of every process descended from the given one, read from the POSIX ps listing.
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

# Kills the Editor and every process it started. The worker runs as the Editor's child, and one left running would go
# on writing mutated sources into the project after the watchdog has restored it and moved on.
kill_editor() {
    # Stopped first, so it starts no new process while its children are listed.
    kill -s STOP "$1" 2>/dev/null
    for child in $(descendants "$1"); do
        kill -s KILL "$child" 2>/dev/null
    done

    kill -s KILL "$1" 2>/dev/null
}

# Unity refuses to open a project that another Editor still holds; a killed Editor may take a moment to release it.
project_locked_error() {
    grep -q -e "another Unity instance is running with this project open" \
        -e "Multiple Unity instances cannot open the same project" "$1" 2>/dev/null
}

# Puts the project's files back when the worker changed any. Fails when they stay changed.
restore_if_needed() {
    if [ ! -f "$manifest_file" ]; then
        return 0
    fi

    if [ ! -f "$worker_command_file" ]; then
        log "manifest without $worker_command_file; cannot restore"
        return 1
    fi

    host=$(sed -n 1p "$worker_command_file")
    dll=$(sed -n 2p "$worker_command_file")
    "$host" "$dll" restore "$manifest_file" >> "$log_file" 2>&1
    restore_code=$?
    if [ "$restore_code" -ne 0 ]; then
        log "restore exited $restore_code"
        return 1
    fi

    log "restored the project's files"
    return 0
}

# Ends with the given code once the project's files are back, or with 7 when they could not be put back.
finish() {
    if ! restore_if_needed; then
        log "the project's files were not restored -> exit 7"
        exit 7
    fi

    log "exit $1"
    exit "$1"
}

stop_unless_progressing() {
    if [ "$no_progress" -ge "$no_progress_limit" ]; then
        log "$no_progress launches in a row made no progress -> give up"
        finish 2
    fi
}

# Continue the attempt numbers of an earlier watchdog on the same output folder, so its Editor logs are kept.
attempt=0
while [ -e "$output/unity-attempt$((attempt + 1)).log" ]; do
    attempt=$((attempt + 1))
done

lock_retried=false
no_progress=0
log "start: stale ${stale}s, grace ${grace}s, memory ${memory_limit_mb} MB, stop after prepare $stop_after_prepare"
while true; do
    attempt=$((attempt + 1))
    attempt_log="$output/unity-attempt$attempt.log"
    before=$(next_index)
    # A heartbeat left by the previous Editor could be newer than this launch by the second and pass for this one's.
    rm -f "$heartbeat_file"
    started_at=$(date +%s)
    "$unity" "$@" -logFile "$attempt_log" &
    pid=$!
    log "attempt $attempt: pid $pid, next mutant at $before"
    seen_heartbeat=false
    reason=exited
    while kill -0 "$pid" 2>/dev/null; do
        sleep 2
        if [ -f "$done_file" ]; then
            # The runner exits by itself right after the marker; a process still there after a minute is stuck.
            waited=0
            while kill -0 "$pid" 2>/dev/null && [ "$waited" -lt 60 ]; do
                sleep 1
                waited=$((waited + 1))
            done

            kill_editor "$pid"
            break
        fi

        now=$(date +%s)
        hb=$(heartbeat_mtime)
        if [ "$hb" -ge "$started_at" ]; then
            seen_heartbeat=true
        fi

        if [ "$seen_heartbeat" = false ] && [ $((now - started_at)) -gt "$grace" ]; then
            reason=startup-timeout
            log "no heartbeat after $((now - started_at))s -> kill $pid"
            kill_editor "$pid"
            break
        fi

        if [ "$seen_heartbeat" = true ] && [ $((now - hb)) -gt "$stale" ]; then
            reason=stale
            log "heartbeat is $((now - hb))s old -> kill $pid"
            kill_editor "$pid"
            break
        fi

        if [ "$seen_heartbeat" = true ]; then
            rss=$(rss_mb "$pid")
            if [ "$rss" -gt "$memory_limit_mb" ]; then
                reason=memory
                log "the Editor uses $rss MB -> kill $pid"
                kill_editor "$pid"
                break
            fi
        fi
    done

    wait "$pid"
    code=$?
    # An Editor that writes its heartbeat and ends within one poll is gone before the loop above has looked.
    if [ "$(heartbeat_mtime)" -ge "$started_at" ]; then
        seen_heartbeat=true
    fi

    after=$(next_index)
    log "attempt $attempt ended: code $code, reason $reason, heartbeat $seen_heartbeat, next mutant at $after"

    if [ -f "$done_file" ]; then
        log "done"
        exit 0
    fi

    # The preparing launch exits with 5 once the mutated sources are in place, before the runner writes a heartbeat.
    if [ "$reason" = exited ] && [ "$code" -eq 5 ] && [ "$seen_heartbeat" = false ]; then
        if [ "$stop_after_prepare" = 1 ]; then
            log "prepared; stopping before the mutants run"
            exit 0
        fi

        if [ "$after" -gt "$before" ]; then no_progress=0; else no_progress=$((no_progress + 1)); fi
        stop_unless_progressing
        lock_retried=false
        continue
    fi

    if [ "$reason" = exited ] && [ "$code" -eq 4 ]; then
        log "the runner stopped with a fatal error"
        finish 4
    fi

    if [ "$seen_heartbeat" = true ]; then
        # The Editor froze, ran out of memory or crashed in the middle of a mutant; the next Editor records it.
        echo "code=$code reason=$reason" > "$last_exit_file"
        if [ "$after" -gt "$before" ]; then no_progress=0; else no_progress=$((no_progress + 1)); fi
        stop_unless_progressing
        lock_retried=false
        continue
    fi

    if [ "$reason" = exited ] && [ "$lock_retried" = false ] && project_locked_error "$attempt_log"; then
        lock_retried=true
        log "the project is still open in another Editor -> wait 5s and launch again"
        sleep 5
        attempt=$((attempt - 1))
        continue
    fi

    # Every launch after the preparing one writes a heartbeat before it runs anything, so none means it never started.
    log "the runner did not start"
    finish 6
done
