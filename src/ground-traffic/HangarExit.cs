using System.Collections.Generic;
using UnityEngine;

namespace GroundTraffic;

/// <summary>
/// Lets a computer-flown aircraft pass through the walls and doors of its own hangar until it is out. A B-1B is longer and
/// taller than its hangar. Its mod lets it pass, but the game forgets that when it joins an aircraft's parts into one
/// body, as it does with every aircraft far from the camera. The physics then threw the bomber out of the wall, and broke it.
/// The ground isn't part of a hangar, and wheels find a hangar's floor in another way.
/// </summary>
internal static class HangarExit
{
    /// <summary>The game finishes joining the parts at the end of the frame, so once is not enough.</summary>
    private const int FramesToRepeat = 3;

    /// <summary>Weapons can arrive a little after their aircraft.</summary>
    private const float Interval = 1f;

    /// <summary>Half the depth of the deepest hangar and some room to spare, on top of the aircraft's own length.</summary>
    private const float Margin = 30f;

    private const float AirborneHeight = 15f;

    private sealed class Leaving
    {
        internal Aircraft Aircraft;
        internal Hangar Hangar;
        internal int RepeatUntilFrame;
        internal float NextTime;
        internal readonly HashSet<Collider> Body = new HashSet<Collider>();
        internal Collider[] Walls;
    }

    private static readonly List<Leaving> leaving = new List<Leaving>();

    /// <summary>To be called whenever the game has joined or separated an aircraft's parts, which it also does at the start.</summary>
    internal static void AfterPhysicsChange(Aircraft aircraft)
    {
        if (!Plugin.IsOn || aircraft.Player != null) return;
        Leaving entry = leaving.Find(one => one.Aircraft == aircraft);
        if (entry == null)
        {
            Hangar hangar = aircraft.NetworkspawningHangar;
            if (hangar == null || hangar.parentAirbase == null || hangar.parentAirbase.AttachedAirbase || IsOut(aircraft, hangar)) return;
            leaving.Add(entry = new Leaving { Aircraft = aircraft, Hangar = hangar, Walls = hangar.GetComponentsInChildren<Collider>(true) });
        }
        entry.RepeatUntilFrame = Time.frameCount + FramesToRepeat;
    }

    /// <summary>To be called before each step of the physics.</summary>
    internal static void Update()
    {
        for (int i = leaving.Count - 1; i >= 0; i--)
        {
            Leaving entry = leaving[i];
            if (entry.Aircraft == null || entry.Hangar == null)
            {
                leaving.RemoveAt(i);
            }
            else if (entry.Aircraft.disabled || !Plugin.IsOn || IsOut(entry.Aircraft, entry.Hangar))
            {
                Ignore(entry, false);
                leaving.RemoveAt(i);
            }
            else if (Time.frameCount <= entry.RepeatUntilFrame || Time.timeSinceLevelLoad >= entry.NextTime)
            {
                entry.NextTime = Time.timeSinceLevelLoad + Interval;
                FindBody(entry);
                Ignore(entry, true);
            }
        }
    }

    private static bool IsOut(Aircraft aircraft, Hangar hangar) =>
        aircraft.radarAlt > AirborneHeight
        || Vector3.Distance(aircraft.transform.position, hangar.GetSpawnTransform().position) > aircraft.definition.length + Margin;

    /// <summary>Parts that move on their own are no longer below the aircraft in the scene.</summary>
    private static void FindBody(Leaving entry)
    {
        entry.Body.Clear();
        entry.Body.UnionWith(entry.Aircraft.GetComponentsInChildren<Collider>());
        if (entry.Aircraft.simplePhysics) return;
        foreach (UnitPart part in entry.Aircraft.partLookup)
            if (part != null && !part.IsDetached()) entry.Body.UnionWith(part.GetComponentsInChildren<Collider>());
    }

    private static void Ignore(Leaving entry, bool ignore)
    {
        foreach (Collider wall in entry.Walls)
        {
            if (!IsSolid(wall)) continue;
            foreach (Collider part in entry.Body)
                if (IsSolid(part)) Physics.IgnoreCollision(part, wall, ignore);
        }
    }

    private static bool IsSolid(Collider collider) =>
        collider != null && collider.enabled && !collider.isTrigger && collider.gameObject.activeInHierarchy;
}
