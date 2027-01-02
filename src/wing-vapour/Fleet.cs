using System.Collections.Generic;
using UnityEngine;

namespace WingVapour;

/// <summary>Picks the aircraft near the camera and keeps the vapour of the nearest ones going.</summary>
internal sealed class Fleet
{
    /// <summary>Only so many aircraft get vapour at once: in a big battle more would cost time and not be noticed.</summary>
    private const int Most = 10;

    /// <summary>Seconds between two looks at which aircraft are near.</summary>
    private const float Between = .25f;

    /// <summary>A plane that had vapour keeps it until it is this much farther away, so that two at the edge don't take turns.</summary>
    private const float Stays = 1.15f;

    private readonly Others others;
    private readonly Dictionary<Aircraft, Craft> crafts = new();
    private readonly List<(float distance, Aircraft aircraft)> near = new();
    private readonly List<Aircraft> gone = new();
    private readonly HashSet<Aircraft> chosen = new();
    private Camera eye;
    private float next, weather = Rules.ClearSky, clouds = 1800f, light = 1f;

    internal Fleet(Others others) => this.others = others;

    internal void Update()
    {
        foreach (Craft craft in crafts.Values)
            if (craft.Alive && craft.Search()) break;
        if (Time.unscaledTime < next) return;
        next = Time.unscaledTime + Between;
        eye = Camera.main;
        Weather();
        Choose();
    }

    private void Weather()
    {
        LevelInfo level = NetworkSceneSingleton<LevelInfo>.i;
        float conditions = 0f;
        if (level != null)
        {
            conditions = level.conditions;
            clouds = level.cloudHeight;
        }
        weather = others.Humidity ?? Mathf.Lerp(Rules.ClearSky, Rules.Overcast, conditions);
        Color haze = RenderSettings.fogColor;
        light = Mathf.Clamp(1.6f * (.2126f * haze.r + .7152f * haze.g + .0722f * haze.b), .12f, 1f);
    }

    private void Choose()
    {
        near.Clear();
        chosen.Clear();
        if (eye != null && Datum.origin != null)
        {
            Vector3 from = eye.transform.position;
            foreach (Aircraft aircraft in UnitRegistry.allAircraft)
            {
                if (aircraft == null || aircraft.disabled) continue;
                float distance = Vector3.Distance(from, aircraft.transform.position);
                crafts.TryGetValue(aircraft, out Craft known);
                if (distance > (known == null ? Rules.SeenFrom(0f) : Rules.SeenFrom(known.Span) * Stays)) continue;
                near.Add((known == null ? distance : distance / Stays, aircraft));
            }
            near.Sort((a, b) => a.distance.CompareTo(b.distance));
            for (int i = 0; i < near.Count && i < Most; i++) chosen.Add(near[i].aircraft);
        }
        gone.Clear();
        foreach (Aircraft aircraft in crafts.Keys)
            if (aircraft == null || !chosen.Contains(aircraft)) gone.Add(aircraft);
        foreach (Aircraft aircraft in gone)
        {
            crafts[aircraft].Remove();
            crafts.Remove(aircraft);
        }
        foreach (Aircraft aircraft in chosen)
            if (!crafts.ContainsKey(aircraft)) crafts.Add(aircraft, new Craft(aircraft, others));
    }

    /// <summary>Every physics step: how hard each aircraft turns.</summary>
    internal void Measure()
    {
        foreach (Craft craft in crafts.Values)
            if (craft.Alive) craft.Measure(weather, clouds);
    }

    internal void Draw()
    {
        if (eye == null) return;
        Vector3 from = eye.transform.position;
        foreach (Craft craft in crafts.Values)
            if (craft.Alive) craft.Draw(from, light);
    }

    internal void Clear()
    {
        foreach (Craft craft in crafts.Values) craft.Remove();
        crafts.Clear();
    }
}
