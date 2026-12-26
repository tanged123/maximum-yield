using System;
using System.Collections.Generic;
using System.Reflection;
using Akula941;
using HarmonyLib;
using Undertow.Acoustics;
using Undertow.Display;
using Undertow.Tracks;
using UnityEngine;

namespace UndertowCompat;

/// <summary>
/// Puts the Submarine Pack's boats into Undertow's sea. Undertow only knows ships, and these boats are aircraft to the
/// game. Each gets a source of noise that moves with it, which Undertow's sonars and magnetic detectors then find, plot
/// on the map and hand to its computer pilots. A side with a good fix also gets the boat on its ordinary map, as it does
/// from the pack's own sonobuoys, so that every weapon in the modpack can be aimed at it.
/// </summary>
internal static class Boats
{
    /// <summary>One boat in Undertow's sea.</summary>
    internal sealed class Boat
    {
        internal SubAcoustics Ears;
        internal AcousticSource Noise;
        internal MagneticTarget Hull;
    }

    private const float KnotsPerMetreASecond = 1.94384f;

    /// <summary>In metres: how near an aircraft must pass to feel the hull. Undertow uses 550 for a nuclear boat.</summary>
    private const float MagneticRange = 550f;

    /// <summary>How well the hull returns a ping. Undertow uses 0.85 for a nuclear boat.</summary>
    private const float TargetSize = 0.85f;

    /// <summary>In metres, the longest half axis of an estimate that is good enough to aim at.</summary>
    internal const float AimableError = 1200f;

    /// <summary>In seconds. A side forgets a contact slowly enough for this.</summary>
    private const float ReportInterval = 2f;

    /// <summary>Noise at 5 knots in dB, on Undertow's scale, where a larger number is heard from further away.</summary>
    private static readonly Dictionary<string, float> Loudness = new()
    {
        ["LVT_Ohio"] = 109f,
        ["LVT_Columbia"] = 108f,
        ["LVT_Borei"] = 110f,
        ["LVT_Leviathan"] = 112f,
        ["LVT_Belgorod"] = 114f,
    };

    private static readonly List<Boat> boats = new();
    private static Func<AcousticDriver, FactionHQ, int> sideFor;
    private static AcousticWorld sea;
    private static float nextReport;
    private static bool failed;

    internal static void Install(Harmony harmony)
    {
        sideFor = AccessTools.MethodDelegate<Func<AcousticDriver, FactionHQ, int>>(Patching.Method(typeof(AcousticDriver), "SideFor"));
        harmony.Patch(Patching.Method(typeof(AcousticWorld), nameof(AcousticWorld.Step)),
            prefix: Patching.Own(typeof(Boats), nameof(BeforeStep)));
        harmony.Patch(Patching.Method(typeof(AirKit), nameof(AirKit.Step)),
            prefix: Patching.Own(typeof(Boats), nameof(BeforeAircraftListens)));
        harmony.Patch(Patching.Method(typeof(AcousticDriver), nameof(AcousticDriver.IsTrackTargetAlive)),
            postfix: Patching.Own(typeof(Boats), nameof(AfterAliveCheck)));
    }

    internal static bool IsBoat(Unit unit) => unit is Aircraft && unit.TryGetComponent(out SubController _);

    /// <summary>Undertow moves its sea on ten times a second, only on the machine that runs the mission.</summary>
    private static void BeforeStep(AcousticWorld __instance)
    {
        AcousticDriver driver = AcousticDriver.Instance;
        if (failed || driver == null || driver.World != __instance) return;
        try
        {
            Update(driver);
        }
        catch (Exception e)
        {
            // An error here would stop all of Undertow's sonar.
            failed = true;
            Plugin.Log?.LogError("Undertow's sonar can no longer hear the Submarine Pack's boats: " + e);
        }
    }

    private static void Update(AcousticDriver driver)
    {
        if (sea != driver.World)
        {
            sea = driver.World;
            boats.Clear();
        }
        for (int i = boats.Count - 1; i >= 0; i--)
            if (!Sails(boats[i].Ears))
                Remove(driver, boats[i]);
        foreach (SubAcoustics ears in SubAcoustics.All)
        {
            if (!Sails(ears)) continue;
            Boat boat = boats.Find(b => b.Ears == ears) ?? Add(driver, ears);
            Move(boat, driver);
        }
        if (Time.time < nextReport && nextReport - Time.time <= ReportInterval) return;
        nextReport = Time.time + ReportInterval;
        foreach (Boat boat in boats) Report(driver, boat);
    }

    private static bool Sails(SubAcoustics ears) =>
        ears != null && ears.sub != null && !ears.sub.Preview && ears.sub.aircraft != null
        && !ears.sub.aircraft.disabled && ears.sub.aircraft.IsServer && ears.sub.aircraft.NetworkHQ != null;

    private static Boat Add(AcousticDriver driver, SubAcoustics ears)
    {
        Aircraft unit = ears.sub.aircraft;
        AcousticSource noise = driver.World.AddSource(unit.definition.unitName, SourceKind.NuclearSubmarine, sideFor(driver, unit.NetworkHQ));
        noise.TargetSize = TargetSize;
        noise.Owner = unit;
        var boat = new Boat { Ears = ears, Noise = noise, Hull = new MagneticTarget { Id = noise.Id, Range = MagneticRange } };
        boats.Add(boat);
        Plugin.Log?.LogInfo($"{unit.definition.unitName} joins Undertow's sea");
        return boat;
    }

    private static void Remove(AcousticDriver driver, Boat boat)
    {
        boats.Remove(boat);
        boat.Noise.Alive = false;
        driver.World.Remove(boat.Noise);
        foreach (TrackPicture picture in driver.SidePictures) picture.DropByTruthSource(boat.Noise.Id);
        foreach (AcousticCarrier listener in driver.Carriers) listener.Own?.DropByTruthSource(boat.Noise.Id);
    }

    private static void Move(Boat boat, AcousticDriver driver)
    {
        SubController sub = boat.Ears.sub;
        GlobalPosition at = sub.aircraft.GlobalPosition();
        Vector3 ahead = sub.transform.forward;
        float knots = Mathf.Abs(sub.Speed) * KnotsPerMetreASecond;
        AcousticSource noise = boat.Noise;
        noise.Side = sideFor(driver, sub.aircraft.NetworkHQ);
        noise.X = at.x;
        noise.Z = at.z;
        noise.Depth = Mathf.Max(0f, -at.y);
        noise.HeadingDeg = Mathf.Repeat(Mathf.Atan2(ahead.x, ahead.z) * Mathf.Rad2Deg, 360f);
        noise.SpeedKnots = knots;
        noise.Level = Level(sub.aircraft.definition.jsonKey, knots, sub.damage != null ? sub.damage.floodLevel : 0f, boat.Ears.IsTransientActive);
        boat.Hull.Side = noise.Side;
        boat.Hull.X = noise.X;
        boat.Hull.Z = noise.Z;
        boat.Hull.Depth = noise.Depth;
    }

    /// <summary>How loud a boat is in dB. It grows with speed as for Undertow's own boats, and with flooding and launches.</summary>
    internal static float Level(string key, float knots, float flooded, bool launching)
    {
        float level = Loudness.TryGetValue(key, out float quiet) ? quiet : 112f;
        level += 20f * Mathf.Log10(Mathf.Max(knots, 6f) / 5f) + 10f * Mathf.Clamp01(flooded);
        return launching ? level + 25f : level;
    }

    private static void Report(AcousticDriver driver, Boat boat)
    {
        for (int side = 0; side < driver.SidePictures.Count; side++)
        {
            FactionHQ hunters = driver.HqForSide(side);
            if (side == boat.Noise.Side || hunters == null || !HasFix(driver.SidePictures[side].Tracks, boat.Noise.Id)) continue;
            SonarManager.ReportToHQ(hunters, boat.Ears.sub.aircraft);
            boat.Ears.MarkDetected("SONAR");
        }
    }

    internal static bool HasFix(List<Track> tracks, int source) =>
        tracks.Exists(track => track.TruthId == source && track.SemiMajor <= AimableError && SonarHudMarkers.QualifiesForHudMarker(track));

    /// <param name="hulls">What a magnetic detector can feel. Undertow fills it again for each step, for all aircraft.</param>
    private static void BeforeAircraftListens(AcousticWorld world, IList<MagneticTarget> hulls)
    {
        if (world != sea) return;
        foreach (Boat boat in boats)
            if (!hulls.Contains(boat.Hull))
                hulls.Add(boat.Hull);
    }

    /// <summary>Undertow's crews drop a target that is not one of its own ships.</summary>
    private static void AfterAliveCheck(Track t, ref bool __result)
    {
        if (!__result && t != null && !t.Dropped && boats.Exists(boat => boat.Noise.Id == t.TruthSourceId && boat.Noise.Alive))
            __result = true;
    }
}
