using System;
using System.Linq;
using UnityEngine;

namespace BlackWidow;

/// <summary>The nozzle flaps, which open for the afterburner, and the cover over the gun, which opens while it fires.</summary>
public sealed class Covers : MonoBehaviour
{
    private const float FlapsOpen = 9f, FlapSpeed = 18f, GunOpen = 75f, GunSpeed = 400f, GunHold = 0.75f;

    [SerializeField] private Aircraft aircraft;
    [SerializeField] private Transform[] flaps = Array.Empty<Transform>();
    [SerializeField] private Transform gun;

    private float flap, cover;
    private WeaponStation station;

    internal void Set(Aircraft owner, Transform[] nozzleFlaps, Transform gunCover)
    {
        aircraft = owner;
        flaps = nozzleFlaps;
        gun = gunCover;
    }

    private void LateUpdate()
    {
        float throttle = aircraft.Ignition ? aircraft.GetInputs().throttle : 0f;
        if (Move(ref flap, Mathf.InverseLerp(0.85f, 1f, throttle) * FlapsOpen, FlapSpeed))
            foreach (Transform one in flaps)
                if (one != null) one.localRotation = Quaternion.Euler(flap, 0f, 0f);

        station ??= aircraft.weaponStations.FirstOrDefault(candidate => candidate.WeaponInfo != null && candidate.WeaponInfo.gun);
        bool firing = station != null && station.LastFiredTime > 0f && Time.timeSinceLevelLoad - station.LastFiredTime < GunHold;
        if (Move(ref cover, firing ? GunOpen : 0f, GunSpeed) && gun != null) gun.localRotation = Quaternion.Euler(0f, 0f, cover);
    }

    /// <summary>Turns towards an angle, and says whether anything changed.</summary>
    private static bool Move(ref float angle, float wanted, float speed)
    {
        if (Mathf.Approximately(angle, wanted)) return false;
        angle = Mathf.MoveTowards(angle, wanted, speed * Time.deltaTime);
        return true;
    }
}
