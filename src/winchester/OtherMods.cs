using System;
using System.Reflection;
using BepInEx;
using BepInEx.Bootstrap;
using BepInEx.Configuration;
using HarmonyLib;

namespace Winchester;

/// <summary>What this plugin asks other mods. None of them has to be there.</summary>
internal static class OtherMods
{
    private static Func<Aircraft, object> aceFlight;
    private static MethodInfo rtsService, rtsOrder;
    private static ConfigEntry<bool> reloads;

    /// <summary>Looks the other mods up, once all plugins are loaded.</summary>
    internal static void Find()
    {
        Type aces = AccessTools.TypeByName("NOAcesHigh.Encounters"), rts = AccessTools.TypeByName("GroundControlRts.CommanderAirCommandService");
        if (aces != null)
        {
            MethodInfo method = AccessTools.DeclaredMethod(aces, "EncounterOf", new[] { typeof(Aircraft) }) ?? throw new MissingMethodException(aces.Name, "EncounterOf");
            aceFlight = (Func<Aircraft, object>)Delegate.CreateDelegate(typeof(Func<Aircraft, object>), method);
        }
        if (rts != null)
        {
            rtsService = AccessTools.PropertyGetter(rts, "Instance") ?? throw new MissingMethodException(rts.Name, "Instance");
            rtsOrder = AccessTools.DeclaredMethod(rts, "GetMissionMode", new[] { typeof(Aircraft) }) ?? throw new MissingMethodException(rts.Name, "GetMissionMode");
        }
        if (Chainloader.PluginInfos.TryGetValue("AceCombatReloads", out PluginInfo mod) && mod.Instance != null)
            mod.Instance.Config.TryGetEntry("General", "AffectAI", out reloads);
    }

    /// <summary>Aces High sends its own pilots home, with a line on the radio.</summary>
    internal static bool IsAce(Aircraft aircraft) => aceFlight != null && aceFlight(aircraft) != null;

    /// <summary>Whether the computer's empty racks fill up again in flight, a setting of Ace Combat Reloads that is off in this pack.</summary>
    internal static bool ReloadsInFlight => reloads != null && reloads.Value;

    /// <summary>Whether the RTS mode has given this aircraft an order. Then it decides when the aircraft goes home, and rearms the player's.</summary>
    internal static bool HasRtsOrder(Aircraft aircraft)
    {
        object service = rtsService?.Invoke(null, null);
        return service != null && rtsOrder.Invoke(service, new object[] { aircraft }) != null;
    }
}
