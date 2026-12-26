using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using NuclearOption.Networking;
using UnityEngine;

namespace SubmarineFixes;

/// <summary>
/// Teaches computer-flown aircraft to hunt with the pack's sonobuoys and torpedoes. The pack rates them as bombs against
/// everything on the surface, so aircraft would drop them on tanks. They would also give up as soon as a submarine moved
/// away from where it was last heard, and helicopters never get high enough for the game's bombing run to release anything.
/// </summary>
internal static class Hunters
{
    /// <summary>How long, in seconds, the place where a submarine was last heard is worth a search.</summary>
    internal const float SearchTime = 600f;

    /// <summary>A torpedo that enters the water this close to a submarine, in metres, finds it.</summary>
    internal const float TorpedoReach = 2000f;

    /// <summary>Buoys go into the water within this distance, in metres, of the last known position. They hear at least 5 km.</summary>
    internal const float BuoyReach = 2500f;

    private const float GlideReach = 9000f, GlideHeight = 400f, ParachuteSpeed = 24f, Opportunity = 0.92f, Threat = 0.78f;
    private const float TorpedoPause = 25f, SearchPause = 45f, BuoyLife = 200f;

    private enum Store { Other, Torpedo, Glider, Buoy }

    /// <summary>What a side has already dropped on a submarine.</summary>
    private sealed class Hunt
    {
        internal float torpedo = float.NegativeInfinity, buoy = float.NegativeInfinity;
    }

    private static HashSet<WeaponInfo> stores;
    private static Type buoy, round;
    private static FieldInfo roundKind;
    private static Func<Vector3, Transform, float> seabed;
    private static bool searching;
    private static readonly Dictionary<WeaponInfo, Store> kinds = new Dictionary<WeaponInfo, Store>();
    private static readonly Dictionary<(PersistentID, FactionHQ), Hunt> hunts = new Dictionary<(PersistentID, FactionHQ), Hunt>();
    private static readonly List<Aircraft> hunters = new List<Aircraft>();

    /// <summary>Returns what is missing in the pack, or null when everything was found. It changes all or nothing.</summary>
    internal static string Install(Harmony harmony, Assembly mod)
    {
        stores = AccessTools.Field(mod.GetType("Akula941.AswWeapons"), "AllAswInfos")?.GetValue(null) as HashSet<WeaponInfo>;
        buoy = mod.GetType("Akula941.AswSonobuoy");
        round = mod.GetType("Akula941.AswRound");
        roundKind = AccessTools.Field(round, "kind");
        MethodInfo depth = AccessTools.Method(mod.GetType("Akula941.WaterNav"), "SampleSeabedY", new[] { typeof(Vector3), typeof(Transform) });
        if (stores == null) return "no AswWeapons.AllAswInfos";
        if (buoy == null || roundKind == null) return "no AswSonobuoy or AswRound.kind";
        if (depth == null || !depth.IsStatic || depth.ReturnType != typeof(float)) return "no WaterNav.SampleSeabedY";
        seabed = (Func<Vector3, Transform, float>)Delegate.CreateDelegate(typeof(Func<Vector3, Transform, float>), depth);

        // Last, because the pack has its say about submarines in a postfix of its own.
        harmony.Patch(AccessTools.DeclaredMethod(typeof(CombatAI), nameof(CombatAI.AnalyzeTarget)),
            postfix: new HarmonyMethod(typeof(Hunters), nameof(AfterAnalyze)) { priority = Priority.Last });
        harmony.Patch(AccessTools.DeclaredMethod(typeof(CombatAI), nameof(CombatAI.ChooseHQTarget)),
            prefix: new HarmonyMethod(typeof(Hunters), nameof(BeforeChoose)), finalizer: new HarmonyMethod(typeof(Hunters), nameof(AfterChoose)));
        harmony.Patch(AccessTools.DeclaredMethod(typeof(FactionHQ), nameof(FactionHQ.IsTargetPositionAccurate)),
            postfix: new HarmonyMethod(typeof(Hunters), nameof(AfterAccurate)));
        return null;
    }

    internal static void Forget()
    {
        hunts.Clear();
        hunters.Clear();
    }

    // ---- Choosing a target -------------------------------------------------------------------------------------------

    private static void AfterAnalyze(WeaponStation weaponStation, Unit analyzer, TrackingInfo trackingInfo, ref OpportunityThreat __result)
    {
        if (weaponStation?.WeaponInfo == null || !stores.Contains(weaponStation.WeaponInfo)) return;
        if (!trackingInfo.TryGetUnit(out Unit target)) return;
        // Torpedoes in the water stay a matter between them and the pack.
        if (target is Missile) return;
        bool worthwhile = Submarines.IsSubmarine(target) && target.NetworkHQ != analyzer.NetworkHQ;
        __result = worthwhile
            ? new OpportunityThreat(Mathf.Max(__result.opportunity, Opportunity), Mathf.Max(__result.threat, Threat))
            : new OpportunityThreat(0f, 0f);
    }

    private static void BeforeChoose(Unit searcher, List<WeaponStation> stationList)
    {
        searching = false;
        if (!(searcher is Aircraft aircraft) || aircraft.Player != null) return;
        foreach (WeaponStation station in stationList)
            if (station.Ammo > 0 && station.WeaponInfo != null && stores.Contains(station.WeaponInfo))
            {
                searching = true;
                if (!hunters.Contains(aircraft)) hunters.Add(aircraft);
                return;
            }
    }

    private static void AfterChoose() => searching = false;

    /// <summary>A hunter flies to where a submarine was last heard, even though it won't be there anymore.</summary>
    private static void AfterAccurate(FactionHQ __instance, Unit target, ref bool __result)
    {
        if (!searching || __result || !Submarines.IsSubmarine(target)) return;
        TrackingInfo seen = __instance.GetTrackingData(target.persistentID);
        __result = seen != null && IsWorthSearching(Time.timeSinceLevelLoad - seen.lastSpottedTime);
    }

    internal static bool IsWorthSearching(float age) => age < SearchTime;

    // ---- Dropping ----------------------------------------------------------------------------------------------------

    /// <summary>Called twice a second. Only aircraft that carry anti-submarine weapons are ever on the list.</summary>
    internal static void Tick()
    {
        for (int i = hunters.Count - 1; i >= 0; i--)
        {
            Aircraft aircraft = hunters[i];
            if (aircraft == null || aircraft.disabled || !Carries(aircraft)) hunters.RemoveAt(i);
            else if (aircraft.IsServer && !aircraft.remoteSim && aircraft.NetworkHQ != null && aircraft.radarAlt > 20f) Work(aircraft);
        }
    }

    private static bool Carries(Aircraft aircraft)
    {
        foreach (WeaponStation station in aircraft.weaponStations)
            if (station.Ammo > 0 && station.WeaponInfo != null && stores.Contains(station.WeaponInfo)) return true;
        return false;
    }

    private static void Work(Aircraft aircraft)
    {
        FactionHQ side = aircraft.NetworkHQ;
        TrackingInfo contact = Nearest(side, aircraft.transform.position, out Unit boat);
        if (contact == null) return;
        var key = (boat.persistentID, side);
        if (!hunts.TryGetValue(key, out Hunt hunt)) hunts[key] = hunt = new Hunt();
        bool heard = contact.Observed();
        float now = Time.timeSinceLevelLoad;

        foreach (WeaponStation station in aircraft.weaponStations)
        {
            if (station.WeaponInfo == null || !stores.Contains(station.WeaponInfo) || !station.Ready() || station.SalvoInProgress) continue;
            Store kind = KindOf(station.WeaponInfo);
            bool isBuoy = kind == Store.Buoy;
            if (!(isBuoy ? BuoyIsDue(heard, now - hunt.buoy) : kind != Store.Other && TorpedoIsDue(heard, now - hunt.torpedo))) continue;

            float height = aircraft.transform.position.y - Datum.LocalSeaY;
            bool glides = kind == Store.Glider && height > GlideHeight;
            Vector3 entry = glides ? aircraft.transform.position : Entry(aircraft.transform.position, aircraft.rb.linearVelocity, height, isBuoy);
            Vector3 aim = isBuoy ? contact.GetPosition().ToLocalPosition() : boat.transform.position;
            if (Flat(entry - aim) > (isBuoy ? BuoyReach : glides ? GlideReach : TorpedoReach)) continue;
            if (!glides && !IsWater(entry) || station.SafetyIsOn(aircraft)) continue;

            station.LaunchMount(aircraft, boat, contact.GetPosition());
            if (isBuoy) hunt.buoy = now;
            else hunt.torpedo = now;
            Plugin.Log?.LogInfo($"{aircraft.unitName} drops {station.WeaponInfo.weaponName} {(isBuoy ? "in search of" : "on")} {boat.UniqueName}");
            return;
        }
    }

    /// <summary>One buoy keeps a contact for its whole life. While nothing is heard, more follow.</summary>
    internal static bool BuoyIsDue(bool heard, float sinceLast) => sinceLast > (heard ? BuoyLife : SearchPause);

    /// <summary>A torpedo needs a fresh contact, and time to show whether it hits.</summary>
    internal static bool TorpedoIsDue(bool heard, float sinceLast) => heard && sinceLast > TorpedoPause;

    /// <summary>Where a store meets the water: buoys fall freely, torpedoes keep their speed under a parachute.</summary>
    internal static Vector3 Entry(Vector3 from, Vector3 velocity, float height, bool freeFall)
    {
        height = Mathf.Max(height, 0f);
        float time = freeFall
            ? (velocity.y + Mathf.Sqrt(velocity.y * velocity.y + 2f * 9.81f * height)) / 9.81f
            : height / ParachuteSpeed;
        return new Vector3(from.x + velocity.x * time, from.y - height, from.z + velocity.z * time);
    }

    private static TrackingInfo Nearest(FactionHQ side, Vector3 position, out Unit boat)
    {
        TrackingInfo nearest = null;
        boat = null;
        float best = float.MaxValue;
        foreach (TrackingInfo seen in side.trackingDatabase.Values)
        {
            if (seen == null || !seen.TryGetUnit(out Unit unit) || unit.disabled || unit.NetworkHQ == side || !Submarines.IsSubmarine(unit)
                || !IsWorthSearching(Time.timeSinceLevelLoad - seen.lastSpottedTime)) continue;
            float distance = Flat(seen.GetPosition().ToLocalPosition() - position);
            if (distance >= best) continue;
            best = distance;
            nearest = seen;
            boat = unit;
        }
        return nearest;
    }

    private static float Flat(Vector3 way) => Mathf.Sqrt(way.x * way.x + way.z * way.z);

    private static bool IsWater(Vector3 place)
    {
        float floor = seabed(place, null);
        return float.IsNegativeInfinity(floor) || floor < Datum.LocalSeaY - 5f;
    }

    private static Store KindOf(WeaponInfo info)
    {
        if (kinds.TryGetValue(info, out Store kind)) return kind;
        kind = Store.Other;
        if (info.weaponPrefab != null)
        {
            Component torpedo = info.weaponPrefab.GetComponent(round);
            if (info.weaponPrefab.GetComponent(buoy) != null) kind = Store.Buoy;
            else if (torpedo != null) kind = roundKind.GetValue(torpedo).ToString() == "GlideTorpedo" ? Store.Glider : Store.Torpedo;
        }
        return kinds[info] = kind;
    }
}
