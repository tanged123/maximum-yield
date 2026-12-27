using System;
using System.Reflection;
using BepInEx;
using BepInEx.Logging;
using HarmonyLib;
using NuclearOption.Networking;

namespace Ka50Fixes;

/// <summary>
/// Makes the Ka-50 (local.blackshark.ka50) follow the same rules as the pack's other helicopters, without touching its
/// file. The mod gives every airbase that is looked at 12 of them, whatever the mission says, and offers them wherever any
/// aircraft can take off vertically. Here it stands in the hangars of the game's own attack helicopter instead, and its
/// stock comes from the mission and Equalizer. <see cref="HangarStance"/> keeps it from falling through the floor in the
/// hangar view, <see cref="RotorSounds"/> gives it a helicopter's sound, and <see cref="Pictures"/> and
/// <see cref="Meshes"/> make its textures and models smaller.
/// </summary>
[BepInPlugin("tanged123.ka50fixes", "Ka-50 Fixes", "1.5.0")]
[BepInDependency(ModGuid, BepInDependency.DependencyFlags.SoftDependency)]
public sealed class Plugin : BaseUnityPlugin
{
    private const string ModGuid = "local.blackshark.ka50";

    /// <summary>The SAH-46 Chicane. Its hangars are the Ka-50's too.</summary>
    private const string AttackHelicopter = "AttackHelo1";

    private static readonly AccessTools.FieldRef<Hangar, AircraftDefinition[]> Roster =
        AccessTools.FieldRefAccess<Hangar, AircraftDefinition[]>("availableAircraft");

    private static Func<AircraftDefinition> ka50;
    private static ManualLogSource log;

    private void Awake()
    {
        log = Logger;
        Assembly mod = Array.Find(AppDomain.CurrentDomain.GetAssemblies(), assembly => assembly.GetName().Name == "Ka50");
        if (mod == null)
        {
            Logger.LogInfo("The Ka-50 is not installed; nothing to do");
            return;
        }
        var harmony = new Harmony(Info.Metadata.GUID);
        string problem = Install(harmony, mod);
        if (problem == null) Logger.LogInfo("Ready");
        else Logger.LogWarning($"This version of the Ka-50 is different ({problem}), so it keeps its own rules");

        problem = HangarStance.Install(harmony, mod);
        if (problem != null) Logger.LogWarning($"This version of the Ka-50 is different ({problem}), so it may sink into the ground in the hangar view");

        if (Config.Bind("Sound", "Borrowed Rotor Sounds", true,
                "Plays the rotor and turbine sounds of the UH-90 Ibis, which has two rotors on one mast too, in place of the mod's own "
                + "quiet ones. Takes effect after a restart.").Value)
        {
            problem = RotorSounds.Install(harmony, mod, Logger);
            if (problem != null) Logger.LogWarning($"This version of the Ka-50 is different ({problem}), so it keeps its own, quieter rotor sounds");
        }

        if (Config.Bind("Memory", "Smaller Models", true,
                "Leaves out what the Ka-50's models carry but nothing uses. They look the same. Takes effect after a restart.").Value)
        {
            problem = Meshes.Install(harmony, mod);
            if (problem != null) Logger.LogWarning($"This version of the Ka-50 is different ({problem}), so its models keep their size");
        }

        if (!Config.Bind("Memory", "Smaller Textures", true,
                "Loads the Ka-50's textures at no more than 2048 x 2048 pixels, and its weapons and pilot at 1024 x 1024. The "
                + "cockpit's instruments keep their size. They take about a fifth of the memory. Takes effect after a restart.").Value) return;
        problem = Pictures.Install(harmony, mod, Logger);
        if (problem != null) Logger.LogWarning($"This version of the Ka-50 is different ({problem}), so its textures keep their size");
    }

    /// <summary>Returns what is missing in the mod, or null when everything was changed. It changes all or nothing.</summary>
    internal static string Install(Harmony harmony, Assembly mod)
    {
        FieldInfo definition = DefinitionOf(mod);
        MethodInfo stock = PatchOf(mod, "AirbaseAvailablePatch", "Postfix"), hangar = PatchOf(mod, "HangarCanSpawnPatch", "Prefix");
        if (definition == null) return "no aircraft definition";
        if (stock == null) return "no AirbaseAvailablePatch";
        if (hangar == null) return "no HangarCanSpawnPatch";

        ka50 = () => (AircraftDefinition)definition.GetValue(null);
        harmony.Unpatch(AccessTools.DeclaredMethod(typeof(Airbase), nameof(Airbase.GetAvailableAircraft)), stock);
        harmony.Unpatch(AccessTools.DeclaredMethod(typeof(Hangar), nameof(Hangar.CanSpawnAircraft)), hangar);
        harmony.Patch(AccessTools.DeclaredMethod(typeof(Hangar), "Awake"),
            postfix: new HarmonyMethod(typeof(Plugin), nameof(AfterHangarAwake)));
        harmony.Patch(AccessTools.DeclaredMethod(typeof(Airbase), nameof(Airbase.TrySpawnAircraft)),
            prefix: new HarmonyMethod(typeof(Plugin), nameof(BeforeTrySpawnAircraft)));
        return null;
    }

    /// <summary>The field that holds the mod's aircraft once it is built, or null.</summary>
    internal static FieldInfo DefinitionOf(Assembly mod)
    {
        FieldInfo field = mod.GetType("BlackShark.Plugin")?.GetField("Def",
            BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
        return field?.FieldType == typeof(AircraftDefinition) ? field : null;
    }

    private static MethodInfo PatchOf(Assembly mod, string type, string method)
    {
        Type patch = mod.GetType("BlackShark." + type);
        return patch == null ? null : AccessTools.DeclaredMethod(patch, method);
    }

    /// <summary>The list is a hangar's own, so this lasts as long as the hangar does.</summary>
    private static void AfterHangarAwake(Hangar __instance)
    {
        AircraftDefinition aircraft = ka50();
        AircraftDefinition[] roster = Roster(__instance);
        if (aircraft is null || roster == null || Array.IndexOf(roster, aircraft) >= 0) return;
        if (!Array.Exists(roster, other => other is not null && other.jsonKey == AttackHelicopter)) return;
        Array.Resize(ref roster, roster.Length + 1);
        roster[roster.Length - 1] = aircraft;
        Roster(__instance) = roster;
    }

    /// <summary>
    /// The mod flies the Ka-50 with its own physics and gives it no autopilot, so a computer pilot fails on every frame.
    /// Refusing the launch lets the game go on to the next aircraft in stock.
    /// </summary>
    private static bool BeforeTrySpawnAircraft(Player player, AircraftDefinition definition, ref Airbase.TrySpawnResult __result)
    {
        if (player is not null || definition is null || !ReferenceEquals(definition, ka50())) return true;
        __result = default;
        if (!refused) log?.LogInfo("Kept the computer from launching a Ka-50: it can only be flown by a player");
        refused = true;
        return false;
    }

    private static bool refused;
}
