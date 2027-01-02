using System;
using System.Collections.Generic;
using UnityEngine;

namespace WingVapour;

/// <summary>The vapour of one aircraft: finds its wings, measures how hard it turns and lets streaks rush over it.</summary>
internal sealed class Craft
{
    private const int MostPerFrame = 200;

    /// <summary>A place on the skin, fixed to the piece it lies on, so that it follows a swinging wing and goes with a lost one.</summary>
    private struct Anchor
    {
        internal Transform Piece;
        internal Vector3 Place;
        internal UnitPart[] Holds;
    }

    private sealed class Wing
    {
        internal Anchor[] Front, Back;
        internal float[] Out;
        // Where they are this frame, in metres from the aircraft's origin.
        internal Vector3[] Fronts, Backs;
        internal bool[] There;
        internal float Due;
        internal int Count;
    }

    /// <summary>What was found on the first aircraft of a type, for the others: on which piece each place lies, and where.</summary>
    private sealed class Known
    {
        internal float HalfSpan;
        internal readonly List<Spot[]> Wings = new();
    }

    private struct Spot
    {
        internal string Front, Back;
        internal Vector3 FrontPlace, BackPlace;
        internal float Out;
    }

    private static readonly Dictionary<string, Known> Types = new();

    private readonly Aircraft aircraft;
    private readonly Transform root;
    private readonly Others others;
    private readonly System.Random random = new(); // Unity's own is left alone: the game and other mods draw from it
    private readonly List<Wing> wings = new();

    private readonly string type;
    private Shape shape;
    private ParticleSystem streaks;
    private ParticleSystem.EmitParams streak;
    private float halfSpan, chord, tonnes;
    private Vector3 middle;
    private Vector3 before;
    private bool searched, measured;
    private float g = 1f, strength, cone, coneDue, nextSweep;
    private int sweeps;

    internal Craft(Aircraft aircraft, Others others)
    {
        this.aircraft = aircraft;
        this.others = others;
        root = aircraft.transform;
        type = aircraft.definition != null ? aircraft.definition.jsonKey : aircraft.name;
    }

    internal float Span => 2f * halfSpan;

    internal bool Alive => aircraft != null && !aircraft.disabled;

    /// <summary>
    /// Looks for its wings, once it flies: then wings are unfolded, the flaps mostly in and nothing covers them. Returns true while it is
    /// busy, so that only one aircraft is looked at a time.
    /// </summary>
    internal bool Search()
    {
        if (searched || aircraft.rb == null || aircraft.speed < 70f) return false;
        try
        {
            if (shape == null)
            {
                if (Types.TryGetValue(type, out Known known) && Recall(known)) Begin();
                else shape = new Shape(root);
            }
            else if (shape.Ready())
            {
                Take();
                shape = null;
            }
        }
        catch (Exception problem)
        {
            Plugin.Log.LogWarning($"{type}: its wings can't be read, it keeps what it has. {problem}");
            Types[type] = new Known();
            shape = null;
        }
        searched = shape == null;
        return !searched;
    }

    private void Take()
    {
        var known = new Known { HalfSpan = halfSpan = shape.HalfSpan };
        foreach (List<Layout.Station> found in new[] { shape.Left, shape.Right })
        {
            if (found.Count == 0) continue;
            var spots = new Spot[found.Count];
            for (int i = 0; i < spots.Length; i++)
            {
                Layout.Station at = found[i];
                spots[i].Out = at.Out;
                spots[i].Front = Path(shape.Holder(at.FrontPart));
                spots[i].Back = Path(shape.Holder(at.BackPart));
                spots[i].FrontPlace = shape.Inside(at.FrontPart, new Vector3(at.X, at.FrontY, at.FrontZ));
                spots[i].BackPlace = shape.Inside(at.BackPart, new Vector3(at.X, at.BackY, at.BackZ));
            }
            known.Wings.Add(spots);
        }
        Types[type] = known;
        if (known.Wings.Count == 0) Plugin.Log.LogInfo($"{type}: no wings found, it keeps what it has");
        else if (!Recall(known)) Plugin.Log.LogWarning($"{type}: its wings can't be found again, it keeps what it has");
        else
        {
            Begin();
            Plugin.Log.LogInfo($"{type}: {Span:0.0} m wide, wings {chord:0.0} m deep");
        }
    }

    private string Path(Transform piece)
    {
        string path = piece.name;
        for (Transform up = piece.parent; up != null && up != root; up = up.parent) path = up.name + "/" + path;
        return path;
    }

    private bool Recall(Known known)
    {
        halfSpan = known.HalfSpan;
        wings.Clear();
        foreach (Spot[] spots in known.Wings)
        {
            var wing = new Wing
            {
                Count = spots.Length, Front = new Anchor[spots.Length], Back = new Anchor[spots.Length], Out = new float[spots.Length],
                Fronts = new Vector3[spots.Length], Backs = new Vector3[spots.Length], There = new bool[spots.Length]
            };
            for (int i = 0; i < spots.Length; i++)
            {
                wing.Front[i] = Hold(spots[i].Front, spots[i].FrontPlace);
                wing.Back[i] = Hold(spots[i].Back, spots[i].BackPlace);
                wing.Out[i] = spots[i].Out;
                if (wing.Front[i].Piece == null || wing.Back[i].Piece == null) return false;
            }
            wings.Add(wing);
        }
        return true;
    }

    private Anchor Hold(string path, Vector3 place)
    {
        Transform piece = root.Find(path);
        return piece == null ? default : new Anchor { Piece = piece, Place = place, Holds = piece.GetComponentsInParent<UnitPart>(true) };
    }

    private void Begin()
    {
        if (wings.Count == 0) return;
        float chords = 0f;
        int count = 0;
        foreach (Wing wing in wings)
        {
            for (int i = 0; i < wing.Count; i++)
            {
                Place(wing, i);
                chords += wing.Fronts[i].z - wing.Backs[i].z;
                count++;
            }
            middle = new Vector3(0f, (wing.Fronts[0].y + wing.Backs[0].y) / 2f, (wing.Fronts[0].z + wing.Backs[0].z) / 2f);
        }
        chord = chords / count;
        tonnes = aircraft.GetMass() / 1000f;
        streaks = Look.Make(root);
        others.Silence(aircraft);
    }

    private void Place(Wing wing, int i)
    {
        wing.Fronts[i] = root.InverseTransformPoint(wing.Front[i].Piece.TransformPoint(wing.Front[i].Place));
        wing.Backs[i] = root.InverseTransformPoint(wing.Back[i].Piece.TransformPoint(wing.Back[i].Place));
    }

    private static bool There(Anchor anchor)
    {
        if (anchor.Piece == null || !anchor.Piece.gameObject.activeInHierarchy) return false;
        foreach (UnitPart part in anchor.Holds)
            if (part == null || part.IsDetached() || part.fragmented) return false;
        return true;
    }

    internal void Measure(float weather, float clouds)
    {
        if (streaks == null) return;
        if (sweeps < 3 && Time.time >= nextSweep)
        {
            // Some mods add their vapour a moment after the aircraft appears.
            others.Silence(aircraft);
            sweeps++;
            nextSweep = Time.time + 2f;
        }
        Rigidbody body = aircraft.CockpitRB();
        if (body == null) return;
        Vector3 velocity = body.linearVelocity;
        float seconds = Time.fixedDeltaTime;
        if (measured)
        {
            float pull = Vector3.Dot((velocity - before) / seconds - Physics.gravity, root.up) / 9.81f;
            if (Mathf.Abs(pull) < 30f) g += (pull - g) * (1f - Mathf.Exp(-seconds / .1f)); // more is a collision or a jump, not a turn
        }
        before = velocity;
        measured = true;

        Vector3 air = root.InverseTransformDirection(velocity);
        float speed = velocity.magnitude, altitude = root.GlobalPosition().y;
        float mach = speed / LevelInfo.GetSpeedOfSound(altitude), density = LevelInfo.GetAirDensity(altitude);
        float angle = Mathf.Atan2(-air.y, Mathf.Max(1f, air.z)) * Mathf.Rad2Deg;
        float damp = Rules.Damp(weather, altitude, clouds);
        strength = Rules.Follow(strength, Rules.Wings(g, angle, speed, mach, density, damp, tonnes), seconds);
        cone = Rules.Follow(cone, air.z > 0f ? Rules.Cone(mach, density, damp) : 0f, seconds);
    }

    internal void Draw(Vector3 from, float light)
    {
        if (streaks == null || Time.deltaTime <= 0f) return;
        bool overWings = strength > .02f, around = cone > .02f;
        if (!overWings && !around) return;
        float distance = Vector3.Distance(from, root.position);
        if (distance > Rules.SeenFrom(Span)) return;
        float coarse = Rules.Coarse(distance, Span);
        float fade = 1f - Rules.Ramp(.8f, 1f, distance / Rules.SeenFrom(Span));
        float seconds = Mathf.Min(Time.deltaTime, .05f);
        if (overWings)
            foreach (Wing wing in wings) Over(wing, seconds, coarse, fade, light);
        if (around) Around(seconds, coarse, fade, light);
    }

    private void Over(Wing wing, float seconds, float coarse, float fade, float light)
    {
        float reach = Rules.Reach(strength), deepest = 0f;
        for (int i = 0; i < wing.Count; i++)
        {
            wing.There[i] = There(wing.Front[i]) && There(wing.Back[i]);
            if (!wing.There[i]) continue;
            Place(wing, i);
            float depth = wing.Fronts[i].z - wing.Backs[i].z;
            deepest = Mathf.Max(deepest, depth);
        }
        if (deepest <= 0f) return;
        // Streaks are thrown evenly over a rectangle round the wing, and those beside the wing are dropped again.
        float area = deepest * (wing.Out[wing.Count - 1] - wing.Out[0]) * halfSpan;

        float width = Flow.Width(chord) * coarse;
        wing.Due = Mathf.Min(wing.Due + Flow.Rate(area, width, Flow.Life(chord), Flow.Layers) * seconds, MostPerFrame);
        for (; wing.Due >= 1f; wing.Due--)
        {
            bool thin = random.Next(Flow.ThinEvery) == 0;
            float at = (thin ? .35f * Next() : Next()) * (wing.Count - 1);
            int inner = Math.Min((int)at, wing.Count - 2);
            float share = at - inner;
            if (!wing.There[inner] || !wing.There[inner + 1]) continue;
            float outwards = Mathf.Lerp(wing.Out[inner], wing.Out[inner + 1], share);
            if (outwards > reach) continue;
            Vector3 front = Vector3.Lerp(wing.Fronts[inner], wing.Fronts[inner + 1], share);
            Vector3 back = Vector3.Lerp(wing.Backs[inner], wing.Backs[inner + 1], share);
            if (!thin && Next() * deepest > front.z - back.z) continue;

            float size = width * (thin ? .45f : Mathf.Lerp(.7f, 1.3f, Next()));
            Vector3 way = back - front;
            Vector3 start = front + way * (thin ? .1f : .15f + .4f * Next());
            Vector3 end = thin ? back + .5f * way : back;
            start.y += Flow.Lift(size, chord, false);
            end.y += Flow.Lift(size, chord, true);
            // Thinner towards the edge of what it covers, so that no line shows where the vapour ends.
            float alpha = Flow.Opacity * (thin ? 1.3f : 1f) * Mathf.Sqrt(strength) * (1f - .7f * Rules.Smooth(.5f * reach, reach, outwards));
            Emit(start, end, size, alpha * fade, light);
        }
    }

    private void Around(float seconds, float coarse, float fade, float light)
    {
        float rim = Flow.Rim * halfSpan, inside = Flow.Root * halfSpan, depth = Flow.Depth * rim;
        float side = Mathf.Sqrt((rim - inside) * (rim - inside) + depth * depth);
        float width = Flow.Width(1.3f * side) * coarse, life = Flow.Life(side);
        coneDue = Mathf.Min(coneDue + Flow.Rate(Mathf.PI * (rim + inside) * side, width, life, Flow.ConeLayers) * seconds, MostPerFrame);
        for (; coneDue >= 1f; coneDue--)
        {
            float angle = 2f * Mathf.PI * Next(), along = .6f * Next();
            var outwards = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f);
            Vector3 first = middle + inside * outwards + .5f * depth * Vector3.forward;
            Vector3 last = middle + rim * outwards - .5f * depth * Vector3.forward;
            Emit(Vector3.Lerp(first, last, along), last, width * Mathf.Lerp(.7f, 1.3f, Next()), Flow.ConeOpacity * cone * fade, light);
        }
    }

    private void Emit(Vector3 start, Vector3 end, float size, float alpha, float light)
    {
        float life = Flow.Life((end - start).magnitude);
        streak.position = start;
        streak.velocity = (end - start) / life;
        streak.startLifetime = life;
        streak.startSize = size;
        streak.startColor = new Color(.96f * light, .98f * light, light, alpha);
        streaks.Emit(streak, 1);
    }

    private float Next() => (float)random.NextDouble();

    internal void Remove()
    {
        if (streaks != null) UnityEngine.Object.Destroy(streaks.gameObject);
        streaks = null;
    }
}
