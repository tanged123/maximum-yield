#!/usr/bin/env bash
# Runs one of the scripts here with the older ones it builds on: ./run.sh skin.py ada01 map
set -euo pipefail
here=$(cd "$(dirname "$0")" && pwd)
export LOOKS_WORK=${LOOKS_WORK:?a work folder outside the repository}
PYTHONPATH="$here:$here/../../bomber-looks/model:$here/../../courier-fixes/model" exec python3 "$here/$1" "${@:2}"
