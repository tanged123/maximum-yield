# Eroge Compat

Makes two mods from game version 0.34 run on 0.35: the Eroge J-36 and the Type 004 carrier. Neither mod is included here, and no changed copy
of them.

| Folder | What it is |
| --- | --- |
| `plugin` | A helper that both mods need on 0.35: it stands in for what the game no longer has, and repairs the J-36's cockpit and materials |
| `porter` | Rewrites a mod's own DLL on your PC, so that it calls the helper where the game changed |

```
dotnet build plugin -c Release "-p:LibDir=<folder>"
dotnet run --project porter -- <the mod's DLL> <new DLL> <folder> <ErogeCompat.dll>
```

`<folder>` holds the DLLs from the game's `NuclearOption_Data/Managed`, from `BepInEx/core`, and Blueprinter's.
