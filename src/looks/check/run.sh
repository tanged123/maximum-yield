#!/usr/bin/env bash
# Builds the plugin and tries it on the mods' real code, outside the game:
#   check/run.sh <game folder> <folder with the mods' DLLs> <data folder> [<folder with other plugins>]
# 1. Core.cs: the rules that hold for every look.
# 2. Scenes.cs and Acts.cs: every aircraft, weapon and ship once with our looks and once without. Nothing may go wrong, and our looks must show.
#    With other plugins, such as an earlier version of this one, it also compares both: what they leave behind must be the same.
# 3. The same with damaged and missing files: those looks must stay the mods' own, and the others must not notice.
# What the scenes wrote down stays in $WORK, if that is set. SCENES picks some of them.
set -euo pipefail
game=$(realpath "$1"); mods=$(realpath "$2"); data=$(realpath "$3"); other=${4:+$(realpath "$4")}; here=$(cd "$(dirname "$0")" && pwd)
if [ -n "${WORK:-}" ]; then mkdir -p "$WORK"; work=$(realpath "$WORK"); else work=$(mktemp -d); trap 'rm -rf "$work"' EXIT; fi
all="b52 centurion praetor trident yulong lancer adler scarface revenant poeing eroge models undertow primrose frogfoot drone varun phantom variants repainted"
scenes=${SCENES:-$all}
failed=0

mkdir -p "$work/src" "$work/out" "$work/none" "$work/looks/Looks"
tar -C "$here/.." --exclude=check --exclude=data --exclude=model --exclude=bin --exclude=obj -cf - . | tar -C "$work/src" -xf -
dotnet build "$work/src/Looks.csproj" -c Release -v q --nologo -clp:ErrorsOnly -o "$work/built" "-p:GameDir=$game/" "-p:Shared=$here/../../shared/"
cp "$work/built/Looks.dll" "$work/looks/Looks/"
ln -sfn "$data" "$work/looks/Looks/data"
cp "$game"/BepInEx/core/*.dll "$work"
cp "$(find "$game/BepInEx/plugins" -iname 'Blueprinter*.dll' | head -1)" "$work/com.nikkorap.blueprinter.dll"
cd "$work"
rm -rf lib; mkdir lib
mcs -langversion:latest -nowarn:0168 -r:Mono.Cecil.dll "$here/../../startup-check/Stub.cs" -out:stub.exe
mono stub.exe "$game/NuclearOption_Data/Managed" lib
cp "$game/NuclearOption_Data/Managed/netstandard.dll" lib
unity=lib/UnityEngine.dll,lib/UnityEngine.CoreModule.dll,lib/UnityEngine.AssetBundleModule.dll,lib/UnityEngine.ImageConversionModule.dll,lib/netstandard.dll
mcs -langversion:latest -t:library -r:$unity "$here/Engine.cs" -out:Engine.dll
mcs -langversion:latest -r:Mono.Cecil.dll "$here/Redirect.cs" -out:redirect.exe
mono redirect.exe lib
# Its name lets it into the plugin's internal classes.
mcs -langversion:latest -nowarn:0168 -r:$unity,lib/Assembly-CSharp.dll,lib/Mirage.dll,BepInEx.dll,0Harmony.dll,Engine.dll,com.nikkorap.blueprinter.dll,looks/Looks/Looks.dll \
  "$here/Scenes.cs" "$here/Acts.cs" "$here/Core.cs" -out:check.exe

export mods
play() { MONO_PATH=lib:. timeout 100 mono check.exe "$2" "$mods" looks/Looks/Looks.dll "$1" > "out/$1.$3" 2> "out/$1.$3.log" || echo "FAIL  $1 with $3 stopped" | tee -a out/stopped; }
export -f play
rm -f out/stopped
MONO_PATH=lib:. mono check.exe none "$mods" looks/Looks/Looks.dll core 2> /dev/null || failed=1

# One look of each kind gets a file that is cut off or missing.
rm -rf damaged; mkdir -p damaged/Looks; cp looks/Looks/Looks.dll damaged/Looks
# Folders of our own with links in them, so that spoiling a file can never reach the real one.
(cd "$data"; find -L . -type d) | while read -r one; do mkdir -p "damaged/Looks/data/$one"; done
(cd "$data"; find -L . -type f) | while read -r one; do ln -s "$data/$one" "damaged/Looks/data/$one"; done
spoil() { local whole="$data/$1"; rm "damaged/Looks/data/$1"; head -c "$2" "$whole" > "damaged/Looks/data/$1"; }
spoil j36/relief.bin 200000; spoil b52j/shapes.bin 9000; spoil centurion/centurion_shapes.bin 800; spoil b1b/b1b_shapes.bin 20000; spoil models/mig29.looks 50000; spoil eroge-weapons/agm158.bin 9000
spoil p220/shapes.bin 100000; spoil su25/hull.bin 100000; spoil fq20an/nose.bin 100000; spoil varun/navy.bin 100000; spoil varun/shapes.looks 100000; spoil p220m/p220m.bin 9000; spoil b1r/b1r.bin 3000; spoil su57m/moving.bin 1500; spoil su34mp/grey.bin 100000; spoil ac48/night.bin 100000; spoil f35b/f35b.bin 5000; spoil j20s/hull.bin 100000
rm damaged/Looks/data/adler/adler_gloss.bin
rm -r damaged/Looks/data/kr44

{
  for scene in $scenes; do
    echo "$scene none none"; echo "$scene looks ours"; echo "$scene damaged damaged"
    if [ -n "$other" ]; then echo "$scene $other other"; fi
  done
} | xargs -P "$(nproc)" -L 1 bash -c 'play $0 $1 $2'
[ ! -f out/stopped ] || failed=1

# What a plugin makes is named after it, so these names don't count.
names='s/(P220|Su-25) Fixes /OURS /g; s/Looks (P220|Su-25) /OURS /g; s/(Bomber|Model|B-?52J?|KR-44|J-36|Macmillan|Poeing|Undertow|Eroge Weapon) ?(Looks|Models) /OURS /g; s/Looks (B-52J|Poeing|Undertow) /OURS /g; s/ \((Bomber |Model |B-52 )?Looks\)/ (OURS)/g; s/Looks //g; s/KR-44 (original|relief|gloss|breakwater|nocturne)_/OURS \1_/g; s/^LOG Warning (Models of )?[^:]*: /LOG Warning /'
plain() { sed -E "$names" "out/$1"; }
# Without what the log says, which spans several lines after an error.
seen() { plain "$1" | grep -vE '^(LOG|  at | *---|File name|$)' || true; }
apart() { diff "$@" | grep -c '^[<>]' || true; }
that() { if [ "$1" = 1 ]; then echo "ok    $2"; else echo "FAIL  $2"; failed=1; fi; }
for scene in $scenes; do
  wrong=$(grep -cE '^(THROWN|BLUEPRINTER|STILL)|DESTROYED' "out/$scene.ours" || true)
  ours=$(apart <(seen $scene.none) <(seen $scene.ours))
  that $(( wrong == 0 && ours > 0 )) "$scene: $(wc -l < "out/$scene.ours") lines, our looks change $ours of them, $wrong go wrong"
  if [ -n "$other" ]; then
    lines=$(apart <(plain $scene.other) <(plain $scene.ours))
    that $(( lines == 0 )) "$scene: $lines lines differ from the other plugins"
  fi
  case $scene in
    yulong|adler|revenant) lines=$(apart <(seen $scene.none) <(seen $scene.damaged)); that $(( lines == 0 )) "$scene: with a damaged file the mod's own look stays ($lines lines differ)";;
    praetor|trident|scarface|undertow|poeing|phantom) lines=$(apart <(seen $scene.ours) <(seen $scene.damaged)); that $(( lines == 0 )) "$scene: damaged files of other looks don't matter ($lines lines differ)";;
    *) warned=$(grep -cE '^LOG Warning .*(is damaged|is cut off)' "out/$scene.damaged" || true); that $(( warned > 0 )) "$scene: a damaged file is reported";;
  esac
  wrong=$(grep -cE '^(THROWN|BLUEPRINTER|STILL)' "out/$scene.damaged" || true)
  that $(( wrong == 0 )) "$scene: and nothing else stops"
done
[ $failed = 0 ] && echo "All checks passed" || echo "Some checks FAILED"
exit $failed
