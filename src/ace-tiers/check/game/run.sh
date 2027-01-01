#!/usr/bin/env bash
# Usage: check/game/run.sh <game folder> [NOAcesHigh.dll] [work folder] [Squadrons folder]. Needs mono, mcs and dotnet.
# Changes nothing in the game folder. The squadrons in this repository have no music files; give a packaged folder to check those too.
set -euo pipefail
game=$(realpath "$1"); work=${3:-$(mktemp -d)}
here=$(cd "$(dirname "$0")" && pwd)
squadrons=$(realpath "${4:-$here/../../squadrons}")
core="$game/BepInEx/core"
aces=$(realpath "${2:-$game/BepInEx/plugins/NOAcesHigh/NOAcesHigh.dll}")
mkdir -p "$work/lib" "$work/game/BepInEx/config"; cd "$work"
cp "$core"/*.dll lib/
mcs -nologo -langversion:latest -nowarn:0168 -r:"$core/Mono.Cecil.dll" "$here/../../../startup-check/Stub.cs" -out:stub.exe
cp "$core/Mono.Cecil.dll" .
FAKE_COMPONENTS=1 mono stub.exe "$game/NuclearOption_Data/Managed" lib
dotnet build "$here/../.." -c Release "-p:GameDir=$game/" -o "$work/plugin" -v q -nologo -clp:ErrorsOnly
rm -rf "$here/../../bin" "$here/../../obj"
cp plugin/AceTiers.dll "$aces" lib/
# For the squadron of motherships. Left out of the check where they aren't installed.
for mod in MercatorStealthPods DroneOrders; do find "$game/BepInEx/plugins" -name "$mod.dll" -exec cp {} lib/ \; ; done
rm -rf squadrons; cp -r "$squadrons" squadrons
mcs -nologo -langversion:latest -r:lib/BepInEx.dll,lib/0Harmony.dll,lib/Assembly-CSharp.dll,lib/Mirage.dll,lib/UnityEngine.dll,lib/UnityEngine.CoreModule.dll,lib/Newtonsoft.Json.dll,lib/AceTiers.dll \
  -r:/usr/lib/mono/4.5/Facades/netstandard.dll "$here/Check.cs" -out:lib/check.exe
mono lib/check.exe ${4:+music}
