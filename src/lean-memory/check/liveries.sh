#!/usr/bin/env bash
# Tries what frees the liveries seen in the encyclopedia, and the FS-20's paint, on the mods' real code outside the game:
#   check/liveries.sh <game folder> <folder with the DLLs of the Macmillan jets and VortexConventional.dll>
# Unity is the stand-in of src/looks/check. Needs dotnet 8 and mono with mcs and Mono.Cecil.
set -euo pipefail
game=$(realpath "$1"); mods=$(realpath "$2"); here=$(cd "$(dirname "$0")" && pwd); looks=$here/../../looks/check
work=$(mktemp -d); trap 'rm -rf "$work"' EXIT
dotnet build "$here/../LeanMemory.csproj" -c Release -v q --nologo -clp:ErrorsOnly -o "$work/built" "-p:GameDir=$game/"
managed=$game/NuclearOption_Data/Managed
cp "$game"/BepInEx/core/*.dll "$managed"/System.IO.Compression*.dll "$work/built/LeanMemory.dll" "$work"
cd "$work"; mkdir lib
mcs -langversion:latest -nowarn:0168 -r:Mono.Cecil.dll "$here/../../startup-check/Stub.cs" -out:stub.exe
mono stub.exe "$managed" lib
cp "$managed/netstandard.dll" lib
unity=lib/UnityEngine.dll,lib/UnityEngine.CoreModule.dll,lib/UnityEngine.AssetBundleModule.dll,lib/UnityEngine.ImageConversionModule.dll,lib/netstandard.dll
mcs -langversion:latest -t:library -r:$unity "$looks/Engine.cs" -out:Engine.dll
mcs -langversion:latest -r:Mono.Cecil.dll "$looks/Redirect.cs" -out:redirect.exe
mono redirect.exe lib
# Its name lets it into the plugin's internal classes.
mcs -langversion:latest -unsafe -r:$unity,BepInEx.dll,0Harmony.dll,Engine.dll,LeanMemory.dll "$here/Liveries.cs" -out:check.exe
MONO_PATH=lib:. mono check.exe "$mods"
