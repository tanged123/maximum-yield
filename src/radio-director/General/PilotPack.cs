using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;

namespace RadioDirector.Battlefield
{
    /// <summary>
    /// The recordings of the ordinary pilots, from packs/pilots/pilots.json: who flies under which callsign, and what each
    /// of them says when. Two aircraft can share a pilot, so a phrase returns only once that pilot has said all others.
    /// </summary>
    internal sealed class PilotPack
    {
        internal sealed class Clip
        {
            public string File { get; set; }
            public string Text { get; set; }
        }

        internal struct Call
        {
            public Clip Name, Phrase;
        }

        private sealed class Callsign
        {
            public string Voice { get; set; }
            public string Text { get; set; } // as spoken: "Viper two-one"
            public string Calm { get; set; } // the recording for routine calls
            public string Fight { get; set; } // the recording for a fight
        }

        private sealed class Content
        {
            public string[] Calm { get; set; } // the events that are routine
            public Dictionary<string, Callsign> Callsigns { get; set; }
            public Dictionary<string, Dictionary<string, Clip[]>> Voices { get; set; }
        }

        private readonly Content content;
        private readonly HashSet<string> calm;
        private readonly Random random;
        private readonly Dictionary<string, Queue<Clip>> decks = new Dictionary<string, Queue<Clip>>();
        private readonly Dictionary<string, Clip> last = new Dictionary<string, Clip>();

        private PilotPack(Content content, Random random)
        {
            this.content = content;
            this.random = random;
            calm = new HashSet<string>(content.Calm);
        }

        public static PilotPack Parse(string json, Random random)
        {
            var content = JsonConvert.DeserializeObject<Content>(json);
            if (content?.Calm == null || content.Callsigns == null || content.Voices == null)
                throw new InvalidDataException("pilots.json is incomplete");
            foreach (var callsign in content.Callsigns)
                if (!content.Voices.ContainsKey(callsign.Value.Voice)) throw new InvalidDataException($"{callsign.Key} has no pilot");
            return new PilotPack(content, random);
        }

        public int Voices => content.Voices.Count;
        public int Callsigns => content.Callsigns.Count;

        /// <summary>The names of all recordings.</summary>
        public IEnumerable<string> Files => content.Callsigns.Values.SelectMany(c => new[] { c.Calm, c.Fight })
            .Concat(content.Voices.Values.SelectMany(v => v.Values).SelectMany(phrases => phrases).Select(p => p.File)).Distinct();

        /// <summary>Some call, without marking its phrase as said.</summary>
        public Call Any()
        {
            Callsign who = content.Callsigns.Values.First();
            return new Call { Name = new Clip { File = who.Calm, Text = who.Text }, Phrase = content.Voices[who.Voice].Values.First()[0] };
        }

        public bool Knows(string callsign) => callsign != null && content.Callsigns.ContainsKey(callsign);

        /// <summary>Who speaks under this callsign, or null.</summary>
        public string VoiceOf(string callsign) => Knows(callsign) ? content.Callsigns[callsign].Voice : null;

        public bool Has(string callsign, string occasion) => Phrases(callsign, occasion).Length > 0;

        public bool Next(string callsign, string occasion, out Call call)
        {
            call = default;
            Clip[] phrases = Phrases(callsign, occasion);
            if (phrases.Length == 0) return false;
            Callsign who = content.Callsigns[callsign];
            call.Name = new Clip { File = calm.Contains(occasion) ? who.Calm : who.Fight, Text = who.Text };
            call.Phrase = Draw(who.Voice + "/" + occasion, phrases);
            return true;
        }

        private Clip[] Phrases(string callsign, string occasion)
        {
            if (!Knows(callsign) || occasion == null) return Array.Empty<Clip>();
            return content.Voices[content.Callsigns[callsign].Voice].TryGetValue(occasion, out Clip[] phrases) ? phrases : Array.Empty<Clip>();
        }

        private Clip Draw(string name, Clip[] phrases)
        {
            if (!decks.TryGetValue(name, out Queue<Clip> deck) || deck.Count == 0)
            {
                last.TryGetValue(name, out Clip before);
                // Shuffled, but the phrase that closed the last round doesn't open this one.
                decks[name] = deck = new Queue<Clip>(phrases.OrderBy(p => p == before ? 1 : 0).ThenBy(_ => random.Next()));
            }
            return last[name] = deck.Dequeue();
        }
    }
}
