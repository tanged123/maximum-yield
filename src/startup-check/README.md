# Plugin start-up check (Mono)
Runs every plugin's Awake in BepInEx order without Unity, to find Harmony clashes between mods.
1. `Stub.cs` (Mono.Cecil): copies the game's Managed DLLs with native Unity calls replaced by empty bodies. With `FAKE_COMPONENTS=1`, component lookups are answered by `GameObject.Fake`, which `modpack-balance/check` uses.
2. `Run.cs`: `mono run.exe <fake game root> <stubbed libs> <plugin dir> [<more plugin dirs>]`. Prints OK/FAIL per plugin, then methods several mods transpile (T) or can block (B).
3. `build.sh` / `go.sh` build and run it: base = installed mods, all = installed + new. Only compare the two; a few installed mods always fail here because of the stubs.
`P.cs` + `tool.csproj`: lists every type/member a DLL needs that the game lacks (`tool <search dirs, colon separated> <dlls>`). `scan.py`: lists units in a .nobp (UnityPy).
Paths inside expect ~/a/NuclearOption_Data/Managed, ~/a/BepInEx/core, ~/a/inst, ~/a/new.
