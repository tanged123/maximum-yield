using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace AceTiers
{
    /// <summary>A jet as an intro sees it. Places are counted in a frame that stands still over the ground.</summary>
    internal sealed class IntroJet
    {
        internal string Pilot;
        internal Vector3 Position, Velocity, Forward, Up;
        /// <summary>The longer of length and wingspan, in metres.</summary>
        internal float Size;
    }

    /// <summary>
    /// Flies a squadron through the moves of its intro as one flight. Whoever flies a move keeps the place beside the first pilot of
    /// it, so that a turn is one turn of the whole flight. The stick alone can't do that: each kind of jet has its own thrust and drag,
    /// and an error of a few metres takes seconds to fly out. So each jet also gets a push that a viewer doesn't notice.
    /// </summary>
    internal sealed class IntroFlight
    {
        /// <summary>What the push may be at most, in metres a second squared: to hold a place, and for two jets that circle each other.</summary>
        internal const float MostPush = 25f, MostScissorsPush = 60f;
        /// <summary>Two jets are never put closer than this many times their size (the mean of both), from centre to centre.</summary>
        internal const float Closest = 1.7f;
        /// <summary>Closer than this many times their size, something went wrong and the mod has to pull them apart.</summary>
        private const float Collision = 1.2f;
        /// <summary>How fast an error in place is flown out. Twice the root of the first keeps it from overshooting.</summary>
        private const float Hold = 1.2f, Damp = 2.2f, HoldScissors = 5f, DampScissors = 4.5f;
        private const float Gravity = 9.81f;

        private struct Moment
        {
            internal float Time;
            internal Vector3 Position, Velocity;
        }

        private sealed class Pair
        {
            internal float Start, Half, Angle, Lead;
            internal Vector3 Centre, Ahead;
        }

        private readonly IntroScript script;
        private readonly float slowMotion;
        private readonly Dictionary<string, List<Moment>> tracks = new Dictionary<string, List<Moment>>();
        private readonly Dictionary<string, Vector3> places = new Dictionary<string, Vector3>();
        private readonly Dictionary<IntroMove, Pair> pairs = new Dictionary<IntroMove, Pair>();
        private readonly Dictionary<IntroMove, Moment> left = new Dictionary<IntroMove, Moment>();
        private readonly Dictionary<IntroMove, Dictionary<string, float>> sides = new Dictionary<IntroMove, Dictionary<string, float>>();
        private List<IntroJet> jets;
        private Vector3 heading;
        private float now = -1f;

        /// <param name="slowMotion">How fast the game runs in a shot with a pace of 1.</param>
        internal IntroFlight(IntroScript script, float slowMotion)
        {
            this.script = script;
            this.slowMotion = slowMotion;
        }

        /// <summary>Tells it where everybody is. Once for each physics step, the leader first.</summary>
        /// <param name="time">Seconds of the game's time.</param>
        internal void See(float time, List<IntroJet> flight)
        {
            now = time;
            jets = flight;
            if (places.Count == 0) TakePlaces();
            foreach (IntroJet jet in jets)
            {
                if (!tracks.TryGetValue(jet.Pilot, out List<Moment> track)) tracks[jet.Pilot] = track = new List<Moment>();
                track.Add(new Moment { Time = time, Position = jet.Position, Velocity = jet.Velocity });
            }
        }

        /// <summary>
        /// The places are those that the mod's formation has, drawn closer by the script. They don't turn with the flight: everybody
        /// flies the same way at the same time, as a flight that turns together does.
        /// </summary>
        private void TakePlaces()
        {
            IntroJet leader = jets[0];
            heading = new Vector3(leader.Velocity.x, 0f, leader.Velocity.z).normalized;
            float spacing = script.Spacing;
            foreach (IntroJet one in jets)
                foreach (IntroJet other in jets)
                    if (one != other) spacing = Mathf.Max(spacing, Mathf.Min(1f, Closest * (one.Size + other.Size) / 2f / Mathf.Max(1f, Vector3.Distance(one.Position, other.Position))));
            foreach (IntroJet jet in jets) places[jet.Pilot] = (jet.Position - leader.Position) * spacing;

            // A wave starts on the side that the flight turns to, and those who break apart start with the outermost. The other way
            // round, each jet would cut across the next one.
            Vector3 right = Vector3.Cross(Vector3.up, heading);
            foreach (IntroMove move in script.Moves)
                if (move.Delay > 0f && move.Outward && move.Pilots != null)
                    move.Pilots = jets.Where(jet => move.Has(jet.Pilot)).OrderByDescending(jet => Mathf.Round(Mathf.Abs(Vector3.Dot(places[jet.Pilot], right)))).Select(jet => jet.Pilot).ToArray();
                else if (move.Delay > 0f && move.Pilots == null)
                    move.Pilots = jets.OrderByDescending(jet => Mathf.Round(Vector3.Dot(places[jet.Pilot], right) * (move.Turn < 0f ? -1f : 1f))).Select(jet => jet.Pilot).ToArray();
        }

        /// <summary>True when this jet has come too close to another one for show.</summary>
        internal bool TooClose(string pilot)
        {
            IntroJet jet = jets.FirstOrDefault(one => one.Pilot == pilot);
            return jet != null && jets.Any(other => other != jet && Vector3.Distance(other.Position, jet.Position) < Collision * (jet.Size + other.Size) / 2f);
        }

        /// <summary>What a pilot does now. False when no move is on for them.</summary>
        /// <param name="seconds">Seconds after the camera has cut away.</param>
        /// <param name="rates">How fast to turn: radians a second, about the axes of the world.</param>
        /// <param name="push">The push, in metres a second squared.</param>
        internal bool Fly(string pilot, float seconds, float lowestClimb, out Vector3 rates, out Vector3 push)
        {
            rates = push = Vector3.zero;
            IntroJet jet = jets.FirstOrDefault(one => one.Pilot == pilot);
            IntroMove move = jet == null ? null : script.MoveOf(pilot, seconds);
            if (move == null) return false;
            // The first of the move's pilots who is still there; the others keep their places beside this one.
            List<IntroJet> together = (move.Pilots == null ? jets : move.Pilots.Select(name => jets.FirstOrDefault(one => one.Pilot == name)).Where(one => one != null)).ToList();
            if (move.Scissors != 0f && together.Count == 2)
            {
                Circle(move, together, jet, seconds, out rates, out push);
                return true;
            }
            // Whoever keeps a place steers as the first one did, not by its own errors, so all of them bank alike.
            bool follows = !move.Outward && together[0] != jet;
            float late = script.GameTime(move.Start + move.Late(together[0].Pilot), move.Start + move.Late(pilot), slowMotion);
            Moment first = At(tracks[together[0].Pilot], now - late);
            if (follows && late == 0f)
            {
                // In a wave the first one is gone while the last ones still fly the move before it. They go on as if it hadn't left.
                if (script.MoveOf(together[0].Pilot, seconds) == move) left[move] = first;
                else if (left.TryGetValue(move, out Moment last)) first = new Moment { Position = last.Position + last.Velocity * (now - last.Time), Velocity = last.Velocity };
            }
            if (move.Rolls != 0f)
                rates = jet.Forward * (-move.Rolls * 2f * Mathf.PI / script.GameTime(move.Start, move.End, slowMotion));
            else
            {
                Vector3 course = move.Course(heading, move.Outward ? SideOf(move, jet, together) : 1f);
                course.y = Mathf.Max(course.y, lowestClimb);
                rates = IntroMove.Rates(jet.Forward, jet.Up, follows ? first.Velocity : jet.Velocity, course.normalized, move.G);
            }
            if (!follows) return true;
            Vector3 place = first.Position + first.Velocity * late + places[pilot] - places[together[0].Pilot];
            push = Vector3.ClampMagnitude((place - jet.Position) * Hold + (first.Velocity - jet.Velocity) * Damp, MostPush);
            return true;
        }

        /// <summary>
        /// 1 for a jet that is on the right when they break apart, -1 for one on the left: of the leader, or of their middle when the leader
        /// breaks as well. Those in between take turns.
        /// </summary>
        private float SideOf(IntroMove move, IntroJet jet, List<IntroJet> together)
        {
            if (!sides.TryGetValue(move, out Dictionary<string, float> side))
            {
                // Where they will be in a second: a jet that crosses over goes on to that side.
                Vector3 middle = together.Aggregate(Vector3.zero, (sum, one) => sum + one.Position + one.Velocity) / together.Count;
                if (!together.Contains(jets[0])) middle = jets[0].Position + jets[0].Velocity;
                Vector3 right = Vector3.Cross(Vector3.up, heading);
                sides[move] = side = new Dictionary<string, float>();
                foreach (IntroJet one in together)
                {
                    float beside = Vector3.Dot(one.Position + one.Velocity - middle, right);
                    side[one.Pilot] = Mathf.Abs(beside) > one.Size * 0.4f ? Mathf.Sign(beside) : side.Count % 2 == 0 ? 1f : -1f;
                }
            }
            return side.TryGetValue(jet.Pilot, out float known) ? known : 1f;
        }

        private static Moment At(List<Moment> track, float time)
        {
            for (int i = track.Count - 1; i > 0; i--)
                if (track[i - 1].Time <= time)
                {
                    float through = Mathf.Clamp01((time - track[i - 1].Time) / Mathf.Max(0.0001f, track[i].Time - track[i - 1].Time));
                    return new Moment { Time = time, Position = Vector3.Lerp(track[i - 1].Position, track[i].Position, through), Velocity = Vector3.Lerp(track[i - 1].Velocity, track[i].Velocity, through) };
                }
            // Before the first picture everybody flew straight on.
            return new Moment { Position = track[0].Position + track[0].Velocity * (time - track[0].Time), Velocity = track[0].Velocity };
        }

        /// <summary>
        /// Rolling scissors: the two circle a line between them, always on opposite sides, and each pulls towards the other.
        /// </summary>
        private void Circle(IntroMove move, List<IntroJet> two, IntroJet jet, float seconds, out Vector3 rates, out Vector3 push)
        {
            if (!pairs.TryGetValue(move, out Pair pair))
            {
                Vector3 way = (two[0].Velocity + two[1].Velocity).normalized, apart = two[0].Position - two[1].Position;
                float ahead = Vector3.Dot(apart, way);
                apart -= way * ahead;
                Vector3 flat = Vector3.Cross(Vector3.up, way).normalized, over = Vector3.Cross(way, flat);
                pairs[move] = pair = new Pair
                {
                    Start = now, Ahead = way, Centre = (two[0].Position + two[1].Position) / 2f, Half = apart.magnitude / 2f, Lead = ahead / 2f,
                    Angle = Mathf.Atan2(Vector3.Dot(apart, over), Vector3.Dot(apart, flat))
                };
            }
            const float step = 0.02f;
            float length = script.GameTime(move.Start, move.End, slowMotion), time = now - pair.Start, side = jet == two[0] ? 1f : -1f;
            float narrow = Mathf.Max(two[0].Size, two[1].Size) * Closest / 2f;
            Vector3 right = Vector3.Cross(Vector3.up, pair.Ahead).normalized, up = Vector3.Cross(pair.Ahead, right);
            // Beside the line only. Along it, the two keep level with each other, however fast they are.
            Func<float, Vector3> beside = t =>
            {
                float through = Mathf.Clamp01(t / length), angle = pair.Angle - move.Scissors * 2f * Mathf.PI * Turned(through);
                float half = Mathf.Lerp(pair.Half, narrow, Mathf.SmoothStep(0f, 1f, through * 2f));
                return (right * Mathf.Cos(angle) + up * Mathf.Sin(angle)) * (half * side);
            };
            Vector3 place = beside(time), later = beside(time + step), latest = beside(time + 2f * step);
            Vector3 speed = (later - place) / step, pull = (latest - 2f * later + place) / (step * step);
            Vector3 middle = (two[0].Position + two[1].Position) / 2f, along = (two[0].Velocity + two[1].Velocity) / 2f;
            float level = pair.Lead * side * (1f - Mathf.SmoothStep(0f, 1f, time / length * 2f));
            Vector3 centre = pair.Centre + pair.Ahead * Vector3.Dot(middle - pair.Centre, pair.Ahead);
            Vector3 off = centre + place + pair.Ahead * level - jet.Position, faster = pair.Ahead * Vector3.Dot(along, pair.Ahead) + speed - jet.Velocity;
            rates = IntroMove.Pull(jet.Forward, jet.Up, jet.Velocity, pull + Vector3.ClampMagnitude(off * 2f + faster, 15f));
            push = Vector3.ClampMagnitude(off * HoldScissors + faster * DampScissors, MostScissorsPush);
        }

        /// <summary>How much of all the turning is done, 0 to 1: it takes a third of the time to get going.</summary>
        internal static float Turned(float through)
        {
            const float start = 0.3f;
            return (through < start ? through * through / (2f * start) : through - start / 2f) / (1f - start / 2f);
        }
    }
}
