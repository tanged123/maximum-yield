using System.Collections.Generic;
using System.Text;
using HarmonyLib;
using UnityEngine;

namespace GroundTraffic;

/// <summary>
/// Remembers the last seconds of the take-off run of the types <see cref="TakeoffPitch"/> looks after. When one is damaged,
/// the log shows what came before: the first hit is often only the end of the story.
/// </summary>
internal static class TakeoffRecorder
{
    private const float Interval = 0.25f;
    private const int Kept = 16;

    private static readonly AccessTools.FieldRef<LandingGear, float> Compression = AccessTools.FieldRefAccess<LandingGear, float>("compressionDistance");

    private sealed class Run
    {
        internal readonly Queue<string> Samples = new Queue<string>();
        internal LandingGear[] Gear;
        internal Vector3 Start;
        internal float Next;
        internal bool IsUp;
    }

    private static readonly Dictionary<Aircraft, Run> runs = new Dictionary<Aircraft, Run>();

    /// <summary>To be called every physics step of a take-off, after the controls are set.</summary>
    internal static void Sample(Aircraft aircraft, float nose, float wheelHeight)
    {
        if (!runs.TryGetValue(aircraft, out Run run)) runs[aircraft] = run = Begin(aircraft);
        if (Time.timeSinceLevelLoad < run.Next) return;
        run.Next = Time.timeSinceLevelLoad + Interval;
        if (aircraft.speed < 10f)
        {
            run.Start = aircraft.transform.position - Datum.origin.position;
            return;
        }
        if (run.Samples.Count == Kept) run.Samples.Dequeue();
        ControlInputs inputs = aircraft.GetInputs();
        run.Samples.Enqueue($"{aircraft.speed:0} m/s nose {nose:0.0} height {wheelHeight:0.0} pitch {inputs.pitch:0.0} throttle {inputs.throttle:0.0} wheels {Wheels(run.Gear)}");
        if (run.IsUp || wheelHeight < 10f) return;
        run.IsUp = true;
        float distance = Vector3.Distance(aircraft.transform.position - Datum.origin.position, run.Start);
        Plugin.Log.LogInfo($"{aircraft.unitName} is in the air after {distance:0} m, {aircraft.speed:0} m/s");
    }

    /// <summary>Writes what is remembered about this aircraft, once.</summary>
    internal static void Report(Aircraft aircraft)
    {
        if (!runs.TryGetValue(aircraft, out Run run) || run.Samples.Count == 0) return;
        StringBuilder text = new StringBuilder($"{aircraft.unitName}, the {run.Samples.Count * Interval:0.0} seconds before, {(aircraft.simplePhysics ? "as one body" : "in parts")}: ");
        text.Append(string.Join("; ", run.Samples));
        run.Samples.Clear();
        Plugin.Log.LogInfo(text.ToString());
    }

    private static Run Begin(Aircraft aircraft)
    {
        List<Aircraft> gone = new List<Aircraft>();
        foreach (Aircraft known in runs.Keys)
            if (known == null) gone.Add(known);
        foreach (Aircraft known in gone) runs.Remove(known);
        List<LandingGear> gear = new List<LandingGear>();
        foreach (UnitPart part in aircraft.partLookup)
            if (part != null && !part.IsDetached())
                foreach (LandingGear leg in part.GetComponentsInChildren<LandingGear>())
                    if (!gear.Contains(leg)) gear.Add(leg);
        return new Run { Gear = gear.ToArray(), Start = aircraft.transform.position - Datum.origin.position };
    }

    /// <summary>How far each leg is pressed in, in metres. The game removes a leg that breaks.</summary>
    private static string Wheels(LandingGear[] gear)
    {
        string text = "";
        foreach (LandingGear leg in gear) text += (text == "" ? "" : "/") + (leg == null ? "broken" : Compression(leg).ToString("0.00"));
        return text;
    }
}
