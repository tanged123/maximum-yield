using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;

namespace RadioDirector.Battlefield
{
    /// <summary>
    /// The recordings of the ground crews and controllers who work beside Overwatch's own, from packs/crews/crews.json. A crew
    /// always has the same voice. A tower has two controllers, Overwatch's and ours, who take turns from mission to mission.
    /// </summary>
    internal sealed class CrewPack
    {
        internal sealed class Clip
        {
            public string File { get; set; }
            public string Text { get; set; }
        }

        internal sealed class Callsign
        {
            public string Voice { get; set; }
            public string Text { get; set; } // as spoken: "Hunter two"
            public string Calm { get; set; } // the recording for routine calls
            public string Fight { get; set; } // the recording for a fight
        }

        private sealed class Tower
        {
            public string Voice { get; set; }
            public Dictionary<string, Clip> Lines { get; set; } // what our controller says in place of each of Overwatch's lines
        }

        private sealed class Content
        {
            public string[] Calm { get; set; } // the occasions that are routine
            public Dictionary<string, Callsign> Callsigns { get; set; }
            public Dictionary<string, Dictionary<string, Clip[]>> Voices { get; set; }
            public Dictionary<string, Tower> Towers { get; set; }
        }

        private readonly Content content;
        private readonly HashSet<string> calm;
        private readonly Dictionary<string, Callsign> callsigns;
        private readonly Random random;
        private readonly Dictionary<string, int> said = new Dictionary<string, int>(); // the turn in which each phrase was last heard
        private readonly Dictionary<string, bool> onDuty = new Dictionary<string, bool>();
        private int turn;

        private CrewPack(Content content, Random random)
        {
            this.content = content;
            this.random = random;
            calm = new HashSet<string>(content.Calm);
            callsigns = new Dictionary<string, Callsign>(content.Callsigns, StringComparer.OrdinalIgnoreCase);
        }

        public static CrewPack Parse(string json, Random random)
        {
            var content = JsonConvert.DeserializeObject<Content>(json);
            if (content?.Calm == null || content.Callsigns == null || content.Voices == null || content.Towers == null)
                throw new InvalidDataException("crews.json is incomplete");
            foreach (var callsign in content.Callsigns)
                if (!content.Voices.ContainsKey(callsign.Value.Voice)) throw new InvalidDataException($"{callsign.Key} has no voice");
            return new CrewPack(content, random);
        }

        public int Crews => callsigns.Count;
        public int Towers => content.Towers.Count;

        /// <summary>The names of all recordings.</summary>
        public IEnumerable<string> Files => callsigns.Values.SelectMany(c => new[] { c.Calm, c.Fight })
            .Concat(content.Voices.Values.SelectMany(v => v.Values).SelectMany(phrases => phrases).Select(p => p.File))
            .Concat(content.Towers.Values.SelectMany(t => t.Lines.Values).Select(l => l.File)).Distinct();

        public bool Knows(string callsign) => callsign != null && callsigns.ContainsKey(callsign);

        /// <summary>Who speaks under this callsign, or null.</summary>
        public string VoiceOf(string callsign) => Knows(callsign) ? callsigns[callsign].Voice : null;

        /// <summary>The recording of a crew's callsign for this occasion.</summary>
        public Clip Name(string callsign, string occasion)
        {
            Callsign who = callsigns[callsign];
            return new Clip { File = calm.Contains(occasion) ? who.Calm : who.Fight, Text = who.Text };
        }

        /// <summary>
        /// What the crew can say on this occasion, the phrase that its voice hasn't used for longest first. The occasion is
        /// Overwatch's event, alone ("tac_moving") or with a detail ("support_pack_armor/urgent").
        /// </summary>
        public List<Clip> Phrases(string callsign, string occasion)
        {
            if (!Knows(callsign) || !content.Voices[callsigns[callsign].Voice].TryGetValue(occasion, out Clip[] phrases)) return new List<Clip>();
            return phrases.OrderBy(p => said.TryGetValue(p.File, out int when) ? when : 0).ThenBy(_ => random.Next()).ToList();
        }

        public void Said(Clip phrase) => said[phrase.File] = ++turn;

        /// <summary>A new mission: who is on duty at each tower is open again.</summary>
        public void NewMission() => onDuty.Clear();

        /// <summary>What our controller says in place of this line. Null if Overwatch's is on duty, or if ours can't say it.</summary>
        public Clip Reply(string station, string line, out string controller)
        {
            controller = null;
            const string Approach = "APPROACH|"; // how Overwatch marks the same tower for an aircraft that is still far out
            if (station != null && station.StartsWith(Approach, StringComparison.Ordinal)) station = station.Substring(Approach.Length);
            if (station == null || line == null || !content.Towers.TryGetValue(station, out Tower tower)) return null;
            if (!onDuty.TryGetValue(station, out bool ours)) onDuty[station] = ours = random.Next(2) == 0;
            if (!ours || !tower.Lines.TryGetValue(line, out Clip reply)) return null;
            controller = tower.Voice;
            return reply;
        }
    }
}
