#!/bin/sh
# Runs a whole mutation session on the sample in Assets/UniMutationSample with the given Unity version. It checks that
# the project's files come back unchanged, that every outcome matches the sample's expected-outcomes.tsv, and that the
# reports are written. The Unity Editor must not have the project open.
# usage: e2e.sh <unity version> <project path>
set -u

if [ "$#" -ne 2 ]; then
    echo "usage: $0 <unity version> <project path>" >&2
    exit 64
fi

here=$(cd "$(dirname "$0")" && pwd)
version=$1
project=$(cd "$2" && pwd)
unity=$(sh "$here/unity-path.sh" "$version") || exit 1
sample="$project/Assets/UniMutationSample"
out="$project/Library/UniMutation/dev/e2e-$version"
work=$(mktemp -d)
trap 'rm -rf "$work"' EXIT
failures=0

fail() {
    echo "FAIL: $*"
    failures=$((failures + 1))
}

checksums() {
    (cd "$project" && find Assets/UniMutationSample -type f \( -name '*.cs' -o -name '*.asmdef' \) -exec shasum {} + | LC_ALL=C sort -k 2)
}

rm -rf "$out"
checksums > "$work/before"
sh "$project/Packages/src/Tools~/uni-mutation.sh" run --unity "$unity" --project "$project" \
    --target UniMutation.Sample.Target --tests UniMutation.Sample.Tests --output "$out" \
    --guard-seconds 1 --run-seconds 10 --log-limit 1000 --stale-seconds 20
code=$?
if [ "$code" -ne 0 ]; then
    fail "uni-mutation.sh exited $code"
fi

checksums > "$work/after"
if ! diff "$work/before" "$work/after"; then
    fail "the sample's sources were not restored"
fi

switch="$sample/Target/UniMutation.MutantSwitch.g.cs"
if [ -e "$switch" ] || [ -e "$switch.meta" ]; then
    fail "the mutant switch is still in the sample"
fi

for report in mutation-report.json mutation-report.html summary.md outcomes.tsv; do
    if [ ! -f "$out/$report" ]; then
        fail "$out/$report was not written"
    fi
done

tail -n +2 "$sample/expected-outcomes.tsv" | LC_ALL=C sort > "$work/expected"
tail -n +2 "$out/outcomes.tsv" 2>/dev/null | cut -f 2,3,4,5,7,8,9 | LC_ALL=C sort > "$work/actual"
if ! diff "$work/expected" "$work/actual"; then
    fail "the outcomes differ from expected-outcomes.tsv (< expected, > actual)"
fi

sed -n '/^## Tests that detected no mutant/,/^## /p' "$out/summary.md" 2>/dev/null > "$work/undetecting"
for test in ConstLimit_IsFifteen Classify_Sixteen; do
    if ! grep -q "$test" "$work/undetecting"; then
        fail "summary.md does not list $test under the tests that detected no mutant"
    fi
done

if [ "$failures" -ne 0 ]; then
    echo "$failures check(s) failed; the Editor logs are $out/unity-attempt*.log"
    exit 1
fi

echo "e2e passed on Unity $version"
