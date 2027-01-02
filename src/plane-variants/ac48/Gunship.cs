using System.Linq;
using HarmonyLib;
using NuclearOption.SavedMission;
using UnityEngine;

namespace PlaneVariants.Ac48;

/// <summary>
/// The AC-48, a small gunship made from our UC-48 transport. Three guns look out of its left side, so it circles to the left around what
/// it shoots at: two in ball mounts in the wall, and the howitzer in the open door. They take the place of the hold and of the door guns.
/// </summary>
internal sealed class Gunship : Variant
{
    internal const string OurKey = "MY_AC48";

    /// <summary>How far the left door has slid back on its rails (m). It stays open.</summary>
    private static readonly Vector3 slide = new Vector3(-0.065f, 0f, -1.16f);

    private static readonly (string Station, Vector3 Place, SideGun Gun)[] guns =
    {
        ("Front Gun", new Vector3(-1.02f, -0.40f, 1.78f), new SideGun
        {
            Key = "MY_AC48_30mm", Name = "30mm Side Gun", Short = "GUN 30MM", SoundsLike = "30mm Chaingun",
            Text = "A 30 mm chaingun in the left side, for trucks, light vehicles and boats within 3 km.",
            Length = 1f, Radius = 0.034f, Ahead = 0f, Turns = 18f, // no further, or it would hit the propeller
            Speed = 805f, Pierce = 650f, Blast = 0.1f, Range = 3000f, Rate = 450f, Spread = 0.15f, Rounds = 500, Armour = 5,
            Mass = 200f, RoundMass = 0.5f, Cost = 0.7f, RoundCost = 0.0001f, Kick = 150f, Jump = 0.04f,
            GoodAgainst = new RoleIdentity { antiSurface = 0.45f, antiAir = 0.1f }, FastestTarget = 60f
        }),
        ("Middle Gun", new Vector3(-1.02f, -0.42f, -0.74f), new SideGun
        {
            Key = "MY_AC48_40mm", Name = "40mm Side Gun", Short = "GUN 40MM", SoundsLike = "40mm Cannon",
            Text = "A 40 mm gun in the left side, two shots a second, for armoured vehicles and buildings within 4.5 km.",
            Length = 1.45f, Radius = 0.048f, Ahead = -5f, Turns = 15f,
            Speed = 900f, Pierce = 550f, Blast = 0.25f, Range = 4500f, Rate = 120f, Spread = 0.08f, Rounds = 200, Armour = 5,
            Mass = 350f, RoundMass = 2.1f, Cost = 1f, RoundCost = 0.001f, Kick = 600f, Jump = 0.2f,
            GoodAgainst = new RoleIdentity { antiSurface = 0.6f, antiAir = 0.05f }, FastestTarget = 50f
        }),
        ("Rear Gun", new Vector3(-0.72f, -0.45f, -1.75f), new SideGun
        {
            Key = "MY_AC48_105mm", Name = "105mm Side Howitzer", Short = "GUN 105MM", SoundsLike = "155mm Cannon",
            Text = "A 105 mm howitzer in the left door, for tanks, buildings and groups of vehicles within 7 km. It fires ten times a minute and its shells aren't guided.",
            OnCarriage = true, Length = 2.05f, Radius = 0.075f, Ahead = 0f, Turns = 25f,
            Speed = 470f, Pierce = 500f, Blast = 2.2f, Range = 7000f, Rate = 10f, Spread = 0.05f, Rounds = 40, Armour = 7,
            Mass = 1100f, RoundMass = 19f, Cost = 2f, RoundCost = 0.01f, Kick = 1500f, Jump = 0.5f,
            GoodAgainst = new RoleIdentity { antiSurface = 0.75f }, FastestTarget = 20f
        }),
    };

    internal override string From => "BS_UC48Bustard";
    internal override string Key => OurKey;
    internal override string Name => "AC-48 Bustard";
    internal override int NetworkId => 1530531417;
    internal override string OwnPaint => "Night Grey";
    internal override string Summary => "Adds the AC-48, a small gunship with three guns in its left side, made from our UC-48 Bustard.";

    /// <summary>What our plugin Bustard does for its own aircraft only, by key.</summary>
    internal override void Patch(Harmony harmony)
    {
        var stayDown = new HarmonyMethod(typeof(Gunship), nameof(StayDown));
        harmony.Patch(Methods.Of(typeof(Aircraft), nameof(Aircraft.SetGear), new[] { typeof(bool) }), stayDown);
        harmony.Patch(Methods.Of(typeof(Aircraft), "GearStateChanged", new[] { typeof(bool) }), stayDown);
        harmony.Patch(Methods.Of(typeof(Aircraft), nameof(Aircraft.SetLiveryKey)), new HarmonyMethod(typeof(Gunship), nameof(BeforeSetLivery)));
    }

    internal override void Change(AircraftDefinition definition, Aircraft aircraft)
    {
        AircraftParameters parameters = definition.aircraftParameters;
        definition.code = "AC-48";
        definition.description = "A UC-48 with guns in place of its hold. A 30 mm chaingun, a 40 mm gun and a 105 mm howitzer look out of its left side, so fly a slow "
            + "circle to the left around the target, from 2 km up and 3 to 5 km away. The guns pick targets by themselves, or fire where the pilot looks. It is slow and hardly armoured: "
            + "stay away from air defences and fighters.";
        definition.value = 45f;
        definition.roleIdentity = new RoleIdentity { antiSurface = 0.7f, antiAir = 0.05f };
        parameters.rankRequired = 2;

        Equipment.Drop(aircraft, parameters, "Cargo Bay", "Door guns");
        AeroPart hull = Equipment.Part(aircraft, "fuselage");
        foreach ((string station, Vector3 place, _) in guns) Equipment.Single(aircraft, parameters, station, place, hull);

        HoldOpen(aircraft);

        // Sight, fire computer, a third crew member and armour for all of them. They also balance the guns behind the wing.
        Equipment.Part(aircraft, "cockpit_F").mass += 600f;
        Equipment.Part(aircraft, "nose").mass += 300f;
        hull.dragArea += 0.2f;
        foreach (TargetDetector sight in aircraft.GetComponentsInChildren<TargetDetector>(true).Where(one => one is not Radar))
        {
            Methods.Set(sight, "visualRange", 12000f);
            Methods.Set(sight, "magnification", 3f);
        }
        foreach (FlareEjector flares in aircraft.GetComponentsInChildren<FlareEjector>(true)) flares.ammo = System.Math.Max(flares.ammo, 120);
    }

    /// <summary>The UC-48 slides a side door open only while a door gun stands behind it, and here the howitzer does.</summary>
    private static void HoldOpen(Aircraft aircraft)
    {
        Component linkage = aircraft.GetComponents<MonoBehaviour>().FirstOrDefault(one => one.GetType().Name == "Linkage") ?? throw new System.InvalidOperationException("the UC-48 moves its doors in another way now");
        Transform[] doors = Methods.Get<Transform[]>(linkage, "doors");
        doors[0].localPosition = slide;
        doors[0] = null; // one that isn't there is left alone
    }

    /// <summary>The guns are new to the game's list each time it is filled, and every ready-made loadout has all three.</summary>
    internal override void Stock(Aircraft aircraft, Aircraft original)
    {
        Equipment.Offer(aircraft, original);
        AircraftParameters parameters = ((AircraftDefinition)((Unit)aircraft).definition).aircraftParameters;
        HardpointSet[] sets = aircraft.weaponManager.hardpointSets;
        foreach ((string station, _, SideGun gun) in guns)
        {
            WeaponMount mount = gun.Enter(Roster.Book, aircraft.transform.parent);
            HardpointSet set = Equipment.Station(aircraft, station);
            Equipment.Offer(set, new[] { mount });
            int place = System.Array.IndexOf(sets, set);
            foreach (Loadout loadout in (parameters.StandardLoadouts ?? new StandardLoadout[0]).Select(one => one.loadout).Append(parameters.DefaultPlayerLoadout))
                if (loadout != null) loadout.mounts[place] = new Loadout.Mount(mount);
        }
    }

    private static bool IsOurs(Aircraft aircraft) => ((Unit)aircraft).definition?.jsonKey == OurKey;

    /// <summary>Its wheels don't fold, like the UC-48's.</summary>
    private static void StayDown(Aircraft __instance, ref bool __0)
    {
        if (!__0 && IsOurs(__instance)) __0 = true;
    }

    /// <summary>It wears its one paint from the start. The game would look for it in its own files, where it isn't.</summary>
    private static bool BeforeSetLivery(Aircraft __instance, LiveryKey liveryKey)
    {
        if (liveryKey.Type != LiveryKey.KeyType.Builtin || !IsOurs(__instance)) return true;
        __instance.NetworkLiveryKey = liveryKey;
        return false;
    }
}
