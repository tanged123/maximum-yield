using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace ModpackBalance
{
    /// <summary>
    /// Works out ready-made loadouts from what an aircraft's stations offer. It knows nothing of the game's classes, so
    /// that check/Check.cs can plan every aircraft from a list that the game wrote.
    /// </summary>
    internal static class LoadoutPlanner
    {
        /// <summary>What an option is, apart from its name.</summary>
        internal enum Sort { Weapon, Laser, Radar, Jammer, Gun, Flares, Hook, Cargo, Other }

        internal sealed class Option
        {
            /// <summary>The rack's key.</summary>
            internal string Key = "";

            /// <summary>The weapon's name without its quantity, and the rack's.</summary>
            internal string Weapon = "", Rack = "";
            internal int Rounds;

            /// <summary>Of one rack with everything on it: in millions and in kilograms.</summary>
            internal float Cost, Mass;
            internal Sort Sort;

            private string plainWeapon, plainRack;

            internal bool Is(string name)
            {
                // Asked thousands of times for one aircraft, so the names are only cleaned up once.
                plainWeapon = plainWeapon ?? Plain(Weapon);
                plainRack = plainRack ?? Plain(Rack);
                return plainWeapon.Equals(name, StringComparison.OrdinalIgnoreCase) || plainRack.Equals(name, StringComparison.OrdinalIgnoreCase);
            }
        }

        internal sealed class Station
        {
            internal string Name = "";

            /// <summary>How many pylons it stands for. Each gets the same rack.</summary>
            internal int Points = 1;

            /// <summary>The stations that must be empty for this one to be used.</summary>
            internal int[] Blocks = new int[0];
            internal Option[] Options = new Option[0];

            /// <summary>What <see cref="Choices"/> found for each entry, during one call of <see cref="All"/>.</summary>
            internal readonly Dictionary<string, List<Option>> Found = new Dictionary<string, List<Option>>();

            internal bool IsBay => Bay.IsMatch(Name);

            /// <summary>Whether stores hang here in the open, where radar sees them. A built-in gun or a hook doesn't count.</summary>
            internal bool IsExposed => !IsBay && Options.Any(option => option.Sort == Sort.Weapon || option.Sort == Sort.Jammer || option.Sort == Sort.Flares);
            internal bool IsOuter => Outer.IsMatch(Name) && !Name.StartsWith("Outer weapon bays", StringComparison.Ordinal);

            /// <summary>Left and right get the same, so they share a name here.</summary>
            internal string Pair => Side.Replace(Name, "").Trim();
        }

        internal sealed class Craft
        {
            internal string Key = "";
            internal Station[] Stations = new Station[0];

            /// <summary>In millions.</summary>
            internal float Price;

            /// <summary>Carries as much as fits, rather than what a fighter can still turn with.</summary>
            internal bool Heavy;

            /// <summary>A real aircraft takes real weapons first, any other one the game's own.</summary>
            internal bool Real;

            /// <summary>Weapons that its own mod brings along, by kind. They come before all others: <see cref="UnitTables.Own"/>.</summary>
            internal Dictionary<string, string[]> Own = new Dictionary<string, string[]>();

            /// <summary>Its drones come back aboard, so they are not spent like other weapons.</summary>
            internal bool TakesDronesBack;

            /// <summary>In kilograms: how much the stores may weigh with the usual fuel. 0 if unknown.</summary>
            internal float Payload;
        }

        internal sealed class Plan
        {
            internal string Job = "";

            /// <summary>By station, null for an empty one.</summary>
            internal Option[] Racks = new Option[0];
            internal float Cost, Mass;
            internal bool ForAi = true;

            /// <summary>At least one inner station has a weapon that the job is about.</summary>
            internal bool Fits;
        }

        private static readonly Regex Bay = new Regex(@"\b(bay|bays|internal|magazine|heater)\b", RegexOptions.IgnoreCase);
        private static readonly Regex Outer = new Regex(@"tip|outer|outboard|side|heater|rail|quick|lateral|shoulder(?! weapon bay)|end pylon|aux|conformal aam", RegexOptions.IgnoreCase);
        private static readonly Regex Joined = new Regex(@"combined|whole|full|tandem|31K", RegexOptions.IgnoreCase);
        private static readonly Regex Quantity = new Regex(@"\s*\((x\d+|\d+ rounds)\)$", RegexOptions.IgnoreCase);
        private static readonly Regex Side = new Regex(@"\b(left|right|L|R)\b", RegexOptions.IgnoreCase);

        /// <summary>Weapons by what they are for, the best first: real ones, and the game's own and other fictional ones.</summary>
        internal static readonly Dictionary<string, (string[] Real, string[] Own)> Kinds = new Dictionary<string, (string[], string[])>
        {
            ["Short"] = (Names("AIM-9X|PL-10|R-73|IRIS-T|AIM-132 ASRAAM|AAM-3|Python-5|PL-5EII|9M39|R-60M|PL-2|AIM-9M|yan-1 Escort Missile|R-74M2|Matra Magic 2"), Names("MMR-S3|IRM-S2|IRM-S1|IRM-S5 Gladius")),
            ["Medium"] = (Names("AIM-120D|AIM-120C-5|PL-15E|R-77-1|R-77|MICA-EM|PL-12A|AAM-4|MBDA METEOR|R-27R|AIM-120B|AIM-7M|MICA-IR|MPS-90"), Names("AAM-29 Scythe|AAM-29|MRM-S4 Broadsword|AAM-36 Scimitar|AAM-36")),
            ["Long"] = (Names("PL-17E|AIM-174B|PL-16E|PL-15E|AIM-120D|R-27ER|R-77-1|R-77|MBDA METEOR|AIM-260A JATM|R-37M|AIM-424 Malice"), Names("AAM-36 Scimitar|AAM-36|AAM-29 Scythe|AAM-29")),
            ["Antitank"] = (Names("Vikhr|Kh-38ML|Kh-29T|Kh-25ML|AGM-65"), Names("AGM-68|AT-145|AGM-48|ATP-1")),
            ["Rocket"] = (Names("S-8KOM|S-13T"), Names("AGR-24 Kingpin|AGR-24|AGR-18 Lynchpin|AGR-18")),
            ["Guided"] = (Names("GBU-54B LJDAM|AASM 250 HAMMER|KAB-500Kr|KAB-500L|LS-6 500|GBU-31 JDAM|GBU-31V2/B|GBU-12 Paveway II|GBU-38 JDAM|GBU-38/B"), Names("PAB-250LR|PAB-80LR|AGM-68|GPO-500")),
            ["Glide"] = (Names("GBU-64 JDAM-ER|AGM-154 JSOW|GBU-53/B SDB II|LS-6 500|Grom-2|GBU-39 SDB|LS-6 250"), Names("PAB-250LR|PAB-80LR|PAB-3000LR")),
            ["Bomb"] = (Names("Mk 82|Mk 84|FAB-500 N3|GB500|GBU-31 JDAM|GBU-31V2/B|KAB-500Kr|GBU-54B LJDAM"), Names("GPO-500|PAB-250|PAB-125|PAB-250LR")),
            ["Cruise"] = (Names("AGM-158 JASSM|AGM-158B JASSM-ER|KD-88|Kh-59MK2|StormX Shadow|AGM-86B ALCM|SCALP-EG|Taurus KEPD-350|AKF-98A"), Names("ALM-C450|AGM-99")),
            ["Antiship"] = (Names("AGM-158C LRASM|YJ-12|Kh-35U|ASM-2|AM39E Exocet|AGM-84H SLAM-ER|JSM|SEA BREAKER"), Names("AShM-300|AGM-99|Tusko-B (HE)|Tusko-B")),
            ["Antiradar"] = (Names("AGM-88G AARGM-ER|Kh-31P|LD-10|Kh-58UShK|CM-102|YJ-91|LD-8A|AGM Armiger"), Names("ARAD-116|ARAD-45")),
            ["Jammer"] = (Names("KG600 ECM Pod"), Names("AEC-124 Offensive Jammer|Radar Jamming Pod|ECM Pod|MJP-67")),
            ["Torpedo"] = (Names("HAAWC MK 54|MK 54 MAKO|APR-3M ORLAN"), Names("LT-324 ASW torpedo|LT-324|LT-324G glide ASW torpedo|LT-324G|Type-88 'Lemon'|SCT-350 'Mako'")),
            ["Sonobuoy"] = (Names("AN/SSQ-53F"), Names("SB-Hunt|SB-Mix|AN/SSQ-53F")),
            ["Drone"] = (Names("FQ-102 Hydra (A2G)"), Names("Q-4D (Interceptor)|Q-4D (Strike)|Q-4D (A2G)|FQ-102 Hydra (A2G)|FQ-102 Hydra (A2A)|Q-4D (A2A)|MQ-53L Mantis (AGM)|MQ-53L Mantis (AGR)"))
        };

        /// <summary>
        /// A job: what the inner stations carry, from the fuselage outwards and then again from the start, and what the
        /// outer ones and wingtips carry. A station that offers none of it takes the first of the others it does offer.
        /// </summary>
        private sealed class Job
        {
            internal readonly string[] Inner, Outer, Rest;

            /// <summary>Everything outside stays empty, pylons and wingtips too.</summary>
            internal bool BaysOnly;
            internal bool ForAi = true;

            /// <summary>What the aircraft has built in, such as a howitzer or a radar, is enough for the job.</summary>
            internal bool BuiltIn;

            /// <summary>The job needs a surveillance radar, even where the station also takes a gun.</summary>
            internal bool Radar;

            /// <summary>The job needs its first entry, such as troops, and not only what goes with it.</summary>
            internal bool NeedsFirst;

            internal Job(string inner, string outer, string rest)
            {
                Inner = Names(inner);
                Outer = Names(outer);
                Rest = Names(rest);
            }
        }

        /// <summary>For taking off and landing heavy.</summary>
        private const string Rockets = "JAL Rockets|JATO Rockets|RATO Rockets";

        private const string Drones = "Drones";

        private static readonly Dictionary<string, Job> Jobs = new Dictionary<string, Job>
        {
            ["Stealth"] = new Job("@Medium/@Short", "@Short", "@Medium|@Short|@Glide|@Guided") { BaysOnly = true },
            ["Air to air"] = new Job("@Medium/@Short", "@Short", "@Medium|@Short"),
            ["Long range"] = new Job("@Long|@Long|@Medium", "@Short", "@Long|@Medium|@Short"),
            ["Multirole"] = new Job("@Guided|@Medium", "@Short", "@Medium|@Guided|@Short"),
            ["Close support"] = new Job("@Antitank|@Rocket|@Guided", "@Short", "@Antitank|@Rocket|@Guided|@Bomb|@Short"),
            ["Strike"] = new Job("@Glide|@Guided", "@Short", "@Guided|@Glide|@Bomb|@Medium"),
            ["Bombing"] = new Job("@Bomb", "@Bomb", "@Bomb|@Guided|@Glide|@Short"),
            ["Recon"] = new Job("Eyeball Mk.II", "@Short", "@Antitank|@Short") { ForAi = false, NeedsFirst = true },
            ["Anti-ship"] = new Job("@Antiship", "@Short", "@Antiship|@Medium|@Short"),
            ["SEAD"] = new Job("@Antiradar", "@Short", "@Antiradar|@Jammer|@Medium|@Short"),
            ["Cruise missiles"] = new Job("@Cruise", "@Cruise", "@Cruise|@Medium|@Short"),
            ["Gunship"] = new Job("@Rocket", "@Rocket", "@Rocket|@Antitank") { ForAi = false, BuiltIn = true },
            ["Jamming"] = new Job("@Antiradar|@Jammer", "@Jammer", "@Jammer|@Antiradar|@Medium|@Short"),
            ["Submarine hunt"] = new Job("@Torpedo|@Sonobuoy", "@Torpedo", "@Torpedo|@Sonobuoy|@Antiship|@Short"),
            ["Anti-satellite"] = new Job("ASM-9A Mjolnir|@Long", "@Short", "@Long|@Medium|@Short") { ForAi = false, NeedsFirst = true },
            ["AWACS"] = new Job("@Medium", "@Short", "@Medium|@Short|@Jammer") { Radar = true },
            ["Missile defence"] = new Job("@Medium", "@Short", "@Medium|@Short|@Jammer") { BuiltIn = true },
            ["Refuelling"] = new Job(Rockets, Rockets, Rockets) { ForAi = false, BuiltIn = true },
            ["Troops"] = new Job("Troops|@Rocket", "@Rocket|@Short", "@Rocket|@Short|@Antitank") { ForAi = false, NeedsFirst = true },
            ["Supplies"] = new Job("Supplies", "@Short", "@Short|@Jammer|" + Rockets) { ForAi = false },
            ["Vehicles"] = new Job("Vehicles", "@Short", "@Short|@Jammer|" + Rockets) { ForAi = false },
            ["Air defence"] = new Job("Air defence", "@Short", "@Short|@Jammer|" + Rockets) { ForAi = false },
            [Drones] = new Job("@Drone", "@Drone", "@Drone|@Medium|@Short") { ForAi = false }
        };

        /// <summary>
        /// The kinds of weapon that the name of a loadout promises. They, and those that <see cref="UnitTables.Wanted"/> names
        /// for the job, make up at least half of its weapons, by weight or by number. Jobs that are missing here promise no
        /// kind of weapon, or a mix. tools/pack-guide/read_units.py reads this table to check the loadouts that the game reports.
        /// </summary>
        internal static readonly Dictionary<string, string> Promised = new Dictionary<string, string>
        {
            ["Air to air"] = "Short|Medium|Long",
            ["Long range"] = "Short|Medium|Long",
            ["Close support"] = "Antitank|Rocket|Guided|Bomb",
            ["Strike"] = "Glide|Guided|Bomb|Antitank",
            ["Bombing"] = "Bomb|Guided|Glide",
            ["Anti-ship"] = "Antiship",
            ["SEAD"] = "Antiradar|Jammer",
            ["Cruise missiles"] = "Cruise",
            ["Jamming"] = "Jammer|Antiradar",
            ["Submarine hunt"] = "Torpedo|Sonobuoy"
        };

        private static readonly HashSet<string> Weapons = new HashSet<string>(
            Kinds.Values.SelectMany(kind => kind.Real.Concat(kind.Own)).Concat(UnitTables.Wanted.Values.SelectMany(Named))
                .Concat(UnitTables.Own.Values.SelectMany(line => OwnOf(line).Values).SelectMany(names => names)), StringComparer.OrdinalIgnoreCase);

        /// <summary>Whether a ready-made loadout can ask for a weapon or rack of this name.</summary>
        internal static bool Knows(string name) => Weapons.Contains(Plain(name));

        /// <summary>Without a quantity in brackets: "MK 54 MAKO (x1)" and "Arclight EML (24 rounds)".</summary>
        private static string Plain(string name) => Quantity.Replace(name, "");

        /// <summary>The weapons that a line of <see cref="UnitTables.Wanted"/> names.</summary>
        internal static IEnumerable<string> Named(string wanted)
        {
            return wanted.Split(';').Where(job => job.Contains(':')).SelectMany(job => Names(job.Substring(job.IndexOf(':') + 1)))
                .SelectMany(Parts).Where(name => !name.StartsWith("@", StringComparison.Ordinal));
        }

        /// <summary>Reads a line of <see cref="UnitTables.Own"/>, such as "Short: AAM-I; Long: Darkfire/AAM-I".</summary>
        internal static Dictionary<string, string[]> OwnOf(string line)
        {
            return line.Split(';').Select(part => part.Split(':')).ToDictionary(part => part[0].Trim(), part => Parts(part[1].Trim()).ToArray());
        }

        /// <summary>The names a loadout can have. Equalizer goes by them too.</summary>
        internal static IEnumerable<string> JobNames => Jobs.Keys;

        /// <summary>How many of its weapon a fighter hangs on one pylon. A bay, a helicopter and a bomber take the biggest rack.</summary>
        private static int Most(string kind)
        {
            switch (kind)
            {
                case "Short":
                case "Medium":
                case "Long":
                case "Antiship":
                case "Cruise":
                case "Antiradar": return 2;
                case "Guided":
                case "Glide":
                case "Bomb": return 4;
                default: return int.MaxValue;
            }
        }

        /// <summary>How much better a weapon that <see cref="UnitTables.Wanted"/> names, or that the aircraft's mod brings along, is than one of a kind.</summary>
        private const float NamedWorth = 10f;

        /// <summary>Such a weapon also counts as much as this many kilograms when bays compete.</summary>
        private const float Signature = 100000f;

        /// <summary>The most of an aircraft's own price that its weapons may cost, and the least and most this comes to, in millions.</summary>
        internal const float CostShare = 0.25f, CostFree = 3f, CostMost = 75f;

        /// <summary>The same for a bomber or other big aircraft: a bay full of cruise missiles alone costs 45M.</summary>
        private const float CostMostHeavy = 100f;

        /// <summary>The same for drones that come back aboard: six of them on the C-75. The computer flies these too, as a carrier that stays back.</summary>
        private const float DroneShare = 0.5f;

        /// <summary>What an aircraft flies that is not in <see cref="UnitTables.Wanted"/>, such as a new mod's.</summary>
        internal static string Usual(float antiAir, float antiSurface)
        {
            if (antiAir > antiSurface * 1.5f) return "Air to air; Multirole; Strike";
            return antiSurface > antiAir * 1.5f ? "Strike; Close support; Air to air" : "Multirole; Air to air; Strike";
        }

        /// <summary>
        /// Plans the jobs in a text such as "Long range: AIM-174B/AIM-120D | @Medium; Strike". After the colon stand the
        /// weapons for the inner stations in place of the job's usual ones: names, or kinds with an @, the best first.
        /// Jobs that the aircraft has no weapons for, or that come out the same as an earlier one, are left out.
        /// </summary>
        internal static List<Plan> All(Craft craft, string wanted)
        {
            var plans = new List<Plan>();
            foreach (Station station in craft.Stations) station.Found.Clear();
            foreach (string text in wanted.Split(';').Select(part => part.Trim()).Where(part => part.Length > 0))
            {
                int colon = text.IndexOf(':');
                string name = colon < 0 ? text : text.Substring(0, colon).Trim();
                Job job = Jobs[name];
                Plan plan = Make(craft, name, job, colon < 0 ? job.Inner : Names(text.Substring(colon + 1)));
                // The guns and radar alone can be too heavy, and nothing smaller is there to take instead.
                if (craft.Payload > 0f && plan.Mass > craft.Payload) continue;
                if ((plan.Fits || job.BuiltIn && plan.Racks.Any(rack => rack != null)) && !plans.Any(other => other.Racks.SequenceEqual(plan.Racks))) plans.Add(plan);
            }
            return plans;
        }

        /// <summary>Some bays can be used as two small ones or a big one. Whichever takes more of the job's weapons wins.</summary>
        private static Plan Make(Craft craft, string name, Job job, string[] inner)
        {
            var orders = new[] { true, false }.Select(last => Enumerable.Range(0, craft.Stations.Length).OrderBy(i => Joined.IsMatch(craft.Stations[i].Name) == last).ToArray());
            return orders.Select(order => Fill(craft, name, job, inner, order)).OrderByDescending(pair => pair.Load).First().Plan;
        }

        private static (Plan Plan, float Load) Fill(Craft craft, string name, Job job, string[] inner, int[] order)
        {
            Station[] stations = craft.Stations;
            var choices = new List<Option>[stations.Length];
            var racks = new Option[stations.Length];
            // What each pair of stations was given, and how often each entry was used, for the inner and the outer ones.
            var given = new Dictionary<string, int>();
            var used = new Dictionary<bool, int[]> { [true] = new int[job.Outer.Length], [false] = new int[inner.Length] };
            float load = 0f;
            foreach (int i in order)
            {
                Station station = stations[i];
                if (Blocked(stations, racks, i)) continue;
                if (job.Radar && (racks[i] = station.Options.FirstOrDefault(option => option.Sort == Sort.Radar)) != null) continue;
                if (job.BaysOnly && station.IsExposed) continue;
                string[] cycle = station.IsOuter ? job.Outer : inner;
                int[] times = used[station.IsOuter];
                if (!given.TryGetValue(station.Pair, out int entry))
                    entry = Enumerable.Range(0, cycle.Length).Where(n => Choices(craft, station, cycle[n]).Count > 0).OrderBy(n => times[n]).DefaultIfEmpty(-1).First();

                List<Option> own = entry < 0 ? new List<Option>() : Choices(craft, station, cycle[entry]);
                choices[i] = own.Concat(cycle.Concat(job.Rest).SelectMany(other => Choices(craft, station, other))).Distinct().ToList();
                racks[i] = choices[i].FirstOrDefault() ?? Fitting(station);
                if (own.Count == 0) continue;
                load += racks[i].Mass * station.Points + (IsSignature(craft, inner, racks[i]) ? Signature : 0f);
                if (given.ContainsKey(station.Pair)) continue;
                given[station.Pair] = entry;
                times[entry]++;
            }
            bool mothership = craft.TakesDronesBack && name == Drones;
            if (!job.BuiltIn) LeaveOutDearGear(craft, choices, racks, mothership);
            KeepAffordable(craft, choices, racks, mothership ? craft.Price * DroneShare : Budget(craft.Price, craft.Heavy), job.NeedsFirst ? inner[0] : null);
            KeepPromise(craft, name, inner, racks);
            bool fits = job.Radar ? racks.Any(rack => rack != null && rack.Sort == Sort.Radar) : job.NeedsFirst ? racks.Any(rack => rack != null && rack.Is(inner[0])) : Enumerable.Range(0, stations.Length).Any(i => racks[i] != null && inner.Any(entry => Choices(craft, stations[i], entry).Contains(racks[i])));
            return (new Plan
            {
                Job = name, Racks = racks, ForAi = job.ForAi || mothership, Fits = fits,
                Cost = Sum(stations, racks, rack => rack.Cost), Mass = Sum(stations, racks, rack => rack.Mass)
            }, load);
        }

        /// <summary>Whether the job names the weapon, or asks for a kind that the aircraft's own mod has this weapon for.</summary>
        private static bool IsSignature(Craft craft, string[] inner, Option rack)
        {
            return inner.SelectMany(Parts).Any(part => rack.Is(part) || part.StartsWith("@", StringComparison.Ordinal) && craft.Own.TryGetValue(part.Substring(1), out string[] own) && own.Any(rack.Is));
        }

        private static bool Blocked(Station[] stations, Option[] racks, int station)
        {
            return Enumerable.Range(0, stations.Length).Any(i => racks[i] != null && (stations[station].Blocks.Contains(i) || stations[i].Blocks.Contains(station)));
        }

        /// <summary>The station's racks for an entry, the best first. A bigger rack makes up for a slightly worse weapon.</summary>
        private static List<Option> Choices(Craft craft, Station station, string entry)
        {
            if (station.Found.TryGetValue(entry, out List<Option> known)) return known;
            bool Limited(string kind, Option option) => kind != null && !craft.Heavy && !station.IsBay && option.Rounds > Most(kind);
            var found = new List<(Option Option, float Score)>();
            float worth = 1f;
            foreach (string part in Parts(entry))
            {
                string kind = part.StartsWith("@", StringComparison.Ordinal) ? part.Substring(1) : null;
                string[] own = kind != null && craft.Own.TryGetValue(kind, out string[] special) ? special : new string[0];
                foreach (string name in own.Concat(kind == null ? new[] { part } : craft.Real ? Kinds[kind].Real.Concat(Kinds[kind].Own) : Kinds[kind].Own.Concat(Kinds[kind].Real)))
                {
                    bool named = kind == null || own.Contains(name);
                    foreach (Option option in station.Options.Where(option => option.Sort != Sort.Other && option.Is(name)))
                        // More than the limit counts as if it were less than one: better than nothing.
                        found.Add((option, worth * (named ? NamedWorth : 1f) * (Limited(kind, option) ? 0.5f : (float)Math.Sqrt(Math.Max(option.Rounds, 1)))));
                    worth *= 0.75f;
                }
            }
            return station.Found[entry] = found.OrderByDescending(pair => pair.Score).Select(pair => pair.Option).Distinct().ToList();
        }

        /// <summary>A station that is only there for a gun, a radar or a hook always gets it. A pylon without a weapon for the job stays empty.</summary>
        private static Option Fitting(Station station)
        {
            if (station.Options.Length == 0 || station.Options.Any(option => option.Sort == Sort.Weapon)) return null;
            return station.Options.Where(option => option.Sort < Sort.Cargo).OrderBy(option => option.Sort).FirstOrDefault();
        }

        /// <summary>What the weapons of an aircraft may cost, in millions.</summary>
        internal static float Budget(float price, bool heavy = false) => Math.Min(Math.Max(price * CostShare, CostFree), heavy ? CostMostHeavy : CostMost);

        /// <summary>
        /// Lasers and guns on stations of their own must leave half the money for what the job is about. The radar stays, except on a
        /// cargo flight or beside drones that come back: the C-75's costs 45M and the C-31F's twice that, which left next to nothing
        /// for the rest.
        /// </summary>
        private static void LeaveOutDearGear(Craft craft, List<Option>[] choices, Option[] racks, bool mothership)
        {
            bool freight = mothership || racks.Any(rack => rack != null && ReadyCargo.Kinds.ContainsKey(rack.Weapon));
            int[] gear = Enumerable.Range(0, racks.Length).Where(i => racks[i] != null && (freight || racks[i].Sort != Sort.Radar) && (choices[i] == null || choices[i].Count == 0)).ToArray();
            foreach (int i in gear.OrderByDescending(i => racks[i].Cost * craft.Stations[i].Points))
            {
                if (gear.Sum(k => racks[k] == null ? 0f : racks[k].Cost * craft.Stations[k].Points) <= Budget(craft.Price, craft.Heavy) / 2f) return;
                racks[i] = null;
            }
        }

        /// <summary>
        /// Takes the dearest or heaviest rack down a step until the whole load fits the aircraft and its price. What the job
        /// can't do without comes last, and only for a smaller one: a squad is the heaviest thing aboard a light helicopter, and
        /// rockets make room for it.
        /// </summary>
        private static void KeepAffordable(Craft craft, List<Option>[] choices, Option[] racks, float budget, string needed)
        {
            Lower(craft, choices, racks, budget, rack => rack.Cost, needed);
            if (craft.Payload > 0f) Lower(craft, choices, racks, craft.Payload, rack => rack.Mass, needed);
        }

        /// <summary>
        /// Takes out other weapons, the heaviest first, while they outweigh and outnumber those that the loadout's name
        /// promises. Nobody expects ten air to air missiles beside the two anti-radar ones of a SEAD loadout.
        /// </summary>
        private static void KeepPromise(Craft craft, string job, string[] inner, Option[] racks)
        {
            if (!Promised.TryGetValue(job, out string kinds)) return;
            bool IsPromised(Option rack) => inner.SelectMany(Parts).Any(rack.Is) || Names(kinds).Any(kind =>
                Kinds[kind].Real.Concat(Kinds[kind].Own).Any(rack.Is) || craft.Own.TryGetValue(kind, out string[] own) && own.Any(rack.Is));
            float Weight(IEnumerable<int> stations) => stations.Sum(i => racks[i].Mass * craft.Stations[i].Points);
            int Rounds(IEnumerable<int> stations) => stations.Sum(i => racks[i].Rounds * craft.Stations[i].Points);

            int[] armed = Enumerable.Range(0, racks.Length).Where(i => racks[i] != null && (racks[i].Sort == Sort.Weapon || racks[i].Sort == Sort.Jammer)).ToArray();
            int[] promised = armed.Where(i => IsPromised(racks[i])).ToArray();
            float weight = Weight(promised);
            if (weight <= 0f) return; // some mods don't say what their weapons weigh
            int[] others = armed.Except(promised).ToArray();
            while (Weight(others) > weight && Rounds(others) > Rounds(promised))
            {
                int[] heaviest = others.GroupBy(i => craft.Stations[i].Pair).Select(pair => pair.ToArray()).OrderByDescending(pair => Weight(pair)).First();
                others = others.Except(heaviest).ToArray();
                foreach (int i in heaviest) racks[i] = null;
            }
        }

        private static void Lower(Craft craft, List<Option>[] choices, Option[] racks, float limit, Func<Option, float> figure, string needed)
        {
            while (Sum(craft.Stations, racks, figure) > limit)
            {
                int[] open = Enumerable.Range(0, racks.Length).Where(i => racks[i] != null && choices[i] != null && choices[i].Count > 0 && figure(racks[i]) > 0f && (needed == null || !racks[i].Is(needed))).ToArray();
                // Fewer squads are still troops.
                if (open.Length == 0 && needed != null)
                    open = Enumerable.Range(0, racks.Length).Where(i => racks[i] != null && racks[i].Is(needed) && choices[i].Any(option => option.Is(needed) && figure(option) < figure(racks[i]) * 0.8f)).ToArray();
                if (open.Length == 0) return;
                int most = open.OrderByDescending(i => figure(racks[i]) * craft.Stations[i].Points).First();
                // Left and right step down together. Without a smaller rack they stay empty.
                foreach (int i in open.Where(i => craft.Stations[i].Pair == craft.Stations[most].Pair))
                {
                    Option rack = racks[i];
                    racks[i] = choices[i].FirstOrDefault(option => figure(option) < figure(rack) * 0.8f && option.Is(rack.Weapon))
                        ?? choices[i].FirstOrDefault(option => figure(option) < figure(rack) * 0.8f);
                }
            }
        }

        private static float Sum(Station[] stations, Option[] racks, Func<Option, float> figure)
        {
            return Enumerable.Range(0, stations.Length).Sum(i => racks[i] == null ? 0f : figure(racks[i]) * stations[i].Points);
        }

        /// <summary>Weapons between slashes. Some have a slash in their name: "GBU-53/B SDB II" and "GBU-31V2/B".</summary>
        private static IEnumerable<string> Parts(string entry)
        {
            return entry.Replace("/B ", "\n ").Replace("/B/", "\n/").Split('/').Select(part => (part.EndsWith("\n", StringComparison.Ordinal) ? part.TrimEnd('\n') + "/B" : part.Replace("\n ", "/B ")).Trim());
        }

        private static string[] Names(string text)
        {
            return text.Split('|').Select(name => name.Trim()).ToArray();
        }
    }
}
