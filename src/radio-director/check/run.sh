#!/usr/bin/env bash
# Builds the plugin and runs Check.cs against an installed game: check/run.sh <game folder>
set -euo pipefail
game=$(realpath "$1"); here=$(cd "$(dirname "$0")" && pwd); work=$(mktemp -d); trap 'rm -rf "$work"' EXIT
mkdir "$work/lib"
cp "$game"/BepInEx/core/*.dll "$work"
cp "$here/../"*.cs "$here/../"*.csproj "$work"; cp -r "$here/../General" "$work"
dotnet build "$work/RadioDirector.csproj" -c Release -v q --nologo -clp:ErrorsOnly -o "$work/out" "-p:GameDir=$game/"
cp "$work/out/RadioDirector.dll" "$work"
cd "$work"
mcs -langversion:latest -nowarn:0168 -r:Mono.Cecil.dll "$here/../../startup-check/Stub.cs" -out:stub.exe
mono stub.exe "$game/NuclearOption_Data/Managed" lib
mcs -langversion:latest -out:check.exe \
  -r:RadioDirector.dll,BepInEx.dll,0Harmony.dll,lib/UnityEngine.dll,lib/UnityEngine.CoreModule.dll,lib/UnityEngine.AudioModule.dll,lib/Assembly-CSharp.dll,lib/Mirage.dll \
  -r:/usr/lib/mono/4.5/Facades/netstandard.dll "$here/Check.cs"
mcs -langversion:latest -target:library "$here/Overwatch.cs" -out:Overwatch.dll
mkdir packs; for story in "$here"/../../../missions/*/story.json; do
  name=$(basename "$(dirname "$story")"); mkdir "packs/$name"; cp "$story" "packs/$name/script.json"
done
MONO_PATH=lib mono check.exe
