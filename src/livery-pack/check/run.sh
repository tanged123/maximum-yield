#!/usr/bin/env bash
# Runs Check.cs on the parts that need neither the game nor Unity: check/run.sh
set -euo pipefail
here=$(cd "$(dirname "$0")" && pwd); work=$(mktemp -d); trap 'rm -rf "$work"' EXIT
mkdir "$work/check"; cp "$here/../"*.cs "$here/../workshop.txt" "$here/../ai-liveries.txt" "$work"; cp "$here/"*.cs* "$work/check"
dotnet run --project "$work/check/check.csproj" -- "$work/workshop.txt" "$(grep -c '^[0-9]' "$work/workshop.txt")" "$work/ai-liveries.txt"
