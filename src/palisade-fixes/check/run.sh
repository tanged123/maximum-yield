#!/usr/bin/env bash
# Builds the plugin and runs Check.cs against the game: check/run.sh <game folder> <NOAirborneCarrier.dll> <DroneOrders.dll> [other DLLs, such as the C-75 mod's and NOWT's]
set -euo pipefail
game=$(realpath "$1"); here=$(cd "$(dirname "$0")" && pwd); work=$(mktemp -d); trap 'rm -rf "$work"' EXIT
shift; mkdir "$work/others" "$work/lib"; for other in "$@"; do cp "$other" "$work/others"; done
cp "$game"/BepInEx/core/*.dll "$here/../"*.cs "$here/../"*.csproj "$work"
dotnet build "$work/PalisadeFixes.csproj" -c Release -v q --nologo -clp:ErrorsOnly -o "$work/out" "-p:GameDir=$game/"
cp "$work/out/PalisadeFixes.dll" "$work"
cd "$work"
mcs -langversion:latest -nowarn:0168 -r:Mono.Cecil.dll "$here/../../startup-check/Stub.cs" -out:stub.exe
mono stub.exe "$game/NuclearOption_Data/Managed" lib
mcs -langversion:latest -out:check.exe \
  -r:PalisadeFixes.dll,BepInEx.dll,0Harmony.dll,lib/UnityEngine.dll,lib/UnityEngine.CoreModule.dll,lib/Assembly-CSharp.dll,lib/Mirage.dll \
  -r:/usr/lib/mono/4.5/Facades/netstandard.dll "$here/Check.cs"
MONO_PATH=lib mono check.exe lib others .
