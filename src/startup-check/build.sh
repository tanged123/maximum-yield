cd ~/a/run; C=~/a/BepInEx/core; mcs -langversion:latest -r:$C/Mono.Cecil.dll Stub.cs -out:stub.exe | grep error; mono stub.exe ~/a/NuclearOption_Data/Managed lib
mcs -langversion:latest -r:lib/BepInEx.dll,lib/0Harmony.dll,lib/UnityEngine.CoreModule.dll,lib/UnityEngine.dll -r:/usr/lib/mono/4.5/Facades/netstandard.dll Run.cs -out:run.exe 2>&1 | grep error
