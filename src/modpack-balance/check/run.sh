#!/usr/bin/env bash
# Usage: check/run.sh <game folder> [work folder]. Needs mono, mcs and dotnet. Changes nothing in the game folder.
set -euo pipefail
game=$(realpath "$1"); work=${2:-$(mktemp -d)}
here=$(cd "$(dirname "$0")" && pwd)
core="$game/BepInEx/core"
mkdir -p "$work/lib" "$work/game/BepInEx/config"; cd "$work"
cp "$core"/*.dll lib/
mcs -nologo -langversion:latest -nowarn:0168 -r:"$core/Mono.Cecil.dll" "$here/../../startup-check/Stub.cs" -out:stub.exe
cp "$core/Mono.Cecil.dll" .
cp "$game/NuclearOption_Data/Managed/netstandard.dll" lib
FAKE_COMPONENTS=1 mono stub.exe "$game/NuclearOption_Data/Managed" lib
dotnet build "$here/.." -c Release "-p:GameDir=$game/" -o "$work/plugin" -v q -nologo -clp:ErrorsOnly
rm -rf "$here/../bin" "$here/../obj"
cp plugin/ModpackBalance.dll lib/
mcs -nologo -langversion:latest -r:lib/BepInEx.dll,lib/0Harmony.dll,lib/Assembly-CSharp.dll,lib/Mirage.dll,lib/UnityEngine.dll,lib/UnityEngine.CoreModule.dll,lib/ModpackBalance.dll \
  -r:lib/netstandard.dll "$here/Check.cs" -out:lib/check.exe
mods=()
while IFS= read -r -d '' dll; do mods+=("$dll"); done < <(find -L "$game/BepInEx/plugins" \( -name 'F35A.Vector.dll' -o -name 'ErogeWeaponPack*.dll' -o -name 'C31.HeavyTransport.dll' -o -name 'F4PhantomMod.dll' -o -name 'VortexConventional.dll' -o -name 'J16_Compat035.dll' -o -name 'KF21_Compat035.dll' -o -name 'Centurion.dll' -o -name 'Eroge_J35_Lansha_*.dll' \) -print0)
mono lib/check.exe "${RACKS:-1500}" "${mods[@]}"
