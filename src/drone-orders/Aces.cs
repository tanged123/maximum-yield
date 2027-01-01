using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using BepInEx.Bootstrap;
using HarmonyLib;
using NuclearOption.SavedMission;
using UnityEngine;

namespace DroneOrders;

/// <summary>
/// Drones for the squadrons of NO Aces High, whose aces appear in the air and so never leave a hangar. An ace in one of the
/// fighters of <see cref="Wingmen.Leaders"/> may bring some. They appear behind it, guard it until it attacks, go for what it
/// attacks, and leave with it. That mod isn't public in its parts, so they are looked up by name.
/// </summary>
internal static class Aces
{
    private const string Guid = "NOAcesHigh", Space = "NOAcesHigh.";

    /// <summary>Each drone is one more aircraft to compute, and a mission can have several squadrons at once.</summary>
    internal const int MostInSquadron = 4, MostAtOnce = 8;

    /// <summary>From this many pilots on a squadron already fills the sky.</summary>
    internal const int LargeSquadron = 6;

    /// <summary>Seconds after the launch, and between two drones, so that they don't all appear in one frame.</summary>
    private const float After = 2f, Apart = 0.5f;

    /// <summary>Metres. A squadron this near to a player has its drones from the start: nobody should see them appear later.</summary>
    private const float Near = 15000f;

    /// <summary>Metres to the right, up and ahead of the ace, and how much room a drone needs there.</summary>
    private static readonly Vector3[] Places =
    {
        new Vector3(150f, 40f, -300f), new Vector3(-150f, 40f, -300f), new Vector3(300f, 70f, -450f), new Vector3(-300f, 70f, -450f),
        new Vector3(0f, 110f, -600f), new Vector3(450f, 110f, -750f), new Vector3(-450f, 110f, -750f)
    };
    private const float Room = 90f;

    private sealed class Waiting
    {
        internal Aircraft Ace;
        internal int Choice, Tier;
        internal float From;
    }

    private static readonly List<Waiting> waiting = new List<Waiting>();
    private static readonly List<(Aircraft Drone, Aircraft Ace)> with = new List<(Aircraft, Aircraft)>();
    private static Func<bool> intro;
    private static Func<Aircraft, bool> leaving;
    private static MethodInfo despawn;
    private static FieldInfo tier, members, squadron, craft, lead;
    private static float next;

    internal static bool Installed => Chainloader.PluginInfos.ContainsKey(Guid);

    /// <summary>A drone that came with an ace. It takes one of the places of its side's aircraft.</summary>
    internal static bool Is(Aircraft aircraft) => aircraft != null && with.Any(one => one.Drone == aircraft);

    internal static void Install(Harmony harmony)
    {
        Type encounters = Of("Encounters"), encounter = Of("ActiveEncounter"), member = Of("AceMember");
        tier = Field(encounter, "Tier");
        members = Field(encounter, "Members");
        squadron = Field(encounter, "SquadronName");
        craft = Field(member, "Aircraft");
        lead = Field(member, "Lead");
        intro = (Func<bool>)Delegate.CreateDelegate(typeof(Func<bool>), AccessTools.DeclaredPropertyGetter(Of("IntroDirector"), "Active") ?? throw new MissingMemberException("IntroDirector", "Active"));
        leaving = (Func<Aircraft, bool>)Delegate.CreateDelegate(typeof(Func<Aircraft, bool>), Method(encounters, "IsEgressing"));
        despawn = Method(encounters, "Despawn");
        // Both are called once, when all pilots of a squadron are there.
        foreach (string name in new[] { "AnnounceLaunch", "AnnounceSupport" })
            harmony.Patch(Method(encounters, name), postfix: new HarmonyMethod(typeof(Aces), nameof(AfterArrival)));
        harmony.Patch(despawn, prefix: new HarmonyMethod(typeof(Aces), nameof(BeforeRemoval)));
    }

    private static Type Of(string name) => AccessTools.TypeByName(Space + name) ?? throw new MissingMemberException("NO Aces High", name);
    private static FieldInfo Field(Type type, string name) => AccessTools.DeclaredField(type, name) ?? throw new MissingFieldException(type.Name, name);
    private static MethodInfo Method(Type type, string name) => AccessTools.DeclaredMethod(type, name) ?? throw new MissingMethodException(type.Name, name);

    // ---------- who brings how many ----------

    /// <summary>
    /// Whether a pilot brings drones. Order: 0 for the first of the squadron who can, the leader if possible. Tier 1 seldom,
    /// tier 2 every other time, tier 3 always and often with a second pilot. Chance: 0 to 1.
    /// </summary>
    internal static bool Brings(int tier, int pilots, int order, float chance)
    {
        if (order == 0) return chance < (tier <= 1 ? 0.25f : tier == 2 ? 0.5f : 1f);
        return order == 1 && tier >= 3 && pilots < LargeSquadron && chance < 0.5f;
    }

    /// <summary>What an ace may bring: armed for aircraft, as aces hunt those. The better classes come from tier 2 on.</summary>
    internal static bool Suits(int choice, int tier, bool heavy)
    {
        var (_, kind, count, _, _) = Wingmen.Choices[choice];
        if (count == 1 && (!heavy || tier < 2)) return false;
        Tactics.Skill skill = Tactics.SkillOf(kind);
        return skill == Tactics.Skill.Air || tier >= 2 && (skill == Tactics.Skill.Shield || kind == "Msp_UCAV1_Jammer");
    }

    private static void AfterArrival(object __0)
    {
        try
        {
            if (__0 == null || !Fleet.Host) return;
            int level = (int)tier.GetValue(__0);
            object[] pilots = ((IEnumerable)members.GetValue(__0)).Cast<object>().OrderByDescending(pilot => (bool)lead.GetValue(pilot)).ToArray();
            Forget();
            int order = 0, brought = 0;
            foreach (object pilot in pilots)
            {
                var ace = craft.GetValue(pilot) as Aircraft;
                // One with bays has drones of its own.
                if (ace == null || ace.disabled || ace.NetworkHQ == null || Fleet.Deck(ace) != null || !Wingmen.Leaders.TryGetValue(ace.definition.jsonKey ?? "", out bool heavy)) continue;
                if (!Brings(level, pilots.Length, order++, UnityEngine.Random.value)) continue;
                int room = Mathf.Min(MostInSquadron - brought, MostAtOnce - with.Count - waiting.Count);
                int[] fit = Enumerable.Range(0, Wingmen.Choices.Length).Where(i => Suits(i, level, heavy) && Wingmen.Choices[i].Count <= room && Wingmen.Available(i, ace.NetworkHQ)).ToArray();
                if (fit.Length == 0) continue;
                int choice = fit[UnityEngine.Random.Range(0, fit.Length)];
                float from = Time.timeSinceLevelLoad + (NearPlayer(ace) ? -1f : After);
                for (int i = 0; i < Wingmen.Choices[choice].Count; i++) waiting.Add(new Waiting { Ace = ace, Choice = choice, Tier = level, From = from });
                brought += Wingmen.Choices[choice].Count;
                Plugin.Log.LogInfo($"{squadron.GetValue(__0)} (aces, tier {level}): {ace.definition.unitName} brings {Wingmen.Choices[choice].Name}.");
            }
            while (waiting.Count > 0 && waiting[0].From < Time.timeSinceLevelLoad) Next();
        }
        catch (Exception e)
        {
            Plugin.Log.LogError($"Aces come without drones: {e}");
        }
    }

    private static bool NearPlayer(Aircraft ace) =>
        UnitRegistry.allUnits.Any(unit => unit is Aircraft other && !other.disabled && other.Player != null && FastMath.InRange(other.GlobalPosition(), ace.GlobalPosition(), Near));

    // ---------- how they arrive and leave ----------

    /// <summary>From the plugin's own update. One drone at a time, and none while the squadron's intro is on the screen.</summary>
    internal static void Tick()
    {
        if (waiting.Count == 0) return;
        float now = Time.timeSinceLevelLoad;
        // Another mission has begun.
        if (ReferenceEquals(waiting[0].Ace, null) || waiting[0].Ace == null || waiting[0].From > now + After + 1f) { waiting.RemoveAt(0); return; }
        if (now < waiting[0].From || now < next && next < now + 5f || intro()) return;
        next = now + Apart;
        try
        {
            Next();
        }
        catch (Exception e)
        {
            Plugin.Log.LogError($"An ace's drone didn't come: {e}");
        }
    }

    private static void Next()
    {
        Waiting one = waiting[0];
        waiting.RemoveAt(0);
        if (one.Ace == null || one.Ace.disabled || one.Ace.NetworkHQ == null || leaving(one.Ace)) return;
        var (key, kind, _, name, _) = Wingmen.Choices[one.Choice];
        AircraftDefinition drone = Wingmen.Definition(key);
        FactionHQ side = one.Ace.NetworkHQ;
        StandardLoadout ready = drone.aircraftParameters.GetRandomStandardLoadout(drone, side);
        Loadout arms = Drones.Arms(drone, kind) ?? ready?.loadout;
        Vector3 ahead = one.Ace.transform.forward, speed = ahead * one.Ace.speed;
        Quaternion heading = Quaternion.LookRotation(ahead, Vector3.up);
        GlobalPosition at = Free(one.Ace.GlobalPosition(), heading);
        Aircraft made = NetworkSceneSingleton<Spawner>.i.SpawnAircraft(null, drone.unitPrefab, arms?.Clone(), ready?.FuelRatio ?? drone.aircraftParameters.DefaultFuelLevel,
            new LiveryKey(drone.aircraftParameters.GetRandomLiveryForFaction(side.faction)), at, heading, speed, null, side, null, Skill(one.Tier), 1f);
        if (made == null) { Plugin.Log.LogWarning($"{name} for an ace: the game made none."); return; }
        with.Add((made, one.Ace));
        Fleet.Join(made, one.Ace, kind);
    }

    /// <summary>Below the aces of the same tier, who have 1.5 to 2.5.</summary>
    internal static float Skill(int tier) => tier <= 1 ? 1f : tier == 2 ? 1.5f : 2f;

    private static GlobalPosition Free(GlobalPosition ace, Quaternion heading)
    {
        // Level, so that a climbing or diving ace doesn't put them into the ground.
        Quaternion level = Quaternion.Euler(0f, heading.eulerAngles.y, 0f);
        foreach (Vector3 place in Places)
        {
            GlobalPosition at = ace + level * place;
            if (!UnitRegistry.allUnits.Any(unit => unit is Aircraft other && !other.disabled && FastMath.InRange(other.GlobalPosition(), at, Room))) return at;
        }
        return ace + level * (Places[0] + Vector3.up * 400f);
    }

    /// <summary>The mod takes an ace out of the game that has reached the edge of the map. Its drones go the same way.</summary>
    private static void BeforeRemoval(Aircraft __0)
    {
        if (ReferenceEquals(__0, null)) return;
        foreach (var one in with.Where(one => ReferenceEquals(one.Ace, __0)).ToArray())
        {
            with.Remove(one);
            if (one.Drone == null || one.Drone.disabled || one.Drone.Player != null) continue;
            Plugin.Log.LogInfo($"{one.Drone.definition.unitName} leaves with its ace.");
            despawn.Invoke(null, new object[] { one.Drone, one.Drone.definition.unitName });
        }
    }

    private static void Forget() => with.RemoveAll(one => one.Drone == null || one.Drone.disabled);
}
