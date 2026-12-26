using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace TankPack;

/// <summary>A private field of one of the game's scripts. Making one fails when the game no longer has it, so a changed game is found at the start.</summary>
internal sealed class Hidden<TOwner, TValue>
{
    private readonly FieldInfo field;

    internal Hidden(string name)
    {
        field = AccessTools.Field(typeof(TOwner), name) ?? throw new MissingFieldException(typeof(TOwner).Name, name);
        if (!typeof(TValue).IsAssignableFrom(field.FieldType)) throw new MissingFieldException($"{typeof(TOwner).Name}.{name} is now a {field.FieldType.Name}");
    }

    internal Type Kind => field.FieldType;

    internal TValue this[TOwner owner]
    {
        get => (TValue)field.GetValue(owner);
        set => field.SetValue(owner, value);
    }
}

/// <summary>All private fields this plugin touches.</summary>
internal static class Of
{
    /// <summary>A turret that fires at what its side knows of.</summary>
    internal const int Datalink = 3;

    internal static class Vehicle
    {
        internal static readonly Hidden<GroundVehicle, float> Road = new("topSpeedOnroad"), OffRoad = new("topSpeedOffroad"), Travel = new("suspensionTravel"), Spring = new("springRate"), Damping = new("dampingRate");
        internal static readonly Hidden<GroundVehicle, bool> SeeksObjectives = new("navigateToObjectives");
        internal static readonly Hidden<GroundVehicle, GameObject> Wreck = new("wreckage"), Parachute = new("parachuteSystem");
        internal static readonly Hidden<GroundVehicle, GameObject[]> Wheels = new("wheels");
        internal static readonly Hidden<GroundVehicle, Renderer> Tracks = new("tracks");
        internal static readonly Hidden<GroundVehicle, AudioSource> Idle = new("engineIdleSound"), Drive = new("engineDriveSound");
        internal static readonly Hidden<GroundVehicle, float> MinPitch = new("engineMinPitch"), MaxPitch = new("engineMaxPitch"), PitchRise = new("enginePitchMult");
        internal static readonly Hidden<GroundVehicle, Array> Folding = new("deployableParts");
    }

    internal static class Part
    {
        internal static readonly Hidden<UnitPart, ArmorProperties> Armour = new("armorProperties");
        internal static readonly Hidden<UnitPart, DamageMaterial> Marks = new("damageMaterial");
        internal static readonly Hidden<UnitPart, GameObject[]> Lost = new("disintegrateObjects");
    }

    internal static class Turret
    {
        internal static readonly Hidden<global::Turret, WeaponStation[]> Stations = new("weaponStations");
        internal static readonly Hidden<global::Turret, FireControl> Control = new("fireControl");
        internal static readonly Hidden<global::Turret, Enum> Search = new("targetAcquisitionMode");
        internal static readonly Hidden<global::Turret, bool> NoAiming = new("firesWithoutAiming"), LooksAgain = new("newTargetSearchAfterFire"), Stowed = new("stowed");
        internal static readonly Hidden<global::Turret, float> TurnRate = new("traverseRate"), TurnRange = new("traverseRange"), Lowest = new("minElevation"), Highest = new("maxElevation"), TiltRate = new("elevationRate"), LockTime = new("lockTime");
        internal static readonly Hidden<global::Turret, Transform> Tilts = new("elevationTransform");
        internal static readonly Hidden<global::Turret, UnitPart[]> Needs = new("criticalParts");
    }

    internal static class Detector
    {
        internal static readonly Hidden<TargetDetector, float> Range = new("visualRange");
    }

    internal static class Gun
    {
        internal static readonly Hidden<global::Gun, Transform[]> Muzzles = new("muzzles");
        internal static readonly Hidden<global::Gun, ParticleSystem[]> Flashes = new("muzzleParticles");
        internal static readonly Hidden<global::Gun, Transform> Recoils = new("recoilTransform");
        internal static readonly Hidden<global::Gun, float> Reload = new("reloadTime"), Spread = new("bulletSpread");
        internal static readonly Hidden<global::Gun, AudioClip[]> Sounds = new("fireSounds");
        internal static readonly Hidden<global::Gun, int> Magazines = new("magazines");
    }

    internal static class Launcher
    {
        internal static readonly Hidden<MissileLauncher, float> Interval = new("fireInterval"), Reload = new("reloadTime");
        internal static readonly Hidden<MissileLauncher, Vector3> Push = new("ejectionVelocity");
        internal static readonly Hidden<MissileLauncher, Transform[]> Tubes = new("launchTransforms");
        internal static readonly Hidden<MissileLauncher, AudioSource> Sound = new("launchSound");
        internal static readonly Hidden<MissileLauncher, ParticleSystem> Smoke = new("launchParticles");
    }

    internal static class Laser
    {
        internal static readonly Hidden<global::Laser, float> Power = new("power"), Burn = new("fireDamage");
        internal static readonly Hidden<global::Laser, Transform> Aim = new("directionTransform");
    }

    internal static class Artillery
    {
        internal static readonly Hidden<MobileArtilleryAI, global::Turret> Turret = new("turret");
        internal static readonly Hidden<MobileArtilleryAI, GroundVehicle> Vehicle = new("vehicle");
        internal static readonly Hidden<MobileArtilleryAI, float> Least = new("attackDurationMin"), Most = new("attackDurationMax");
    }

    internal static class Effects
    {
        internal static readonly Hidden<SetGlobalParticles, List<ParticleSystem>> Systems = new("systems");
    }
}
