using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace DroneOrders;

/// <summary>
/// What the computer's drones do. The mod lets them all hunt by themselves. Here some stay with their carrier, a fighter's
/// drones go for what the fighter attacks, and in the command view a carrier uses them for the task it was given.
/// </summary>
internal static class Tactics
{
    /// <summary>What a drone is good for.</summary>
    internal enum Skill { Any, Air, Ground, Radar, Shield, Eyes }

    /// <summary>What a drone should do now. Its carrier keeps it aboard for "Aboard", and calls it home if it is out.</summary>
    internal enum Role { Own, Aboard, Guard, Hunt, Attack }

    /// <summary>The tasks of the command view, by the numbers that <see cref="Command.TaskOf"/> hands over.</summary>
    internal enum Task { Free, Patrol, FightAir, HelpArmy, Strike, Radar, Ready }

    private const float Every = 2f;

    /// <summary>Metres. The mod's own carriers launch at this distance from the enemy.</summary>
    private const float Reach = 50000f;

    /// <summary>A lone drone or a pair hunts. From this many on, one that can fight aircraft stays with its carrier.</summary>
    internal const int GuardFrom = 3;

    private static readonly Dictionary<string, Skill> Skills = new Dictionary<string, Skill>
    {
        ["UCAV1_internal_A2A"] = Skill.Air, ["Msp_UCAV1_Gunfighter"] = Skill.Air, ["Aryx_UCAV1_internal_Fighter"] = Skill.Air, ["P_MiniDrone1_single_A2A"] = Skill.Air,
        ["UCAV1_internal_A2G"] = Skill.Ground, ["Aryx_UCAV1_internal_Strike"] = Skill.Ground, ["P_MiniDrone1_single_A2G"] = Skill.Ground,
        ["MY_MQ53L_AGM"] = Skill.Ground, ["MY_MQ53L_AGR"] = Skill.Ground,
        [Drones.VortexAir] = Skill.Air, [Drones.KestrelAir] = Skill.Air, [Drones.VortexGround] = Skill.Ground, [Drones.KestrelGround] = Skill.Ground,
        ["Aryx_UCAV1_internal_EWAR"] = Skill.Radar, ["baanish_ucav1_karambit6"] = Skill.Radar
    };

    private static readonly Dictionary<object, string> given = new Dictionary<object, string>();
    private static IList flights;

    /// <summary>All aircraft with drones, as the mod's own objects, the oldest first.</summary>
    internal static IEnumerable<Component> Flights => flights.Cast<Component>();

    private static MethodInfo canHurt, preyOf;
    private static FieldInfo homeward, station, placed, home, bays, hold, bayDuty, holdDuty, holdKind, standing, dutyPoint, dutyArea;
    private static PropertyInfo bayKind;
    private static Type duty;
    private static float next;

    /// <summary>In the command view the sides' own stock is the commanders' business.</summary>
    internal static bool Commanded => Command.TaskOf != null && Command.Running != null && Command.Running();

    internal static void Install(Harmony harmony)
    {
        flights = (IList)Mothership.Field("Flight", "Flights").GetValue(null);
        canHurt = Mothership.Method("Flight", "CanHurt");
        preyOf = Mothership.Method("Flight", "PreyOf");
        homeward = Mothership.Field("Drone", "Homeward");
        foreach (var (name, skill) in new[] { ("Interceptor", Skill.Air), ("Hunter", Skill.Radar), ("Jammer", Skill.Radar), ("Strike", Skill.Ground), ("Guardian", Skill.Shield), ("Scout", Skill.Eyes), ("Decoy", Skill.Eyes), ("Ships", Skill.Ground) })
            Skills[(string)Mothership.Field("Hammerheads", name).GetRawConstantValue()] = skill;

        duty = Inner("Deck", "Duty");
        Type bay = Inner("Deck", "Bay");
        bays = Mothership.Field("Deck", "Bays");
        hold = Mothership.Field("Deck", "Hold");
        Type held = hold.FieldType.GetGenericArguments()[0];
        bayDuty = Need(AccessTools.DeclaredField(bay, "Duty"), "Bay.Duty");
        bayKind = Need(AccessTools.DeclaredProperty(bay, "Kind"), "Bay.Kind");
        holdDuty = Need(AccessTools.DeclaredField(held, "Duty"), "Hold.Duty");
        holdKind = Need(AccessTools.DeclaredField(held, "Kind"), "Hold.Kind");
        standing = Need(AccessTools.DeclaredField(duty, "Standing"), "Duty.Standing");
        dutyPoint = Need(AccessTools.DeclaredField(duty, "Point"), "Duty.Point");
        dutyArea = Need(AccessTools.DeclaredField(duty, "Area"), "Duty.Area");
        station = Mothership.Field("CarrierPilot", "_station");
        placed = Mothership.Field("CarrierPilot", "_placed");
        home = Mothership.Field("CarrierPilot", "_home");
        harmony.Patch(Mothership.Method("CarrierPilot", "Decide"), postfix: new HarmonyMethod(typeof(Tactics), nameof(AfterDecide)));
    }

    private static Type Inner(string type, string name) => AccessTools.Inner(Mothership.Type(type), name) ?? throw new MissingMemberException(type, name);
    private static T Need<T>(T member, string name) where T : MemberInfo => member ?? throw new MissingMemberException(name);

    internal static Skill SkillOf(string kind) => Skills.TryGetValue(kind ?? "", out Skill skill) ? skill : Skill.Any;

    // ---------- the rules ----------

    /// <summary>What a carrier's drone does for the task in the command view.</summary>
    internal static Role For(Task task, Skill skill)
    {
        switch (task)
        {
            case Task.Ready: return Role.Aboard;
            case Task.Free: return Role.Own;
            case Task.Patrol: return skill == Skill.Shield ? Role.Guard : Role.Hunt;
            case Task.FightAir: return skill == Skill.Shield ? Role.Guard : skill == Skill.Air || skill == Skill.Any || skill == Skill.Eyes ? Role.Hunt : Role.Aboard;
            case Task.HelpArmy:
            case Task.Strike: return skill == Skill.Air || skill == Skill.Shield ? Role.Guard : Role.Hunt;
            // The carrier's own radar and jammers do this work, so it needs protection more than a drone in front.
            case Task.Radar: return skill == Skill.Radar ? Role.Hunt : skill == Skill.Ground ? Role.Aboard : Role.Guard;
            default: return Role.Own;
        }
    }

    /// <summary>What the commander's own order to the drones makes of it, whatever the task is.</summary>
    internal static Role For(Command.Say order, Skill skill)
    {
        switch (order)
        {
            case Command.Say.Send: return skill == Skill.Shield ? Role.Guard : Role.Hunt;
            case Command.Say.Keep: return Role.Guard;
            default: return Role.Aboard;
        }
    }

    /// <summary>Which of the drones that are out stays as a guard, or -1. The first that can fight aircraft, if nobody guards yet.</summary>
    internal static int Guard(IReadOnlyList<Skill> drones)
    {
        if (drones.Count < GuardFrom || drones.Contains(Skill.Shield)) return -1;
        for (int i = 0; i < drones.Count; i++) if (drones[i] == Skill.Air) return i;
        return -1;
    }

    // ---------- the drones that are out ----------

    /// <summary>From the plugin's own update. Only the host flies drones.</summary>
    internal static void Tick()
    {
        if (flights == null || flights.Count == 0) { given.Clear(); return; }
        float now = Time.timeSinceLevelLoad;
        if (now < next && now > next - Every - 1f) return;
        next = now + Every;
        if (!Fleet.Host) return;
        var known = new HashSet<object>();
        foreach (Component flight in flights.Cast<Component>().ToArray())
        {
            if (flight == null) continue;
            Aircraft leader = Fleet.Mother(flight);
            if (leader == null || leader.disabled || leader.Player != null) continue;
            object[] drones = Fleet.Out(flight).Cast<object>().Where(drone => Fleet.Craft(drone) != null).ToArray();
            known.UnionWith(drones);
            try
            {
                Lead(flight, leader, drones);
            }
            catch (Exception e)
            {
                Plugin.Log.LogError($"The drones of {leader.definition.unitName} choose for themselves: {e}");
            }
        }
        foreach (object gone in given.Keys.Where(drone => !known.Contains(drone)).ToArray()) given.Remove(gone);
    }

    private static void Lead(Component flight, Aircraft leader, object[] drones)
    {
        bool aboard = Fleet.Deck(leader) != null || Hosts.Is(leader);
        bool commanded = Command.Read(leader, out Command.Say? order, out Task task, out GlobalPosition place, out Unit at);
        Skill[] skills = drones.Select(drone => SkillOf(Fleet.Kind(drone))).ToArray();
        int guard = aboard ? Guard(skills) : -1;
        var prey = aboard ? null : (Unit)preyOf.Invoke(null, new object[] { leader });
        for (int i = 0; i < drones.Length; i++)
        {
            Role role = order is Command.Say said ? For(said, skills[i]) : commanded ? For(task, skills[i]) : Role.Own;
            bool there = commanded;
            // Without bays there is no "aboard": these land at a base, and only when they are called.
            if (role == Role.Aboard && !aboard && order != Command.Say.Recall) role = Role.Guard;
            if (role == Role.Own)
            {
                there = false;
                role = !aboard ? prey != null && Can(drones[i], prey) ? Role.Attack : Raven.Is(drones[i]) || Aces.Is(Fleet.Craft(drones[i])) ? Role.Guard : Role.Hunt
                    : i == guard ? Role.Guard : skills[i] == Skill.Shield ? Role.Guard : Role.Hunt;
                if (aboard && role == Role.Hunt && Carried.PreyFor(leader, Fleet.Craft(drones[i])) is Unit wanted && Can(drones[i], wanted)) (role, prey) = (Role.Attack, wanted);
            }
            else if (role == Role.Hunt && at != null && !at.disabled && Can(drones[i], at)) (role, prey) = (Role.Attack, at);
            Give(flight, leader, drones[i], role, prey, place, there, again: aboard && role != Role.Aboard);
        }
    }

    private static bool Can(object drone, Unit target) => (bool)canHurt.Invoke(null, new object[] { drone, target, false });

    /// <summary>Only what is new. A drone that is told the same again would begin anew each time.</summary>
    private static void Give(Component flight, Aircraft leader, object drone, Role role, Unit target, GlobalPosition place, bool area, bool again)
    {
        // It is on its way to new weapons or fuel. It hears the order again when it comes back out.
        if ((bool)homeward.GetValue(drone) && role != Role.Aboard) { given.Remove(drone); return; }
        if (Jammed.Cuts(Fleet.Craft(drone))) return;
        // The place moves with a unit that is followed, so it is only compared by the kilometre.
        string what = role == Role.Attack ? $"{role} {target.persistentID.Id}" : role == Role.Hunt && area ? $"{role} {Mathf.RoundToInt(place.x / 1000f)} {Mathf.RoundToInt(place.z / 1000f)}" : role.ToString();
        if (given.TryGetValue(drone, out string before) && before == what) return;
        given[drone] = what;
        switch (role)
        {
            case Role.Attack: Fleet.Give(flight, drone, Fleet.Order.Attack, new List<Unit> { target }, target.GlobalPosition(), again: again); break;
            case Role.Guard: Fleet.Give(flight, drone, Fleet.Order.Escort, null, leader.GlobalPosition(), again: again); break;
            case Role.Aboard: Fleet.Give(flight, drone, Fleet.Order.Home, null, leader.GlobalPosition()); break;
            default: Fleet.Give(flight, drone, Fleet.Order.Hunt, null, area ? place : leader.GlobalPosition(), area, again); break;
        }
    }

    // ---------- the drones that are aboard, and the carrier itself ----------

    /// <summary>
    /// The computer's carrier has looked where to be and what to send. Its commander knows better: it circles near the area of
    /// its task, short of it when that is on the ground, and launches the drones that fit.
    /// </summary>
    private static void AfterDecide(object __instance, Aircraft ___aircraft, ref bool __result)
    {
        if (!__result || !Command.Read(___aircraft, out Command.Say? order, out Task task, out GlobalPosition place, out _)) return;
        if (task == Task.Ready && order == null) { __result = false; return; }
        if (task != Task.Free)
        {
            Vector3 back = (GlobalPosition)home.GetValue(__instance) - place;
            back.y = 0f;
            float off = Mathf.Min(Standoff(task), back.magnitude);
            station.SetValue(__instance, place + (back.magnitude > 1f ? back.normalized * off : Vector3.zero));
            placed.SetValue(__instance, true);
        }
        if (task == Task.Free && order == null) return;
        // A drone launched far from the area would arrive without fuel to fight.
        bool near = FastMath.InRange(place, ___aircraft.GlobalPosition(), Reach);
        Component deck = Fleet.Deck(___aircraft);
        foreach (object bay in (IEnumerable)bays.GetValue(deck)) Set(bay, bayDuty, (string)bayKind.GetValue(bay), order, task, place, near);
        foreach (object held in (IEnumerable)hold.GetValue(deck)) Set(held, holdDuty, (string)holdKind.GetValue(held), order, task, place, near);
    }

    /// <summary>Metres between the carrier's circle and the middle of its area.</summary>
    internal static float Standoff(Task task) => task == Task.HelpArmy || task == Task.Strike ? 26000f : task == Task.Patrol ? 15000f : 0f;

    private static void Set(object from, FieldInfo field, string kind, Command.Say? order, Task task, GlobalPosition place, bool near)
    {
        Skill skill = SkillOf(kind);
        Role role = order is Command.Say said ? For(said, skill) : For(task, skill);
        if (role == Role.Aboard || !near) { field.SetValue(from, null); return; }
        if (role == Role.Own) return;
        object its = field.GetValue(from) ?? Activator.CreateInstance(duty, true);
        standing.SetValue(its, Enum.Parse(standing.FieldType, (role == Role.Guard ? Fleet.Order.Escort : Fleet.Order.Hunt).ToString()));
        dutyArea.SetValue(its, role == Role.Hunt);
        dutyPoint.SetValue(its, place);
        field.SetValue(from, its);
    }
}
