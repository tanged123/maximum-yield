using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;

namespace DroneOrders;

/// <summary>
/// Orders for the drones of an aircraft that can't take them back. The mod asks the bays before it obeys "come home", opens
/// the orders or writes a message, so without bays all of that would do nothing. These drones land at a base instead.
/// </summary>
internal static class Homeless
{
    private const string NoRoom = ", there is no place left aboard";

    private static bool sendingHome;
    private static Action<string> overMap;
    private static int textMark;
    private static Func<int[], string> unpack;

    internal static void Install(Harmony harmony)
    {
        overMap = AccessTools.MethodDelegate<Action<string>>(Mothership.Method("Wheel", "Say"));
        unpack = AccessTools.MethodDelegate<Func<int[], string>>(Mothership.Method("Flight", "Unpack"));
        textMark = (int)Mothership.Field("Flight", "TextMark").GetRawConstantValue();
        HarmonyMethod Ours(string name) => new HarmonyMethod(typeof(Homeless), name);
        harmony.Patch(Mothership.Method("Flight", "Give"), prefix: Ours(nameof(BeforeGive)), finalizer: Ours(nameof(AfterGive)));
        harmony.Patch(Mothership.Method("Deck", "Never"), postfix: Ours(nameof(AfterNever)));
        harmony.Patch(Mothership.Method("Deck", "Offered"), postfix: Ours(nameof(AfterOffered)));
        harmony.Patch(Mothership.Method("Wheel", "Allowed"), postfix: Ours(nameof(AfterAllowed)));
        harmony.Patch(Mothership.Method("Flight", "Report"), postfix: Ours(nameof(AfterReport)));
        harmony.Patch(Mothership.Method("Deck", "Heard"), postfix: Ours(nameof(AfterHeard)));
    }

    private static void BeforeGive(Component __instance, object order) =>
        sendingHome = order.ToString() == nameof(Fleet.Order.Home) && Fleet.Deck(__instance) == null;

    private static void AfterGive() => sendingHome = false;

    /// <summary>"Come home" is an order they can follow, although not to the aircraft that gives it.</summary>
    private static void AfterNever(ref string __result)
    {
        if (sendingHome) __result = null;
    }

    /// <summary>Another class only makes sense for drones that are armed again aboard.</summary>
    private static void AfterOffered(Aircraft mother, ref IEnumerable<string> __result)
    {
        if (Fleet.Deck(mother) == null) __result = Enumerable.Empty<string>();
    }

    private static void AfterAllowed(Aircraft aircraft, ref bool __result)
    {
        if (!__result && Fleet.Flight(aircraft) is Component flight && flight != null) __result = Fleet.Out(flight).Count > 0;
    }

    /// <summary>The mod sends the text to another player's machine itself, and shows it here only if there are bays.</summary>
    private static void AfterReport(Component __instance, string text)
    {
        if (Fleet.Deck(__instance) == null) Show(Fleet.Mother(__instance), text);
    }

    private static void AfterHeard(Unit unit, RearmEventArgs args)
    {
        if (Fleet.Host || args.Stations == null || args.Stations.Length == 0 || args.Stations[0] != textMark) return;
        if (Fleet.Deck(unit) == null) Show(unit as Aircraft, unpack(args.Stations));
    }

    private static void Show(Aircraft carrier, string text)
    {
        if (carrier == null || SceneSingleton<CombatHUD>.i == null || SceneSingleton<CombatHUD>.i.aircraft != carrier) return;
        text = Messages.For(text.Replace(NoRoom, ""));
        if (text == "") return;
        if (SceneSingleton<AircraftActionsReport>.i != null) SceneSingleton<AircraftActionsReport>.i.ReportText(text, 4f);
        overMap(text);
    }
}
