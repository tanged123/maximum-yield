using System;
using System.Collections.Generic;
using System.Linq;
using NuclearOption.Networking;
using UnityEngine;
using Random = UnityEngine.Random;

namespace PalisadeFixes;

/// <summary>
/// Fights an AC-91 that no player flies. The mod's own pilot holds the circle and uses the flares, the game's turrets aim the lasers, and
/// the mod's escort leads the drones. This launches the drones and takes them back, fires the missiles, points the jammers, switches off
/// what is shot to pieces, and decides when the ship is lost. Only the host does any of it.
/// </summary>
public sealed class Captain : MonoBehaviour
{
    /// <summary>Seconds between two looks around.</summary>
    private const float Every = 0.5f;

    /// <summary>Metres. Drones start when an enemy aircraft is this near, and some are always out.</summary>
    private const float DronesFrom = 70000f;
    private const int Patrol = 8;

    /// <summary>Seconds without an enemy aircraft until the drones beyond the patrol come back, and the fuel at which any of them does.</summary>
    private const float Calm = 120f, LowFuel = 0.25f;

    /// <summary>Below this many frames a second only this many drones are launched.</summary>
    private const float SlowFrames = 30f;
    private const int OutWhenSlow = 12;

    /// <summary>It can't stay up on fewer engines than three.</summary>
    internal const int EnginesToLose = 5;

    private const float JamWithin = 45000f;

    /// <summary>A launcher in the hull. It works until its part of the hull is at zero or gone.</summary>
    private sealed class Launcher
    {
        internal string Name, Part;
        internal Vector3 At;
        internal int Full, Left;
        internal float Interval, Reload, Next, NextRound;
        internal bool Lost;
    }

    private readonly Launcher[] strike =
    {
        new Launcher { Name = "Port strike launcher", Part = "PLENUM.P", At = new Vector3(-42f, 10f, 20f), Full = 8, Interval = 1.5f, Reload = 120f },
        new Launcher { Name = "Starboard strike launcher", Part = "PLENUM.S", At = new Vector3(42f, 10f, 20f), Full = 8, Interval = 1.5f, Reload = 120f }
    };

    private readonly Launcher[] defence =
    {
        new Launcher { Name = "Port air defence launcher", Part = "ROOT.P", At = new Vector3(-70f, 6f, -2f), Full = 16, Interval = 7f, Reload = 60f },
        new Launcher { Name = "Starboard air defence launcher", Part = "ROOT.S", At = new Vector3(70f, 6f, -2f), Full = 16, Interval = 7f, Reload = 60f },
        new Launcher { Name = "Stern air defence launcher", Part = "STERN", At = new Vector3(0f, 8f, -36f), Full = 16, Interval = 7f, Reload = 60f }
    };

    private static readonly string[] bayParts = { "BAY.P", "BAY.S" };

    /// <summary>The wings hold it up. Losing one of these is the end.</summary>
    private static readonly string[] vital = { "PLENUM.P", "PLENUM.S", "ROOT.P", "ROOT.S", "MID.P", "MID.S" };

    private const string AtShips = "AShM1", AtLand = "AShM2", CloseIn = "AAM2", FarOut = "AAM4";

    private Aircraft plane;
    private Component ship;
    private Dictionary<string, AeroPart> parts;
    private readonly HashSet<string> lost = new HashSet<string>();
    private readonly List<Unit> jammed = new List<Unit>();
    private float next, lastEnemy, frame = 1f / 60f, nextSalvo, nextDrone, nextReport;
    private readonly Dictionary<string, int> fired = new Dictionary<string, int>();
    private int salvoLeft;
    private Unit salvoAt;
    private bool on = true;

    /// <summary>Asks at the main menu for all that a fight needs by name, so that a wrong name shows in the log before one starts.</summary>
    internal static void Check(Dictionary<string, AeroPart> parts)
    {
        string[] missing = new[] { AtShips, AtLand, CloseIn, FarOut }.Where(key => !(Encyclopedia.Lookup.TryGetValue(key, out UnitDefinition one) && one is MissileDefinition && one.unitPrefab != null))
            .Concat(vital.Concat(bayParts).Append("STERN").Where(part => !parts.ContainsKey(part))).ToArray();
        if (missing.Length > 0) throw new KeyNotFoundException(string.Join(", ", missing));
    }

    private void Start()
    {
        plane = GetComponent<Aircraft>();
        parts = Refit.Parts(plane);
        foreach (Launcher one in strike.Concat(defence)) one.Left = one.Full;
        nextSalvo = Time.timeSinceLevelLoad + 30f;
    }

    private bool Commands => on && plane != null && plane.networked && plane.IsServer && !plane.disabled && plane.NetworkHQ != null && plane.Player == null;

    private void Update()
    {
        if (!Commands) return;
        frame = Mathf.Lerp(frame, Time.unscaledDeltaTime, 0.02f);
        try
        {
            Jam();
            float now = Time.timeSinceLevelLoad;
            if (now < next) return;
            next = now + Every;
            Look(now);
        }
        catch (Exception e)
        {
            on = false;
            Plugin.Log.LogError($"The AC-91's crew gives up, so it only flies its circle: {e}");
        }
    }

    private void Look(float now)
    {
        if (ship == null && (ship = Ship.Of(plane)) == null) return;
        if (Damage()) return;
        if (plane.radarAlt < 200f) return; // not while a mission still sets it up
        var air = new List<(Aircraft Unit, float Distance)>();
        var ground = new List<(Unit Unit, TrackingInfo Track, float Distance)>();
        jammed.Clear();
        foreach (TrackingInfo track in plane.NetworkHQ.trackingDatabase.Values)
        {
            if (!track.TryGetUnit(out Unit unit) || unit.disabled || unit.NetworkHQ == null || unit.NetworkHQ == plane.NetworkHQ) continue;
            float distance = FastMath.Distance(track.lastKnownPosition, plane.GlobalPosition());
            if (unit is Aircraft flyer) { if (flyer.radarAlt > 20f) air.Add((flyer, distance)); }
            else if (unit is global::Ship || unit is Building || unit is GroundVehicle) ground.Add((unit, track, distance));
        }
        air.Sort((a, b) => a.Distance.CompareTo(b.Distance));
        if (air.Count > 0 && air[0].Distance < DronesFrom) lastEnemy = now;
        Report(now);
        Drones(now);
        Defend(now, air);
        Strike(now, ground);
        jammed.AddRange(air.Where(one => one.Distance < JamWithin).Select(one => (Unit)one.Unit)
            .Concat(ground.Where(one => one.Distance < JamWithin && one.Unit.radar != null).OrderBy(one => one.Distance).Select(one => one.Unit)).Take(2));
        if (plane.GetFuelLevel() < 0.35f) foreach (FuelTank tank in plane.GetFuelTanks()) tank.Refuel(0.6f); // it stays up as long as the battle does
    }

    /// <summary>How the fight goes, every half minute while an enemy aircraft is near. Its numbers are set by what these lines say.</summary>
    private void Report(float now)
    {
        if (now < nextReport || lastEnemy <= 0f || now - lastEnemy > Calm) return;
        nextReport = now + 30f;
        object[] bays = Ship.Bays(ship);
        if (bays.Any(bay => bay == null)) return;
        List<float> away = bays.SelectMany(Bay.Wing).Where(one => one != null && !one.disabled).Select(one => FastMath.Distance(one.GlobalPosition(), plane.GlobalPosition()) / 1000f).ToList();
        PointDefence lasers = GetComponent<PointDefence>();
        string shots = string.Join(", ", fired.Select(one => one.Value + " " + one.Key));
        Plugin.Log.LogInfo($"{plane.definition.unitName} at {now:0} s: {away.Count} drones out, the farthest at {(away.Count > 0 ? away.Max() : 0f):0} km, {bays.Sum(Bay.Stock)} aboard; fired {(shots == "" ? "nothing" : shots)}; lasers burned for {lasers?.Seconds ?? 0f:0} s, {lasers?.Missiles ?? 0} missiles shot down; {1f / frame:0} frames a second.");
    }

    // ---------- what is left of it ----------

    private bool Gone(string part) => !parts.TryGetValue(part, out AeroPart one) || one == null || one.IsDetached() || one.hitPoints <= 0f;
    private bool Off(string part) => !parts.TryGetValue(part, out AeroPart one) || one == null || one.IsDetached();

    /// <summary>True once the ship is lost.</summary>
    private bool Damage()
    {
        foreach (Launcher one in strike.Concat(defence)) one.Lost |= News(one.Part, one.Name);
        foreach (string bay in bayParts) News(bay, bay == "BAY.P" ? "Port hangar" : "Starboard hangar");
        foreach (var laser in Refit.Lasers)
            if (News(laser.Part, laser.Name) && lost.Add(laser.Name + " off")) Silence(laser.Name);
        int engines = parts.Keys.Where(name => Refit.Kind(name) == "ENGINE").Count(name => News(name, "Engine " + name.Substring(7)));
        string torn = vital.FirstOrDefault(Off);
        if (engines < EnginesToLose && torn == null) return false;
        Plugin.Log.LogInfo($"{plane.definition.unitName} is lost at {Time.timeSinceLevelLoad:0} s: {(torn != null ? torn + " broke off" : engines + " engines are out")}.");
        plane.DisableUnit();
        return true;
    }

    /// <summary>Whether this part is out of action, with a blast and a line in the log the first time.</summary>
    private bool News(string part, string name)
    {
        if (!Gone(part)) return false;
        if (!lost.Add(name)) return true;
        Plugin.Log.LogInfo($"{plane.definition.unitName}: {name} is destroyed.");
        if (parts.TryGetValue(part, out AeroPart one) && one != null) Blasts.Medium(one.CenterOfMass != null ? one.CenterOfMass.position : one.transform.position);
        return true;
    }

    private void Silence(string station)
    {
        HardpointSet set = plane.weaponManager.hardpointSets.FirstOrDefault(one => one.name == station);
        GameObject mount = set?.hardpoints[0].GetSpawnedPrefab();
        if (mount == null) return;
        foreach (Turret turret in mount.GetComponentsInChildren<Turret>()) turret.DestroyTurret();
        foreach (Weapon weapon in mount.GetComponentsInChildren<Weapon>()) weapon.enabled = false;
    }

    private bool RadarWorks => plane.radar != null && plane.radar.IsOperational() && !(plane.radar is Radar radar && radar.IsJammed());

    // ---------- drones ----------

    private void Drones(float now)
    {
        if (now < nextDrone) return;
        nextDrone = now + 2f;
        object[] bays = Ship.Bays(ship);
        if (bays.Any(bay => bay == null)) return;
        bool fight = now - lastEnemy < Calm && lastEnemy > 0f;
        int most = Mathf.Min(fight ? Launches.Most.Value : Patrol, frame > 1f / SlowFrames ? OutWhenSlow : int.MaxValue);
        int room = most - Launches.Out(ship);
        // The fuller hangar first, so both empty evenly.
        foreach (object bay in bays.OrderByDescending(Bay.Stock))
        {
            if (Bay.Busy(bay)) continue;
            Aircraft home = Bay.Wing(bay).Where(one => one.Player == null && one.LocalSim).OrderBy(one => one.GetFuelLevel())
                .FirstOrDefault(one => one.GetFuelLevel() < LowFuel || !fight && room < 0 || Hangars.IsEmptyMantis(one));
            if (home != null && Bay.TakeBack(bay, home) == null) room++;
            else if (room > 0 && Bay.Stock(bay) > 0 && Bay.Launch(bay) == null) room--;
        }
    }

    // ---------- missiles ----------

    /// <summary>A round comes back slowly: a long attack wears the ship down, but never leaves it without missiles for good.</summary>
    private static Launcher Ready(IEnumerable<Launcher> launchers, float now)
    {
        Launcher ready = null;
        foreach (Launcher one in launchers)
        {
            if (one.Lost) continue;
            if (one.Left >= one.Full) one.NextRound = now + one.Reload;
            else if (now >= one.NextRound) { one.Left++; one.NextRound = now + one.Reload; }
            if (one.Left > 0 && now >= one.Next && (ready == null || one.Left > ready.Left)) ready = one;
        }
        return ready;
    }

    /// <summary>At the nearest aircraft with fewer than two missiles on their way to it: Scimitars while the radar works, Scythes close in.</summary>
    private void Defend(float now, List<(Aircraft Unit, float Distance)> air)
    {
        const float NotNearer = 2500f, Close = 18000f, Far = 60000f;
        Launcher launcher = Ready(defence, now);
        if (launcher == null) return;
        float reach = RadarWorks ? Far : Close;
        foreach (var (target, distance) in air)
        {
            if (distance > reach) return;
            if (distance < NotNearer || !Worth(target, 2)) continue;
            Fire(launcher, now, distance < Close ? CloseIn : FarOut, target);
            return;
        }
    }

    /// <summary>Four at a time at the most valuable target in reach: AShM-300 at ships, AGM-99 at everything on land.</summary>
    private void Strike(float now, List<(Unit Unit, TrackingInfo Track, float Distance)> ground)
    {
        const float Pause = 50f, NotNearer = 8000f, ShipsWithin = 150000f, LandWithin = 80000f;
        if (salvoLeft == 0)
        {
            if (now < nextSalvo) return;
            salvoAt = ground.Where(one => one.Distance > NotNearer && one.Distance < (one.Unit is global::Ship ? ShipsWithin : LandWithin) && Worth(one.Unit, 4))
                .OrderByDescending(one => Mathf.Max(one.Unit.definition.value, 0.1f) / (1f + one.Distance / 50000f)).Select(one => one.Unit).FirstOrDefault();
            nextSalvo = now + (salvoAt == null ? 5f : Pause);
            if (salvoAt == null) return;
            salvoLeft = salvoAt is global::Ship ? 4 : 2;
        }
        if (salvoAt == null || salvoAt.disabled) { salvoLeft = 0; return; }
        Launcher launcher = Ready(strike, now);
        if (launcher == null)
        {
            if (strike.All(one => one.Lost || one.Left == 0)) salvoLeft = 0;
            return;
        }
        Fire(launcher, now, salvoAt is global::Ship ? AtShips : AtLand, salvoAt);
        salvoLeft--;
    }

    private bool Worth(Unit target, int most) => plane.NetworkHQ.GetTrackingData(target.persistentID) is TrackingInfo track && track.missileAttacks < most;

    /// <summary>Thrown up out of the hull, clear of the fins, and then on its own.</summary>
    private void Fire(Launcher launcher, float now, string missile, Unit target)
    {
        var kind = (MissileDefinition)Encyclopedia.Lookup[missile];
        Vector3 from = plane.transform.TransformPoint(launcher.At + Vector3.right * Random.Range(-4f, 4f));
        Vector3 up = plane.transform.up, ahead = plane.transform.forward;
        NetworkSceneSingleton<Spawner>.i.SpawnMissile(kind, from, Quaternion.LookRotation(ahead + up * 0.6f, up), plane.rb.GetPointVelocity(from) + up * 30f, target, plane);
        fired[kind.unitName] = (fired.TryGetValue(kind.unitName, out int before) ? before : 0) + 1;
        launcher.Left--;
        launcher.Next = now + launcher.Interval;
    }

    // ---------- jamming ----------

    /// <summary>The game's own pods work only while they are fired, in every frame.</summary>
    private void Jam()
    {
        if (jammed.Count == 0) return;
        int pod = 0;
        foreach (WeaponStation station in plane.weaponStations)
        {
            if (station?.WeaponInfo == null || !station.WeaponInfo.jammer) continue;
            foreach (Weapon weapon in station.Weapons)
            {
                if (weapon == null || Gone(pod == 0 ? "ROOT.P" : "ROOT.S")) { pod++; continue; }
                Unit target = jammed[pod++ % jammed.Count];
                if (target == null || target.disabled) continue;
                weapon.SetTarget(target);
                weapon.Fire(plane, target, plane.rb.linearVelocity, station, target.GlobalPosition());
            }
        }
    }
}
