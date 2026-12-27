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

        internal float Through(float seconds) => Mathf.Clamp01((seconds - Start) / (End - Start));

        /// <summary>The point for a camera that stands: the flight is closest halfway through the shot.</summary>
        internal Vector3 Stand(IntroSubject subject, float speed) => subject.At(From) + subject.Ahead * speed * (End - Start) * 0.5f;

        internal IntroView Place(IntroSubject subject, float through, Vector3? stand)
        {
            float tilt = Mathf.Lerp(Tilt, TiltTo, through) * Mathf.Deg2Rad;
            return new IntroView
            {
                Position = stand ?? subject.At(Vector3.Lerp(From, To, through)),
                LookAt = subject.At(Vector3.Lerp(Look, LookTo, through)),
                Up = subject.Up * Mathf.Cos(tilt) + subject.Right * Mathf.Sin(tilt),
                FieldOfView = Mathf.Lerp(View, ViewTo, through)
            };
        }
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
        /// <summary>The screen needs a moment to go dark before the first cut.</summary>
        private const float Earliest = 0.4f;

        private static readonly string[] Entrances = { "bombburst", "peeloff", "vertical" };

        private float beat, firstBeat;

        internal readonly List<IntroShot> Shots = new List<IntroShot>();
        internal readonly List<IntroLine> Radio = new List<IntroLine>();
        /// <summary>Seconds after the cut: when the title card comes, and when the flight starts its entrance.</summary>
        internal float Card, EntranceAt;
        /// <summary>One of NO Aces High's entrances, which the jets really fly. Null for none.</summary>
        internal string Entrance;

        internal float Length => Shots[Shots.Count - 1].End;
        internal IEnumerable<string> Pilots => Shots.Select(shot => shot.Pilot).Concat(Radio.Select(line => line.Pilot)).Where(pilot => pilot != null).Distinct();

        internal IntroShot ShotAt(float seconds) => Shots.FirstOrDefault(shot => seconds < shot.End) ?? Shots[Shots.Count - 1];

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
            var script = new IntroScript { beat = Number(file, "beat"), firstBeat = Number(file, "firstBeat", 0f) };
            if (script.beat < 0.2f || script.beat > 5f) throw new FormatException("a beat has to be 0.2 to 5 seconds");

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
                    View = view.x, ViewTo = view.y, Tilt = tilt.x, TiltTo = tilt.y
                };
                if (made.Named && made.Pilot == null) throw new FormatException("a shot with a name needs a pilot");
                if (made.Stays && shot["to"] != null) throw new FormatException("a camera that stays has no \"to\"");
                if (Mathf.Min(view.x, view.y) < 2f || Mathf.Max(view.x, view.y) > 90f) throw new FormatException("a view has to be 2 to 90 degrees");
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

            if (file["entrance"] is JObject entrance)
            {
                script.Entrance = (string)entrance["kind"];
                if (!Entrances.Contains(script.Entrance)) throw new FormatException($"there is no entrance \"{script.Entrance}\"");
                script.EntranceAt = Number(entrance, "at") * script.beat;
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
