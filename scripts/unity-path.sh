#!/bin/sh
# Prints the path of a Unity Editor binary. Given a version, it looks where Unity Hub installs that version on this OS;
# given the path of an existing Unity binary, it prints that path unchanged, so CI can pass the one it installed.
# usage: unity-path.sh <unity version or binary path>
set -eu
if [ "$#" -ne 1 ]; then
    echo "usage: $0 <unity version or binary path>" >&2
    exit 64
fi
# -f rather than -x: Git Bash on Windows does not report the executable bit of an .exe reliably.
if [ -f "$1" ]; then
    echo "$1"
    exit 0
fi
case $(uname -s) in
    Darwin) unity="/Applications/Unity/Hub/Editor/$1/Unity.app/Contents/MacOS/Unity" ;;
    Linux) unity="$HOME/Unity/Hub/Editor/$1/Editor/Unity" ;;
    MINGW* | MSYS* | CYGWIN*) unity="/c/Program Files/Unity/Hub/Editor/$1/Editor/Unity.exe" ;;
    *)
        echo "unsupported OS: $(uname -s)" >&2
        exit 1
        ;;
esac
if [ ! -f "$unity" ]; then
    echo "Unity $1 is not installed: $unity" >&2
    exit 1
fi
echo "$unity"
