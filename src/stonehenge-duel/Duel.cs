using System;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using UnityEngine;

namespace StonehengeDuel;

/// <summary>Puts <see cref="Rules"/> on the mod's gun controller, on the computer that runs the mission.</summary>
internal static class Duel
{
    /// <summary>A mission opts in by ending the gun's unique name with this.</summary>
    internal const string Mark = "(duel)";

    private const string GunKey = "Gunmaggedon_R230N_Stonehenge", FireControlKey = "Gunmaggedon_Stonehenge_JammingFacility";

    private sealed class State
    {
        internal bool Marked, Aiming, Committed;
        internal float RestUntil = float.NegativeInfinity, WarnedAt = float.NegativeInfinity;
    }

    private static readonly ConditionalWeakTable<object, State> states = new ConditionalWeakTable<object, State>();
    private static FieldInfo capacitor;
    private static ConstructorInfo newCapacitor;

    /// <summary>Returns what is missing, or null if everything is in place.</summary>
    internal static string Install(Harmony harmony, Type controller)
    {
        foreach (string field in new[] { "owner", "target", "committed", "trackingStarted", "capacitor" })
            if (AccessTools.Field(controller, field) == null) return "no " + field;
        capacitor = AccessTools.Field(controller, "capacitor");
        newCapacitor = AccessTools.Constructor(capacitor.FieldType, new[] { typeof(int), typeof(double), typeof(double) });
        if (newCapacitor == null) return "no capacitor settings";
        MethodInfo eligible = AccessTools.Method(controller, "Eligible"), update = AccessTools.Method(controller, "FixedUpdate"),
            fired = AccessTools.Method(controller, "ShotFired");
        if (eligible == null || update == null || fired == null) return "no gun control";
        // Last, because the mod's own later part adds ships to the targets.
        harmony.Patch(eligible, postfix: new HarmonyMethod(typeof(Duel), nameof(Restrict)) { priority = Priority.Last });
        harmony.Patch(update, postfix: new HarmonyMethod(typeof(Duel), nameof(Announce)));
        harmony.Patch(fired, postfix: new HarmonyMethod(typeof(Duel), nameof(Rest)));
        return null;
    }

    internal static bool IsMarked(string key, string name) => key == GunKey && name != null && name.EndsWith(Mark, StringComparison.Ordinal);

    private static State Of(object gun, Unit owner)
    {
        if (states.TryGetValue(gun, out State state)) return state;
        // A unit gets its name right after it was created, so wait for one before deciding.
        if (owner == null || owner.definition == null || string.IsNullOrEmpty(owner.UniqueName)) return null;
        state = new State { Marked = IsMarked(owner.definition.jsonKey, owner.UniqueName) };
        states.Add(gun, state);
        if (!state.Marked) return state;
        capacitor.SetValue(gun, newCapacitor.Invoke(new object[] { 1, Rules.Charge, 20.0 }));
        Plugin.Log?.LogInfo($"{owner.UniqueName} plays by the duel's rules");
        return state;
    }

    /// <summary>Once the aim is fixed the shot goes off, so diving below the safe height then no longer stops it.</summary>
    private static void Restrict(object __instance, Unit __0, Unit ___owner, bool ___committed, ref bool __result)
    {
        if (!__result || ___committed) return;
        State state = Of(__instance, ___owner);
        if (state == null || !state.Marked) return;
        __result = __0 is Aircraft aircraft && Rules.MayAim(aircraft.Player != null,
            aircraft.transform.position.y - Datum.LocalSeaY, BaseDistance(aircraft), Time.time, state.RestUntil);
    }

    private static float BaseDistance(Unit aircraft)
    {
        float nearest = float.PositiveInfinity;
        foreach (Airbase airbase in aircraft.NetworkHQ.GetAirbases())
        {
            Transform middle = airbase.center != null ? airbase.center : airbase.transform;
            nearest = Mathf.Min(nearest, Vector3.Distance(middle.position, aircraft.transform.position));
        }
        return nearest;
    }

    private static void Announce(object __instance, Unit ___owner, Unit ___target, bool ___committed, float ___trackingStarted)
    {
        if (___owner == null || !___owner.LocalSim || !___owner.IsServer) return;
        State state = Of(__instance, ___owner);
        if (state == null || !state.Marked) return;
        bool aiming = ___target != null && !float.IsNaN(___trackingStarted);
        if (aiming && !state.Aiming && !___committed && Time.time >= state.WarnedAt + Rules.WarningGap)
        {
            state.WarnedAt = Time.time;
            Say(___target, $"Stonehenge is aiming at you! Get below {Rules.SafeHeight:0} metres!");
        }
        if (___committed && !state.Committed && ___target != null)
            Say(___target, $"Stonehenge fires in {Rules.Charge:0} seconds! Turn hard, now!");
        state.Aiming = aiming;
        state.Committed = ___committed;
    }

    private static void Say(Unit target, string text) =>
        MissionMessages.ShowMessage(text, true, target.NetworkHQ, sendToClients: true);

    private static void Rest(object __instance, Unit ___owner)
    {
        State state = Of(__instance, ___owner);
        if (state != null && state.Marked) state.RestUntil = Time.time + Rules.RestAfterShot(FireControlStands(___owner));
    }

    private static bool FireControlStands(Unit gun)
    {
        foreach (Unit unit in UnitRegistry.allUnits)
            if (unit != null && !unit.Networkdisabled && unit.definition != null && unit.definition.jsonKey == FireControlKey
                && unit.NetworkHQ == gun.NetworkHQ) return true;
        return false;
    }
}
