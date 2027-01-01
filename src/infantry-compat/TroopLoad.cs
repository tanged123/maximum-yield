using System;
using System.Collections;
using System.Linq;
using HarmonyLib;
using UnityEngine;

namespace InfantryCompat;

/// <summary>
/// The game's own load of troops ("Infantry Squad", "Infantry x40") never leaves the aircraft: it counts for a capture while the
/// aircraft stands at a base, and fire only opens the door. With soldiers in the game, a player expects them to get out. So fire
/// also sends out one real squad for each press, off the ramp on the ground and by parachute in flight, as from the cargo panel.
/// Whoever is still aboard counts for a capture as before. Aircraft that the computer flies keep the game's way.
/// </summary>
internal static class TroopLoad
{
    internal const string SquadKey = "LEO_INF_STANDARD_SQUAD";

    /// <summary>NO Infantry opens parachutes for a squad that appears more than 8 m above the ground. A little more, as it starts below the aircraft.</summary>
    private const float DropAbove = 11f;

    /// <summary>Soldiers walk off below this height and speed. Between the two heights they stay aboard, or they would fall.</summary>
    private const float WalkOffBelow = 3f, WalkOffSpeed = 5f;

    private const float DoorSeconds = 10f, BetweenSquads = 1.5f;

    private static readonly AccessTools.FieldRef<Weapon, Hardpoint> HardpointOf = AccessTools.FieldRefAccess<Weapon, Hardpoint>("hardpoint");
    private static readonly AccessTools.FieldRef<MountedTroops, float> Strength = AccessTools.FieldRefAccess<MountedTroops, float>("captureStrength");
    private static readonly AccessTools.FieldRef<MountedTroops, float> Mass = AccessTools.FieldRefAccess<MountedTroops, float>("mass");
    private static readonly AccessTools.FieldRef<MountedTroops, bool> Capturing = AccessTools.FieldRefAccess<MountedTroops, bool>("captureActive");

    internal static void LetOut(Harmony harmony) =>
        harmony.Patch(Patching.Method(typeof(MountedTroops), nameof(MountedTroops.Fire)),
            postfix: Patching.Own(typeof(TroopLoad), nameof(Fired)));

    private static void Fired(Unit owner, WeaponStation weaponStation)
    {
        if (owner is not global::Aircraft aircraft || !aircraft.IsServer || aircraft.Player == null || aircraft.disabled) return;
        Door door = aircraft.GetComponent<Door>() ?? aircraft.gameObject.AddComponent<Door>();
        if (!door.Busy) door.StartCoroutine(door.SendOut(aircraft, weaponStation));
    }

    /// <summary>The squad nearest the tail goes first. The game always fires the first one of a station.</summary>
    private static MountedTroops Next(global::Aircraft aircraft, WeaponStation station) =>
        station.Weapons.OfType<MountedTroops>().Where(troops => troops != null && Strength(troops) > 0f && troops.IsAttached())
            .OrderBy(troops => aircraft.transform.InverseTransformPoint(troops.transform.position).z).FirstOrDefault();

    /// <summary>The seats are empty: no weight, no capture, no ammunition, nobody to see.</summary>
    internal static void Empty(Unit aircraft, MountedTroops troops)
    {
        if (Capturing(troops)) aircraft.ModifyCaptureStrength(-Strength(troops));
        float men = troops.ammo * troops.info.massPerRound;
        HardpointOf(troops).ModifyMass(-men);
        Mass(troops) -= men;
        Strength(troops) = 0f;
        troops.ammo = 0;
        foreach (Renderer renderer in troops.GetComponentsInChildren<Renderer>(true)) renderer.enabled = false;
    }

    /// <summary>On the aircraft, so that it ends with it.</summary>
    private sealed class Door : MonoBehaviour
    {
        internal bool Busy { get; private set; }

        internal IEnumerator SendOut(global::Aircraft aircraft, WeaponStation station)
        {
            Busy = true;
            try
            {
                MountedTroops troops = Next(aircraft, station);
                if (troops == null) yield break;
                BayDoor door = HardpointOf(troops).bayDoors?.FirstOrDefault(bay => bay != null);
                for (float waited = 0f; door != null && !door.IsOpen() && waited < DoorSeconds; waited += Time.deltaTime) yield return null;
                yield return new WaitForFixedUpdate();
                if (aircraft.disabled || troops == null || !troops.IsAttached()) yield break;
                bool inFlight = aircraft.radarAlt > DropAbove;
                if (!inFlight && (aircraft.radarAlt > WalkOffBelow || aircraft.speed > WalkOffSpeed)) yield break;
                if (!Encyclopedia.Lookup.TryGetValue(SquadKey, out var found) || found is not UnitDefinition squad) yield break;
                Spawn(aircraft, squad, door != null ? door.transform.position : troops.transform.position, door is CargoRamp, inFlight);
                Empty(aircraft, troops);
                station.AccountAmmo();
                station.Updated();
                yield return new WaitForSeconds(BetweenSquads);
            }
            finally
            {
                Busy = false;
            }
        }
    }

    private static void Spawn(global::Aircraft aircraft, UnitDefinition squad, Vector3 door, bool ramp, bool inFlight)
    {
        Transform body = aircraft.transform;
        float side = body.InverseTransformPoint(door).x;
        Vector3 away = ramp || Mathf.Abs(side) < 0.3f ? -body.forward : body.right * Mathf.Sign(side);
        Vector3 velocity = inFlight ? aircraft.rb.linearVelocity + away * 5f : Vector3.zero;
        Vector3 place = door + away * (inFlight ? 5f : 3f);
        Unit unit = NetworkSceneSingleton<Spawner>.i.SpawnUnit(squad, place, Quaternion.LookRotation(away, body.up), velocity, aircraft, aircraft.Player);
        if (unit is not GroundVehicle soldiers) return;
        if (inFlight)
        {
            soldiers.rb.linearVelocity = velocity;
            Cargo.KeepApart(soldiers, aircraft);
            soldiers.RpcAirdrop(aircraft);
            return;
        }
        Orders.PutOnGround(soldiers);
        soldiers.DeployFromRamp(aircraft);
    }
}
