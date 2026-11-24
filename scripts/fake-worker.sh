#!/bin/sh
# Stands in for the worker in test-watchdog.sh. A restore records that it ran and deletes the manifest, as the worker
# does; with FAKE_WORKER_RESULT=conflict it ends in a conflict (exit code 5) and changes nothing.
# usage: fake-worker.sh restore <manifest>
set -u

if [ "${FAKE_WORKER_RESULT:-}" = conflict ]; then
    exit 5
fi

echo restored >> "$(dirname "$2")/fake-restored"
rm -f "$2"
exit 0
