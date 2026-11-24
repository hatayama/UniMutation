#!/bin/sh
# Stands in for the Unity Editor in test-watchdog.sh. It reads only -projectPath, to find the session folder, and
# -logFile, to write Unity's project lock message, and acts out the case named by FAKE_UNITY_CASE. It counts its
# launches in the session folder's fake-count file.
set -u

project=""
log_file=""
while [ "$#" -gt 0 ]; do
    case $1 in
        -projectPath) project=$2; shift 2 ;;
        -logFile) log_file=$2; shift 2 ;;
        *) shift ;;
    esac
done

session="$project/Library/UniMutation/session"
mkdir -p "$session"
count=$(cat "$session/fake-count" 2>/dev/null || echo 0)
count=$((count + 1))
echo "$count" > "$session/fake-count"

heartbeat() {
    date > "$session/heartbeat"
}

finish_done() {
    heartbeat
    : > "$session/done"
    exit 0
}

# A process the Editor started, like the worker, which has to stop when the watchdog kills the Editor.
start_child() {
    sleep 600 &
    echo "$!" > "$session/child-pid"
}

lock_message() {
    echo "Aborting batchmode due to fatal error: It looks like another Unity instance is running with this project open." > "$log_file"
}

case ${FAKE_UNITY_CASE:-} in
    done-marker)
        finish_done
        ;;
    prepared)
        if [ "$count" -eq 1 ]; then exit 5; fi
        finish_done
        ;;
    runner-error)
        heartbeat
        exit 4
        ;;
    stale)
        if [ "$count" -eq 1 ]; then heartbeat; start_child; exec sleep 600; fi
        finish_done
        ;;
    memory)
        if [ "$count" -eq 1 ]; then heartbeat; exec perl -e '$x = "a" x (64 * 1024 * 1024); sleep 600'; fi
        finish_done
        ;;
    crash)
        if [ "$count" -eq 1 ]; then heartbeat; exit 139; fi
        finish_done
        ;;
    locked)
        if [ "$count" -eq 1 ]; then lock_message; exit 1; fi
        finish_done
        ;;
    locked-twice)
        lock_message
        exit 1
        ;;
    no-heartbeat)
        exit 1
        ;;
    startup-hang)
        start_child
        exec sleep 600
        ;;
    always-crash)
        heartbeat
        exit 139
        ;;
    progress-crash)
        if [ "$count" -ge 13 ]; then finish_done; fi
        # The same shape SessionStore writes: one line, no space after the colons.
        printf '{"schemaVersion":1,"phase":"Running","nextIndex":%s,"currentId":-2}' "$count" > "$session/state.json"
        heartbeat
        exit 139
        ;;
    restore-conflict)
        heartbeat
        exit 4
        ;;
    *)
        echo "fake-unity: unknown FAKE_UNITY_CASE '${FAKE_UNITY_CASE:-}'" >&2
        exit 70
        ;;
esac
