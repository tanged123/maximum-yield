#!/usr/bin/env bash
# Builds the plugin and runs Check.cs against an installed game: check/run.sh <game folder> [<F4PhantomMod.dll> [<folder with Macmillan's DLLs> [<F35A.Vector.dll> [<J-20 DLL> <folder with the plugins inside it>]]]]. Needs mono, mcs and dotnet.
set -euo pipefail
game=$(realpath "$1"); here=$(cd "$(dirname "$0")" && pwd); phantom=${2:+$(realpath "$2")}; macmillan=${3:+$(realpath "$3")}; lightning=${4:+$(realpath "$4")}; j20=${5:+$(realpath "$5")}; inside=${6:+$(realpath "$6")}; looks="$here/../../looks/check"; work=$(mktemp -d); trap 'rm -rf "$work"' EXIT
mkdir "$work/lib" "$work/src"
tar -C "$here/.." --exclude=check --exclude=bin --exclude=obj -cf - . | tar -C "$work/src" -xf -
blueprinter=$(find "$game/BepInEx/plugins" -iname 'Blueprinter*.dll' | head -1)
dotnet build "$work/src/PlaneVariants.csproj" -c Release -v q --nologo -clp:ErrorsOnly -o "$work/out" "-p:GameDir=$game/" "-p:Shared=$here/../../shared/" "-p:Blueprinter=$blueprinter"
cp "$game"/BepInEx/core/*.dll "$work"; cp "$work/out/PlaneVariants.dll" "$work"
cp "$blueprinter" "$work/com.nikkorap.blueprinter.dll" # looked up by its own name, which its file does not have
cd "$work"
mcs -langversion:latest -nowarn:0168 -r:Mono.Cecil.dll "$here/../../startup-check/Stub.cs" -out:stub.exe
mono stub.exe "$game/NuclearOption_Data/Managed" lib
cp "$game"/NuclearOption_Data/Managed/{netstandard,System.IO.Compression,System.IO.Compression.FileSystem}.dll lib
unity=lib/UnityEngine.dll,lib/UnityEngine.CoreModule.dll,lib/UnityEngine.AssetBundleModule.dll,lib/UnityEngine.ImageConversionModule.dll,lib/netstandard.dll
mcs -langversion:latest -t:library -r:$unity "$looks/Engine.cs" -out:Engine.dll
mcs -langversion:latest -r:Mono.Cecil.dll "$looks/Redirect.cs" -out:redirect.exe
mono redirect.exe lib
# Its name lets it into the plugin's internal classes.
mcs -langversion:latest -nowarn:0168 -r:$unity,lib/UnityEngine.AudioModule.dll,lib/Assembly-CSharp.dll,lib/Mirage.dll,BepInEx.dll,0Harmony.dll,Engine.dll,PlaneVariants.dll "$here/Check.cs" -out:check.exe
MONO_PATH=lib:. mono check.exe ${phantom:+"$phantom"} ${macmillan:+"$macmillan"} ${lightning:+"$lightning"} ${j20:+"$j20"} ${inside:+"$inside"}
