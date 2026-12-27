using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;
using Object = UnityEngine.Object;

namespace TankPack;

/// <summary>The weapons. Those of other mods are looked up in the running game, never copied into this one.</summary>
internal sealed partial class Build
{
    // ---- guns ----

    /// <param name="name">Null keeps the game's 130 mm gun as it is.</param>
    /// <param name="spread">Of the shells, in the game's own measure. Its tanks have 1.5 and 3.5.</param>
    internal void Cannon(string name, float pierce, float range, float reload, float spread, int rounds)
    {
        var gun = (Gun)weapon;
        if (name != null)
        {
            gun.info = Like(gun.info, name, 0, range);
            gun.info.pierceDamage = pierce;
        }
        Of.Gun.Reload[gun] = reload;
        Of.Gun.Spread[gun] = spread;
        Of.Gun.Magazines[gun] = rounds;
        Muzzles(gun, file.Shots);
    }

    internal void Railgun(string info, float range, float reload, int rounds)
    {
        WeaponInfo theirs = Info(info);
        var gun = (Gun)weapon;
        gun.info = Like(theirs, "Railgun", 0, range);
        // On its jet it is for things that stand still. A tank has to hit tanks on the move.
        TargetRequirements wanted = gun.info.targetRequirements;
        wanted.maxSpeed = 60f;
        gun.info.targetRequirements = wanted;
        gun.info.armorTierEffectiveness = 8f;
        Of.Gun.Reload[gun] = reload;
        Of.Gun.Spread[gun] = .6f;
        Of.Gun.Magazines[gun] = rounds;
        Gun jets = Resources.FindObjectsOfTypeAll<Gun>().FirstOrDefault(g => g.info == theirs && Of.Gun.Sounds[g]?.Length > 0);
        if (jets != null) Of.Gun.Sounds[gun] = Of.Gun.Sounds[jets];
        // No powder, no smoke.
        Of.Gun.Flashes[gun] = Of.Gun.Flashes[gun].Where(p => !p.name.Contains("moke")).ToArray();
        Muzzles(gun, file.Shots);
    }

    /// <summary>The Spearhead's missiles, launched through the gun.</summary>
    internal void GunMissiles(int count, float range)
    {
        Transform theirs = game["MBT1"].unitPrefab.transform.Find("MBT_turret/ATGM");
        GameObject tube = Object.Instantiate(theirs.gameObject, weapon.transform, false);
        tube.name = "gun missiles";
        tube.transform.localPosition = Vector3.zero;
        tube.transform.localRotation = Quaternion.identity;
        Bare(tube.transform);
        var launcher = tube.GetComponent<MissileLauncher>();
        launcher.attachedUnit = unit;
        launcher.info = Like(launcher.info, launcher.info.weaponName, 1500, range);
        Load(launcher, new[] { file.Shots[0] }, count, interval: 8, reload: 30);
        AddStation(launcher);
    }

    /// <summary>A gun and two missiles side by side.</summary>
    internal void GremlinWeapons()
    {
        var gun = (Gun)weapon;
        Muzzles(gun, file.Shots.Take(1).ToArray());
        Load(gun.GetComponentInChildren<MissileLauncher>(true), file.Shots.Skip(1).ToArray(), 2, interval: 8, reload: 45);
        Sees(3500);
    }

    /// <summary>Moves flash and smoke to our muzzles. Every further muzzle gets its own.</summary>
    private void Muzzles(Gun gun, Vector3[] shots)
    {
        var muzzles = new List<Transform>();
        var flashes = new List<ParticleSystem>();
        ParticleSystem[] first = Of.Gun.Flashes[gun];
        for (int i = 0; i < shots.Length; i++)
        {
            Transform muzzle = Child(gun.transform, "muzzle " + (i + 1));
            muzzle.localPosition = shots[i];
            muzzles.Add(muzzle);
            foreach (ParticleSystem flash in first)
            {
                ParticleSystem here = i == 0 ? flash : Object.Instantiate(flash.gameObject, flash.transform.parent, false).GetComponent<ParticleSystem>();
                // The recoiling barrel starts where the gun turns, so both count from the same point.
                here.transform.localPosition = shots[i];
                flashes.Add(here);
            }
        }
        Of.Gun.Muzzles[gun] = muzzles.ToArray();
        Of.Gun.Flashes[gun] = flashes.ToArray();
        SetGlobalParticles effects = root.GetComponent<SetGlobalParticles>();
        if (effects != null) Of.Effects.Systems[effects].AddRange(flashes.Skip(first.Length));
    }

    // ---- launchers ----

    /// <summary>The game's own thermobaric rockets, for a short range.</summary>
    internal void Rockets(string name, float from, float to, float interval, float reload)
    {
        var launcher = (MissileLauncher)weapon;
        launcher.info = Like(launcher.info, name, from, to);
        // They steer a little. So the tubes needn't point exactly, and stay clear of the hull.
        launcher.info.boresight = false;
        Load(launcher, file.Shots, file.Shots.Length, interval, reload);
        Tilts(6f, 30f);
    }

    /// <summary>Missiles of another mod, out of all our tubes.</summary>
    /// <param name="push">Speed they leave with, in m/s.</param>
    /// <param name="lowest">How far the launcher tilts up to fire, in degrees, at least and at most.</param>
    internal void Missiles(string key, float push, float interval, float reload, float lowest, float highest)
    {
        MissileDefinition missile = Missile(key, out WeaponInfo info);
        var launcher = (MissileLauncher)weapon;
        launcher.missile = missile;
        launcher.info = info;
        Load(launcher, file.Shots, file.Shots.Length, interval, reload);
        Of.Launcher.Push[launcher] = new Vector3(0f, 0f, push);
        if (Vehicle.Base == "Truck2-TBM") RaiseToFire(highest);
        else Tilts(lowest, highest);
    }

    private void Tilts(float lowest, float highest)
    {
        Of.Turret.Lowest[turret] = lowest;
        Of.Turret.Highest[turret] = highest;
        // These fire once they point the right way, so they need the time to rise.
        Of.Turret.LockTime[turret] = 2f;
    }

    /// <summary>
    /// The game's missile truck waits for a nuclear escalation. Ours works like its rocket truck: drive up, stop, raise the
    /// launcher, fire at what the side knows of, and go for new missiles.
    /// </summary>
    private void RaiseToFire(float angle)
    {
        const float rate = .12f;
        Object.DestroyImmediate(root.GetComponent<FireControl>());
        Of.Turret.Control[turret] = null;
        Of.Turret.Search[turret] = (Enum)Enum.ToObject(Of.Turret.Search.Kind, Of.Datalink);
        Of.Turret.NoAiming[turret] = true;
        Of.Turret.Stowed[turret] = true;
        // It may be told to fire while the rack is still coming up. A good crew takes two thirds of this time.
        Of.Turret.LockTime[turret] = 1.5f / rate;
        // The game's truck never lowers a gun, so it has nothing here. Ours does when it drives on.
        Of.Turret.Tilts[turret] = Child(turret.transform, "level");

        Type kind = Of.Vehicle.Folding.Kind.GetElementType();
        object rack = Activator.CreateInstance(kind, true);
        void Set(string name, object value) => AccessTools.Field(kind, name).SetValue(rack, value);
        Set("transform", weapon.transform);
        Set("deployRate", rate);
        Set("angleDeployed", new Vector3(-angle, 0f, 0f));
        Set("positionStowed", weapon.transform.localPosition);
        Set("positionDeployed", weapon.transform.localPosition);
        Set("turret", turret);
        Array old = Of.Vehicle.Folding[unit], all = Array.CreateInstance(kind, old.Length + 1);
        old.CopyTo(all, 0);
        all.SetValue(rack, old.Length);
        Fold(all);

        var driver = root.gameObject.AddComponent<MobileArtilleryAI>();
        Of.Artillery.Turret[driver] = turret;
        Of.Artillery.Vehicle[driver] = unit;
        Of.Artillery.Least[driver] = Of.Artillery.Most[driver] = 60f;
        Of.Vehicle.SeeksObjectives[unit] = false;
    }

    internal void OnlyShips() => turret.gameObject.AddComponent<ShipsOnly>();

    /// <summary>Drones of another mod in place of the laser.</summary>
    internal void Drones(string key, float interval, float reload, float tilt)
    {
        MissileDefinition drone = Missile(key, out WeaponInfo info);
        Transform head = weapon.transform;
        Object.DestroyImmediate(weapon);
        foreach (Transform old in head.Cast<Transform>().Where(t => t.name == "aimTransform").ToArray()) Object.DestroyImmediate(old.gameObject);
        var launcher = head.gameObject.AddComponent<MissileLauncher>();
        weapon = launcher;
        launcher.attachedUnit = unit;
        launcher.missile = drone;
        launcher.info = info;
        Load(launcher, file.Shots, file.Shots.Length, interval, reload);
        Of.Launcher.Push[launcher] = new Vector3(0f, 0f, 12f);
        Of.Turret.Stations[turret][0].Weapons = new List<Weapon> { launcher };
        Of.Turret.LooksAgain[turret] = true;
        Of.Turret.LockTime[turret] = .5f;
        Swings(turn: 10000, rate: 70, lowest: tilt, highest: tilt);
        head.localRotation = Quaternion.Euler(-tilt, 0f, 0f);
        Solid(head, "gun");
    }

    private void Load(MissileLauncher launcher, Vector3[] tubes, int count, float interval, float reload)
    {
        foreach (Transform old in Of.Launcher.Tubes[launcher] ?? Array.Empty<Transform>())
            if (old != null) Object.DestroyImmediate(old.gameObject);
        Of.Launcher.Tubes[launcher] = tubes.Select((at, i) =>
        {
            Transform tube = Child(launcher.transform, "tube " + (i + 1));
            tube.localPosition = at;
            return tube;
        }).ToArray();
        launcher.ammo = count;
        Of.Launcher.Interval[launcher] = interval;
        Of.Launcher.Reload[launcher] = reload;
    }

    // ---- the laser ----

    internal void Beam(string info, float power, float burn, float sees)
    {
        var laser = (Laser)weapon;
        laser.info = Info(info);
        Of.Laser.Power[laser] = power;
        Of.Laser.Burn[laser] = burn;
        Of.Laser.Aim[laser].localPosition = file.Shots[0];
        Of.Turret.Lowest[turret] = -5f;
        Sees(sees);
    }

    // ---- what they share ----

    /// <summary>How far the turret turns to each side and how fast, and how far the gun tilts. In degrees.</summary>
    internal void Swings(float turn, float rate, float lowest, float highest)
    {
        Of.Turret.TurnRange[turret] = turn;
        Of.Turret.TurnRate[turret] = rate;
        Of.Turret.Lowest[turret] = lowest;
        Of.Turret.Highest[turret] = highest;
    }

    internal void Sees(float range)
    {
        foreach (TargetDetector eyes in root.GetComponentsInChildren<TargetDetector>(true)) Of.Detector.Range[eyes] = range;
    }

    private void AddStation(Weapon more)
    {
        var station = new WeaponStation(unit, false, false, false, false) { WeaponInfo = more.info };
        station.Weapons.Add(more);
        Of.Turret.Stations[turret] = Of.Turret.Stations[turret].Append(station).ToArray();
    }

    private WeaponInfo Like(WeaponInfo info, string name, float from, float to)
    {
        WeaponInfo own = Object.Instantiate(info);
        own.name = Vehicle.Key + " " + name;
        own.hideFlags = HideFlags.DontUnloadUnusedAsset;
        own.weaponName = own.shortName = name;
        TargetRequirements wanted = own.targetRequirements;
        wanted.minRange = from;
        wanted.maxRange = to;
        own.targetRequirements = wanted;
        return own;
    }

    /// <summary>Whether the weapon of another mod is there, by the missile's key or the name of its data.</summary>
    internal static bool Has(string weapon) => FindMissile(weapon)?.unitPrefab != null || FindInfo(weapon) != null;

    /// <summary>Some mods put a missile in the game's list some time before the game can look it up by key, so both are asked.</summary>
    private static MissileDefinition FindMissile(string key) =>
        Encyclopedia.Lookup.TryGetValue(key, out UnitDefinition found) ? found as MissileDefinition : Plugin.Book.missiles.FirstOrDefault(m => m != null && m.jsonKey == key);

    private static WeaponInfo FindInfo(string name) => Resources.FindObjectsOfTypeAll<WeaponInfo>().FirstOrDefault(i => i.name == name);

    private static WeaponInfo Info(string name) => FindInfo(name) ?? throw new InvalidOperationException("no weapon called " + name);

    private static MissileDefinition Missile(string key, out WeaponInfo info)
    {
        MissileDefinition missile = FindMissile(key) ?? throw new InvalidOperationException("no missile called " + key);
        info = missile.unitPrefab.GetComponent<Missile>().GetWeaponInfo();
        return missile;
    }
}
