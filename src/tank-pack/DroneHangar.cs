using System.Linq;
using HarmonyLib;
using NuclearOption.Networking;
using NuclearOption.SavedMission;
using UnityEngine;

namespace TankPack;

/// <summary>
/// On a vehicle whose box is a hangar for drones. The game only expects hangars on ships and buildings, which leads to three
/// differences: an airbase on a vehicle has to be set up, the drone leaves in flight because there is no deck to take off from, and the truck
/// has to stand still and level.
/// </summary>
internal sealed class DroneHangar : MonoBehaviour
{
    /// <summary>The drones that fit in the box. The second one is another mod's.</summary>
    private static readonly string[] Drones = { "UCAV1", "P_MiniDrone1" };
    /// <summary>How much faster than its take-off speed a drone leaves, so that it flies at once.</summary>
    private const float Boost = 1.4f;
    /// <summary>Metres between the box and the drone's tail when it appears.</summary>
    private const float Gap = 2f;

    /// <summary>Between two launches, in seconds.</summary>
    public float Wait;
    private Hangar hangar;
    private float ready;

    private void Awake()
    {
        hangar = GetComponent<Hangar>();
        // Not when the truck is built: other mods bring their drones later than that.
        Of.Hangar.Offers[hangar] = Drones.Select(key => Encyclopedia.Lookup.TryGetValue(key, out UnitDefinition drone) ? drone as AircraftDefinition : null).Where(d => d != null).ToArray();
    }

    internal static void Hook(Harmony harmony)
    {
        harmony.Patch(AccessTools.DeclaredMethod(typeof(Airbase), "OnStartServer"), prefix: new HarmonyMethod(typeof(DroneHangar), nameof(SetUp)));
        harmony.Patch(AccessTools.DeclaredMethod(typeof(Hangar), "CanSpawnAircraft"), postfix: new HarmonyMethod(typeof(DroneHangar), nameof(OnlyWhenReady)));
        harmony.Patch(AccessTools.DeclaredMethod(typeof(Hangar), "SpawnAircraft"), prefix: new HarmonyMethod(typeof(DroneHangar), nameof(Launch)));
    }

    /// <summary>The game does this for ships as it makes them, and keeps airbases by name. A vehicle bought in a battle has none, so its number goes in.</summary>
    private static void SetUp(Airbase __instance)
    {
        if (!__instance.TryGetComponent(out DroneHangar _) || !__instance.TryGetAttachedUnit(out Unit truck)) return;
        __instance.SetupAttachedAirbase(truck);
        if (string.IsNullOrEmpty(truck.UniqueName)) __instance.SavedAirbase.UniqueName += truck.definition.jsonKey + " " + __instance.NetId;
    }

    private static void OnlyWhenReady(Hangar __instance, ref bool __result)
    {
        if (!__result || !__instance.TryGetComponent(out DroneHangar ours)) return;
        Unit truck = __instance.attachedUnit;
        __result = Time.timeSinceLevelLoad >= ours.ready && truck.speed < 1f && truck.transform.up.y > .9f;
    }

    /// <summary>In place of the game's method, for our trucks only: the same, but for the place and the speed.</summary>
    private static bool Launch(Hangar __instance, Player player, AircraftDefinition definition, Loadout loadout, float fuelLevel, LiveryKey livery, Transform ___spawnTransform)
    {
        if (!__instance.TryGetComponent(out DroneHangar ours)) return true;
        ours.ready = Time.timeSinceLevelLoad + ours.Wait;
        Vector3 ahead = ___spawnTransform.forward;
        GlobalPosition place = ___spawnTransform.GlobalPosition() + ahead * (definition.length * .5f + Gap);
        Vector3 speed = ahead * (definition.aircraftParameters.takeoffSpeed * Boost);
        Aircraft drone = NetworkSceneSingleton<Spawner>.i.SpawnAircraft(player, definition.unitPrefab, loadout, fuelLevel, livery, place, ___spawnTransform.rotation, speed, null, __instance.attachedUnit.NetworkHQ, null, 1f, .5f);
        if (loadout == null) drone.Networkloadout = drone.weaponManager.SelectAIAircraftWeapons(__instance.parentAirbase);
        Of.Hangar.Spawned[__instance] = drone.gameObject;
        return false;
    }
}
