using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using NuclearOption.SavedMission;
using UnityEngine;

namespace MissionWingmen;

/// <summary>Who is a wingman, and where the ones without a target should be.</summary>
internal static class Wingmen
{
    /// <summary>How far ahead of the player wingmen look for the enemy, and how wide they circle there, in metres.</summary>
    private const float HelicopterLead = 3000f, JetLead = 15000f, HelicopterCircle = 500f, JetCircle = 3000f;

    private const string OurMissions = "Modpack ";

    internal sealed class Wingman
    {
        internal GlobalPosition Steer;
        internal float Height;
        internal bool IsNear;
        internal float NextThought = float.NegativeInfinity;
        internal Unit LastTarget;
    }

    private static readonly ConditionalWeakTable<Aircraft, Wingman> known = new ConditionalWeakTable<Aircraft, Wingman>();
    private static readonly HashSet<string> placed = new HashSet<string>();
    private static readonly List<MissionPosition.PositionResult> goals = new List<MissionPosition.PositionResult>();
    private static Mission placedFor;

    /// <summary>The wingman in this aircraft, or null: it must be one that a modpack mission placed on a side with players.</summary>
    internal static Wingman Of(Aircraft aircraft)
    {
        if (!Plugin.IsOn || aircraft == null || aircraft.disabled || aircraft.Player != null) return null;
        if (aircraft.NetworkHQ == null || aircraft.NetworkHQ.factionPlayers.Count == 0 || !IsPlaced(aircraft.UniqueName)) return null;
        return known.GetOrCreateValue(aircraft);
    }

    private static bool IsPlaced(string name)
    {
        Mission mission = MissionManager.CurrentMission;
        if (mission != placedFor)
        {
            placedFor = mission;
            placed.Clear();
            if (mission?.Name != null && mission.Name.StartsWith(OurMissions, StringComparison.Ordinal))
                foreach (SavedAircraft aircraft in mission.aircraft) placed.Add(aircraft.UniqueName);
        }
        return !string.IsNullOrEmpty(name) && placed.Contains(name);
    }

    /// <summary>Whether it has anything left to fight with. Transports never have, so they keep the game's own ways.</summary>
    internal static bool IsArmed(Aircraft aircraft)
    {
        foreach (WeaponStation station in aircraft.weaponStations)
            if (station.Ammo > 0 && !station.Cargo && station.WeaponInfo != null && !station.WeaponInfo.troops) return true;
        return false;
    }

    /// <summary>
    /// Decides once a second where to fly. Returns false when no player of the side has an aircraft: then the game's own way, to the
    /// nearest objective, is the right one.
    /// </summary>
    internal static bool Think(Wingman wingman, Aircraft aircraft, bool isHelicopter)
    {
        if (Time.timeSinceLevelLoad < wingman.NextThought && Time.timeSinceLevelLoad > wingman.NextThought - 2f) return wingman.Height > 0f;
        wingman.NextThought = Time.timeSinceLevelLoad + 1f;
        wingman.Height = 0f;
        Aircraft player = NearestPlayer(aircraft);
        if (player == null) return false;

        GlobalPosition self = aircraft.GlobalPosition(), leader = player.GlobalPosition();
        (float x, float z) station = (leader.x, leader.z);
        // Only what the player sees on the map too, so that wingmen don't give a surprise away.
        MissionPosition.GetAllPositionsResults(aircraft.NetworkHQ, leader, false, goals);
        float nearest = float.MaxValue;
        foreach (MissionPosition.PositionResult goal in goals)
            if (goal.Distance < nearest)
            {
                nearest = goal.Distance;
                station = Station.Ahead((leader.x, leader.z), (goal.Position.x, goal.Position.z), isHelicopter ? HelicopterLead : JetLead);
            }

        float circle = isHelicopter ? HelicopterCircle : JetCircle;
        // Two wingmen, such as Owl 2 and Owl 3, share a station. Turning opposite ways at different heights keeps them apart.
        bool isEven = aircraft.UniqueName[aircraft.UniqueName.Length - 1] % 2 == 0;
        (float x, float z) steer = Station.Steer((self.x, self.z), station, circle, isEven);
        float x = self.x - station.x, z = self.z - station.z;
        wingman.IsNear = x * x + z * z < 4f * circle * circle;
        wingman.Height = isHelicopter
            ? Mathf.Clamp(player.radarAlt, 25f, 120f) + (isEven ? 15f : 0f)
            : Mathf.Clamp(player.radarAlt, 150f, 6000f) + (isEven ? 150f : 0f);
        wingman.Steer = new GlobalPosition(steer.x, self.y, steer.z);
        return true;
    }

    private static Aircraft NearestPlayer(Aircraft aircraft)
    {
        Aircraft nearest = null;
        float best = float.MaxValue;
        foreach (Aircraft other in UnitRegistry.allAircraft)
        {
            if (other == null || other.disabled || other.Player == null || other.NetworkHQ != aircraft.NetworkHQ) continue;
            float distance = FastMath.SquareDistance(other.GlobalPosition(), aircraft.GlobalPosition());
            if (distance >= best) continue;
            best = distance;
            nearest = other;
        }
        return nearest;
    }
}
