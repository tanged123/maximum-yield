#!/usr/bin/env bash
# Usage: check/run.sh <game folder> [work folder]. Needs mono, mcs and dotnet, and Eroge Weapon Pack in the game folder. Changes nothing there.
set -euo pipefail
game=$(realpath "$1"); work=${2:-$(mktemp -d)}
here=$(cd "$(dirname "$0")" && pwd)
mkdir -p "$work/lib"; cd "$work"
cp "$game"/BepInEx/core/*.dll lib/
cp "$game/BepInEx/core/Mono.Cecil.dll" .
mcs -nologo -langversion:latest -nowarn:0168 -r:Mono.Cecil.dll "$here/../../startup-check/Stub.cs" -out:stub.exe
cp "$game/NuclearOption_Data/Managed/netstandard.dll" lib
FAKE_COMPONENTS=1 mono stub.exe "$game/NuclearOption_Data/Managed" lib
dotnet build "$here/.." -c Release "-p:GameDir=$game/" -o "$work/plugin" -v q -nologo -clp:ErrorsOnly
rm -rf "$here/../bin" "$here/../obj"
cp plugin/RapidDragon.dll lib/
mcs -nologo -langversion:latest -r:lib/BepInEx.dll,lib/0Harmony.dll,lib/Assembly-CSharp.dll,lib/Mirage.dll,lib/UniTask.dll,lib/UnityEngine.dll,lib/UnityEngine.CoreModule.dll,lib/RapidDragon.dll,lib/Mono.Cecil.dll \
  -r:lib/netstandard.dll "$here/Check.cs" -out:lib/check.exe
find -L "$game/BepInEx/plugins" -name CargoReticle.dll -exec cp {} lib/ \;
mono lib/check.exe "$(find -L "$game/BepInEx/plugins" -name 'ErogeWeaponPack*.dll' | head -1)" $(find -L "$game/BepInEx/plugins" -name CargoReticle.dll | head -1 | sed 's/.*/lib\/CargoReticle.dll/')
