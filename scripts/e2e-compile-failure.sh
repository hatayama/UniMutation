#!/bin/sh
# Prepares a mutation run on the sample, adds a file that does not compile, and resumes: the Editor cannot compile the
# project, so the runner never starts and the shell has to restore the sample's files by itself. The Unity Editor must
# not have the project open.
# usage: e2e-compile-failure.sh <unity version> <project path>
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
breaker="$sample/Target/E2EBreak.cs"
out="$project/Library/UniMutation/dev/e2e-compile-failure-$version"
work=$(mktemp -d)
failures=0

# A failed check must not leave the sample mutated or broken for whatever runs next. By the time a check fails, the
# session has usually moved into the output folder, so the copy taken at the start is what puts the sample back.
cleanup() {
    rm -f "$breaker" "$breaker.meta"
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

rm -rf "$out"
checksums > "$work/before"
cp -R "$sample" "$work/sample"
sh "$entry" run --unity "$unity" --project "$project" \
    --target UniMutation.Sample.Target --tests UniMutation.Sample.Tests --output "$out" \
    --guard-seconds 1 --run-seconds 10 --log-limit 1000 --stale-seconds 20 --prepare-only
code=$?
if [ "$code" -ne 0 ]; then
    fail "the preparing run exited $code"
fi

# Without mutated sources and a manifest, the restore checks below would pass with nothing to restore.
checksums > "$work/prepared"
if diff -q "$work/before" "$work/prepared" > /dev/null; then
    fail "the sample was not mutated after the preparing run"
fi

if [ ! -f "$session/manifest.json" ]; then
    fail "the preparing run left no manifest in $session"
fi

echo "#error unimutation e2e compile failure" > "$breaker"
sh "$entry" resume --unity "$unity" --project "$project" --stale-seconds 20
code=$?
case $code in
    6) echo "resume exited 6: the Editor stopped on the compile error before the runner started" ;;
    4) echo "resume exited 4: the Editor ran the runner on the old assemblies, which had no mutant switch" ;;
    *) fail "resume exited $code, expected 6 (or 4)" ;;
esac

rm -f "$breaker" "$breaker.meta"
checksums > "$work/after"
if ! diff "$work/before" "$work/after"; then
    fail "the sample's sources were not restored"
fi

switch="$sample/Target/UniMutation.MutantSwitch.g.cs"
if [ -e "$switch" ] || [ -e "$switch.meta" ]; then
    fail "the mutant switch is still in the sample"
fi

if [ -e "$session" ]; then
    fail "$session is still there; the session should have moved into the output folder"
fi

if [ "$failures" -ne 0 ]; then
    echo "$failures check(s) failed; the Editor logs are $out/unity-attempt*.log"
    exit 1
fi

echo "e2e-compile-failure passed on Unity $version"
