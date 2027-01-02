using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using BepInEx.Bootstrap;
using HarmonyLib;
using UnityEngine;

namespace PalisadeFixes;

/// <summary>
/// Both hangars are full: 36 Q-4D armed for aircraft and, with our Mantis plugin, 12 of its small MQ-53L for ground units. Without that there
/// are 48 Q-4D, and without this the mod's own settings fill them.
/// </summary>
internal static class Hangars
{
    private const string Drone = "UCAV1", Kit = "Air patrol", Mantis = "MY_MQ53L";

    /// <summary>Of every four places, the last is the Mantis's.</summary>
    internal const int Every = 4;

    /// <summary>
    /// The mod numbers the four aircraft that it can carry. The Mantis takes the place of the third, the T/A-30, in the same list: nobody flies
    /// this carrier, so nobody can choose that one.
    /// </summary>
    internal const int Place = 2;

    /// <summary>In the mod's hangars a Q-4D has this much of the length, in metres, and stands four abreast. Folded, the Mantis is no larger.</summary>
    private const float Pitch = 10.1f;
    private const int Abreast = 4;

    private static MethodInfo atDrop;
    private static FieldInfo guest, home;
    private static Type escort;

    /// <summary>Its small version came with 1.1.0.</summary>
    internal static bool MantisInstalled => Chainloader.PluginInfos.TryGetValue("tanged123.mantis", out BepInEx.PluginInfo mantis) && mantis.Metadata.Version >= new Version(1, 1, 0);

    internal static void Install(Harmony harmony)
    {
        Mod.Needs(typeof(Ship), typeof(Bay));
        harmony.Patch(Mod.Method("Palisade", "Embark"), prefix: new HarmonyMethod(typeof(Hangars), nameof(BeforeEmbark)));
    }

    /// <summary>On every machine alike, because players' games tell each other the number.</summary>
    internal static void AddMantis(Harmony harmony)
    {
        Mod.Needs(typeof(Ship), typeof(Bay));
        HarmonyMethod Ours(string name) => new HarmonyMethod(typeof(Hangars), name);
        atDrop = Mod.Method("FoldProfile", "AtDrop");
        guest = Mod.Field("Bay", "guest");
        home = Mod.Field("Escort", "home");
        escort = Mod.Type("Escort");
        string[] types = Types;
        if (types.Length != 4 || types[1] != Drone) throw new MissingMemberException("Wing", "Types");
        harmony.Patch(Mod.Method("Berths", "Pitch"), postfix: Ours(nameof(AfterPitch)));
        harmony.Patch(Mod.Method("Berths", "Lanes"), postfix: Ours(nameof(AfterLanes)));
        harmony.Patch(Mod.Method("Bay", "FoldGuest"), postfix: Ours(nameof(AfterFoldGuest)));
        harmony.Patch(Mod.Method("Escort", "Patrol"), prefix: Ours(nameof(BeforePatrol)));
        types[Place] = Mantis;
    }

    private static string[] Types => (string[])Mod.Field("Wing", "Types").GetValue(null);

    private static void AfterPitch(int kind, ref float __result)
    {
        if (kind == Place) __result = Pitch;
    }

    private static void AfterLanes(int kind, ref int __result)
    {
        if (kind == Place) __result = Abreast;
    }

    /// <summary>The mod folds the wings of what it takes aboard by their names, and not the Mantis's. Ours fold as far at the same height.</summary>
    private static void AfterFoldGuest(object __instance)
    {
        if (!(guest.GetValue(__instance) is Aircraft its) || its.disabled || !IsMantis(its)) return;
        if (!(Bay.ShipOf(__instance) is Component ship) || ship == null) return;
        float below = -ship.transform.InverseTransformPoint(its.transform.position).y;
        its.SendMessage("HoldWings", (float)atDrop.Invoke(null, new object[] { below }), SendMessageOptions.DontRequireReceiver);
    }

    /// <summary>In metres from the ship: how far off the Mantises attack what is on the ground or at sea.</summary>
    private const float Reach = 40000f;

    /// <summary>
    /// The mod lets its escort leave formation only for enemy aircraft near the ship. The Mantis is there for the others, so the game's own
    /// pilot flies it while it has such a target and weapons.
    /// </summary>
    /// <param name="__0">The pilot.</param>
    /// <param name="__1">The target that the game has chosen for them.</param>
    private static bool BeforePatrol(Pilot __0, Unit __1, ref bool __result)
    {
        if (__0 == null || !IsMantis(__0.aircraft) || __1 == null || __1.disabled || __1 is Aircraft || __1 is Missile || IsEmptyMantis(__0.aircraft)) return true;
        Component its = __0.aircraft.GetComponent(escort);
        object bay = its == null ? null : home.GetValue(its);
        if (bay == null || !(Bay.ShipOf(bay) is Component ship) || ship == null || FastMath.OutOfRange(ship.transform.position, __1.transform.position, Reach)) return true;
        __result = true;
        return false;
    }

    private static bool IsMantis(Aircraft aircraft) => aircraft != null && aircraft.definition != null && aircraft.definition.jsonKey == Mantis;

    /// <summary>One that has fired everything, which the ship takes back.</summary>
    internal static bool IsEmptyMantis(Aircraft aircraft) => IsMantis(aircraft) && aircraft.weaponManager != null && aircraft.weaponStations.All(station => station.Ammo <= 0);

    private static bool BeforeEmbark(Component __instance)
    {
        try
        {
            string[] types = Types;
            int kind = Array.IndexOf(types, Drone), small = Allowed(Ship.Plane(__instance).NetworkHQ) ? Array.IndexOf(types, Mantis) : -1;
            if (kind < 0 || !Encyclopedia.Lookup.TryGetValue(Drone, out UnitDefinition drone)) throw new KeyNotFoundException(Drone);
            int kit = KitOf((AircraftDefinition)drone);
            foreach (object bay in Ship.Bays(__instance)) Bay.Fill(bay, kind, kit, small, Every);
            return false;
        }
        catch (Exception e)
        {
            Plugin.Log.LogError($"The AC-91's hangars don't get our drones, so the mod's own settings fill them: {e}");
            return true;
        }
    }

    /// <summary>Whether the small Mantis is in the game and the mission lets this side have it. One that may not fly would block the lift.</summary>
    private static bool Allowed(FactionHQ side) =>
        Encyclopedia.Lookup.TryGetValue(Mantis, out UnitDefinition its) && (bool)Mod.Method("Wing", "Permitted").Invoke(null, new object[] { its, side });

    /// <summary>The number of the mod's loadout for air combat, or 0 for the usual one.</summary>
    private static int KitOf(AircraftDefinition drone)
    {
        int count = (int)Mod.Method("Presets", "Count").Invoke(null, new object[] { drone });
        for (int i = 0; i < count; i++)
            if ((string)Mod.Method("Presets", "Name").Invoke(null, new object[] { drone, i }) == Kit) return i;
        return 0;
    }
}
