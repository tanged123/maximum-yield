using System;
using System.Reflection;
using HarmonyLib;

namespace Mantis;

/// <summary>What this plugin asks the RTS mode, if that is installed.</summary>
internal static class OtherMods
{
    private static MethodInfo service, order;

    /// <summary>Looks it up, once all plugins are loaded.</summary>
    internal static void Find()
    {
        Type rts = AccessTools.TypeByName("GroundControlRts.CommanderAirCommandService");
        if (rts == null) return;
        service = AccessTools.PropertyGetter(rts, "Instance") ?? throw new MissingMethodException(rts.Name, "Instance");
        order = AccessTools.DeclaredMethod(rts, "GetMissionMode", new[] { typeof(Aircraft) }) ?? throw new MissingMethodException(rts.Name, "GetMissionMode");
    }

    /// <summary>Whether the RTS mode has given this aircraft an order. Its "Patrol" circles at the height that the commander sets.</summary>
    internal static bool HasRtsOrder(Aircraft aircraft)
    {
        object commander = service?.Invoke(null, null);
        return commander != null && order.Invoke(commander, new object[] { aircraft }) != null;
    }
}
