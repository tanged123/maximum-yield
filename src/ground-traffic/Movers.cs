using System;
using System.Collections.Generic;

namespace GroundTraffic;

/// <summary>A point on the ground, in metres. X is east, Z is north, as in the game.</summary>
internal readonly struct Point
{
    internal readonly float X, Z;

    internal Point(float x, float z)
    {
        X = x;
        Z = z;
    }

    internal float Length => MathF.Sqrt(X * X + Z * Z);
    internal Point Unit => Length < 0.001f ? new Point(0f, 1f) : new Point(X / Length, Z / Length);

    public static Point operator +(Point a, Point b) => new Point(a.X + b.X, a.Z + b.Z);
    public static Point operator -(Point a, Point b) => new Point(a.X - b.X, a.Z - b.Z);
    public static Point operator *(Point a, float by) => new Point(a.X * by, a.Z * by);

    internal static float Dot(Point a, Point b) => a.X * b.X + a.Z * b.Z;
    internal static float Cross(Point a, Point b) => a.X * b.Z - a.Z * b.X;
}

/// <summary>What an aircraft on the ground, or about to be, is doing.</summary>
internal enum Phase
{
    /// <summary>Taxiing from its hangar to a runway.</summary>
    Outbound,

    /// <summary>At the start of its runway, before or during the take-off run.</summary>
    TakingOff,

    /// <summary>Landed and leaving the runway, or taxiing to its stand.</summary>
    Inbound,

    /// <summary>In the air on final approach, or rolling out after touchdown.</summary>
    Landing,

    /// <summary>Not steered from here: a player, a parked aircraft, one that is shutting down.</summary>
    Other,
}

/// <summary>A runway: its centre line and width.</summary>
internal sealed class Strip
{
    internal readonly Point Start, End;
    internal readonly float HalfWidth;
    internal readonly List<Strip> Crossing = new List<Strip>();

    internal Strip(Point start, Point end, float width)
    {
        Start = start;
        End = end;
        HalfWidth = width * 0.5f;
    }

    internal float Length => (End - Start).Length;

    internal float Distance(Point from)
    {
        Point along = End - Start;
        float share = Math.Clamp(Point.Dot(from - Start, along) / Point.Dot(along, along), 0f, 1f);
        return (Start + along * share - from).Length;
    }

    internal bool IsOnPavement(Point position) => Distance(position) < HalfWidth + 3f;

    /// <summary>Fills <see cref="Crossing"/> for a whole airfield.</summary>
    internal static void FindCrossings(IReadOnlyList<Strip> strips)
    {
        foreach (Strip a in strips)
        {
            a.Crossing.Clear();
            foreach (Strip b in strips)
                if (a != b && a.Crosses(b)) a.Crossing.Add(b);
        }
    }

    internal Point Intersection(Strip other)
    {
        Point mine = End - Start, theirs = other.End - other.Start;
        float cross = Point.Cross(mine, theirs);
        return cross == 0f ? Start : Start + mine * (Point.Cross(other.Start - Start, theirs) / cross);
    }

    private bool Crosses(Strip other)
    {
        Point mine = End - Start, theirs = other.End - other.Start;
        float cross = Point.Cross(mine, theirs);
        if (MathF.Abs(cross) < 1f) return false;
        float here = Point.Cross(other.Start - Start, theirs) / cross, there = Point.Cross(other.Start - Start, mine) / cross;
        return here >= 0f && here <= 1f && there >= 0f && there <= 1f;
    }
}

/// <summary>A ground vehicle near a taxiway. It drives where it likes, so aircraft have to look out for it.</summary>
internal readonly struct Vehicle
{
    /// <summary>It counts as being everywhere that it can reach in this many seconds straight ahead.</summary>
    private const float SecondsAhead = 3f;

    internal readonly Point Position, Heading;
    internal readonly float HalfLength, HalfWidth;

    internal Vehicle(Point position, Point heading, float speed, float length, float width)
    {
        float reach = speed * SecondsAhead;
        Position = position + heading * (reach * 0.5f);
        Heading = heading;
        HalfLength = (length + reach) * 0.5f;
        HalfWidth = width * 0.5f;
    }
}

/// <summary>One aircraft. The caller fills the first part before each step and reads the second part after it.</summary>
internal sealed class Mover
{
    internal readonly int Id;

    internal Point Position, Heading = new Point(0f, 1f);
    internal float Speed, HalfLength, HalfWidth;
    internal bool Airborne;
    internal Phase Phase;

    /// <summary>The way ahead, from the next point to turn at to the destination.</summary>
    internal readonly List<Point> Route = new List<Point>();

    /// <summary>The runway it takes off from or lands on, and the direction.</summary>
    internal Strip Runway;
    internal bool Reverse;

    /// <summary>The highest taxi speed that still lets it stop where it has to. Zero means stand still.</summary>
    internal float SpeedLimit;

    /// <summary>At the start of its runway: whether it may begin its take-off run.</summary>
    internal bool MayRoll;

    /// <summary>It stands because it was told to, so it isn't stuck.</summary>
    internal bool IsHeld;

    /// <summary>It stands for a runway, not for another aircraft in its way.</summary>
    internal bool IsWaitingForRunway;

    /// <summary>A ground vehicle is the nearest thing in its way.</summary>
    internal bool IsBehindVehicle;

    /// <summary>Two or more aircraft block each other, and this one has to go for the others to move.</summary>
    internal bool ShouldLeave;

    /// <summary>About to touch down with somebody on the runway: it has to climb away and try again.</summary>
    internal bool ShouldGoAround;

    /// <summary>Seconds it has stood still, whatever the reason.</summary>
    internal float StoodFor;

    // Kept between steps.
    internal readonly List<Point> Ahead = new List<Point>();
    internal Mover WaitsFor, RunwayHeldBy;
    internal Strip Cleared;
    internal bool Rolling;
    internal int WentRound;
    internal float WaitingSince = float.MaxValue, PushUntil, BlockedFor, StoodForVehicle, IgnoresVehiclesUntil, FreeAhead, ToRunway;
    internal Strip NextRunway;

    internal Mover(int id) => Id = id;

    /// <summary>Forgets what it was told on an earlier visit.</summary>
    internal void Reset()
    {
        Cleared = null;
        Rolling = MayRoll = ShouldLeave = ShouldGoAround = IsHeld = IsWaitingForRunway = false;
        SpeedLimit = StoodFor = BlockedFor = PushUntil = StoodForVehicle = IgnoresVehiclesUntil = 0f;
        WaitingSince = float.MaxValue;
    }

    internal bool IsTaxiing => Phase == Phase.Outbound || Phase == Phase.Inbound;
    internal Point Threshold => Reverse ? Runway.End : Runway.Start;
    internal Point TakeoffDirection => (Reverse ? Runway.Start - Runway.End : Runway.End - Runway.Start).Unit;
}
