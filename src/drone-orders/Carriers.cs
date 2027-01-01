using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace DroneOrders;

/// <summary>
/// Gives the bays of the larger carriers what the C-75's have: an arm that takes a Q-4D or a Hydra back aboard, and reloads
/// for it. The mod's own arm, approach and bookkeeping are used as they are.
/// </summary>
internal static class Carriers
{
    internal const string Transport = "C31F_Transport";

    /// <summary>
    /// The carriers and how often each bay's place can arm a drone again. The C-75's bays have two each. The bombers
    /// carry one, because their bays are full of drones and leave no room to work.
    /// </summary>
    internal static readonly Dictionary<string, int> Reloads = new Dictionary<string, int>
    {
        [Transport] = 2, ["baanish_praetor"] = 1, ["jp_bg280_bomber"] = 1, ["JP_B75"] = 1
    };

    private static MethodInfo fit;
    private static FieldInfo arm, bays, bayId, bayHardpoint, bayUnit, bayArm, bayDeck, bayReadyAt, mother, armHardpoint, armPod;
    private static PropertyInfo bayFree, bayLoaded;

    internal static void Install(Harmony harmony)
    {
        Type bay = AccessTools.Inner(Mothership.Type("Deck"), "Bay") ?? throw new MissingMemberException("Deck", "Bay");
        FieldInfo Field(string name) => AccessTools.DeclaredField(bay, name) ?? throw new MissingFieldException("Bay", name);
        PropertyInfo Property(string name) => AccessTools.DeclaredProperty(bay, name) ?? throw new MissingMemberException("Bay", name);
        fit = Mothership.Method("Deck", "Fit");
        arm = Mothership.Field("StealthPods", "Arm");
        bays = Mothership.Field("Deck", "Bays");
        mother = Mothership.Field("Deck", "Mother");
        armHardpoint = Mothership.Field("RecoveryArm", "_hardpoint");
        armPod = Mothership.Field("RecoveryArm", "Pod");
        (bayId, bayHardpoint, bayUnit, bayArm, bayDeck, bayReadyAt) = (Field("Id"), Field("Hardpoint"), Field("Unit"), Field("Arm"), Field("Deck"), Field("ReadyAt"));
        (bayFree, bayLoaded) = (Property("Free"), Property("Loaded"));

        HarmonyMethod Ours(string name) => new HarmonyMethod(typeof(Carriers), name);
        harmony.Patch(AccessTools.PropertyGetter(bay, "Full"), postfix: Ours(nameof(AfterFull)));
        harmony.Patch(AccessTools.DeclaredMethod(typeof(Hardpoint), nameof(Hardpoint.SpawnMount)), postfix: Ours(nameof(AfterSpawnMount)));
        harmony.Patch(Mothership.Method("RecoveryArm", "PutInPlace"), postfix: Ours(nameof(AfterStowed)));
        harmony.Patch(Mothership.Method("Deck", "InTheWay"), postfix: Ours(nameof(AfterInTheWay)));
        harmony.Patch(Mothership.Method("Deck", "Act"), postfix: Ours(nameof(AfterAct)));
    }

    internal static bool TakesBack(Aircraft aircraft) =>
        aircraft != null && aircraft.definition != null && aircraft.definition.jsonKey != null && Reloads.ContainsKey(aircraft.definition.jsonKey);

    /// <summary>How many reloads a place has when it is full. The mod also fills it up to this at a base.</summary>
    private static void AfterFull(object __instance, ref int __result)
    {
        var deck = (Component)bayDeck.GetValue(__instance);
        if (deck != null && mother.GetValue(deck) is Aircraft carrier && TakesBack(carrier)) __result = Reloads[carrier.definition.jsonKey];
    }

    private static void AfterSpawnMount(Hardpoint __instance, Aircraft aircraft, GameObject __result)
    {
        if (__result == null || !(TakesBack(aircraft) || aircraft != null && aircraft.definition != null && aircraft.definition.jsonKey == Hydras.Mercator)) return;
        var model = arm.GetValue(null) as GameObject;
        if (model == null) return;
        MountedUnit[] all = __result.GetComponentsInChildren<MountedUnit>(true), drones = all.Where(unit => Hydras.GetsArm(aircraft.definition.jsonKey, unit.definition, all.Length)).ToArray();
        try
        {
            Fit(aircraft, __instance, drones, model);
        }
        catch (Exception e)
        {
            Plugin.Log.LogError($"The {aircraft.definition.unitName} can't take its drones back: {e}");
        }
    }

    /// <summary>The mod knows one drone for each hardpoint and forgets the one before it. The Bastion has two side by side.</summary>
    private static void Fit(Aircraft carrier, Hardpoint hardpoint, MountedUnit[] drones, GameObject model)
    {
        var fitted = new List<object>();
        foreach (MountedUnit drone in drones)
        {
            fit.Invoke(null, new object[] { carrier, hardpoint, drone, model, null });
            var all = (IList)bays.GetValue(Fleet.Deck(carrier));
            object bay = all[all.Count - 1];
            // These bays' doors open wide enough by themselves. The arm would push the C-75's a little further.
            armPod.SetValue(bayArm.GetValue(bay), TakesBack(carrier));
            // Numbers in one row belong to the places of a station, of which none here has more than four.
            bayId.SetValue(bay, (int)bayId.GetValue(bay) + 4 * fitted.Count);
            foreach (object before in fitted) all.Insert(all.Count - 1, before);
            fitted.Add(bay);
        }
    }

    // The C-31F feeds each drop door from four rails. A drone always leaves from the lowest place, and comes back there.

    internal const int Rails = 4;

    /// <summary>The rail's place in the bay: 0 is above the door, 1 over it, and 2 and 3 are at the sides.</summary>
    internal static int Place(Vector3 rail) => rail.x < -0.5f ? 2 : rail.x > 0.5f ? 3 : rail.y < -3.3f ? 0 : 1;

    /// <summary>
    /// The place of each rail, given which hold a drone that is ready, and when the others will be. Those that are ready
    /// hang lowest, and nothing hangs above the door while a rail is empty, so that the next drone can come in there.
    /// </summary>
    internal static int[] Places(IReadOnlyList<float?> readyAt)
    {
        var places = new int[readyAt.Count];
        int next = readyAt.Count - readyAt.Count(at => at != null);
        foreach (int rail in Enumerable.Range(0, readyAt.Count).Where(i => readyAt[i] != null).OrderBy(i => readyAt[i])) places[rail] = next++;
        return places;
    }

    private static BayDoor DropDoor(Hardpoint hardpoint) =>
        hardpoint?.bayDoors != null && hardpoint.bayDoors.Length == 1 && hardpoint.bayDoors[0] != null && hardpoint.bayDoors[0].GetType().FullName == "C31Mod.DropDoor" ? hardpoint.bayDoors[0] : null;

    private static void AfterStowed(Component __instance)
    {
        var hardpoint = (Hardpoint)armHardpoint.GetValue(__instance);
        if (DropDoor(hardpoint) is BayDoor door && hardpoint.part != null) Rack(Fleet.Deck(hardpoint.part.parentUnit), door);
    }

    /// <summary>Drones also move between the bays and the hold behind them.</summary>
    private static void AfterAct(Component __instance, object what, object bay)
    {
        string name = what.ToString();
        if ((name == "IntoHold" || name == "OutOfHold") && DropDoor((Hardpoint)bayHardpoint.GetValue(bay)) is BayDoor door) Rack(__instance, door);
    }

    private static void Rack(Component deck, BayDoor door)
    {
        if (deck == null || ((ICollection)AccessTools.Field(door.GetType(), "shifts").GetValue(door)).Count > 0) return;
        object[] mine = ((IList)bays.GetValue(deck)).Cast<object>().Where(bay => DropDoor((Hardpoint)bayHardpoint.GetValue(bay)) == door).OrderBy(bay => (int)bayId.GetValue(bay)).ToArray();
        if (mine.Length != Rails) return;
        int[] places = Places(mine.Select(bay => (bool)bayFree.GetValue(bay) ? (float?)null : (bool)bayLoaded.GetValue(bay) ? 0f : (float)bayReadyAt.GetValue(bay)).ToArray());
        MethodInfo park = AccessTools.Method(door.GetType(), "Park");
        for (int i = 0; i < Rails; i++) park.Invoke(null, new object[] { ((Hardpoint)bayHardpoint.GetValue(mine[i])).transform, places[i], false });
        // It leaves the rail that it fed last where it is, which is no longer above the door.
        AccessTools.Field(door.GetType(), "lastRail").SetValue(door, null);
    }

    /// <summary>On a rail above one that is loaded too, a drone has to wait until that one is gone.</summary>
    private static void AfterInTheWay(Component __instance, object bay, ref bool __result)
    {
        if (__result) return;
        var hardpoint = (Hardpoint)bayHardpoint.GetValue(bay);
        BayDoor door = DropDoor(hardpoint);
        if (door == null) return;
        int place = Place(hardpoint.transform.localPosition);
        foreach (object other in (IList)bays.GetValue(__instance))
            if (other != bay && (bool)bayLoaded.GetValue(other) && (Hardpoint)bayHardpoint.GetValue(other) is Hardpoint rail && DropDoor(rail) == door && Place(rail.transform.localPosition) < place)
            {
                __result = true;
                return;
            }
    }
}
