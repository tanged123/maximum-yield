using System.Collections.Generic;
using UnityEngine;

namespace GroundTraffic;

/// <summary>
/// Lets a taxiing, computer-flown aircraft pass through a ground vehicle beside or in its way. Aircraft wait for vehicles
/// first, but one that is parked there never leaves, and air defences are parked beside taxiways on purpose. Two MiG-21Ks
/// were lost to the same kind of parked launcher at walking pace.
/// </summary>
internal static class VehiclePass
{
    /// <summary>Metres between the two, beyond their own sizes, at which they no longer collide, and at which they do again.</summary>
    private const float Near = 10f, Apart = 20f;

    /// <summary>Looks at each pair again this often, because weapons and parts come and go.</summary>
    private const float Interval = 1f;

    private sealed class Pair
    {
        internal Aircraft Aircraft;
        internal GroundVehicle Vehicle;
        internal float NextTime;
        internal readonly HashSet<Collider> Hull = new HashSet<Collider>(), Obstacle = new HashSet<Collider>();
    }

    private static readonly List<Pair> pairs = new List<Pair>();

    /// <summary>To be called about once a second for each taxiing aircraft and each vehicle in its surroundings.</summary>
    internal static void Look(Aircraft aircraft, GroundVehicle vehicle)
    {
        if (aircraft.Player != null || Gap(aircraft, vehicle) > Near || pairs.Exists(one => one.Aircraft == aircraft && one.Vehicle == vehicle)) return;
        pairs.Add(new Pair { Aircraft = aircraft, Vehicle = vehicle });
    }

    /// <summary>To be called before each step of the physics.</summary>
    internal static void Update()
    {
        for (int i = pairs.Count - 1; i >= 0; i--)
        {
            Pair pair = pairs[i];
            if (pair.Aircraft == null || pair.Vehicle == null)
            {
                pairs.RemoveAt(i);
                continue;
            }
            if (Time.timeSinceLevelLoad < pair.NextTime) continue;
            pair.NextTime = Time.timeSinceLevelLoad + Interval;
            bool isOver = !Plugin.IsOn || pair.Aircraft.disabled || pair.Vehicle.disabled || Gap(pair.Aircraft, pair.Vehicle) > Apart;
            if (!isOver)
            {
                Hulls.Find(pair.Aircraft, pair.Hull);
                Hulls.Find(pair.Vehicle, pair.Obstacle);
            }
            Hulls.Ignore(pair.Hull, pair.Obstacle, !isOver);
            if (isOver) pairs.RemoveAt(i);
        }
    }

    /// <summary>A lower bound for the distance between the two, whichever way they stand.</summary>
    private static float Gap(Aircraft aircraft, GroundVehicle vehicle) =>
        Gap(Vector3.Distance(aircraft.transform.position, vehicle.transform.position), aircraft.definition.length, aircraft.definition.width, vehicle.definition.length);

    internal static float Gap(float distance, float length, float width, float vehicleLength) =>
        distance - (Mathf.Max(length, width) + vehicleLength) * 0.5f;
}
