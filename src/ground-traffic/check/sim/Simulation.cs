using System;
using System.Collections.Generic;
using System.Linq;

namespace GroundTraffic.Simulation;

internal sealed class Result
{
    internal int Departed, Landed, Jams, Left, Home, Rounds, Touches, Runs = 1;
    internal float LongestStand, TotalWait;

    internal void Add(Result other)
    {
        if (Departed + Landed + Jams == 0 && TotalWait == 0f) Runs = 0;
        Departed += other.Departed;
        Landed += other.Landed;
        Jams += other.Jams;
        Left += other.Left;
        Home += other.Home;
        Rounds += other.Rounds;
        Touches += other.Touches;
        LongestStand = Math.Max(LongestStand, other.LongestStand);
        TotalWait += other.TotalWait;
        Runs++;
    }

    public override string ToString() =>
        $"took off {Departed / (float)Runs,5:0.0}, landed {Landed / (float)Runs,4:0.0}, hangar to air {TotalWait / Math.Max(Departed, 1),4:0} s, longest stand {LongestStand,4:0} s, jams {Jams}, sent away {Left}, landed and put away early {Home}, went round {Rounds}, touches {Touches}";
}

/// <summary>Twenty minutes of traffic at one airfield, with aircraft launched as fast as the hangars allow.</summary>
internal sealed class Simulation
{
    private const float Tick = 0.1f, Minutes = 20f, JamSeconds = 240f;

    private sealed class Plane
    {
        internal Mover Mover;
        internal float Born, Along, TakeoffSpeed, Acceleration, Align = 6f, Parked;
        internal bool GameQueued, Jammed;
        internal readonly HashSet<Plane> Touched = new();
    }

    private readonly Airfield field;
    private readonly bool gameRules, limited;
    private readonly Random random;
    private readonly Controller controller;
    private readonly List<Plane> planes = new();
    private readonly Dictionary<Strip, Queue<Plane>> queues = new();
    private readonly float[] hangarFree;
    private readonly Result result = new();
    private int ids;
    private float now;
    internal bool Trace;

    internal Simulation(Airfield field, bool gameRules, bool limited, int seed)
    {
        this.field = field;
        this.gameRules = gameRules;
        this.limited = limited;
        random = new Random(seed);
        var strips = field.Strips.Select(s => new Strip(s.Start, s.End, s.HalfWidth * 2f)).ToList();
        this.strips = strips;
        controller = new Controller(strips);
        foreach (Strip strip in strips) queues[strip] = new Queue<Plane>();
        hangarFree = new float[field.Hangars.Count];
    }

    private readonly List<Strip> strips;

    internal Result Run()
    {
        float nextLaunch = 0f, nextLander = 90f, nextControl = 0f;
        while (now < Minutes * 60f)
        {
            if (now >= nextLaunch)
            {
                nextLaunch = now + 5f;
                Launch();
            }
            if (now >= nextLander)
            {
                nextLander = now + 90f + random.Next(180);
                AddLander();
            }
            if (now >= nextControl)
            {
                nextControl = now + (gameRules ? 1f : 0.2f);
                if (gameRules) StepGame();
                else controller.Step(0.2f);
                if (!gameRules)
                    foreach (Plane plane in planes.Where(p => p.Mover.ShouldLeave).ToList()) { if (plane.Mover.Phase == Phase.Inbound) result.Home++; else result.Left++; if (Trace) Say(plane, "sent away, waits for " + plane.Mover.WaitsFor?.Id); Remove(plane); }
            }
            foreach (Plane plane in planes.ToList()) Move(plane);
            CountTouches();
            now += Tick;
            if (Trace && (int)(now * 10) % 300 == 0)
                Console.WriteLine($"  {now:0}: " + string.Join("; ", planes.Select(p => $"{p.Mover.Id}{p.Mover.Phase.ToString()[0]}({p.Mover.Position.X:0},{p.Mover.Position.Z:0}) v{p.Mover.Speed:0} s{p.Mover.StoodFor:0}{(p.Mover.IsWaitingForRunway ? " rwy" : "")}{(p.Mover.Rolling ? " roll" : "")}{(p.Mover.WaitsFor != null ? " w" + p.Mover.WaitsFor.Id : "")}{(p.Mover.Cleared != null ? " clr" : "")}")));
        }
        return result;
    }

    private void Say(Plane plane, string what) => Console.WriteLine($"  {now:0} {plane.Mover.Id} {plane.Mover.Phase} at {plane.Mover.Position.X:0},{plane.Mover.Position.Z:0}: {what}");

    private void Launch()
    {
        if (limited && !Room.HasRoom(planes.Select(p => p.Mover), strips.Count)) return;
        foreach (int i in Enumerable.Range(0, field.Hangars.Count).OrderBy(_ => random.Next()))
        {
            (Point at, Point facing) = field.Hangars[i];
            if (hangarFree[i] > now || planes.Any(p => (p.Mover.Position - at).Length < 40f + p.Mover.HalfLength)) continue;
            int kind = random.Next(10);
            (float length, float width, float speed, float push) = kind < 7 ? (16f, 11f, 70f, 6f) : kind < 9 ? (24f, 20f, 75f, 4.5f) : (44f, 40f, 80f, 3f);
            Strip strip = null;
            bool reverse = false;
            float nearest = float.MaxValue;
            foreach (Strip s in strips)
            {
                if ((s.Start - at).Length < nearest) (nearest, strip, reverse) = ((s.Start - at).Length, s, false);
                if ((s.End - at).Length < nearest) (nearest, strip, reverse) = ((s.End - at).Length, s, true);
            }
            List<Point> route = field.FindRoute(at, reverse ? strip.End : strip.Start);
            if (route == null) continue;
            var plane = new Plane { Born = now, TakeoffSpeed = speed, Acceleration = push, Mover = new Mover(ids++) { Position = at, Heading = facing.Unit, HalfLength = length / 2, HalfWidth = width / 2, Phase = Phase.Outbound, Runway = strip, Reverse = reverse } };
            plane.Mover.Route.AddRange(route);
            Add(plane);
            hangarFree[i] = now + 20f;
            return;
        }
    }

    private void AddLander()
    {
        int s = random.Next(strips.Count);
        Strip strip = strips[s];
        if (field.Stands.Count == 0 || field.Exits[s].Length == 0) return;
        bool reverse = random.Next(2) == 0;
        var mover = new Mover(ids++) { HalfLength = 8, HalfWidth = 5.5f, Phase = Phase.Landing, Runway = strip, Reverse = reverse, Airborne = true, Speed = 70f };
        mover.Heading = mover.TakeoffDirection;
        mover.Position = mover.Threshold - mover.Heading * 4500f;
        Add(new Plane { Mover = mover, Born = now });
    }

    private void Add(Plane plane)
    {
        planes.Add(plane);
        controller.Movers.Add(plane.Mover);
    }

    private void Remove(Plane plane)
    {
        planes.Remove(plane);
        controller.Movers.Remove(plane.Mover);
    }

    private void Move(Plane plane)
    {
        Mover mover = plane.Mover;
        switch (mover.Phase)
        {
            case Phase.Outbound:
                Taxi(plane);
                if ((mover.Position - mover.Threshold).Length < 12f + mover.HalfLength * 1.2f)
                {
                    mover.Phase = Phase.TakingOff;
                    if (gameRules && !plane.GameQueued) queues[mover.Runway].Enqueue(plane);
                }
                break;
            case Phase.Inbound:
                Taxi(plane);
                if (mover.Route.Count == 0 || mover.Route.Count == 1 && (mover.Route[0] - mover.Position).Length < 25f)
                {
                    mover.Phase = Phase.Other;
                    mover.Speed = 0f;
                }
                break;
            case Phase.TakingOff:
                TakeOff(plane);
                break;
            case Phase.Landing:
                Land(plane);
                break;
            case Phase.Other:
                plane.Parked += Tick;
                if (plane.Parked > 10f)
                {
                    result.Landed++;
                    Remove(plane);
                }
                break;
        }
        if (mover.StoodFor > result.LongestStand) result.LongestStand = mover.StoodFor;
        if (mover.StoodFor > JamSeconds && !plane.Jammed)
        {
            plane.Jammed = true;
            result.Jams++;
            if (Trace) Say(plane, "jammed, waits for " + mover.WaitsFor?.Id);
        }
        if (gameRules) mover.StoodFor = mover.Speed < 0.5f ? mover.StoodFor + Tick : 0f;
    }

    private static void Accelerate(Mover mover, float target)
    {
        float change = target - mover.Speed;
        mover.Speed = Math.Max(0f, mover.Speed + Math.Clamp(change, -3f * Tick, 1.5f * Tick));
    }

    private static void Taxi(Plane plane)
    {
        Mover mover = plane.Mover;
        float turn = mover.Route.Count > 0 ? Point.Dot(mover.Heading, (mover.Route[0] - mover.Position).Unit) : 1f;
        Accelerate(mover, Math.Min(mover.SpeedLimit, turn < 0.9f ? 4f : 14f));
        float left = mover.Speed * Tick;
        while (left > 0f && mover.Route.Count > 0)
        {
            Point leg = mover.Route[0] - mover.Position;
            if (leg.Length <= left)
            {
                left -= leg.Length;
                mover.Position = mover.Route[0];
                mover.Route.RemoveAt(0);
                continue;
            }
            // The nose comes round at a rate, as with a steered wheel.
            mover.Heading = (mover.Heading + leg.Unit * (0.12f * mover.Speed * Tick)).Unit;
            mover.Position += leg.Unit * left;
            left = 0f;
        }
    }

    private void TakeOff(Plane plane)
    {
        Mover mover = plane.Mover;
        Point direction = mover.TakeoffDirection;
        if (mover.Airborne)
        {
            mover.Position += direction * (mover.Speed * Tick);
            plane.Along += mover.Speed * Tick;
            if (plane.Along > 800f)
            {
                result.Departed++;
                result.TotalWait += now - plane.Born;
                Remove(plane);
            }
            return;
        }
        if (!gameRules && !mover.MayRoll)
        {
            Accelerate(mover, 0f);
            return;
        }
        if (plane.Align > 0f)
        {
            plane.Align -= Tick;
            Accelerate(mover, 4f);
            Point line = mover.Runway.Start + direction * Point.Dot(mover.Position - mover.Runway.Start, direction);
            mover.Position += (line - mover.Position) * (0.3f * Tick) + direction * (mover.Speed * Tick);
            mover.Heading = (mover.Heading + direction * (0.8f * Tick)).Unit;
            return;
        }
        mover.Heading = direction;
        // The game's take-off doesn't look ahead: it runs into whatever stands there.
        mover.Speed += plane.Acceleration * Tick;
        mover.Position += direction * (mover.Speed * Tick);
        if (gameRules && mover.Speed > 10f) DequeueHead(mover.Runway, plane);
        if (mover.Speed > plane.TakeoffSpeed) mover.Airborne = true;
    }

    private void Land(Plane plane)
    {
        Mover mover = plane.Mover;
        Point direction = mover.TakeoffDirection;
        mover.Position += direction * (mover.Speed * Tick);
        if (mover.Airborne)
        {
            if (mover.ShouldGoAround)
            {
                result.Rounds++;
                mover.ShouldGoAround = false;
                mover.Position = mover.Threshold - mover.TakeoffDirection * 7000f;
                return;
            }
            if (Point.Dot(mover.Position - mover.Threshold, direction) < 150f) return;
            mover.Airborne = false;
        }
        mover.Speed = Math.Max(12f, mover.Speed - 5f * Tick);
        if (mover.Speed > 14f) return;
        Point[] exits = field.Exits[strips.IndexOf(mover.Runway)];
        Point exit = exits.Where(e => Point.Dot(e - mover.Position, direction) > 0f).DefaultIfEmpty(exits[^1]).MinBy(e => (e - mover.Position).Length);
        Point stand = field.Stands.MinBy(s => (s - exit).Length);
        List<Point> route = field.FindRoute(exit, stand);
        if (route == null)
        {
            Remove(plane);
            return;
        }
        mover.Route.Clear();
        mover.Route.Add(exit);
        mover.Route.AddRange(route);
        mover.Phase = Phase.Inbound;
        mover.Runway = null;
    }

    private void CountTouches()
    {
        for (int i = 0; i < planes.Count; i++)
            for (int j = i + 1; j < planes.Count; j++)
            {
                Mover a = planes[i].Mover, b = planes[j].Mover;
                if (a.Airborne || b.Airborne || planes[i].Touched.Contains(planes[j]) || !Overlap(a, b)) continue;
                planes[i].Touched.Add(planes[j]);
                result.Touches++;
                if (Trace) Say(planes[i], $"touches {b.Id} {b.Phase} at {b.Position.X:0},{b.Position.Z:0}");
            }
    }

    /// <summary>Fuselages and wings as two crossed lines: the corners of a box around an aircraft are empty.</summary>
    private static bool Overlap(Mover a, Mover b)
    {
        if ((a.Position - b.Position).Length > a.HalfLength + b.HalfLength + 5f) return false;
        foreach (var (p, q) in Lines(a))
            foreach (var (r, s) in Lines(b))
                if (Cross(p, q, r, s)) return true;
        return false;
    }

    private static (Point, Point)[] Lines(Mover m)
    {
        Point side = new(m.Heading.Z, -m.Heading.X);
        return new[] { (m.Position - m.Heading * m.HalfLength, m.Position + m.Heading * m.HalfLength), (m.Position - side * m.HalfWidth, m.Position + side * m.HalfWidth) };
    }

    private static bool Cross(Point a, Point b, Point c, Point d) =>
        Point.Cross(b - a, c - a) * Point.Cross(b - a, d - a) < 0f && Point.Cross(d - c, a - c) * Point.Cross(d - c, b - c) < 0f;

    // The game's own rules, from AIPilotTaxiState and Airbase.Runway.

    private void DequeueHead(Strip strip, Plane plane)
    {
        if (queues[strip].TryPeek(out Plane head) && (head == plane || !planes.Contains(head))) queues[strip].Dequeue();
    }

    private bool InUseByOthers(Strip strip, Plane plane) =>
        planes.Any(p => p != plane && p.Mover.Phase == Phase.Landing && p.Mover.Runway == strip) || queues[strip].TryPeek(out Plane head) && head != plane;

    private void StepGame()
    {
        foreach (Plane plane in planes)
        {
            Mover mover = plane.Mover;
            if (!mover.IsTaxiing) continue;
            float urgency = 0f;
            foreach (Plane other in planes)
            {
                if (other == plane || other.Mover.Airborne) continue;
                Point offset = other.Mover.Position - mover.Position, to = offset.Unit;
                float mine = Point.Dot(to, mover.Heading), theirs = -Point.Dot(to, other.Mover.Heading);
                if (mine < 0f) continue;
                float gap = offset.Length - other.Mover.HalfLength * 1.2f - mover.HalfLength * 1.2f;
                if (gap < 50f && theirs > 0f && !(mine > theirs)) break;
                urgency += Math.Max(mover.Speed - 3f * MathF.Sqrt(Math.Max(gap - 10f, 0f)), 0f);
            }
            float speed = 12f * (1f - urgency);
            mover.IsWaitingForRunway = false;
            if (mover.Phase == Phase.Outbound)
            {
                float distance = (mover.Threshold - mover.Position).Length;
                Strip strip = mover.Runway;
                bool wait = false;
                if (distance <= 100f && Point.Dot(mover.TakeoffDirection, mover.Heading) >= 0f)
                {
                    bool free;
                    if (planes.Any(p => p.Mover.Phase == Phase.Landing && p.Mover.Runway == strip)) free = false;
                    else if (queues[strip].TryPeek(out Plane head))
                    {
                        if (!planes.Contains(head)) queues[strip].Dequeue();
                        free = head == plane;
                    }
                    else free = !strip.Crossing.Any(c => InUseByOthers(c, plane));
                    if (free && !plane.GameQueued && urgency < 0.1f)
                    {
                        queues[strip].Enqueue(plane);
                        plane.GameQueued = true;
                    }
                    if (urgency > 0.1f && plane.GameQueued)
                    {
                        DequeueHead(strip, plane);
                        plane.GameQueued = false;
                        free = false;
                    }
                    wait = !free;
                }
                if (distance > 60f && !field.AllowTaxiDuringTakeoffs && !strip.IsOnPavement(mover.Position))
                    wait |= strips.Any(s => InUseByOthers(s, plane) && Approaches(s, mover));
                if (wait) speed = 0f;
                mover.IsWaitingForRunway = wait;
            }
            mover.SpeedLimit = Math.Max(speed, 0f);
        }
    }

    private static bool Approaches(Strip strip, Mover mover)
    {
        Point along = (strip.End - strip.Start).Unit;
        Point nearest = strip.Start + along * Point.Dot(mover.Position - strip.Start, along) - mover.Position;
        return Point.Dot(nearest, mover.Heading) >= 0f && nearest.Length < 40f + mover.HalfLength * 1.2f;
    }
}
