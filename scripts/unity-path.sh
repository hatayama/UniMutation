#!/bin/sh
# Prints the path of the Unity Editor binary installed by Unity Hub for the given version.
# usage: unity-path.sh <version>
set -eu
if [ "$#" -ne 1 ]; then
    echo "usage: $0 <version>" >&2
    exit 64
fi
unity="/Applications/Unity/Hub/Editor/$1/Unity.app/Contents/MacOS/Unity"
if [ ! -x "$unity" ]; then
    echo "Unity $1 is not installed: $unity" >&2
    exit 1
fi
echo "$unity"
