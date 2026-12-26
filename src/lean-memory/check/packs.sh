#!/bin/sh
# Usage: check/packs.sh folder-with-lz4-bundles   Needs dotnet 8, and UnityPy for Python.
set -e
here=$(cd "$(dirname "$0")" && pwd)
out=$(mktemp -d)
trap 'rm -rf "$out"' EXIT
mkdir "$out/program" "$out/marked"
dotnet build -c Release -v quiet -nologo "$here/packs/Packs.csproj" -o "$out/program"
"$out/program/Packs" "$1" "$out/marked"
python3 "$here/compare_packs.py" "$1" "$out/marked"
