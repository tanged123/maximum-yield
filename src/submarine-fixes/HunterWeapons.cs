using System;
using System.Reflection;
using HarmonyLib;

namespace SubmarineFixes;

/// <summary>
/// The pack offers its sonobuoys, torpedoes and depth bombs to every aircraft in the unit list, once, when the game has
/// loaded that list. Aircraft that other mods add afterwards, such as the P-5 Mako patrol plane, are left out. Here the pack
/// goes over the list again whenever it has grown. It skips weapons that a station already has.
/// </summary>
internal static class HunterWeapons
{
    internal static Action<Encyclopedia> mount;
    private static Encyclopedia list;
    private static int done;

    /// <summary>Returns what is missing in the pack, or null when everything was found.</summary>
    internal static string Install(Harmony harmony, Assembly mod)
    {
        MethodInfo method = AccessTools.Method(mod.GetType("Akula941.AswWeapons"), "MountOnAircraft", new[] { typeof(Encyclopedia) });
        if (method == null || !method.IsStatic || method.ReturnType != typeof(void)) return "no AswWeapons.MountOnAircraft";
        mount = (Action<Encyclopedia>)Delegate.CreateDelegate(typeof(Action<Encyclopedia>), method);
        harmony.Patch(AccessTools.DeclaredMethod(typeof(Encyclopedia), "AfterLoad", Type.EmptyTypes),
            postfix: new HarmonyMethod(typeof(HunterWeapons), nameof(AfterListLoaded)));
        return null;
    }

    /// <summary>Asking the game for its list before it is ready would load it too early, so wait until it was seen.</summary>
    private static void AfterListLoaded(Encyclopedia __instance) => list = __instance;

    internal static void AddToNewAircraft()
    {
        int count = list?.aircraft?.Count ?? 0;
        if (count == done) return;
        done = count;
        try
        {
            mount(list);
        }
        catch (Exception ex)
        {
            Plugin.Log?.LogWarning($"Could not add anti-submarine weapons to later aircraft: {ex}");
        }
    }
}
