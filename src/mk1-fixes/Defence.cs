using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace Mk1Fixes;

/// <summary>
/// The BML-U as a shield: it fires a few of its small missiles by itself at each missile that homes in on the aircraft, and steers
/// every one of them that is after a missile, also those that the pilot fired. The game's own steering turns them by about 6 degrees
/// a second, far too slow to meet something at Mach 2. An opened salvo is one of the pilot's, and the next one waits for the
/// usual pause. Only the computer that runs the match does any of this.
/// </summary>
internal sealed class Defence : MonoBehaviour
{
    /// <summary>Small missiles fired at each threat, and the seconds between two of them.</summary>
    internal const int PerThreat = 4;
    internal const float Apart = 0.12f;

    /// <summary>It fires when a threat would arrive within so many seconds and is within so many metres.</summary>
    internal const float Warning = 7f, Reach = 7000f;

    /// <summary>How sharply the small missiles turn: in degrees per second, and in g at speed.</summary>
    internal const float TurnRate = 200f, TurnLoad = 70f;

    /// <summary>In metres: they go off as they pass within this.</summary>
    internal const float Fuse = 12f;

    /// <summary>Seconds they fly straight out of their cells, and after which one without a threat ends itself.</summary>
    private const float Clear = 0.3f, Leftover = 1.5f;

    private const float ScanEvery = 0.2f;

    private sealed class Interceptor { internal Missile Self, Threat; internal float Alone; }

    private static Type launcher;
    private static FieldInfo origins, speed, prefabField, definitionField;
    private static MethodInfo hole;
    private static bool failed;

    internal static bool On = true;

    private readonly List<Interceptor> flying = new();
    private readonly List<Missile> threats = new();
    private Weapon weapon;
    private float nextScan, nextShot;
    private int cells, turn;

    internal static string Find(Assembly mod)
    {
        launcher = mod.GetType("PWMk1.Weapons.BMLWeapon");
        if (launcher == null) return "no BMLWeapon";
        origins = AccessTools.DeclaredField(launcher, "groupOrigins");
        speed = AccessTools.DeclaredField(launcher, "launchSpeed");
        prefabField = AccessTools.DeclaredField(launcher, "missilePrefab");
        definitionField = AccessTools.DeclaredField(launcher, "missile");
        hole = AccessTools.DeclaredMethod(launcher, "GetHoleTransform");
        if (origins?.FieldType != typeof(Transform[]) || speed?.FieldType != typeof(float) || prefabField?.FieldType != typeof(GameObject) || definitionField?.FieldType != typeof(MissileDefinition)) return "no BMLWeapon.groupOrigins";
        return hole?.GetParameters().Length != 6 ? "no BMLWeapon.GetHoleTransform" : null;
    }

    /// <summary>Every aircraft's launcher is a copy of this prefab. Safe to do again.</summary>
    internal static void Prepare(GameObject prefab)
    {
        Component found = prefab == null ? null : prefab.GetComponentInChildren(launcher, true);
        if (found != null && found.GetComponent<Defence>() == null) found.gameObject.AddComponent<Defence>();
    }

    private void FixedUpdate()
    {
        try
        {
            weapon ??= (Weapon)GetComponent(launcher);
            if (weapon == null || weapon.attachedUnit is not Aircraft aircraft || aircraft == null || !aircraft.IsServer) return;
            if (Time.timeSinceLevelLoad >= nextScan)
            {
                nextScan = Time.timeSinceLevelLoad + ScanEvery;
                Scan(aircraft);
            }
            Steer(aircraft);
            if (On && threats.Count > 0 && Time.timeSinceLevelLoad >= nextShot && !aircraft.disabled && aircraft.Ignition) Shoot(aircraft);
        }
        catch (Exception problem)
        {
            if (!failed) Plugin.Log?.LogError($"The BML-U stopped defending by itself: {problem}");
            failed = true;
            enabled = false;
        }
    }

    private void Scan(Aircraft aircraft)
    {
        threats.Clear();
        foreach (Unit unit in UnitRegistry.allUnits)
        {
            if (unit is not Missile missile || missile == null || missile.disabled) continue;
            if (missile.ownerID == aircraft.persistentID)
            {
                // One of ours that the pilot sent after a missile.
                if (IsOurs(missile) && flying.All(one => one.Self != missile) && UnitRegistry.TryGetUnit(missile.targetID, out Unit target) && target is Missile wanted && Hostile(wanted, aircraft))
                    flying.Add(new Interceptor { Self = missile, Threat = wanted });
            }
            else if (missile.targetID == aircraft.persistentID && Hostile(missile, aircraft)
                     && Arrives(missile.transform.position - aircraft.transform.position, missile.rb.linearVelocity - aircraft.rb.linearVelocity) < Warning)
                threats.Add(missile);
        }
        threats.Sort((a, b) => Near(a, aircraft).CompareTo(Near(b, aircraft)));
    }

    private static float Near(Missile missile, Aircraft aircraft) => (missile.transform.position - aircraft.transform.position).sqrMagnitude;

    private static bool Hostile(Missile missile, Aircraft aircraft) => missile.NetworkHQ != aircraft.NetworkHQ;

    private bool IsOurs(Missile missile)
    {
        var definition = (MissileDefinition)definitionField.GetValue(weapon);
        GameObject prefab = definition != null ? definition.unitPrefab : (GameObject)prefabField.GetValue(weapon) ?? weapon.info?.weaponPrefab;
        return prefab != null && prefab.TryGetComponent(out Missile model) && missile.definition == model.definition;
    }

    /// <summary>Seconds until something at this place and speed, relative to us, is here. Endless if it is too far off or not coming.</summary>
    internal static float Arrives(Vector3 place, Vector3 speed)
    {
        float distance = place.magnitude, closing = -Vector3.Dot(place, speed) / Mathf.Max(distance, 1f);
        return distance > Reach || closing < 50f ? float.MaxValue : distance / closing;
    }

    private void Shoot(Aircraft aircraft)
    {
        Missile threat = threats.Find(one => one != null && !one.disabled && flying.Count(other => other.Threat == one) < PerThreat);
        if (threat == null || (cells <= 0 && !Open(aircraft))) return;
        cells--;
        nextShot = Time.timeSinceLevelLoad + Apart;
        var banks = (Transform[])origins.GetValue(weapon);
        int bank = Bank(banks, threat.transform.position);
        object[] found = { bank, turn++ % Tuning.CellsPerBank, Tuning.CellsPerBank, null, null, null };
        hole.Invoke(weapon, found);
        var definition = (MissileDefinition)definitionField.GetValue(weapon);
        Vector3 speedOut = aircraft.rb.linearVelocity + (Vector3)found[5] * (float)speed.GetValue(weapon);
        Spawner spawner = NetworkSceneSingleton<Spawner>.i;
        Missile made = definition != null
            ? spawner.SpawnMissile(definition, (Vector3)found[3], (Quaternion)found[4], speedOut, threat, aircraft)
            : spawner.SpawnMissile((GameObject)prefabField.GetValue(weapon) ?? weapon.info.weaponPrefab, (Vector3)found[3], (Quaternion)found[4], speedOut, threat, aircraft);
        flying.Add(new Interceptor { Self = made, Threat = threat });
        aircraft.NetworkHQ?.CmdUpdateTrackingInfo(threat.persistentID);
    }

    /// <summary>The launch bank nearest to where the threat comes from.</summary>
    internal static int Bank(Transform[] banks, Vector3 from)
    {
        int best = 0;
        float least = float.MaxValue;
        for (int i = 0; i < banks.Length; i++)
        {
            if (banks[i] == null) continue;
            float distance = (banks[i].position - from).sqrMagnitude;
            if (distance < least) (best, least) = (i, distance);
        }
        return best;
    }

    /// <summary>Opens a salvo for the defence, as a shot of the pilot would: one round less, and the pause begins.</summary>
    private bool Open(Aircraft aircraft)
    {
        if (weapon.ammo <= 0 || BurstMissiles.Left(BurstMissiles.LastFired(weapon), Time.timeSinceLevelLoad) > 0f) return false;
        WeaponStation station = aircraft.weaponStations.Find(one => one.Weapons.Contains(weapon));
        weapon.ammo--;
        cells = 4 * Tuning.CellsPerBank;
        BurstMissiles.LastFired(weapon) = Time.timeSinceLevelLoad;
        if (station == null) return true;
        BurstMissiles.Station(weapon) = station;
        station.UpdateLastFired(1);
        station.Reloading = true;
        station.Updated();
        return true;
    }

    private void Steer(Aircraft aircraft)
    {
        for (int i = flying.Count - 1; i >= 0; i--)
        {
            Interceptor one = flying[i];
            Missile self = one.Self;
            if (self == null || self.disabled)
            {
                flying.RemoveAt(i);
                continue;
            }
            if (one.Threat == null || one.Threat.disabled)
            {
                one.Threat = threats.Find(other => other != null && !other.disabled);
                if (one.Threat != null) self.SetTarget(one.Threat);
                else if ((one.Alone += Time.fixedDeltaTime) > Leftover)
                {
                    self.Detonate(self.rb.linearVelocity, hitArmor: false, hitTerrain: false);
                    flying.RemoveAt(i);
                }
                if (one.Threat == null) continue;
            }
            one.Alone = 0f;
            if (self.timeSinceSpawn < Clear) continue;
            Vector3 way = one.Threat.transform.position - self.transform.position, own = self.rb.linearVelocity, theirs = one.Threat.rb.linearVelocity;
            if (Passing(way, theirs - own, Time.fixedDeltaTime) < Fuse)
            {
                Missile threat = one.Threat;
                self.Arm();
                self.Detonate(-way, hitArmor: false, hitTerrain: false);
                threat.TakeDamage(1000f, 1000f, 1f, 0f, 0f, aircraft.persistentID);
                flying.RemoveAt(i);
                continue;
            }
            Vector3 turned = Turn(own, Meeting(way, theirs, own.magnitude + 40f), Time.fixedDeltaTime);
            self.rb.linearVelocity = turned;
            self.rb.angularVelocity = Vector3.zero;
            if (turned.sqrMagnitude > 1f) self.rb.MoveRotation(Quaternion.LookRotation(turned));
        }
    }

    /// <summary>How near something passes within the given time.</summary>
    internal static float Passing(Vector3 way, Vector3 relative, float time)
    {
        float when = Mathf.Clamp(-Vector3.Dot(way, relative) / Mathf.Max(relative.sqrMagnitude, 0.0001f), 0f, time);
        return (way + relative * when).magnitude;
    }

    /// <summary>The way to where something will be when we reach it at our speed.</summary>
    internal static Vector3 Meeting(Vector3 way, Vector3 theirs, float ours)
    {
        float a = theirs.sqrMagnitude - ours * ours, b = 2f * Vector3.Dot(way, theirs), c = way.sqrMagnitude, root = b * b - 4f * a * c, time = float.MaxValue;
        if (root >= 0f && Mathf.Abs(a) > 0.001f)
            foreach (float sign in new[] { 1f, -1f })
            {
                float when = (-b + sign * Mathf.Sqrt(root)) / (2f * a);
                if (when > 0f && when < time) time = when;
            }
        if (time == float.MaxValue) time = way.magnitude / Mathf.Max(ours, 1f);
        return way + theirs * Mathf.Min(time, 10f);
    }

    /// <summary>The speed turned towards a direction, as far as the limits allow in this time.</summary>
    internal static Vector3 Turn(Vector3 speed, Vector3 wanted, float time)
    {
        float size = speed.magnitude, rate = Mathf.Min(TurnRate * Mathf.Deg2Rad, 9.81f * TurnLoad / Mathf.Max(size, 1f));
        if (size < 0.01f || wanted.sqrMagnitude < 0.0001f) return speed;
        Vector3 now = speed / size, then = wanted.normalized, side = then - now * Vector3.Dot(now, then);
        float angle = Mathf.Acos(Mathf.Clamp(Vector3.Dot(now, then), -1f, 1f)), most = rate * time;
        if (angle <= most) return then * size;
        if (side.sqrMagnitude < 1e-6f) side = Mathf.Abs(now.y) < 0.9f ? Vector3.Cross(now, Vector3.up) : Vector3.Cross(now, Vector3.right); // right behind it
        return (now * Mathf.Cos(most) + side.normalized * Mathf.Sin(most)) * size;
    }
}
