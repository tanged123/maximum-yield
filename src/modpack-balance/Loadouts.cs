using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.RegularExpressions;
using HarmonyLib;

namespace ModpackBalance
{
    /// <summary>What one aircraft may select: its tier and the nations whose weapons it uses.</summary>
    internal readonly struct LoadoutRule
    {
        internal readonly Tier Tier;
        internal readonly Nation Nations;

        private LoadoutRule(Tier tier, Nation nations)
        {
            Tier = tier;
            Nations = nations;
        }

        /// <summary>Reads "tier; nation, nation", such as "Workhorse; France, Europe, NATO".</summary>
        internal static bool TryParse(string text, out LoadoutRule rule)
        {
            rule = default;
            string[] parts = (text ?? "").Split(';');
            if (parts.Length != 2) return false;
            if (!Enum.TryParse(parts[0].Trim(), true, out Tier tier) || !Enum.IsDefined(typeof(Tier), tier)) return false;
            if (!Enum.TryParse(parts[1].Trim(), true, out Nation nations) || nations == Nation.None || (nations & ~Nation.Any) != 0) return false;
            rule = new LoadoutRule(tier, nations);
            return true;
        }
    }

    /// <summary>
    /// Decides which weapons a station offers. Mods add their weapons to nearly every aircraft, so a station can hold
    /// hundreds, many of them the same weapon on another aircraft's rack.
    ///
    /// The stations themselves are not changed. Options are only left out where the game asks what can be selected,
    /// so loadouts that a mission, an ace squadron or another mod has already made keep working.
    /// </summary>
    internal sealed class Loadouts
    {
        /// <summary>The options that one station leaves out, and for each hidden duplicate the one that stays.</summary>
        internal sealed class Verdict
        {
            internal int Count;
            internal readonly HashSet<WeaponMount> Options = new HashSet<WeaponMount>();
            internal readonly Dictionary<WeaponMount, string> Hidden = new Dictionary<WeaponMount, string>();
            internal readonly Dictionary<WeaponMount, WeaponMount> Twin = new Dictionary<WeaponMount, WeaponMount>();
        }

        internal const string Duplicate = "duplicate";
        private const string Nuclear = "nuclear";
        internal const string Spare = "spare quantity";

        /// <summary>A list longer than this gets one quantity per weapon instead of two.</summary>
        internal const int LongList = 40;

        /// <summary>A copy of a rack with some of its weapons taken off, as the Huntsman's mod makes them: "HS2_HW_maul_x3_bay_qty1".</summary>
        private static readonly Regex PartFilled = new Regex(@"^HS\d+_.+_qty\d+$");

        /// <summary>Called with the text of the report for a station whose options changed after the last report.</summary>
        internal Action<string> Changed;

        /// <summary>Called when a station's aircraft is unknown. Its rules are then unknown too, and only duplicates are left out.</summary>
        internal Action<HardpointSet> OwnerMissing;

        private readonly Settings settings;

        /// <summary>By aircraft type and station number, so that aircraft that launch later cost nothing.</summary>
        private readonly Dictionary<(AircraftDefinition, int, string), Verdict> verdicts = new Dictionary<(AircraftDefinition, int, string), Verdict>();

        /// <summary>Stations whose aircraft the game itself has named, see <see cref="Remember"/>.</summary>
        private readonly ConditionalWeakTable<HardpointSet, Aircraft> named = new ConditionalWeakTable<HardpointSet, Aircraft>();

        /// <summary>A bomb or missile this strong is a nuclear one, also when its mod does not say so. In kg of TNT.</summary>
        internal const float NuclearYield = 1e6f;

        private static readonly AccessTools.FieldRef<Missile, float> Yield = AccessTools.FieldRefAccess<Missile, float>("blastYield");

        internal Loadouts(Settings settings)
        {
            this.settings = settings;
        }

        /// <summary>The verdict on a station, worked out again only when a mod has added or removed options.</summary>
        internal Verdict Judge(HardpointSet station)
        {
            Aircraft owner = Owner(station);
            if (owner == null || owner.definition == null)
            {
                OwnerMissing?.Invoke(station);
                return Judge(station, null);
            }
            HardpointSet[] stations = owner.weaponManager != null ? owner.weaponManager.hardpointSets : null;
            var key = (owner.definition, stations != null ? Array.IndexOf(stations, station) : -1, station.name);
            // A mod can swap options without changing their number, so every one is looked up.
            bool known = verdicts.TryGetValue(key, out Verdict verdict);
            if (known && verdict.Count == station.weaponOptions.Count && station.weaponOptions.TrueForAll(mount => mount == null || verdict.Options.Contains(mount))) return verdict;
            verdict = verdicts[key] = Judge(station, owner.definition);
            if (known) Changed?.Invoke($"\n=== {owner.definition.unitName} ({owner.definition.jsonKey}), changed later\n{Describe(station, verdict)}");
            return verdict;
        }

        internal Verdict Judge(HardpointSet station, AircraftDefinition aircraft)
        {
            var verdict = new Verdict { Count = station.weaponOptions.Count };
            WeaponMount[] options = station.weaponOptions.Where(mount => mount != null).Distinct().ToArray();
            verdict.Options.UnionWith(options);
            HashSet<WeaponMount> own = OwnLoadouts(aircraft);

            string key = aircraft != null ? aircraft.jsonKey ?? "" : "";
            bool limited = settings.LoadoutRules.TryGetValue(key, out LoadoutRule rule);
            settings.Chosen.TryGetValue(key, out HashSet<string> chosen);

            if (limited || chosen != null)
            {
                var offered = new HashSet<string>(options.Where(mount => mount.info != null).SelectMany(Names), StringComparer.OrdinalIgnoreCase);
                foreach (WeaponMount mount in options)
                {
                    string reason = Objection(mount, key, limited ? rule : (LoadoutRule?)null, chosen, own.Contains(mount), offered);
                    if (reason == null && settings.LimitByTier && UnitTables.Gear.TryGetValue(key, out HashSet<string> gear) && IsStrayGear(mount, gear)) reason = "another aircraft's equipment";
                    if (reason != null) verdict.Hidden[mount] = reason;
                }
                // An empty station helps nobody, so one that would lose everything only loses its super weapons.
                if (verdict.Hidden.Count == options.Length)
                    foreach (WeaponMount mount in options.Where(mount => !IsSuper(mount) && verdict.Hidden[mount] != Nuclear).ToArray()) verdict.Hidden.Remove(mount);
            }

            if (settings.F35KeepInside && F35Bays.Aircraft.Contains(key) && F35Bays.IsBay(station))
                foreach (WeaponMount mount in options.Where(F35Bays.TooBig)) verdict.Hidden[mount] = "too big for the bay";

            // Also what the aircraft's own loadouts put there: the whole load is the trouble, not one weapon.
            if (settings.LimitByTier && UnitTables.Overloaded.TryGetValue(key, out var overloaded))
                foreach (HashSet<string> weapons in overloaded.Where(part => station.name != null && station.name.StartsWith(part.Station, StringComparison.Ordinal)).Select(part => part.Weapons))
                    foreach (WeaponMount mount in options.Where(mount => mount.info != null && Names(mount).Any(weapons.Contains) && !Names(mount).Any(settings.AlwaysAllow.Contains)))
                        verdict.Hidden[mount] = "too much for this aircraft";

            if (settings.NuclearDrone && key == NuclearDrone.Key)
                foreach (WeaponMount mount in options.Where(mount => NuclearDrone.Refuses(station, mount))) verdict.Hidden[mount] = "not for this drone";

            foreach (WeaponMount mount in options.Where(mount => DroneBays.IsLeftOut(options, mount))) verdict.Hidden[mount] = "can't come back aboard";

            if (settings.FillWeaponGaps) HideWeaker(verdict, options);
            if (settings.HideDuplicates) HideOldRacks(verdict, options);
            if (settings.BastionRacks && key == BastionRacks.Bastion) HideReplaced(verdict, options);
            if (settings.HideDuplicates && UnitTables.OwnRacks.TryGetValue(key, out string ownRacks)) HideOtherRacks(verdict, options, ownRacks);
            if (settings.HideDuplicates) HideDuplicates(verdict, options, own);
            if (settings.LimitQuantities && key.Length > 0) HideSpareQuantities(verdict, options, own, key, limited && rule.Tier >= Tier.Bomber);
            return verdict;
        }

        /// <summary>
        /// Whether an aircraft may load missiles as cargo, by its nations and tier. A list of chosen weapons is about bays and
        /// pylons, so it doesn't count here.
        /// </summary>
        internal bool MayLoad(AircraftDefinition aircraft, WeaponMount pallet)
        {
            return !settings.LoadoutRules.TryGetValue(aircraft.jsonKey ?? "", out LoadoutRule rule) || Objection(pallet, aircraft.jsonKey, rule, null, false) == null;
        }

        private static void HideOldRacks(Verdict verdict, WeaponMount[] options)
        {
            foreach (var weapon in options.Where(mount => !verdict.Hidden.ContainsKey(mount)).GroupBy(mount => BaseName(mount.mountName), StringComparer.OrdinalIgnoreCase))
            {
                WeaponMount kept = weapon.Where(mount => !WeaponGaps.IsOldRack(mount)).OrderByDescending(mount => mount.ammo).FirstOrDefault();
                if (kept == null) continue;
                foreach (WeaponMount mount in weapon.Where(WeaponGaps.IsOldRack))
                {
                    verdict.Hidden[mount] = "old rack";
                    verdict.Twin[mount] = kept;
                }
            }
        }

        /// <summary>A weak weapon of the aircraft's own mod, where a better one has taken its place.</summary>
        private static void HideWeaker(Verdict verdict, WeaponMount[] options)
        {
            foreach (WeaponMount mount in options)
            {
                if (!WeaponGaps.Replaced.TryGetValue(mount.jsonKey ?? "", out string better)) continue;
                WeaponMount kept = options.FirstOrDefault(option => option.jsonKey == better && !verdict.Hidden.ContainsKey(option));
                if (kept == null) continue;
                verdict.Hidden[mount] = "a better one is offered";
                verdict.Twin[mount] = kept;
            }
        }

        /// <summary>The Bastion's own options that its new loads make pointless, and its nuclear shell.</summary>
        private static void HideReplaced(Verdict verdict, WeaponMount[] options)
        {
            foreach (WeaponMount mount in options)
            {
                if (mount.jsonKey == BastionRacks.NuclearShell) verdict.Hidden[mount] = Nuclear;
                if (!BastionRacks.Replaced.TryGetValue(mount.jsonKey ?? "", out string full)) continue;
                verdict.Hidden[mount] = Spare;
                WeaponMount kept = options.FirstOrDefault(option => option.jsonKey == full);
                if (kept != null) verdict.Twin[mount] = kept;
            }
        }

        /// <summary>A weapon that the aircraft's own mod has a rack for here is not offered on a weapon pack's rack too.</summary>
        private static void HideOtherRacks(Verdict verdict, WeaponMount[] options, string ownRacks)
        {
            bool IsOwn(WeaponMount mount) => (mount.jsonKey ?? "").StartsWith(ownRacks, StringComparison.Ordinal);
            foreach (var weapon in options.Where(mount => mount.info != null && !verdict.Hidden.ContainsKey(mount)).GroupBy(mount => BaseName(mount.info.weaponName), StringComparer.OrdinalIgnoreCase))
            {
                WeaponMount[] own = weapon.Where(IsOwn).ToArray();
                if (own.Length == 0) continue;
                foreach (WeaponMount mount in weapon.Where(mount => !IsOwn(mount)))
                {
                    verdict.Hidden[mount] = Duplicate;
                    verdict.Twin[mount] = own.OrderBy(other => Math.Abs(other.ammo - mount.ammo)).First();
                }
            }
        }

        private static void HideDuplicates(Verdict verdict, WeaponMount[] options, HashSet<WeaponMount> own)
        {
            foreach (var same in options.Where(mount => !verdict.Hidden.ContainsKey(mount) && !string.IsNullOrEmpty(mount.mountName) && !mount.Cargo)
                         .GroupBy(mount => (mount.mountName.Trim().ToUpperInvariant(), mount.ammo)))
            {
                // The aircraft's own loadouts come first, then the order the options were added in.
                WeaponMount kept = same.FirstOrDefault(own.Contains) ?? same.First();
                foreach (WeaponMount mount in same.Where(mount => mount != kept))
                {
                    verdict.Hidden[mount] = Duplicate;
                    verdict.Twin[mount] = kept;
                }
            }
        }

        /// <summary>
        /// Keeps the smallest and the largest quantity of each missile and bomb. In a long list only one stays, from the
        /// middle, first for modded weapons and then for the game's own. There a part-filled copy of a rack doesn't count as
        /// long as a rack of its own kind is offered, or full bays would be left out for half-empty ones.
        /// </summary>
        private static void HideSpareQuantities(Verdict verdict, WeaponMount[] options, HashSet<WeaponMount> own, string aircraft, bool nuclearCarrier)
        {
            bool vanillaAircraft = UnitTables.VanillaAircraft.Contains(aircraft);
            var weapons = options.Where(mount => !verdict.Hidden.ContainsKey(mount) && mount.info != null && IsMissileOrBomb(mount.info))
                .GroupBy(mount => BaseName(mount.mountName), StringComparer.OrdinalIgnoreCase)
                .Select(group => new { vanilla = group.All(IsVanilla), racks = group.OrderBy(mount => mount.ammo).ToArray() })
                .Where(weapon => !(weapon.vanilla && vanillaAircraft)).ToArray();

            foreach (var weapon in weapons)
            {
                WeaponMount first = weapon.racks[0], last = weapon.racks[weapon.racks.Length - 1];
                bool one = IsNuclear(first.info) && !nuclearCarrier;
                Keep(weapon.racks, weapon.racks, one ? new[] { first } : new[] { first, last });
            }
            foreach (bool vanilla in new[] { false, true })
            {
                if (options.Length - verdict.Hidden.Count <= LongList) return;
                foreach (var weapon in weapons.Where(weapon => weapon.vanilla == vanilla && !IsNuclear(weapon.racks[0].info)))
                {
                    WeaponMount[] whole = weapon.racks.Where(mount => !PartFilled.IsMatch(mount.jsonKey ?? "")).ToArray();
                    if (whole.Length == 0) whole = weapon.racks;
                    Keep(weapon.racks, whole, new[] { whole[whole.Length / 2] });
                }
            }

            // The quantities in the aircraft's own loadouts come before the ones picked here.
            void Keep(WeaponMount[] racks, WeaponMount[] candidates, WeaponMount[] picked)
            {
                WeaponMount[] kept = candidates.Where(own.Contains).ToArray();
                if (kept.Length < picked.Length) kept = kept.Union(picked).Take(picked.Length).ToArray();
                foreach (WeaponMount mount in racks)
                {
                    verdict.Hidden.Remove(mount);
                    verdict.Twin.Remove(mount);
                    if (kept.Contains(mount)) continue;
                    verdict.Hidden[mount] = Spare;
                    verdict.Twin[mount] = kept.OrderBy(other => Math.Abs(other.ammo - mount.ammo)).First();
                }
                // A copy that stood for one of these now leads to the quantity that stays.
                foreach (WeaponMount copy in verdict.Twin.Where(pair => racks.Contains(pair.Value) && !kept.Contains(pair.Value)).Select(pair => pair.Key).ToArray())
                    verdict.Twin[copy] = verdict.Twin[verdict.Twin[copy]];
            }
        }

        /// <summary>Why this aircraft should not offer the weapon, or null if it may.</summary>
        private string Objection(WeaponMount mount, string aircraft, LoadoutRule? limits, HashSet<string> chosen, bool own, HashSet<string> offered = null)
        {
            WeaponInfo info = mount.info;
            if (info == null) return null;
            string[] names = Names(mount);
            if (names.Any(settings.AlwaysAllow.Contains)) return null;

            Tier tier = limits?.Tier ?? Tier.Elite;
            string copy = names.Append(mount.jsonKey ?? "").FirstOrDefault(Arsenal.SameAs.ContainsKey);
            if (settings.HideDuplicates && !own && copy != null)
            {
                if (offered == null || !Arsenal.StandIns.Contains(copy) || offered.Contains(Arsenal.SameAs[copy])) return Duplicate;
                names = names.Append(Arsenal.SameAs[copy]).ToArray(); // it stands in, so the original's rules count
            }
            if (settings.LimitByTier && !own && names.Any(name => Arsenal.OnlyOn.TryGetValue(name, out HashSet<string> carriers) && !carriers.Contains(aircraft))) return names.Any(Arsenal.HighEnd.Contains) ? "only where a single one fits" : "only for submarine and ship hunters";
            if (settings.LimitByTier && tier != Tier.Ace && (IsMadeForAnother(names, aircraft) || IsRackOfAnother(mount, aircraft))) return "made for another aircraft";
            if (settings.LimitByTier && UnitTables.NoNuclear.Contains(aircraft) && IsNuclear(info)) return Nuclear;
            if (settings.LimitByTier && !own && UnitTables.Unfit.TryGetValue(aircraft, out HashSet<string> unfit) && names.Any(unfit.Contains)) return "not for this jet";
            if (!IsMissileOrBomb(info)) return null;
            if (settings.LimitByTier && tier != Tier.Ace && names.Any(Arsenal.AceOnly.Contains)) return "for aces only";
            if (IsVanilla(mount) || names.Any(Arsenal.LikeVanilla.Contains)) return null;
            if (settings.LimitByTier && tier < Tier.Bomber && IsNuclear(info)) return Nuclear;
            if (own) return null;
            if (chosen != null) return names.Any(chosen.Contains) ? null : "not chosen for this jet";
            if (settings.LimitByNation && limits != null)
            {
                Nation origin = names.Select(Arsenal.OriginOf).FirstOrDefault(nation => nation != Nation.None);
                if (origin != Nation.None && (origin & limits.Value.Nations) == 0) return "from " + origin;
            }
            if (settings.LimitByTier)
            {
                bool soldAsOne = names.Any(name => Arsenal.SoldAsOne.Any(start => name.StartsWith(start, StringComparison.Ordinal)));
                bool counter = tier >= Tier.Elite && names.Any(Arsenal.HighEnd.Contains);
                if (PricePerMissile(mount) > Arsenal.PriceLimit(tier) && !soldAsOne && !counter) return "too strong";
                if (tier > Tier.Fodder && names.Any(Arsenal.Outdated.Contains)) return "outdated";
            }
            return null;
        }

        /// <summary>A pallet counts by its single missiles, and not at all when those are the game's own.</summary>
        private static float PricePerMissile(WeaponMount mount)
        {
            float price = mount.info.costPerRound;
            if (!Arsenal.IsPallet(mount.mountName ?? "", out int missiles, out string missile)) return price;
            return Arsenal.Vanilla.Contains(missile) ? 0f : price / Math.Max(1, missiles);
        }

        private static bool IsVanilla(WeaponMount mount)
        {
            return mount.info != null && Arsenal.Vanilla.Contains(BaseName(mount.info.weaponName));
        }

        internal static bool IsSuper(WeaponMount mount)
        {
            return mount.info != null && !IsVanilla(mount)
                && (IsNuclear(mount.info) || Names(mount).Any(name => Arsenal.AceOnly.Contains(name) || Arsenal.MadeFor.ContainsKey(name)));
        }

        private static bool IsMadeForAnother(string[] names, string aircraft)
        {
            return names.Any(name => Arsenal.MadeFor.TryGetValue(name, out string homes) && !homes.Split(new[] { ", " }, StringSplitOptions.None).Contains(aircraft));
        }

        /// <summary>Some mods hang every rack that fits on their own aircraft, and so also the closed pod that only belongs on a stealthy one.</summary>
        private static bool IsRackOfAnother(WeaponMount mount, string aircraft)
        {
            return Arsenal.RacksOf.Any(racks => racks.Value != aircraft && (mount.jsonKey ?? "").StartsWith(racks.Key, StringComparison.Ordinal));
        }

        internal static bool IsNuclear(WeaponInfo info)
        {
            // Empty pylons, tanks and tail hooks have no weapon at all.
            return info != null && (info.nuclear || info.weaponPrefab != null && info.weaponPrefab.TryGetComponent(out Missile missile) && Yield(missile) >= NuclearYield);
        }

        /// <summary>
        /// Anything but a missile or bomb that is not in the aircraft's `gear`. For a mod that lets its pylons take every mount
        /// in the game, and so also the YAL-1's laser, a helicopter's pontoons and the canopy of another jet.
        /// </summary>
        private static bool IsStrayGear(WeaponMount mount, HashSet<string> gear)
        {
            if (mount.info != null && IsMissileOrBomb(mount.info)) return false;
            return !gear.Contains(PlainName(mount.mountName)) && (mount.info == null || !gear.Contains(PlainName(mount.info.weaponName)));
        }

        private static bool IsMissileOrBomb(WeaponInfo info)
        {
            if (info.gun || info.energy || info.jammer || info.troops || info.cargo) return false;
            return info.missile || info.bomb || info.glideBomb || info.nuclear
                || (info.weaponPrefab != null && info.weaponPrefab.TryGetComponent(out Missile _));
        }

        /// <summary>A mod can rename the weapon or only its rack, so both names count.</summary>
        private static string[] Names(WeaponMount mount)
        {
            return new[] { mount.info.weaponName, mount.mountName }.SelectMany(name => NuclearNames.AllGivenByMod(PlainName(name))).ToArray();
        }

        private static readonly Regex Decoration = new Regex(@"^LEGACY: |\s*\(Internal\)|\s*JDAM \(\d+lb\)|\s*[x×]\s*\d+$", RegexOptions.IgnoreCase);

        /// <summary>The same few hundred names are asked for on every station of every aircraft.</summary>
        private static readonly Dictionary<string, string> baseNames = new Dictionary<string, string>();

        /// <summary>The name in the weapon tables: without the rack's quantity, and as the mod wrote it if we changed it.</summary>
        internal static string BaseName(string name)
        {
            return NuclearNames.GivenByMod(PlainName(name));
        }

        /// <summary>"R-77-1 (Internal) x3" is an R-77-1, and "GBU-38/B JDAM (500lb)" a GBU-38/B.</summary>
        internal static string PlainName(string name)
        {
            if (string.IsNullOrEmpty(name)) return "";
            if (baseNames.TryGetValue(name, out string known)) return known;
            string plain = Decoration.Replace(name.Trim(), "");
            return baseNames[name] = Decoration.Replace(plain, "").Trim().Replace("  ", " ");
        }

        /// <summary>The weapons in the loadouts that come with the aircraft. Its author chose them, so they stay.</summary>
        private HashSet<WeaponMount> OwnLoadouts(AircraftDefinition aircraft)
        {
            var own = new HashSet<WeaponMount>();
            AircraftParameters parameters = aircraft != null ? aircraft.aircraftParameters : null;
            if (parameters == null || settings.LimitByTier && UnitTables.OwnLoadoutsIgnored.Contains(aircraft.jsonKey ?? "")) return own;
            var loadouts = new List<NuclearOption.SavedMission.Loadout> { ReadyLoadouts.OwnDefault(parameters) };
            if (parameters.StandardLoadouts != null) loadouts.AddRange(parameters.StandardLoadouts.Where(standard => standard != null).Select(standard => standard.loadout));
            foreach (NuclearOption.SavedMission.Loadout loadout in loadouts.Where(loadout => loadout != null))
                own.UnionWith(loadout.mounts.Select(mount => mount.WeaponMount).Where(mount => mount != null));
            return own;
        }

        /// <summary>Tells which aircraft a station belongs to, where the game says so.</summary>
        internal void Remember(HardpointSet station, Aircraft aircraft)
        {
            named.Remove(station);
            named.Add(station, aircraft);
        }

        /// <summary>
        /// The aircraft that a station belongs to. The station's place in the scene only tells for a prefab: a spawned
        /// aircraft, the one in the hangar too, lets go of its parts, so they are no longer below it.
        /// </summary>
        private Aircraft Owner(HardpointSet station)
        {
            if (named.TryGetValue(station, out Aircraft known) && known != null) return known;
            Hardpoint[] points = station.hardpoints?.Where(point => point != null).ToArray() ?? Array.Empty<Hardpoint>();
            return points.Select(point => point.part != null ? point.part.parentUnit as Aircraft : null).FirstOrDefault(aircraft => aircraft != null)
                ?? points.Where(point => point.transform != null).Select(Above).FirstOrDefault(aircraft => aircraft != null);
        }

        private static Aircraft Above(Hardpoint point)
        {
            return point.transform.GetComponentInParent<Aircraft>(true);
        }

        /// <summary>
        /// Lists, for every aircraft and station, what stays and what is left out and why. Everything is judged anew,
        /// because mods also change prices and standard loadouts while the game loads.
        /// </summary>
        internal string Report(Encyclopedia book, out int hidden, out int total)
        {
            verdicts.Clear();
            hidden = total = 0;
            var text = new StringBuilder("What each aircraft can select in the hangar, written by Modpack Balance.\n");
            foreach (AircraftDefinition aircraft in book.aircraft.Where(a => a != null && a.unitPrefab != null))
            {
                Aircraft prefab = aircraft.unitPrefab.GetComponent<Aircraft>();
                HardpointSet[] stations = prefab != null && prefab.weaponManager != null ? prefab.weaponManager.hardpointSets : null;
                if (stations == null) continue;
                text.Append($"\n=== {aircraft.unitName} ({aircraft.jsonKey})\n{DescribeLoadouts(aircraft)}");
                foreach (HardpointSet station in stations.Where(s => s?.weaponOptions != null))
                {
                    Remember(station, prefab);
                    Verdict verdict = Judge(station);
                    total += verdict.Options.Count;
                    hidden += verdict.Hidden.Count;
                    text.Append(Describe(station, verdict));
                }
            }
            return text.ToString();
        }

        /// <summary>What a new pilot and the AI start with. An aircraft that says "empty" here takes off unarmed unless someone picks weapons.</summary>
        private static string DescribeLoadouts(AircraftDefinition aircraft)
        {
            AircraftParameters parameters = aircraft.aircraftParameters;
            if (parameters == null) return "";
            StandardLoadout[] standard = (parameters.StandardLoadouts ?? Array.Empty<StandardLoadout>()).Where(loadout => loadout != null).ToArray();
            int armed = standard.Count(loadout => WeaponGaps.HasWeapon(loadout.loadout));
            string first = WeaponGaps.HasWeapon(parameters.DefaultPlayerLoadout)
                ? string.Join(", ", parameters.DefaultPlayerLoadout.mounts.Select(mount => mount.WeaponMount != null ? mount.WeaponMount.mountName : "-")) : "empty";
            return $"  first loadout: {first}\n  AI loadouts: {armed} of {standard.Length} armed\n";
        }

        private static string Describe(HardpointSet station, Verdict verdict)
        {
            var text = new StringBuilder($"{station.name}: {verdict.Options.Count - verdict.Hidden.Count} of {verdict.Options.Count}\n");
            Line(text, "stays", verdict.Options.Where(mount => !verdict.Hidden.ContainsKey(mount)));
            foreach (var reason in verdict.Hidden.GroupBy(pair => pair.Value, pair => pair.Key).OrderBy(group => group.Key, StringComparer.Ordinal))
                Line(text, reason.Key, reason);
            return text.ToString();
        }

        private static void Line(StringBuilder text, string label, IEnumerable<WeaponMount> mounts)
        {
            string names = string.Join(", ", mounts.Select(mount => $"{mount.mountName} [{mount.jsonKey}]"));
            if (names.Length > 0) text.Append($"  {label}: {names}\n");
        }
    }
}
