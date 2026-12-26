// Rewrites the 0.34 game references in Eroge's J-36 and Type 004 DLLs to their 0.35 equivalents.
// usage: porter <original.dll> <output.dll> <folder with game, BepInEx and dependency DLLs> <ErogeCompat.dll>
using Mono.Cecil;
using Mono.Cecil.Cil;

var resolver = new DefaultAssemblyResolver();
resolver.AddSearchDirectory(args[2]);
resolver.AddSearchDirectory(Path.GetDirectoryName(Path.GetFullPath(args[3])));
using var module = ModuleDefinition.ReadModule(args[0], new ReaderParameters { AssemblyResolver = resolver });
using var compat = ModuleDefinition.ReadModule(args[3], new ReaderParameters { AssemblyResolver = resolver });
var legacy = compat.GetType("ErogeCompat.Legacy");
MethodReference Legacy(string name) => module.ImportReference(legacy.Methods.Single(m => m.Name == name));

TypeDefinition Game(string name) => module.AssemblyReferences.Where(a => a.Name == "Assembly-CSharp")
    .Select(a => resolver.Resolve(a)).First().MainModule.GetType(name) ?? throw new Exception("no game type " + name);
MethodReference GameMethod(string type, string name) => module.ImportReference(Game(type).Methods.Single(m => m.Name == name));
FieldReference GameField(string type, string name) => module.ImportReference(Game(type).Fields.Single(f => f.Name == name));

const string WeaponList = "System.Collections.Generic.List`1<WeaponMount>";
const string SelectedMount = "NuclearOption.SavedMission.SavedLoadout/SelectedMount";
int edits = 0;

// ---- 1. Whole-method cases ----

var types = module.GetTypes().ToList();
TypeDefinition? Mod(string name) => types.SingleOrDefault(t => t.Name == name);

// UnitPart.Detach / UnitPart_OnParentDetached are now Break / UnitPart_OnParentDetach; keep the mod's overrides overriding.
if (Mod("DetachableDeckPart") is { } deck)
{
    foreach (var m in deck.Methods)
    {
        if (m.Name == "Detach") { m.Name = "Break"; edits++; }
        if (m.Name == "UnitPart_OnParentDetached") { m.Name = "UnitPart_OnParentDetach"; edits++; }
    }
    // attachInfo?.parentPart cannot be expressed on a struct, so that block becomes one call.
    var destroy = deck.Methods.Single(m => m.Name == "OnDestroy").Body;
    var code = destroy.Instructions;
    int first = code.IndexOf(code.First(i => i.Operand is FieldReference { Name: "attachInfo" })) - 1;
    int last = code.IndexOf(code.First(i => i.Operand is MethodReference { Name: "remove_onParentDetached" }));
    var il = destroy.GetILProcessor();
    var onDetach = deck.Methods.Single(m => m.Name == "UnitPart_OnParentDetach");
    var action = code.Select(i => i.Operand).OfType<MethodReference>()
        .First(m => m.Name == ".ctor" && m.DeclaringType.FullName == "System.Action`1<UnitPart>");
    var start = code[first];
    // Reuse the first instruction, because an earlier branch jumps to it.
    start.OpCode = OpCodes.Ldarg_0; start.Operand = null;
    for (int i = last; i > first; i--) il.RemoveAt(i);
    var at = start;
    foreach (var i in new[]
    {
        il.Create(OpCodes.Ldarg_0), il.Create(OpCodes.Dup), il.Create(OpCodes.Ldvirtftn, onDetach),
        il.Create(OpCodes.Newobj, action), il.Create(OpCodes.Call, Legacy("ForgetParent")),
    }) { il.InsertAfter(at, i); at = i; }
    edits++;
}

// Harmony patches name their arguments after the game's: "WeaponMount weaponMount" is now "Loadout.Mount mount".
if (Mod("J36StockBayLoadouts") is { } bays)
{
    var mountType = module.ImportReference(Game("NuclearOption.SavedMission.Loadout").NestedTypes.Single(t => t.Name == "Mount"));
    foreach (var name in new[] { "SpawnSet", "SpawnOne", "RestoreCarrier" })
    {
        var method = bays.Methods.Single(m => m.Name == name);
        var parameter = method.Parameters.Single(p => p.Name == "weaponMount");
        var il = method.Body.GetILProcessor();
        foreach (var i in method.Body.Instructions.Where(i => Loads(i, method) == parameter).ToList())
        {
            il.InsertAfter(i, il.Create(OpCodes.Call, Legacy("WeaponOf")));
            edits++;
        }
        parameter.Name = "mount";
        parameter.ParameterType = mountType;
    }
    var add = bays.Methods.Single(m => m.Name == "ResolveSavedLoadout").Body.Instructions
        .Single(i => i.Operand is MethodReference { Name: "Add" } m && m.DeclaringType.FullName == WeaponList);
    add.OpCode = OpCodes.Call; add.Operand = Legacy("AddWeapon"); edits++;
}

foreach (var name in new[] { "DeckFitting", "Ly1DeckMount" })
    if (Mod(name) is { } fitting)
    {
        fitting.Methods.Single(m => m.Name == "Start").Body.Instructions
            .Single(i => i.Operand is GenericInstanceMethod { Name: "Field" }).Operand = Legacy("AttachInfoOrNull");
        edits++;
    }

if (Mod("GameplayFracture") is { } fracture)
{
    fracture.Methods.Single(m => m.Name == "Install").Body.Instructions.Single(i => i.Operand is "Detach").Operand = "Break";
    edits++;
}

// ---- 2. One-to-one replacements everywhere ----

foreach (var method in types.SelectMany(t => t.Methods).Where(m => m.HasBody))
{
    foreach (var local in method.Body.Variables) UseSavedMount(local.VariableType);
    foreach (var i in method.Body.Instructions)
    {
        if (i.Operand is FieldReference field)
        {
            switch (field.DeclaringType.FullName + "." + field.Name)
            {
                case "NuclearOption.SavedMission.Loadout.weapons":
                    Call(i, method.Name == "ResolveSavedLoadout" ? GameMethod("NuclearOption.SavedMission.Loadout", "get_mounts") : Legacy("Weapons"));
                    break;
                case "NuclearOption.SavedMission.SavedLoadout.Selected":
                    i.Operand = GameField("NuclearOption.SavedMission.SavedLoadout", "Selected"); edits++;
                    break;
                case SelectedMount + ".Key":
                    Call(i, Legacy("KeyOf"));
                    break;
            }
        }
        else if (i.Operand is MethodReference called)
        {
            string type = called.DeclaringType.FullName;
            if (type == $"System.Collections.Generic.List`1<{SelectedMount}>")
            {
                UseSavedMount(called.DeclaringType);
                continue;
            }
            switch (type + "." + called.Name)
            {
                case "UnitPart.Detach": Swap(i, GameMethod("UnitPart", "Break")); break;
                case "UnitPart.UnitPart_OnParentDetached": Swap(i, GameMethod("UnitPart", "UnitPart_OnParentDetach")); break;
                case "UnitPart.add_onParentDetached":
                case "UnitPart.add_onPartDetached": Swap(i, GameMethod("UnitPart", "add_OnDetach")); break;
                case "UnitPart.remove_onParentDetached": Swap(i, GameMethod("UnitPart", "remove_OnDetach")); break;
                case "Unit.get_NetworkunitName": i.OpCode = OpCodes.Ldfld; i.Operand = GameField("Unit", "unitName"); edits++; break;
                case "Unit.set_NetworkunitName": i.OpCode = OpCodes.Stfld; i.Operand = GameField("Unit", "unitName"); edits++; break;
                case "Unit.get_NetworkstartPosition": Call(i, Legacy("StartPosition")); break;
                case "Unit.get_NetworkstartRotation": Call(i, Legacy("StartRotation")); break;
                case "Hangar.TrySpawnAircraft": Call(i, Legacy("TrySpawnAircraft")); break;
                case "Hardpoint.GetMount": Call(i, Legacy("MountOn")); break;
                case "NuclearOption.UIStyleSystem.ThemeManager.add_ThemeGroupChanged": Call(i, Legacy("OnThemeChanged")); break;
            }
        }
    }
}

module.Write(args[1]);
Console.WriteLine($"{Path.GetFileName(args[1])}: {edits} references rewritten");

// List<SelectedMount> is now List<SavedMount>.
void UseSavedMount(TypeReference type)
{
    if (type is not GenericInstanceType list || list.GenericArguments[0].FullName != SelectedMount) return;
    list.GenericArguments[0] = module.ImportReference(Game("NuclearOption.SavedMission.SavedMount"));
    edits++;
}
void Call(Instruction i, MethodReference to) { i.OpCode = OpCodes.Call; i.Operand = to; edits++; }
void Swap(Instruction i, MethodReference to) { i.Operand = to; edits++; }

static ParameterDefinition? Loads(Instruction i, MethodDefinition m) => i.OpCode.Code switch
{
    Code.Ldarg_0 => m.Parameters[0],
    Code.Ldarg_1 => m.Parameters[1],
    Code.Ldarg_2 => m.Parameters[2],
    Code.Ldarg_3 => m.Parameters[3],
    Code.Ldarg or Code.Ldarg_S => (ParameterDefinition)i.Operand,
    _ => null,
};
