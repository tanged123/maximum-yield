using System;
using System.Collections.Generic;

namespace GroundTraffic;

/// <summary>
/// Ground control of one airfield. Decides who may move, who gives way and who gets the runway next. Knows nothing of the
/// game, so the simulation in check/sim can run it on any airfield.
/// </summary>
/// <remarks>
/// Three rules make up the speed limit of a taxiing aircraft. It stops short of anything that stands or moves on its way.
/// Where its way meets another's, one of the two waits before the meeting point. And it stays off every runway until it is
/// cleared for it, one aircraft at a time.
/// </remarks>
internal sealed class Controller
{
    internal const float TaxiSpeed = 18f;

    private const float LookAhead = 260f, StepLength = 6f, Braking = 1.3f;
    private const float Gap = 6f, SideGap = 2f, RunwayMargin = 6f;

    /// <summary>A lander this close in time keeps others off its runway. Entering and taking off takes about this long.</summary>
    private const float LanderSeconds = 40f, LanderSecondsLinedUp = 25f;

    /// <summary>After a long wait for the runway a lander has to be this close to come first. One further out goes round.</summary>
    private const float LanderSecondsAtMost = 14f, GoAroundSeconds = 8f;

    /// <summary>A lander that went round this often comes first again.</summary>
    private const int MostRounds = 3;

    /// <summary>Who has waited this long for a runway goes before everybody who has not.</summary>
    private const float LongWait = 60f;

    /// <summary>The next aircraft may enter once the one before it is this far down the runway and this fast.</summary>
    private const float FollowMeters = 150f, FollowSpeed = 15f;

    /// <summary>The next one may start its run once the one before it is this far ahead and this fast, or in the air.</summary>
    private const float RollMeters = 500f, RollSpeed = 45f;

    /// <summary>After this long in a ring of aircraft that wait for each other, one of them ignores who goes first.</summary>
    private const float PushAfter = 5f, PushFor = 12f;

    /// <summary>After this long nose to nose, one of them has to go.</summary>
    private const float LeaveAfter = 45f, LandedLeavesAfter = 12f;

    /// <summary>After this long behind somebody who is parked in the way, such as a player who left the keyboard, it goes.</summary>
    private const float ParkedLeavesAfter = 120f;

    /// <summary>
    /// How long an aircraft stands for a ground vehicle. One that is parked there never goes away, so then the aircraft
    /// drives on for a while, whatever comes of it, and doesn't hold up everybody behind it.
    /// </summary>
    private const float VehiclePatience = 20f, VehicleIgnoredFor = 20f;

    internal readonly List<Mover> Movers = new List<Mover>();
    internal readonly List<Vehicle> Vehicles = new List<Vehicle>();
    private readonly IReadOnlyList<Strip> strips;
    private readonly List<Mover> ring = new List<Mover>();
    private float now;

    internal Controller(IReadOnlyList<Strip> strips)
    {
        this.strips = strips;
        Strip.FindCrossings(strips);
    }

    /// <summary>Works out what everybody does next. Call it a few times a second.</summary>
    internal void Step(float seconds)
    {
        now += seconds;
        foreach (Mover mover in Movers) Prepare(mover, seconds);
        foreach (Mover mover in Movers)
            if (mover.IsTaxiing) FindWay(mover);
        foreach (Strip strip in strips) ClearNext(strip);
        foreach (Mover mover in Movers)
        {
            if (mover.IsTaxiing) SetSpeed(mover);
            else if (mover.Phase == Phase.TakingOff) SetTakeoff(mover);
            else if (mover.Phase == Phase.Landing) SetLanding(mover);
        }
        foreach (Mover mover in Movers)
        {
            LosePatience(mover, seconds);
            Untangle(mover, seconds);
        }
    }

    private void Prepare(Mover mover, float seconds)
    {
        mover.StoodFor = mover.Speed < 0.5f ? mover.StoodFor + seconds : 0f;
        mover.WaitsFor = mover.RunwayHeldBy = null;
        mover.IsHeld = mover.IsWaitingForRunway = mover.IsBehindVehicle = mover.ShouldLeave = false;
        mover.FreeAhead = mover.ToRunway = float.MaxValue;
        mover.NextRunway = null;
        mover.Ahead.Clear();
        if (mover.Phase != Phase.TakingOff) mover.Rolling = false;
        if (!mover.IsTaxiing)
        {
            mover.WaitingSince = float.MaxValue;
            if (mover.Phase != Phase.TakingOff) mover.Cleared = null;
            return;
        }
        Sample(mover);
        FindRunway(mover);
    }

    /// <summary>Lays points along the way ahead at even distances. Point n is n times <see cref="StepLength"/> away.</summary>
    private static void Sample(Mover mover)
    {
        Point from = mover.Position;
        mover.Ahead.Add(from);
        float left = StepLength;
        int most = (int)(LookAhead / StepLength);
        for (int i = 0; i < mover.Route.Count && mover.Ahead.Count < most; i++)
        {
            Point leg = mover.Route[i] - from;
            float length = leg.Length;
            float at = left;
            for (; at <= length && mover.Ahead.Count < most; at += StepLength) mover.Ahead.Add(from + leg * (at / length));
            left = at - length;
            from = mover.Route[i];
        }
    }

    /// <summary>How far its nose may go before it reaches a runway that it isn't cleared for.</summary>
    private void FindRunway(Mover mover)
    {
        bool stillOnCleared = false;
        foreach (Strip strip in strips)
        {
            float edge = strip.HalfWidth + RunwayMargin;
            bool on = strip.Distance(mover.Position) < strip.HalfWidth + mover.HalfLength;
            int first = -1;
            for (int i = 0; i < mover.Ahead.Count && first < 0; i++)
                if (strip.Distance(mover.Ahead[i]) < edge) first = i;
            if (strip == mover.Cleared) stillOnCleared = first >= 0 || on;
            // On it already, or landed on it: the only way is off.
            if (first < 0 || strip.IsOnPavement(mover.Position)) continue;
            float distance = Math.Max(first * StepLength - mover.HalfLength, 0f);
            if (distance >= mover.ToRunway) continue;
            mover.ToRunway = distance;
            mover.NextRunway = strip;
        }
        if (mover.Cleared != null && !stillOnCleared) mover.Cleared = null;
    }

    /// <summary>How far it may go before another aircraft is in the way, and which one.</summary>
    private void FindWay(Mover mover)
    {
        foreach (Mover other in Movers)
        {
            if (other == mover || other.Airborne) continue;
            float reach = LookAhead + other.HalfLength + mover.HalfLength;
            if ((other.Position - mover.Position).Length > reach) continue;
            float free = DistanceTo(mover, other.Position, other.Heading, other.HalfLength, other.HalfWidth, SideGap);
            if (other.IsTaxiing && now >= mover.PushUntil) free = Math.Min(free, DistanceToMeeting(mover, other));
            if (free >= mover.FreeAhead) continue;
            mover.FreeAhead = free;
            mover.WaitsFor = other;
        }
        if (now < mover.IgnoresVehiclesUntil) return;
        foreach (Vehicle vehicle in Vehicles)
        {
            if ((vehicle.Position - mover.Position).Length > LookAhead) continue;
            // Many stand close beside a taxiway, so only what a wing would touch counts.
            float free = DistanceTo(mover, vehicle.Position, vehicle.Heading, vehicle.HalfLength, vehicle.HalfWidth, 0f);
            if (free >= mover.FreeAhead) continue;
            mover.FreeAhead = free;
            mover.WaitsFor = null;
            mover.IsBehindVehicle = true;
        }
    }

    private void LosePatience(Mover mover, float seconds)
    {
        mover.StoodForVehicle = mover.IsHeld && mover.IsBehindVehicle && !mover.IsWaitingForRunway ? mover.StoodForVehicle + seconds : 0f;
        if (mover.StoodForVehicle > VehiclePatience) mover.IgnoresVehiclesUntil = now + VehicleIgnoredFor;
    }

    /// <summary>How far its nose may go before it touches where something else is now.</summary>
    private static float DistanceTo(Mover mover, Point place, Point heading, float halfLength, float halfWidth, float sideGap)
    {
        for (int i = 0; i < mover.Ahead.Count; i++)
        {
            Point ahead = mover.Ahead[i];
            Point direction = i + 1 < mover.Ahead.Count ? (mover.Ahead[i + 1] - ahead).Unit : i > 0 ? (ahead - mover.Ahead[i - 1]).Unit : mover.Heading;
            float along = MathF.Abs(Point.Dot(direction, heading)), across = MathF.Abs(Point.Cross(direction, heading));
            // The points ahead are some metres apart, so nothing thin may slip through between two of them.
            float between = StepLength * 0.5f;
            Point offset = ahead - place;
            if (MathF.Abs(Point.Dot(offset, heading)) > halfLength + mover.HalfWidth * across + MathF.Max(sideGap, between * along)) continue;
            if (MathF.Abs(Point.Cross(offset, heading)) > halfWidth + mover.HalfWidth * along + MathF.Max(sideGap, between * across)) continue;
            float distance = i * StepLength - mover.HalfLength - Gap;
            // Close together already, such as side by side at their hangars: only the one behind waits.
            if (distance <= 0f && Point.Dot(direction, place - mover.Position) <= 0f) continue;
            return Math.Max(distance, 0f);
        }
        return float.MaxValue;
    }

    /// <summary>How far its nose may go before the place where its way meets another's, if the other goes first.</summary>
    private float DistanceToMeeting(Mover mover, Mover other)
    {
        float reach = mover.HalfWidth + other.HalfWidth + SideGap;
        for (int i = 0; i < mover.Ahead.Count; i++)
        {
            int j = Nearest(other.Ahead, mover.Ahead[i], reach);
            if (j < 0) continue;
            float mine = i * StepLength - mover.HalfLength, theirs = j * StepLength - other.HalfLength;
            Point direction = Direction(mover, i), theirDirection = Direction(other, j);
            bool sameWay = Point.Dot(direction, theirDirection) > 0.7f;
            // The other is there already. Going the same way it's enough to follow, which DistanceTo sees to.
            if (theirs <= 0f && sameWay) return float.MaxValue;
            if (mine <= 0f && theirs > 0f) return float.MaxValue;
            if (theirs > 0f && GoesFirst(mover, mine, other, theirs)) return float.MaxValue;
            if (theirs <= 0f && mine <= 0f && GoesFirst(mover, mine, other, theirs)) return float.MaxValue;
            return Math.Max(mine - Gap, 0f);
        }
        return float.MaxValue;
    }

    private static Point Direction(Mover mover, int at) =>
        mover.Ahead.Count < 2 ? mover.Heading
        : at + 1 < mover.Ahead.Count ? (mover.Ahead[at + 1] - mover.Ahead[at]).Unit : (mover.Ahead[at] - mover.Ahead[at - 1]).Unit;

    private static int Nearest(List<Point> points, Point to, float within)
    {
        for (int i = 0; i < points.Count; i++)
        {
            Point offset = points[i] - to;
            if (offset.X * offset.X + offset.Z * offset.Z < within * within) return i;
        }
        return -1;
    }

    /// <summary>Cleared for a runway goes first, then landed aircraft, which clear the runway, then who is nearer.</summary>
    private bool GoesFirst(Mover mover, float mine, Mover other, float theirs)
    {
        if (now < other.PushUntil) return false;
        int rank = Rank(mover), otherRank = Rank(other);
        if (rank != otherRank) return rank < otherRank;
        return MathF.Abs(mine - theirs) > StepLength ? mine < theirs : mover.Id < other.Id;
    }

    private static int Rank(Mover mover) => mover.Cleared != null ? 0 : mover.Phase == Phase.Inbound ? 1 : 2;

    /// <summary>Gives a runway to the aircraft that has waited longest for it, if it is free.</summary>
    private void ClearNext(Strip strip)
    {
        Mover next = null;
        foreach (Mover mover in Movers)
        {
            if (mover.Phase == Phase.TakingOff && mover.Cleared == null && !mover.Rolling) mover.WaitingSince = Math.Min(mover.WaitingSince, now);
            else if (!mover.IsTaxiing || mover.NextRunway != strip || mover.Cleared == strip) continue;
            // Only the first of a line counts, and only once it is almost there.
            else if (mover.ToRunway > 40f || mover.FreeAhead < mover.ToRunway) continue;
            else mover.WaitingSince = Math.Min(mover.WaitingSince, now);
            if (mover.Phase == Phase.TakingOff && mover.Runway != strip) continue;
            if (next == null || IsBefore(mover, next)) next = mover;
        }
        if (next == null) return;
        Mover holder = HeldBy(strip, next);
        foreach (Mover mover in Movers)
            if (mover != next && mover.IsTaxiing && mover.NextRunway == strip && mover.Cleared != strip) mover.RunwayHeldBy = next;
        next.RunwayHeldBy = holder;
        if (holder != null) return;
        next.Cleared = strip;
        next.WaitingSince = float.MaxValue;
    }

    private bool IsBefore(Mover a, Mover b)
    {
        // One that already stands on the runway goes first: nobody else can use it.
        bool aReady = IsLinedUp(a), bReady = IsLinedUp(b);
        if (aReady != bReady) return aReady;
        bool aLong = now - a.WaitingSince > LongWait, bLong = now - b.WaitingSince > LongWait;
        if (aLong != bLong) return aLong;
        // Then landed ones, which free the taxiway.
        if (!aLong && a.Phase != b.Phase) return a.Phase == Phase.Inbound;
        return a.WaitingSince != b.WaitingSince ? a.WaitingSince < b.WaitingSince : a.Id < b.Id;
    }

    private static bool IsLinedUp(Mover mover) => mover.Phase == Phase.TakingOff && mover.Runway.IsOnPavement(mover.Position);

    /// <summary>Who keeps a runway from being given to the one that asks, or null if it's free.</summary>
    private Mover HeldBy(Strip strip, Mover asker)
    {
        float seconds = IsLinedUp(asker) ? LanderSecondsLinedUp : LanderSeconds;
        bool waitedLong = now - asker.WaitingSince > LongWait;
        Mover lander = null;
        foreach (Mover other in Movers)
        {
            if (other == asker) continue;
            if (other.Cleared == strip && !HasGone(other, strip, asker)) return other;
            if (!other.Airborne && other.Cleared != strip && strip.IsOnPavement(other.Position)) return other;
            if (other.Runway == strip && LandsWithin(other, strip, waitedLong && other.WentRound < MostRounds ? LanderSecondsAtMost : seconds)) lander = other;
        }
        return lander;
    }

    /// <summary>Whether a cleared aircraft is far enough down the runway for the next one to enter behind it.</summary>
    private static bool HasGone(Mover other, Strip strip, Mover asker)
    {
        if (other.Phase != Phase.TakingOff || !other.Rolling || other.Runway != strip) return false;
        if (other.Airborne) return true;
        // Only behind it: somebody who enters or crosses further down waits until it is in the air.
        Point direction = other.TakeoffDirection;
        float ahead = Point.Dot(other.Position - asker.Position, direction);
        return other.Speed > FollowSpeed && ahead > FollowMeters;
    }

    private static bool LandsWithin(Mover other, Strip strip, float seconds)
    {
        if (other.Phase != Phase.Landing) return false;
        if (!other.Airborne) return strip.IsOnPavement(other.Position);
        float distance = MathF.Min((strip.Start - other.Position).Length, (strip.End - other.Position).Length);
        return distance < MathF.Max(other.Speed, 30f) * seconds;
    }

    private void SetSpeed(Mover mover)
    {
        float free = mover.FreeAhead;
        if (mover.NextRunway != null && mover.NextRunway != mover.Cleared && mover.ToRunway < free)
        {
            free = mover.ToRunway;
            mover.WaitsFor = mover.RunwayHeldBy;
            mover.IsWaitingForRunway = true;
        }
        mover.SpeedLimit = MathF.Min(TaxiSpeed, MathF.Sqrt(2f * Braking * free));
        if (mover.SpeedLimit < 1f) mover.SpeedLimit = 0f;
        mover.IsHeld = mover.SpeedLimit < 1f;
        if (!mover.IsHeld) mover.WaitsFor = null;
    }

    private void SetTakeoff(Mover mover)
    {
        Mover inTheWay = mover.Rolling ? null : mover.Cleared == null ? mover.RunwayHeldBy : InTheWay(mover);
        mover.MayRoll = mover.Rolling || mover.Cleared != null && inTheWay == null;
        mover.IsHeld = !mover.MayRoll;
        mover.WaitsFor = inTheWay;
        mover.IsWaitingForRunway = mover.IsHeld;
        if (mover.MayRoll) mover.Rolling = true;
        if (mover.Airborne) mover.Cleared = null;
    }

    /// <summary>Sends a lander round if somebody is on its runway shortly before it touches down.</summary>
    private void SetLanding(Mover mover)
    {
        mover.ShouldGoAround = false;
        if (!mover.Airborne || mover.Runway == null || !LandsWithin(mover, mover.Runway, GoAroundSeconds)) return;
        foreach (Mover other in Movers)
            if (other != mover && !other.Airborne && mover.Runway.IsOnPavement(other.Position) && !(other.Rolling && other.Speed > RollSpeed))
                mover.ShouldGoAround = true;
        if (mover.ShouldGoAround) mover.WentRound++;
    }

    /// <summary>Who stands or lands where a take-off run would go, or null if it can start.</summary>
    private Mover InTheWay(Mover mover)
    {
        Point direction = mover.TakeoffDirection;
        foreach (Mover other in Movers)
        {
            if (other == mover || other.Airborne) continue;
            float ahead = Point.Dot(other.Position - mover.Position, direction);
            if (ahead > 0f && mover.Runway.IsOnPavement(other.Position)
                && !(other.Rolling && other.Runway == mover.Runway && other.Speed > RollSpeed && ahead > RollMeters)) return other;
        }
        foreach (Strip crossing in mover.Runway.Crossing)
        {
            Point meeting = mover.Runway.Intersection(crossing);
            if (Point.Dot(meeting - mover.Position, direction) < 0f) continue;
            foreach (Mover other in Movers)
            {
                if (other == mover || other.Runway != crossing) continue;
                if (LandsWithin(other, crossing, LanderSecondsLinedUp) && !HasPassed(other, meeting)) return other;
                if (other.Rolling && !other.Airborne && !HasPassed(other, meeting)) return other;
            }
        }
        return null;
    }

    private static bool HasPassed(Mover other, Point meeting) =>
        !other.Airborne && Point.Dot(other.Position - meeting, other.Heading) > other.HalfLength;

    /// <summary>Finds rings of aircraft that wait for each other and lets one of them through. Also gives up behind parked ones.</summary>
    private void Untangle(Mover mover, float seconds)
    {
        mover.ShouldLeave = mover.IsHeld && mover.WaitsFor?.Phase == Phase.Other && Math.Min(mover.StoodFor, mover.WaitsFor.StoodFor) > ParkedLeavesAfter;
        if (!mover.IsHeld || !FindRing(mover))
        {
            // Not back to zero: a lander that goes round breaks the ring for a moment only.
            mover.BlockedFor = Math.Max(0f, mover.BlockedFor - seconds);
            return;
        }
        mover.BlockedFor += seconds;
        Mover first = ring[0], last = ring[0];
        foreach (Mover other in ring)
        {
            if (Goes(other, first)) first = other;
            if (Leaves(other, last)) last = other;
        }
        if (mover == first && mover.BlockedFor > PushAfter && now > mover.PushUntil + PushFor) mover.PushUntil = now + PushFor;
        mover.ShouldLeave |= mover == last && mover.BlockedFor > (mover.Phase == Phase.Inbound ? LandedLeavesAfter : LeaveAfter);
    }

    private static bool Goes(Mover a, Mover b) => Rank(a) != Rank(b) ? Rank(a) < Rank(b) : a.Id < b.Id;

    /// <summary>Who has to go: one that has landed, because its flight is over, and never one on its runway if another can.</summary>
    private static bool Leaves(Mover a, Mover b)
    {
        int rank = LeaveRank(a), other = LeaveRank(b);
        return rank != other ? rank < other : a.Id > b.Id;
    }

    private static int LeaveRank(Mover mover) => mover.Phase == Phase.Inbound ? 0 : mover.Phase == Phase.Outbound ? 1 : 2;

    /// <summary>Fills <see cref="ring"/> if everybody an aircraft waits for, one after the other, leads back to it.</summary>
    private bool FindRing(Mover mover)
    {
        ring.Clear();
        ring.Add(mover);
        for (Mover other = mover.WaitsFor; other != null && other.IsHeld && ring.Count < Movers.Count + 1; other = other.WaitsFor)
        {
            if (other == mover) return true;
            ring.Add(other);
        }
        return false;
    }
}
