#!/bin/sh
# Creates a Unity project that holds this package and its sample the way this repository does, for an Editor that cannot
# open this repository's project, such as 2022.3: the package embedded at Packages/src, the sample at
# Assets/UniMutationSample, and the Player settings the extended sample needs. The EditMode tests and the E2E tests
# (with UNIMUTATION_E2E_PROJECT) then run on it as on this repository.
# The manifest asks for the Test Framework version the package asks for, so the oldest supported one is what is tested.
# usage: create-host-project.sh <unity version or binary path> <new project folder>
# UNITY_EXTRA_ARGS holds extra Unity arguments separated by spaces, such as -nographics on a Linux runner.
set -eu
if [ "$#" -ne 2 ]; then
    echo "usage: $0 <unity version or binary path> <new project folder>" >&2
    exit 64
fi
script_dir=$(cd "$(dirname "$0")" && pwd)
repo=$(cd "$script_dir/.." && pwd)
unity=$(sh "$script_dir/unity-path.sh" "$1")
project=$2
if [ -e "$project" ]; then
    echo "create-host-project: $project already exists" >&2
    exit 1
fi

framework=$(sed -n 's/.*"com.unity.test-framework": *"\([^"]*\)".*/\1/p' "$repo/Packages/src/package.json")
if [ -z "$framework" ]; then
    echo "create-host-project: no com.unity.test-framework version in Packages/src/package.json" >&2
    exit 1
fi
# The Player settings carry the define that the extended sample checks for; Unity leaves it out of the assembly's
# defines, so a project without it stops the extended sample's run.
arguments=$(awk '/^  additionalCompilerArguments:/ { found = 1; print; next } found && /^  [^ ]/ { exit } found { print }' \
    "$repo/ProjectSettings/ProjectSettings.asset")
if [ -z "$arguments" ]; then
    echo "create-host-project: no additionalCompilerArguments in ProjectSettings/ProjectSettings.asset" >&2
    exit 1
fi

mkdir -p "$(dirname "$project")"
log="$project.create.log"
if ! "$unity" -batchmode ${UNITY_EXTRA_ARGS:-} -quit -createProject "$project" -logFile "$log"; then
    tail -n 40 "$log" >&2
    echo "create-host-project: Unity could not create the project. See $log" >&2
    exit 1
fi

settings="$project/ProjectSettings/ProjectSettings.asset"
# The new project's file has the empty map on one line; anything else means the format changed and the define would be
# lost without notice.
if ! grep -q '^  additionalCompilerArguments: {}$' "$settings"; then
    echo "create-host-project: $settings has no empty additionalCompilerArguments to replace" >&2
    exit 1
fi
# ENVIRON rather than -v, which would read backslashes in the value as escapes.
ARGUMENTS="$arguments" awk '/^  additionalCompilerArguments: \{\}$/ { print ENVIRON["ARGUMENTS"]; next } { print }' \
    "$settings" > "$settings.tmp"
mv "$settings.tmp" "$settings"

# The manifest is written whole instead of edited: the template's packages differ between Editor versions, and the
# package needs only the Test Framework and the modules it depends on.
rm -f "$project/Packages/packages-lock.json"
cat > "$project/Packages/manifest.json" << EOF
{
  "dependencies": {
    "com.unity.test-framework": "$framework",
    "com.unity.modules.imgui": "1.0.0",
    "com.unity.modules.jsonserialize": "1.0.0"
  },
  "testables": [
    "io.github.hatayama.unimutation"
  ]
}
EOF

cp -R "$repo/Packages/src" "$project/Packages/src"
cp -R "$repo/Assets/UniMutationSample" "$project/Assets/UniMutationSample"
cp "$repo/Assets/UniMutationSample.meta" "$project/Assets/UniMutationSample.meta"
echo "create-host-project: $project (Test Framework $framework)"
