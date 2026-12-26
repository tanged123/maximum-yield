#!/bin/sh
# Usage: check/pictures.sh picture.png picture.jpg ...   Needs dotnet 8, and numpy, Pillow and texture2ddecoder for Python.
set -e
here=$(cd "$(dirname "$0")" && pwd)
out=$(mktemp -d)
trap 'rm -rf "$out"' EXIT
dotnet build -c Release -v quiet -nologo "$here/pictures/Encode.csproj" -o "$out"
python3 "$here/compare_pictures.py" "$out/Encode" "$@"
