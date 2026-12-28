using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace AceTiers
{
    /// <summary>Where something in an intro is and which way it flies, for placing the camera around it.</summary>
    internal struct IntroSubject
    {
        internal Vector3 Position, Ahead, Right, Up;
        /// <summary>What one unit in a shot is worth, in metres: the jet's size, or the radius of the whole flight.</summary>
        internal float Scale;

        internal IntroSubject(Vector3 position, Vector3 ahead, float scale)
        {
            Position = position;
            Ahead = ahead.normalized;
            Right = Vector3.Cross(Vector3.up, Ahead).normalized;
            Up = Vector3.Cross(Ahead, Right).normalized;
            Scale = scale;
        }

        internal Vector3 At(Vector3 offset) => Position + (Right * offset.x + Up * offset.y + Ahead * offset.z) * Scale;
    }

    internal struct IntroView
    {
        internal Vector3 Position, LookAt, Up;
        internal float FieldOfView;
    }

    internal sealed class IntroShot
    {
        /// <summary>The callsign of the pilot it shows; null for the whole flight.</summary>
        internal string Pilot;
        /// <summary>Seconds after the camera has cut away.</summary>
        internal float Start, End;
        internal Vector3 From, To, Look, LookTo;
        internal float View, ViewTo, Tilt, TiltTo;
        /// <summary>The camera stands in the air and the jets pass it, instead of flying along.</summary>
        internal bool Stays;
        /// <summary>Shows who the pilot is.</summary>
        internal bool Named;
        /// <summary>How fast the game runs during the shot, as a multiple of the player's slow motion setting.</summary>
        internal float Pace;

        internal float Through(float seconds) => Mathf.Clamp01((seconds - Start) / (End - Start));

        /// <summary>The point for a camera that stands: the flight is closest halfway through the shot.</summary>
        internal Vector3 Stand(IntroSubject subject, float speed) => subject.At(From) + subject.Ahead * speed * (End - Start) * 0.5f;

        /// <summary>
        /// Looks almost straight up or down at some point. The horizon is no guide there: crossing the vertical would flip the
        /// picture. Such a shot has the jet's nose at the top instead, from its first picture to its last.
        /// </summary>
        private bool Steep => Mathf.Max(Steepness(From, Look), Steepness(To, LookTo)) > 0.8f;

        private static float Steepness(Vector3 from, Vector3 look) => Mathf.Abs((look - from).normalized.y);

        internal IntroView Place(IntroSubject subject, float through, Vector3? stand)
        {
            Vector3 position = stand ?? subject.At(Vector3.Lerp(From, To, through)), look = subject.At(Vector3.Lerp(Look, LookTo, through));
            // Level first, then rolled about the line of sight, so that a tilt stays a tilt wherever the camera looks.
            Vector3 right = Vector3.Cross(Steep ? subject.Ahead : subject.Up, look - position).normalized, up = Vector3.Cross(look - position, right).normalized;
            float tilt = Mathf.Lerp(Tilt, TiltTo, through) * Mathf.Deg2Rad;
            return new IntroView { Position = position, LookAt = look, Up = up * Mathf.Cos(tilt) + right * Mathf.Sin(tilt), FieldOfView = Mathf.Lerp(View, ViewTo, through) };
        }
    }

    /// <summary>
    /// Takes the shake out of what a shot follows. An ace that turns, or a flight that closes up, would swing the camera with it,
    /// most of all one that is far away with a narrow view. The jet itself is never smoothed: it stays where the shot has it.
    /// </summary>
    internal sealed class IntroSteady
    {
        /// <summary>Seconds in which the camera makes up about two thirds of a change.</summary>
        private const float Settle = 0.8f;

        private IntroShot shot;
        private float last, scale;
        private Vector3 ahead, beside;

        /// <summary>Forgets the shot, for when the next picture has nothing to do with the last one.</summary>
        internal void Reset() => shot = null;

        /// <param name="jet">Where the jet is that the shot is about, or the leader's for the whole flight.</param>
        internal IntroSubject Follow(IntroShot shown, float seconds, Vector3 jet, IntroSubject subject)
        {
            float share = shot == shown ? 1f - Mathf.Exp(-Mathf.Max(0f, seconds - last) / Settle) : 1f;
            shot = shown;
            last = seconds;
            ahead = Vector3.Lerp(ahead, subject.Ahead, share);
            beside = Vector3.Lerp(beside, subject.Position - jet, share);
            scale = Mathf.Lerp(scale, subject.Scale, share);
            return new IntroSubject(jet + beside, ahead, scale);
        }
    }

    /// <summary>Something the jets fly for the camera. Directions count from where the flight was heading when the first one began.</summary>
    internal sealed class IntroMove
    {
        /// <summary>The callsigns of those who fly it; null for everyone. The first one leads, the others keep their places beside this one.</summary>
        internal string[] Pilots;
        /// <summary>Seconds after the camera has cut away.</summary>
        internal float Start, End;
        /// <summary>Degrees to the right and up.</summary>
        internal float Turn, Climb;
        /// <summary>How hard they pull at most, in g. The more, the further they bank.</summary>
        internal float G;
        /// <summary>How many times they roll all the way round, to the right when positive. Then they fly straight on.</summary>
        internal float Rolls;
        /// <summary>They break apart: the turn counts to the right for whoever flies on the right, to the left for the others.</summary>
        internal bool Outward;
        /// <summary>
        /// Seconds between one pilot and the next, so that a turn runs through the flight as a wave. It goes in the order of <see cref="Pilots"/>,
        /// or from the side that they turn to when no pilots are named.
        /// </summary>
        internal float Delay;
        /// <summary>How often two pilots circle each other, to the right when positive.</summary>
        internal float Scissors;

        /// <summary>How long after the first pilot this one begins and ends. Those who break apart do so two by two.</summary>
        internal float Late(string pilot)
        {
            int place = Delay == 0f || Pilots == null ? 0 : Mathf.Max(0, Array.IndexOf(Pilots, pilot));
            return Delay * (Outward ? place / 2 : place);
        }

        internal bool Has(string pilot) => Pilots == null || Pilots.Contains(pilot);

        /// <param name="ahead">The level heading that the directions count from.</param>
        /// <param name="side">1 for a jet on the right, -1 for one on the left. Only counts when they break apart.</param>
        internal Vector3 Course(Vector3 ahead, float side)
        {
            float turn = (Outward ? side : 1f) * Turn * Mathf.Deg2Rad, climb = Climb * Mathf.Deg2Rad;
            Vector3 level = ahead * Mathf.Cos(turn) + Vector3.Cross(Vector3.up, ahead) * Mathf.Sin(turn);
            return level * Mathf.Cos(climb) + Vector3.up * Mathf.Sin(climb);
        }

        /// <summary>
        /// How fast the jet should turn now (radians a second, about the axes of the world): first it rolls until its lift points where
        /// the course needs it, then it pulls. Never faster than a fighter can.
        /// </summary>
        internal static Vector3 Rates(Vector3 forward, Vector3 up, Vector3 velocity, Vector3 course, float g)
        {
            Vector3 along = velocity.normalized, aside = course - along * Vector3.Dot(course, along);
            float off = Mathf.Atan2(aside.magnitude, Vector3.Dot(course, along));
            return Pull(forward, up, velocity, aside.normalized * Mathf.Min(g * Gravity, off * TurnGain * Mathf.Max(velocity.magnitude, SlowestTurn)));
        }

        /// <param name="pull">Where to, and how hard, in metres a second squared.</param>
        internal static Vector3 Pull(Vector3 forward, Vector3 up, Vector3 velocity, Vector3 pull)
        {
            Vector3 lift = pull + Vector3.up * Gravity;
            lift -= forward * Vector3.Dot(lift, forward);
            float roll = lift.magnitude < 0.5f ? 0f : Mathf.Atan2(Vector3.Dot(Vector3.Cross(up, lift), forward), Vector3.Dot(up, lift));
            // Pulling before the wings are there would take it the wrong way.
            Vector3 right = Vector3.Cross(up, forward), turn = Vector3.Cross(velocity.normalized, pull) / Mathf.Max(velocity.magnitude, SlowestTurn) * Mathf.Clamp01(1.5f - Mathf.Abs(roll) * Mathf.Rad2Deg / 60f);
            return forward * Mathf.Clamp(roll * RollGain, -FastestRoll, FastestRoll) + right * Vector3.Dot(turn, right);
        }

        private const float Gravity = 9.81f, TurnGain = 1.2f, RollGain = 3f, SlowestTurn = 100f;
        /// <summary>Radians a second.</summary>
        internal const float FastestRoll = 3.3f;
    }

    internal struct IntroLine
    {
        internal float At;
        internal string Pilot, Text;
    }

    /// <summary>
    /// A squadron's own intro, from intro.json beside its squadron.json. The README explains the file. Lengths are in
    /// beats of the squadron's theme, so the cuts fall on the music.
    /// </summary>
    internal sealed class IntroScript
    {
        internal const string FileName = "intro.json";
        /// <summary>The player's jet flies on alone meanwhile, so an intro can't take as long as it likes.</summary>
        internal const float Longest = 16f;
        /// <summary>The title card needs this long to be read.</summary>
        internal const float CardTime = 3f;
        /// <summary>The mod's slow motion is about a third of the game's speed. Twice that is as fast as an intro gets.</summary>
        private const float FastestPace = 2f, SlowestPace = 0.5f;
        /// <summary>The screen needs a moment to go dark before the first cut.</summary>
        private const float Earliest = 0.4f;

        private static readonly string[] Entrances = { "bombburst", "peeloff", "vertical" };

        private float beat, firstBeat;

        internal readonly List<IntroShot> Shots = new List<IntroShot>();
        internal readonly List<IntroLine> Radio = new List<IntroLine>();
        internal readonly List<IntroMove> Moves = new List<IntroMove>();
        /// <summary>How close the jets fly, as a share of the distance that the mod's formation has.</summary>
        internal float Spacing;
        /// <summary>Who lights the scramjets, and when their flame is there. Null for nobody.</summary>
        internal string Scramjets;
        internal float ScramjetsAt;
        /// <summary>Seconds after the cut: when the title card comes, and when the flight starts its entrance.</summary>
        internal float Card, EntranceAt;
        /// <summary>One of NO Aces High's entrances, which the jets really fly. Null for none.</summary>
        internal string Entrance;

        /// <summary>What an intro that belongs to no squadron is called; null for a squadron's own.</summary>
        internal string Name;
        /// <summary>For how many jets an intro is that belongs to no squadron.</summary>
        internal int Fewest, Most;

        internal float Length => Shots[Shots.Count - 1].End;
        internal IEnumerable<string> Pilots => Shots.Select(shot => shot.Pilot).Concat(Radio.Select(line => line.Pilot))
            .Concat(Moves.SelectMany(move => move.Pilots ?? new string[0])).Concat(new[] { Scramjets }).Where(pilot => pilot != null).Distinct();

        /// <summary>
        /// Gives the parts of an intro that belongs to no squadron to the pilots of one: "#1" is its leader, "#2" the next. Moves may
        /// name more jets than there are.
        /// </summary>
        internal void Cast(IReadOnlyList<string> pilots)
        {
            foreach (IntroShot shot in Shots) shot.Pilot = PilotOf(shot.Pilot, pilots);
            foreach (IntroMove move in Moves) move.Pilots = move.Pilots?.Select(part => PilotOf(part, pilots)).ToArray();
        }

        /// <summary>Stretches an intro that belongs to no squadron to the beat of the theme that is playing.</summary>
        internal void KeepTime(float seconds, float first)
        {
            float stretch = seconds / beat;
            beat = seconds;
            firstBeat = first;
            Card *= stretch;
            foreach (IntroShot shot in Shots)
            {
                shot.Start *= stretch;
                shot.End *= stretch;
            }
            foreach (IntroMove move in Moves)
            {
                move.Start *= stretch;
                move.End *= stretch;
                move.Delay *= stretch;
            }
        }

        private static string PilotOf(string part, IReadOnlyList<string> pilots)
        {
            if (part == null || !part.StartsWith("#") || !int.TryParse(part.Substring(1), out int place)) return part;
            return place >= 1 && place <= pilots.Count ? pilots[place - 1] : part;
        }

        internal IntroShot ShotAt(float seconds) => Shots.FirstOrDefault(shot => seconds < shot.End) ?? Shots[Shots.Count - 1];

        /// <summary>What a pilot flies now: of the moves that are on, the one that began last. Null leaves it to the mod.</summary>
        internal IntroMove MoveOf(string pilot, float seconds) =>
            Moves.LastOrDefault(move => move.Has(pilot) && seconds >= move.Start + move.Late(pilot) && seconds < move.End + move.Late(pilot));

        /// <summary>How long a stretch of the intro is for the jets, with the game at the player's slow motion speed.</summary>
        internal float GameTime(float from, float to, float slowMotion) =>
            Shots.Sum(shot => Mathf.Max(0f, Mathf.Min(to, shot.End) - Mathf.Max(from, shot.Start)) * Mathf.Min(1f, slowMotion * shot.Pace));

        /// <summary>When to cut away, in seconds from now, so that it falls on a beat of the theme.</summary>
        internal float CutIn(float themeTime)
        {
            float late = (themeTime + Earliest - firstBeat) % beat;
            if (late < 0f) late += beat;
            return late < 0.001f ? Earliest : Earliest + beat - late;
        }

        /// <exception cref="FormatException">Something in the file is missing or makes no sense; the message says what.</exception>
        internal static IntroScript Read(string json)
        {
            JObject file = JObject.Parse(json);
            var script = new IntroScript { beat = Number(file, "beat"), firstBeat = Number(file, "firstBeat", 0f), Spacing = Number(file, "spacing", 1f) };
            if (script.beat < 0.2f || script.beat > 5f) throw new FormatException("a beat has to be 0.2 to 5 seconds");
            if (script.Spacing < 0.3f || script.Spacing > 1f) throw new FormatException("the spacing has to be 0.3 to 1");

            if (file["flight"] != null)
            {
                Vector2 flight = Pair(file, "flight", Vector2.zero);
                script.Fewest = (int)flight.x;
                script.Most = (int)flight.y;
                if (script.Fewest < 1 || script.Most < script.Fewest) throw new FormatException("\"flight\" needs the fewest and the most jets");
            }

            float at = 0f;
            foreach (JObject shot in file["shots"] as JArray ?? throw new FormatException("it has no shots"))
            {
                float length = Number(shot, "beats") * script.beat;
                if (length <= 0f) throw new FormatException("a shot has no length");
                Vector3 from = Point(shot, "from", null), look = Point(shot, "look", Vector3.zero);
                Vector2 view = Pair(shot, "view", new Vector2(45f, 45f)), tilt = Pair(shot, "tilt", Vector2.zero);
                var made = new IntroShot
                {
                    Pilot = (string)shot["pilot"], Start = at, End = at += length, Stays = (bool?)shot["stays"] ?? false, Named = (bool?)shot["name"] ?? false,
                    From = from, To = Point(shot, "to", from), Look = look, LookTo = Point(shot, "lookTo", look),
                    View = view.x, ViewTo = view.y, Tilt = tilt.x, TiltTo = tilt.y,
                    Pace = Number(shot, "pace", 1f)
                };
                if (made.Named && made.Pilot == null) throw new FormatException("a shot with a name needs a pilot");
                if (made.Stays && shot["to"] != null) throw new FormatException("a camera that stays has no \"to\"");
                if (Mathf.Min(view.x, view.y) < 2f || Mathf.Max(view.x, view.y) > 90f) throw new FormatException("a view has to be 2 to 90 degrees");
                if (made.Pace < SlowestPace || made.Pace > FastestPace) throw new FormatException($"a pace has to be {SlowestPace} to {FastestPace:0}");
                script.Shots.Add(made);
            }
            if (script.Shots.Count == 0) throw new FormatException("it has no shots");
            if (script.Length > Longest) throw new FormatException($"it takes {script.Length:0.0} seconds, more than {Longest:0}");

            script.Card = Number(file, "card") * script.beat;
            if (script.Card < 0f || script.Card > script.Length - CardTime) throw new FormatException($"the title card has to come {CardTime:0} seconds before the end");
            if (script.Shots.Any(shot => shot.Named && shot.End > script.Card + 0.01f)) throw new FormatException("a pilot's name would be under the title card");

            foreach (JObject line in file["radio"] as JArray ?? new JArray())
            {
                var said = new IntroLine { At = Number(line, "at") * script.beat, Pilot = (string)line["pilot"], Text = (string)line["text"] };
                if (said.Pilot == null || string.IsNullOrEmpty(said.Text)) throw new FormatException("a radio line needs a pilot and a text");
                if (said.At < 0f || said.At > script.Length) throw new FormatException("a radio line comes outside of the intro");
                script.Radio.Add(said);
            }
            script.Radio.Sort((a, b) => a.At.CompareTo(b.At));

            foreach (JObject move in file["moves"] as JArray ?? new JArray())
            {
                var flown = new IntroMove
                {
                    Pilots = move["pilots"]?.ToObject<string[]>(), Start = Number(move, "at") * script.beat, End = Number(move, "until") * script.beat,
                    Turn = Number(move, "turn", 0f), Climb = Number(move, "climb", 0f), G = Number(move, "g", 5f), Rolls = Number(move, "rolls", 0f),
                    Outward = (bool?)move["outward"] ?? false, Delay = Number(move, "delay", 0f) * script.beat, Scissors = Number(move, "scissors", 0f)
                };
                if (flown.Start < 0f || flown.End <= flown.Start || flown.End > script.Length + 0.01f) throw new FormatException("a move has to begin and end within the intro");
                if (flown.G < 1f || flown.G > 9f) throw new FormatException("a move has to be 1 to 9 g");
                if (Mathf.Abs(flown.Climb) > 80f) throw new FormatException("a climb has to be 80 degrees or less");
                if (flown.Rolls != 0f && (flown.Turn != 0f || flown.Climb != 0f)) throw new FormatException("a move is either a roll or a turn");
                if (flown.Scissors != 0f && (flown.Rolls != 0f || flown.Turn != 0f || flown.Climb != 0f || flown.Pilots?.Length != 2)) throw new FormatException("scissors are for two pilots and nothing else");
                if (flown.Delay < 0f || flown.Delay > 0f && flown.Outward && flown.Pilots == null) throw new FormatException("a delay for jets that break apart needs their names");
                script.Moves.Add(flown);
            }
            // The one that began last counts, wherever it is in the file.
            script.Moves.Sort((a, b) => a.Start.CompareTo(b.Start));

            if (file["scramjets"] is JObject scramjets)
            {
                script.Scramjets = (string)scramjets["pilot"] ?? throw new FormatException("the scramjets need a pilot");
                script.ScramjetsAt = Number(scramjets, "at") * script.beat;
                if (script.ScramjetsAt < 0f || script.ScramjetsAt > script.Length) throw new FormatException("the scramjets have to light during the intro");
            }

            if (file["entrance"] is JObject entrance)
            {
                script.Entrance = (string)entrance["kind"];
                if (!Entrances.Contains(script.Entrance)) throw new FormatException($"there is no entrance \"{script.Entrance}\"");
                script.EntranceAt = Number(entrance, "at") * script.beat;
                if (script.Moves.Count > 0) throw new FormatException("it has an entrance and moves; only one of them can steer the jets");
            }
            return script;
        }

        private static float Number(JObject owner, string name, float? otherwise = null) =>
            (float?)owner[name] ?? otherwise ?? throw new FormatException($"\"{name}\" is missing");

        private static Vector3 Point(JObject shot, string name, Vector3? otherwise)
        {
            if (shot[name] == null) return otherwise ?? throw new FormatException($"a shot has no \"{name}\"");
            float[] numbers = shot[name].ToObject<float[]>();
            return numbers.Length == 3 ? new Vector3(numbers[0], numbers[1], numbers[2]) : throw new FormatException($"\"{name}\" needs three numbers");
        }

        private static Vector2 Pair(JObject shot, string name, Vector2 otherwise)
        {
            if (shot[name] == null) return otherwise;
            float[] numbers = shot[name].ToObject<float[]>();
            return numbers.Length == 2 ? new Vector2(numbers[0], numbers[1]) : throw new FormatException($"\"{name}\" needs two numbers");
        }
    }
}
