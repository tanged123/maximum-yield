using System;
using System.Collections.Generic;

namespace WingVapour;

/// <summary>
/// Finds the top of the wings by feeling the aircraft from above, so no aircraft needs figures of its own. Metres from the aircraft's
/// origin: x to the right, y up, z forward. Plain numbers only, so that check/rules can run it without the game.
/// </summary>
internal static class Layout
{
    /// <summary>Places along one wing, and steps from front to back at each.</summary>
    internal const int Stations = 10, Steps = 48;

    /// <summary>The outermost place, as a share of the half span.</summary>
    private const float Outermost = .94f;

    /// <summary>A gap of this many steps is still the same wing, for instance the slot before a flap.</summary>
    private const int Gap = 1;

    /// <summary>Towards the body the front edge may run forward and the rear edge back by at most so much per metre of span.</summary>
    private const float Sweep = 3.5f, RearSweep = 1f;

    /// <summary>The topmost surface under a point: its height, and a number for the part it belongs to. Part below 0: nothing there.</summary>
    internal readonly struct Touch
    {
        internal readonly float Height;
        internal readonly int Part;
        internal Touch(float height, int part) { Height = height; Part = part; }
        internal static readonly Touch Nothing = new(0f, -1);
    }

    /// <summary>One place along a wing: where the air meets it and where it leaves it.</summary>
    internal struct Station
    {
        internal float X, FrontY, FrontZ, BackY, BackZ;
        internal int FrontPart, BackPart;
        internal readonly float Chord => FrontZ - BackZ;
        /// <summary>Distance from the middle as a share of the half span.</summary>
        internal float Out;
    }

    /// <summary>
    /// The wing on one side (<paramref name="side"/> 1 right, -1 left), from the root outwards; empty if there is none. Inboard of the
    /// clean wing only what continues it counts, so that the nose, engines and tailplanes stay free.
    /// </summary>
    internal static List<Station> Wing(float side, float halfSpan, float front, float back, Func<float, float, Touch> feel)
    {
        var surfaces = new List<Station>[Stations];
        for (int i = 0; i < Stations; i++)
        {
            float share = .1f + (Outermost - .1f) * i / (Stations - 1);
            surfaces[i] = Surfaces(side * share * halfSpan, share, front, back, feel);
        }

        // Start from the longest surface well outside the body. That can be a big store under the wing, so several places are tried.
        var found = new List<Station>();
        for (int start = Stations / 2 - 1; start < Stations - 2; start++)
        {
            List<Station> wing = Follow(surfaces, start, feel);
            if (wing.Count > found.Count) found = wing;
        }
        if (found.Count < 3) return new List<Station>();
        // A pylon or engine in front of the wing stands out from both neighbours.
        for (int i = 1; i < found.Count - 1; i++)
        {
            Station one = found[i];
            if (one.FrontZ <= Math.Max(found[i - 1].FrontZ, found[i + 1].FrontZ) + .1f) continue;
            Cut(ref one, (found[i - 1].FrontZ + found[i + 1].FrontZ) / 2f, one.BackZ, feel);
            found[i] = one;
        }
        return found;
    }

    private static List<Station> Follow(List<Station>[] surfaces, int start, Func<float, float, Touch> feel)
    {
        var found = new List<Station>();
        if (surfaces[start].Count == 0) return found;
        Station longest = surfaces[start][0];
        foreach (Station one in surfaces[start])
            if (one.Chord > longest.Chord) longest = one;
        found.Add(longest);
        for (int i = start + 1, missed = 0; i < Stations && missed < 2; i++)
        {
            if (Next(found[^1], surfaces[i]) is { } next) { found.Add(next); missed = 0; }
            else missed++;
        }
        for (int i = start - 1, missed = 0; i >= 0 && missed < 2; i--)
        {
            Station outer = found[0];
            if (Next(outer, surfaces[i]) is { } next)
            {
                float step = Math.Abs(outer.X - next.X);
                Cut(ref next, outer.FrontZ + Sweep * step, outer.BackZ - RearSweep * step, feel);
                found.Insert(0, next);
                missed = 0;
            }
            else missed++;
        }
        return found;
    }

    /// <summary>The surface that carries on from a neighbour: of those that join it, the one that lies beside most of it.</summary>
    private static Station? Next(Station from, List<Station> surfaces)
    {
        Station? best = null;
        float most = 0f;
        foreach (Station one in surfaces)
        {
            float beside = Math.Min(from.FrontZ, one.FrontZ) - Math.Max(from.BackZ, one.BackZ);
            float step = Math.Abs((from.FrontY + from.BackY - one.FrontY - one.BackY) / 2f);
            if (beside <= most || step > .4f + .5f * Math.Abs(from.X - one.X)) continue; // such a step is a radar dish or a pod
            most = beside;
            best = one;
        }
        return best;
    }

    /// <summary>What lies under one line from front to back, as separate surfaces.</summary>
    private static List<Station> Surfaces(float x, float share, float front, float back, Func<float, float, Touch> feel)
    {
        float step = (front - back) / (Steps - 1);
        var found = new List<Station>();
        int first = -1, last = -1;
        Touch atFirst = default, atLast = default;
        for (int i = 0; i <= Steps; i++)
        {
            Touch touch = i < Steps ? feel(x, front - i * step) : Touch.Nothing;
            // A sudden step up or down is the end of the surface: a canted fin, a pod, the edge of a flap.
            bool goesOn = first < 0 || Math.Abs(touch.Height - atLast.Height) < .25f + step;
            if (touch.Part >= 0 && goesOn)
            {
                if (first < 0) { first = i; atFirst = touch; }
                last = i;
                atLast = touch;
            }
            else if (first >= 0 && (i - last > Gap || i >= Steps - 1))
            {
                if (last > first)
                    found.Add(new Station
                    {
                        X = x, Out = share, FrontZ = front - first * step, FrontY = atFirst.Height, FrontPart = atFirst.Part,
                        BackZ = front - last * step, BackY = atLast.Height, BackPart = atLast.Part
                    });
                first = -1;
                if (touch.Part < 0) continue;
                first = last = i;
                atFirst = atLast = touch;
            }
        }
        return found;
    }

    private static void Cut(ref Station station, float front, float back, Func<float, float, Touch> feel)
    {
        if (station.FrontZ > front && feel(station.X, front) is { Part: >= 0 } newFront)
        {
            station.FrontZ = front;
            station.FrontY = newFront.Height;
            station.FrontPart = newFront.Part;
        }
        if (station.BackZ < back && feel(station.X, back) is { Part: >= 0 } newBack)
        {
            station.BackZ = back;
            station.BackY = newBack.Height;
            station.BackPart = newBack.Part;
        }
    }
}
