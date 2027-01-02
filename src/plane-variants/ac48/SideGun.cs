using System;
using System.Collections.Generic;
using System.Linq;
using Mirage;
using UnityEngine;

namespace PlaneVariants.Ac48;

/// <summary>
/// A gun that looks out of the side of an aircraft. It is the game's 76 mm side gun of the big tiltrotor with another barrel, shell and
/// sound, so it aims, finds targets and fires as that one does: by itself, or where the player looks.
/// </summary>
internal sealed class SideGun
{
    private const string Donor = "76mmSideMount";

    /// <summary>How far out the donor's muzzle is, in its barrel's axes.</summary>
    private const float DonorLength = 2.45f;

    /// <summary>How far down the gun rests, in degrees. A gunship circles with its left wing low, so this is the middle of what it can hit.</summary>
    private const float Rest = 13.5f;

    /// <summary>A little less than the holes in the mounts, which Looks draws (m).</summary>
    private const float BallRadius = 0.165f;

    private static readonly string[] effects = { "fireSounds", "impactEffectGround", "impactEffectConcrete", "impactEffectArmor", "impactEffectWater", "selfDestructEffect" };
    private static readonly string[] flashes = { "sparks", "muzzle", "muzzleSmoke", "muzzleFlash" };

    internal string Key, Name, Short, Text;

    /// <summary>The game's gun whose sound and hits it has, as the game calls it.</summary>
    internal string SoundsLike;

    /// <summary>Barrel: how far it sticks out and how thick it is (m).</summary>
    internal float Length, Radius;

    /// <summary>It stands on a column with its breech and recoil cylinders in sight. Otherwise it looks out of a ball in the wall.</summary>
    internal bool OnCarriage;

    /// <summary>How far ahead of straight left it looks, and how far it turns from there (degrees).</summary>
    internal float Ahead, Turns;

    /// <summary>Metres a second, damage, metres, rounds a minute, degrees.</summary>
    internal float Speed, Pierce, Blast, Range, Rate, Spread;
    internal int Rounds, Armour;

    /// <summary>In kg, and in millions.</summary>
    internal float Mass, RoundMass, Cost, RoundCost;

    /// <summary>What one shot pushes the aircraft (N s), and how far the barrel jumps back (m).</summary>
    internal float Kick, Jump;

    internal RoleIdentity GoodAgainst;

    /// <summary>The fastest target it goes for by itself (m/s).</summary>
    internal float FastestTarget;

    private WeaponMount mount;

    /// <summary>The weapon, entered in the game's list. The game can load that list again, so this can be called again.</summary>
    internal WeaponMount Enter(Encyclopedia book, Transform shelf)
    {
        mount ??= Make(shelf);
        if (!Encyclopedia.WeaponLookup.ContainsKey(Key))
        {
            ((INetworkDefinition)mount).LookupIndex = book.IndexLookup.Count;
            book.IndexLookup.Add(mount);
            book.weaponMounts.Add(mount);
            Encyclopedia.WeaponLookup.Add(Key, mount);
        }
        return mount;
    }

    private WeaponMount Make(Transform shelf)
    {
        if (!Encyclopedia.WeaponLookup.TryGetValue(Donor, out WeaponMount like)) throw new InvalidOperationException($"the game has no {Donor} any more");
        WeaponMount made = UnityEngine.Object.Instantiate(like);
        made.name = made.jsonKey = Key;
        made.info = Info(like.info);
        made.mountName = $"{Name} ({Rounds} rounds)";
        made.description = Text;
        made.ammo = Rounds;
        made.emptyMass = Mass;
        made.mass = Mass + Rounds * RoundMass;
        made.emptyCost = Cost;
        made.drag = made.emptyDrag = 0.05f;
        made.RCS = made.emptyRCS = 0.02f;
        made.dontAutomaticallyAddToEncyclopedia = true;
        made.prefab = Prefab(like.prefab, made.info, shelf);
        return made;
    }

    private WeaponInfo Info(WeaponInfo like)
    {
        WeaponInfo info = UnityEngine.Object.Instantiate(like);
        info.name = Key + "_Info";
        info.weaponName = Name;
        info.shortName = Short;
        info.description = Text;
        info.effectiveness = GoodAgainst;
        info.targetRequirements.maxRange = Range;
        info.targetRequirements.maxSpeed = FastestTarget;
        info.pK = 0.01f;
        info.fireInterval = 60f / Rate;
        info.muzzleVelocity = Speed;
        info.maxSpeed = -1f;
        info.dragCoef = 0.1f;
        info.pierceDamage = Pierce;
        info.blastDamage = Blast;
        info.armorTierEffectiveness = Armour;
        info.visibilityWhenFired = 4000f;
        info.costPerRound = RoundCost;
        info.massPerRound = RoundMass;
        return info;
    }

    private GameObject Prefab(GameObject like, WeaponInfo info, Transform shelf)
    {
        GameObject prefab = UnityEngine.Object.Instantiate(like, shelf, false);
        prefab.name = Key;
        prefab.transform.localPosition = Vector3.zero;
        prefab.transform.localRotation = Quaternion.identity;
        // The donor stands in the tiltrotor's hold. Ours sits where its station is.
        Transform foot = Child(prefab, "angleOffset"), breech = Child(prefab, "gun"), barrel = Child(prefab, "barrel");
        foot.localPosition = Vector3.zero;
        foot.localRotation = Quaternion.Euler(0f, Ahead - 90f, 0f);
        int layer = barrel.gameObject.layer;
        foreach (MeshRenderer old in prefab.GetComponentsInChildren<MeshRenderer>(true)) UnityEngine.Object.DestroyImmediate(old);
        foreach (MeshFilter old in prefab.GetComponentsInChildren<MeshFilter>(true)) UnityEngine.Object.DestroyImmediate(old);
        if (prefab.GetComponent<ColorableMount>() is ColorableMount paint && paint != null) UnityEngine.Object.DestroyImmediate(paint); // it lists what was just taken off

        float scale = Length / DonorLength;
        barrel.localScale = Vector3.one * scale;
        Transform flash = Child(prefab, "muzzleFlash");
        flash.localPosition = new Vector3(0f, 0f, Length + 0.15f);
        flash.localScale = Vector3.one * scale;
        breech.localRotation = Quaternion.Euler(Rest, 0f, 0f);
        if (OnCarriage) Carriage(breech, layer);
        else Ball(breech, layer);
        Tubes.Hang(barrel, layer, Tubes.Black, "tube", 1f / scale, (Length * 0.5f, Radius), (Length, Radius * 0.9f));
        Tubes.Hang(barrel, layer, Tubes.Steel, "brake", 1f / scale, (Length - 0.02f, Radius * 1.4f), (Length + 0.16f, Radius * 1.4f));
        Tubes.Hang(barrel, layer, Tubes.Bore, "bore", 1f / scale, (Length + 0.1f, Radius), (Length + 0.163f, Radius));

        Aim(prefab.GetComponentInChildren<Turret>(true), Child(prefab, "firingCone"));
        Load(prefab.GetComponentInChildren<Gun>(true), info);
        return prefab;
    }

    /// <summary>A steel ball that fills the round hole of the mount in the wall, however the gun turns, with the barrel's sleeve in it.</summary>
    private void Ball(Transform breech, int layer)
    {
        Tubes.Turn(breech, layer, Tubes.Steel, "ball", Enumerable.Range(0, 11).Select(i => Mathf.PI * (0.06f + 0.79f * i / 10f)).Select(at => new Vector2(-Mathf.Cos(at), Mathf.Sin(at)) * BallRadius).ToArray());
        Tubes.Hang(breech, layer, Tubes.Black, "collar", 1f, (0.12f, Radius * 2.1f), (0.32f, Radius * 1.8f));
        Tubes.Hang(breech, layer, Tubes.Black, "sleeve", 1f, (0.3f, Radius * 1.45f), (Length * 0.55f, Radius * 1.25f));
    }

    /// <summary>The howitzer's cradle between two cheeks, which stand on the column that Looks draws and turn with it, and a recoil cylinder above and below.</summary>
    private static void Carriage(Transform breech, int layer)
    {
        Tubes.Hang(breech, layer, Tubes.Steel, "breech", 1f, (-0.62f, 0.15f), (-0.2f, 0.15f));
        Tubes.Hang(breech, layer, Tubes.Black, "cradle", 1f, (-0.25f, 0.115f), (0.75f, 0.105f));
        Tubes.Hang(breech, layer, Tubes.Black, "sleeve", 1f, (0.7f, 0.095f), (1.27f, 0.09f));
        foreach (float side in new[] { -1f, 1f })
        {
            Tubes.Hang(breech, layer, Tubes.Steel, "recoil", 1f, (-0.45f, 0.05f), (0.62f, 0.05f)).localPosition = new Vector3(0f, 0.165f * side, 0f);
            Tubes.Cheek(breech.parent, layer, Tubes.Black, 0.1875f * side, 0.035f, new Vector2(-0.14f, -0.28f), new Vector2(0.14f, -0.28f), new Vector2(0.09f, 0.09f), new Vector2(-0.09f, 0.09f));
        }
    }

    private void Aim(Turret turret, Transform middle)
    {
        middle.localRotation = Quaternion.Euler(Rest, 0f, 0f);
        FiringCone cone = Methods.Get<FiringCone[]>(turret, "firingCones").First(one => !Methods.Get<bool>(one, "exclusion"));
        Methods.Set(cone, "coneAngle", Turns);
        Methods.Set(turret, "firingCones", new[] { cone }); // the others keep the donor's shells off the tiltrotor's own rotors
        Methods.Set(turret, "traverseRange", Turns + 5f);
        Methods.Set(turret, "traverseRate", 25f);
        Methods.Set(turret, "elevationRate", 25f);
    }

    private void Load(Gun gun, WeaponInfo info)
    {
        Gun sound = Resources.FindObjectsOfTypeAll<Gun>().FirstOrDefault(one => one != gun && one.info != null && one.info.weaponName == SoundsLike
            && (Methods.Get<AudioClip[]>(one, "fireSounds")?.Length ?? 0) > 0);
        if (sound == null) Plugin.Log?.LogInfo($"The {Name} sounds like the 76 mm gun, because the game has no {SoundsLike} with single shots");
        else foreach (string field in effects) Methods.Set(gun, field, Methods.Field(typeof(Gun), field).GetValue(sound));

        gun.info = info;
        gun.ammo = Rounds;
        Methods.Set(gun, "guidedProjectile", null);
        Methods.Set(gun, "magazineCapacity", Rounds);
        Methods.Set(gun, "magazines", 0);
        Methods.Set(gun, "reloadTime", 0f);
        Methods.Set(gun, "fireRate", Rate);
        Methods.Set(gun, "bulletSpread", Spread);
        Methods.Set(gun, "bulletSelfDestruct", 20f);
        Methods.Set(gun, "tracerRatio", Rate > 100f ? 3 : 1);
        Methods.Set(gun, "tracerSize", Radius * 40f);
        Methods.Set(gun, "recoilImpulse", Kick);
        Methods.Set(gun, "recoilTravel", Jump);
        Methods.Set(gun, "recoilRate", 10f);
        Methods.Set(gun, "recoilReturnRate", Mathf.Max(1.5f, Rate / 60f * 2f));
        Methods.Set(gun, "recoilSound", null);      // the donor's loading machine
        Methods.Set(gun, "ejectionTransform", null); // and the cases that it throws into the hold
        Methods.Set(gun, "heatEnabled", false);
        ParticleSystem[] shown = Methods.Get<ParticleSystem[]>(gun, "muzzleParticles").Where(one => one != null && flashes.Contains(one.name)).ToArray();
        Methods.Set(gun, "muzzleParticles", shown);
    }

    private static Transform Child(GameObject prefab, string name) =>
        prefab.GetComponentsInChildren<Transform>(true).FirstOrDefault(one => one.name == name) ?? throw new InvalidOperationException($"the game's side gun has no {name} any more");
}
