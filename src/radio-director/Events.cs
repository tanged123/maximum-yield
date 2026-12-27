using System;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using NuclearOption.SavedMission;
using UnityEngine;

namespace RadioDirector;

/// <summary>
/// The events of the battle itself: the mission's messages and objectives, units destroyed, and the player's own aircraft.
/// In multiplayer each computer raises them for itself, from what the game tells every player.
/// They run inside the game's own steps, so an error here ends the radio for the mission instead of reaching the game.
/// </summary>
internal static class Events
{
    /// <summary>Below this the player's own aircraft counts as flying low, above it as flying again (metres above the ground).</summary>
    private const float Airborne = 30f;

    private static float nextLook, lastHit;
    private static Aircraft own;
    private static bool flying, fuelLow;

    internal static void Install(Harmony harmony)
    {
        Patch(harmony, typeof(MissionManager), nameof(MissionManager.StartMission), prefix: nameof(MissionStarts));
        Patch(harmony, typeof(MissionManager), "OnDestroy", prefix: nameof(MissionEnds));
        Patch(harmony, typeof(MissionMessages), "ShowMessgeLocal", prefix: nameof(Message));
        // The bodies of the game's network messages carry a number that changes with updates.
        Patch(harmony, typeof(MessageManager), Body(typeof(MessageManager), "RpcKillMessage"), postfix: nameof(Destroyed));
        Patch(harmony, typeof(FactionHQ), Body(typeof(FactionHQ), "RpcDeclareEndGame"), prefix: nameof(Finished));
        Patch(harmony, typeof(Aircraft), Body(typeof(Aircraft), "RpcDamage"), postfix: nameof(Damaged));
    }

    internal static string Body(Type type, string rpc) =>
        type.GetMethods(AccessTools.allDeclared).FirstOrDefault(m => m.Name.StartsWith("UserCode_" + rpc + "_", StringComparison.Ordinal))?.Name;

    internal static void Patch(Harmony harmony, Type type, string name, string prefix = null, string postfix = null, Type ours = null)
    {
        MethodInfo target = name == null ? null : AccessTools.Method(type, name);
        if (target == null)
        {
            Plugin.Log.LogWarning($"This version of the game is different: nothing listens for {prefix ?? postfix} ({type.Name})");
            return;
        }
        HarmonyMethod Ours(string method) => method == null ? null : new HarmonyMethod(ours ?? typeof(Events), method);
        harmony.Patch(target, Ours(prefix), Ours(postfix));
    }

    internal static Happening About(string name, Unit unit)
    {
        var h = new Happening(name);
        if (unit == null) return h;
        h.Unit = unit.UniqueName;
        h.Type = unit.definition != null ? unit.definition.jsonKey : null;
        h.Kind = unit is Aircraft ? "aircraft" : unit is Ship ? "ship" : unit is Building ? "building" : unit is Missile ? "missile" : "vehicle";
        h.Side = Side(unit.NetworkHQ);
        h.Voice = unit.persistentID.Id;
        Camera camera = Camera.main;
        if (camera != null) h.Distance = Vector3.Distance(camera.transform.position, unit.transform.position);
        return h;
    }

    private static string Side(FactionHQ side) =>
        side == null || !Listener.Side(out FactionHQ mine) ? null : side == mine ? "own" : "enemy";

    // ---------------------------------------------------------------- the mission

    private static void MissionStarts()
    {
        try
        {
            own = null;
            flying = fuelLow = false;
            Battlefield.CrewVoices.NewMission();
            Speech.Begin(Plugin.Host, MissionManager.CurrentMission?.Name);
            if (!Speech.On) return;
            MissionManager.onObjectiveStarted.AddListener(typeof(Events), o => Objective("objective started", o));
            MissionManager.onObjectiveComplete.AddListener(typeof(Events), o => Objective("objective done", o));
            Battlefield.BattleWatch.Reset();
            Radio.Raise(new Happening("mission started"));
        }
        catch (Exception e) { Speech.GiveUp(e); }
    }

    private static void MissionEnds() => Speech.End();

    private static void Objective(string name, Objective objective)
    {
        try
        {
            if (Radio.Listens(name)) Radio.Raise(new Happening(name) { Text = objective.SavedObjective.UniqueName });
        }
        catch (Exception e) { Speech.GiveUp(e); }
    }

    /// <summary>A message that a script speaks shows as a caption instead of in the message box.</summary>
    private static bool Message(string message)
    {
        try
        {
            return !Radio.Listens("message") || !Radio.Raise(new Happening("message") { Text = message });
        }
        catch (Exception e)
        {
            Speech.GiveUp(e);
            return true;
        }
    }

    private static void Finished(FactionHQ __instance, NuclearOption.SavedMission.Outcomes.EndType endType)
    {
        try
        {
            if (GameManager.gameResolution != GameResolution.Ongoing || !GameManager.GetLocalHQ(out FactionHQ mine)) return;
            bool won = mine == __instance == (endType == NuclearOption.SavedMission.Outcomes.EndType.Victory);
            Radio.Raise(new Happening(won ? "won" : "lost"));
        }
        catch (Exception e) { Speech.GiveUp(e); }
    }

    // ---------------------------------------------------------------- units

    private static void Destroyed(PersistentID killerID, PersistentID killedID)
    {
        try
        {
            if (!Radio.Listens("destroyed") || !UnitRegistry.TryGetPersistentUnit(killedID, out PersistentUnit killed) || killed.unit == null) return;
            Happening h = About("destroyed", killed.unit);
            if (UnitRegistry.TryGetPersistentUnit(killerID, out PersistentUnit killer))
                h.By = killer.player != null && GameManager.IsLocalPlayer(killer.player) ? "you" : Side(killer.GetHQ());
            Radio.Raise(h);
        }
        catch (Exception e) { Speech.GiveUp(e); }
    }

    private static void Damaged(Aircraft __instance)
    {
        try
        {
            if (!Radio.Listens("hit") || Speech.Clock < lastHit + 1f || !GameManager.IsLocalAircraft(__instance)) return;
            lastHit = Speech.Clock; // a burst hits many parts at once
            Radio.Raise(About("hit", __instance));
        }
        catch (Exception e) { Speech.GiveUp(e); }
    }

    // ---------------------------------------------------------------- the player's own aircraft, looked at twice a second

    internal static void Update()
    {
        if (!Speech.On || Speech.Clock < nextLook) return;
        nextLook = Speech.Clock + 0.5f;
        GameManager.GetLocalAircraft(out Aircraft now);
        if (own != null && own.disabled || own is not null && own == null) // shot down, or gone already
        {
            // Leaving the aircraft after a landing also takes it away.
            if (flying && own.unitState != Unit.UnitState.Returned) Radio.Raise(new Happening("lost aircraft"));
            own = null;
        }
        if (now == null || now.disabled) return;
        if (now != own)
        {
            own = now;
            flying = fuelLow = false;
        }
        if (!flying && own.radarAlt > Airborne)
        {
            flying = true;
            Radio.Raise(About("airborne", own));
        }
        else if (flying && own.IsLanded()) flying = false;
        if (!fuelLow && flying && own.GetFuelLevel() < 0.15f)
        {
            fuelLow = true;
            Radio.Raise(About("fuel low", own));
        }
    }
}
