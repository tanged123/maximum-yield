using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using BepInEx;
using BepInEx.Bootstrap;
using BepInEx.Logging;
using HarmonyLib;
using Newtonsoft.Json.Linq;
using NuclearOption.SavedMission;

namespace AceTiers
{
    /// <summary>
    /// Makes the tier of a NO Aces High squadron decide what it flies and carries. By itself the mod uses the tier for
    /// skill only, and picks jet and weapons without looking at it. Also keeps attackers in the fight while they have
    /// missiles, tells apart who left and who was shot down, gives squadrons intros and music, sews an emblem
    /// for those that have none, lets them arrive inside the map and stay there, lets a mission call in a squadron by name, and keeps aces from shaking a fast jet apart.
    /// </summary>
    [BepInPlugin(Guid, "Ace Tiers", "1.10.20")]
    [BepInDependency(AcesHighGuid)]
    [BepInDependency(Motherships.CarrierMod, BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency(Motherships.DroneMod, BepInDependency.DependencyFlags.SoftDependency)]
    public class Plugin : BaseUnityPlugin
    {
        public const string Guid = "tanged123.acetiers";
        private const string AcesHighGuid = "NOAcesHigh";

        /// <summary>Our copies of hand-made squadrons list equal choices. In other files the first jet is meant and the rest stand in for it.</summary>
        private const string OurCopies = "-modded";
        private static readonly HashSet<string> J20 = new HashSet<string> { "J20_NativeMinimum", "MY_J20S" };
        private const int Remembered = 4;
        /// <summary>Air-to-air missiles that make an attacker worth keeping. The mod gives some a single one for self-defence.</summary>
        private const int EnoughToFight = 2;

        private static ManualLogSource log;
        private static Settings settings;
        private static AcesHigh aces;
        private static readonly Random random = new Random();
        private static readonly List<string> recent = new List<string>();

        private void Awake()
        {
            log = Logger;
            settings = new Settings(Config);
            try
            {
                aces = new AcesHigh(Chainloader.PluginInfos[AcesHighGuid].Instance.GetType().Assembly);
                var harmony = new Harmony(Guid);
                harmony.Patch(aces.PickSquadron, postfix: new HarmonyMethod(typeof(Plugin), nameof(NoBossFirst)));
                harmony.Patch(aces.SpawnInner, prefix: new HarmonyMethod(typeof(Plugin), nameof(ChooseTier)),
                    postfix: new HarmonyMethod(typeof(Plugin), nameof(LeaveUntitled)));
                harmony.Patch(aces.PickAirframe, prefix: new HarmonyMethod(typeof(Plugin), nameof(ChooseJet)));
                harmony.Patch(aces.PickLoadout, prefix: new HarmonyMethod(typeof(Plugin), nameof(ChooseWeapons)));
                harmony.Patch(aces.BoostFlares, prefix: new HarmonyMethod(typeof(Plugin), nameof(AddJ20Flares)));
                harmony.Patch(aces.RetreatMember, prefix: new HarmonyMethod(typeof(Plugin), nameof(FightOn)));
                harmony.Patch(aces.Despawn, prefix: new HarmonyMethod(typeof(Plugin), nameof(LeaveQuietly)));
                log.LogInfo("Ace squadrons get their jets and weapons by tier.");
            }
            catch (Exception ex)
            {
                new Harmony(Guid).UnpatchSelf();
                log.LogError($"This version of NO Aces High is not known, so its squadrons stay as they are: {ex}");
                return;
            }
            var arrivals = new Harmony(Guid + ".arrivals");
            try { Arrivals.Apply(arrivals, aces.Mod, log); }
            catch (Exception ex)
            {
                arrivals.UnpatchSelf();
                log.LogError($"This version of NO Aces High places its squadrons in another way, so they can appear outside the map: {ex}");
            }
            var border = new Harmony(Guid + ".border");
            try { Border.Apply(border, aces, log); }
            catch (Exception ex)
            {
                border.UnpatchSelf();
                log.LogError($"This version of NO Aces High picks its targets in another way, so aces chase a player who leaves the map: {ex}");
            }
            var intros = new Harmony(Guid + ".intros");
            try { Intros.Apply(intros, aces.Mod, settings, log); }
            catch (Exception ex)
            {
                intros.UnpatchSelf();
                log.LogError($"This version of NO Aces High shows its intros in another way, so squadrons have none of their own: {ex}");
            }
            var wait = new Harmony(Guid + ".wait");
            try { IntroWait.Apply(wait, aces.Mod); }
            catch (Exception ex)
            {
                wait.UnpatchSelf();
                log.LogError($"This version of NO Aces High waits for its paint in another way, so a squadron can change colour during its intro: {ex}");
            }
            var patches = new Harmony(Guid + ".patches");
            try { Patches.Apply(patches, aces.Mod, settings, log); }
            catch (Exception ex)
            {
                patches.UnpatchSelf();
                log.LogError($"This version of NO Aces High draws its emblems in another way, so they stay as it makes them: {ex}");
            }
            var paint = new Harmony(Guid + ".paint");
            try { JetPaint.Apply(paint, aces.Mod, log); }
            catch (Exception ex)
            {
                paint.UnpatchSelf();
                log.LogError($"This version of NO Aces High paints its jets in another way, so their colours aren't matched to the emblems: {ex}");
            }
            var skins = new Harmony(Guid + ".skins");
            try
            {
                VisibleSkin.Apply(skins, aces.Mod, log);
                StartCoroutine(new ShapesAhead(aces.Mod, () => Installed(Enumerable.Range(1, 3).SelectMany(tier => settings.Jets(tier))).Where(aces.Allowed), log).Run());
            }
            catch (Exception ex)
            {
                skins.UnpatchSelf();
                log.LogError($"This version of NO Aces High dresses its jets in another way, so its paint can miss parts of some jets: {ex}");
            }
            var themes = new Harmony(Guid + ".themes");
            try { SharedThemes.Apply(themes, aces.Mod, Path.Combine(Path.GetDirectoryName(typeof(Plugin).Assembly.Location), "themes"), log); }
            catch (Exception ex)
            {
                themes.UnpatchSelf();
                log.LogError($"This version of NO Aces High finds its music in another way, so only named squadrons have some: {ex}");
            }
            var missions = new Harmony(Guid + ".missions");
            try { MissionAces.Apply(missions, aces.Mod, log); }
            catch (Exception ex)
            {
                missions.UnpatchSelf();
                log.LogError($"This version of NO Aces High launches its squadrons in another way, so missions can't call them: {ex}");
            }
            var flying = new Harmony(Guid + ".flying");
            try { HardFlying.Apply(flying, aces.Mod, log); }
            catch (Exception ex)
            {
                flying.UnpatchSelf();
                log.LogError($"This version of NO Aces High flies its manoeuvres in another way, which can shake a superplane apart: {ex}");
            }
            var motherships = new Harmony(Guid + ".motherships");
            try { Motherships.Apply(motherships, aces, settings, log); }
            catch (Exception ex)
            {
                motherships.UnpatchSelf();
                log.LogError($"This version of NO Aces High or of C-75 Mothership is not known, so squadrons with motherships bring no drones: {ex}");
            }
        }

        /// <summary>
        /// The J-20 refuses to start its flare doors when its flare capacity is not its own, and the mod raises that together
        /// with the number of flares. So an ace J-20 gets the extra flares only.
        /// </summary>
        /// <returns>False for a J-20, which skips the mod's own way.</returns>
        private static bool AddJ20Flares(Aircraft aircraft, float multiplier)
        {
            try
            {
                if (aircraft == null || aircraft.definition == null || !J20.Contains(aircraft.definition.jsonKey) || multiplier <= 1f) return true;
                foreach (FlareEjector ejector in aircraft.GetComponentsInChildren<FlareEjector>(true))
                    ejector.ammo = (int)Math.Round(ejector.ammo * multiplier);
                return false;
            }
            catch (Exception ex)
            {
                Report(ex);
                return true;
            }
        }

        /// <summary>
        /// The mod sends an attacker home when its ground weapons are gone, whatever else it carries. Long-range missiles
        /// are gone within seconds, so the leader could leave before the fight began.
        /// </summary>
        /// <returns>False when the ace stays, which skips the retreat.</returns>
        private static bool FightOn(Aircraft aircraft, string lineKey)
        {
            try
            {
                if (lineKey == "winchester" && aircraft != null && Motherships.HasDrones(aircraft)) return false;
                if (!settings.AttackersFightOn || lineKey != "winchester" || aircraft == null || !aces.Attacks(aircraft)) return true;
                object encounter = aces.Encounter(aircraft), member = aces.Member(encounter, aircraft);
                if (member == null || aces.Convoy(encounter) || !aces.CanFight(aircraft.definition)) return true;
                int missiles = AirMissiles(aircraft);
                if (missiles < EnoughToFight) return true;
                aces.MakeFighter(encounter, member, aircraft);
                log.LogInfo($"{aces.CallsignInFlight(member)} has used up the ground weapons and stays to fight with {missiles} air-to-air missiles.");
                return false;
            }
            catch (Exception ex)
            {
                Report(ex);
                return true;
            }
        }

        /// <summary>Not every named squadron needs a tagline, so one without a title in its file shows none.</summary>
        private static void LeaveUntitled(object def, object __result)
        {
            try { aces.KeepUntitled(def, __result); }
            catch (Exception ex) { Report(ex); }
        }

        private static int AirMissiles(Aircraft aircraft) =>
            aircraft.weaponStations == null ? 0 : aircraft.weaponStations
                .Where(station => station != null && station.WeaponInfo != null && !station.Cargo && aces.IsAirMissile(station.WeaponInfo))
                .Sum(station => station.Ammo);

        /// <summary>The mod takes an aircraft that vanished for shot down. One it removes itself, at the map's edge, only left.</summary>
        private static void LeaveQuietly(Aircraft aircraft)
        {
            try
            {
                if (aircraft == null || aircraft.disabled) return;
                object member = aces.Member(aces.Encounter(aircraft), aircraft);
                if (member != null) aces.NotLost(member);
            }
            catch (Exception ex) { Report(ex); }
        }

        private static void NoBossFirst(ref object __result)
        {
            try
            {
                if (!settings.LaterBosses || __result == null) return;
                if ((aces.Tier(__result) ?? 1) > SquadronRules.HighestTier(aces.Launched)) __result = aces.NewSquadron();
            }
            catch (Exception ex) { Report(ex); }
        }

        private static void ChooseTier(object def, int encounterIndex)
        {
            try
            {
                if (aces.Tier(def) != null || aces.Handmade(def)) return;
                aces.SetTier(def, SquadronRules.RollTier(encounterIndex, Math.Max(1, Math.Min(aces.MaxTier, 3)), random.NextDouble() * 100));
            }
            catch (Exception ex) { Report(ex); }
        }

        /// <returns>False when a jet was chosen here, which skips the mod's own choice.</returns>
        private static bool ChooseJet(object def, ref AircraftDefinition __result)
        {
            try
            {
                AircraftDefinition jet = Jet(def);
                if (jet == null) return true;
                __result = jet;
                recent.Remove(jet.jsonKey);
                recent.Add(jet.jsonKey);
                if (recent.Count > Remembered) recent.RemoveAt(0);
                log.LogInfo($"Tier {aces.Tier(def)?.ToString() ?? "not set"}: {jet.unitName}.");
                return false;
            }
            catch (Exception ex)
            {
                Report(ex);
                return true;
            }
        }

        private static AircraftDefinition Jet(object def)
        {
            List<string> named = aces.Aircraft(def);
            bool listed = named != null && named.Count > 0;
            if (aces.Handmade(def))
                return listed && Ours(def) ? OneOf(Installed(named)) : null;

            int tier = Clamp(aces.Tier(def) ?? 1);
            // A returning squadron keeps its jet, unless it has moved up a tier since. A jet asked for by name always stays.
            if (listed && !(aces.Returning(def) && !Installed(named).Any(jet => TierOf(jet) == tier))) return null;
            return OneOf(Installed(settings.Jets(tier)).Where(aces.Allowed));
        }

        private static bool Ours(object def) => aces.Folder(def).EndsWith(OurCopies, StringComparison.OrdinalIgnoreCase);

        private static AircraftDefinition OneOf(IEnumerable<AircraftDefinition> jets)
        {
            var byKey = jets.GroupBy(jet => jet.jsonKey).ToDictionary(group => group.Key, group => group.First());
            string key = SquadronRules.PickJet(byKey.Keys.ToList(), recent, random);
            return key == null ? null : byKey[key];
        }

        private static IEnumerable<AircraftDefinition> Installed(IEnumerable<string> names)
        {
            var all = Encyclopedia.i.aircraft.Where(jet => jet != null && jet.unitPrefab != null && !string.IsNullOrEmpty(jet.jsonKey)).ToList();
            return names.Select(name => all.FirstOrDefault(jet => Is(jet.jsonKey, name) || Is(jet.unitName, name))).Where(jet => jet != null);
        }

        private static bool Is(string one, string other) => string.Equals(one, other, StringComparison.OrdinalIgnoreCase);

        private static int Clamp(int tier) => Math.Max(1, Math.Min(tier, 3));

        /// <summary>0 for a jet that is in none of the lists.</summary>
        private static int TierOf(AircraftDefinition jet) =>
            Enumerable.Range(1, 3).FirstOrDefault(tier => settings.Jets(tier).Contains(jet.jsonKey, StringComparer.OrdinalIgnoreCase));

        /// <returns>False when weapons were chosen here, which skips the mod's own choice.</returns>
        private static bool ChooseWeapons(object def, AircraftDefinition airframe, FactionHQ enemy, ref float fuel, object member, object role, ref Loadout __result)
        {
            try
            {
                // Attack missions need the mod's own choice of bombs and anti-radar missiles.
                if (member == null || !(role.ToString() is "Fighter" or "Escort")) return true;
                if (WrittenByHand(aces.MemberLoadout(member)) || WrittenByHand(aces.Loadout(def))) return true;
                int jetTier = TierOf(airframe);
                if (aces.Handmade(def) && jetTier == 0) return true;
                int tier = Clamp(SquadronRules.WeaponTier(aces.Tier(def) ?? 1, jetTier, aces.Handmade(def), Ours(def)));
                bool boss = SquadronRules.Boss(aces.Lead(member), aces.Handmade(def) ? aces.Pilots(def) : 0);

                if (!airframe.unitPrefab.TryGetComponent(out Aircraft aircraft)) return true;
                HardpointSet[] sets = aircraft.weaponManager.hardpointSets;
                WeaponLimits limits = settings.Limits(tier, boss);
                Option[] load = WeaponRules.Load(sets.Select((set, i) => Read(set, i, airframe, enemy, limits)).ToList(), limits, random);
                if (load == null || !load.Any(option => option != null && (option.AirMissile || limits.Super.Contains(option.Name)))) return true;

                var loadout = new Loadout();
                foreach (Option option in load) loadout.mounts.Add(Loadout.Mount.FromWeaponMountSafe((WeaponMount)option?.Mount));
                fuel = Fuel(aces.MemberLoadout(member)) ?? Fuel(aces.Loadout(def)) ?? airframe.aircraftParameters.DefaultFuelLevel;
                __result = loadout;
                log.LogInfo($"Tier {tier}, {aces.Callsign(member)}{(aces.Lead(member) ? " (leader)" : "")}, {airframe.unitName}: " +
                    string.Join(", ", load.Where(option => option != null).GroupBy(option => option.Name).Select(same => $"{same.Key} x{same.Sum(option => option.Rounds)}")) + ".");
                return false;
            }
            catch (Exception ex)
            {
                Report(ex);
                return true;
            }
        }

        /// <summary>A squadron file can name a loadout or fill stations. One that only sets the fuel leaves the weapons open.</summary>
        private static bool WrittenByHand(JToken loadout)
        {
            if (loadout == null || loadout.Type == JTokenType.Null) return false;
            if (!(loadout is JObject built)) return !Is(loadout.ToString(), "default");
            return built["base"] != null || built["stations"] != null || built["cargo"] != null;
        }

        private static float? Fuel(JToken loadout) => loadout is JObject built ? (float?)built["fuel"] : null;

        private static Station Read(HardpointSet set, int index, AircraftDefinition airframe, FactionHQ side, WeaponLimits limits)
        {
            var station = new Station { MirrorsPrevious = set.SymmetryWithPrev && index > 0 };
            foreach (byte other in set.precludingHardpointSets ?? new List<byte>()) station.Excludes.Add(other);
            // The game's own question, so whatever Modpack Balance or the mission holds back is left out here too.
            var offered = new List<WeaponMount>();
            WeaponChecker.GetAvailableWeaponsNonAlloc(null, set, null, side, false, offered);
            foreach (WeaponMount mount in offered)
            {
                WeaponInfo info = mount == null ? null : mount.info;
                if (info == null || info.nuclear || info.cargo || mount.Cargo || mount.Troops || !aces.Allowed(airframe, mount)) continue;
                string rack = Regex.Replace(mount.mountName ?? "", @"\s+x\d+$", "");
                // Modpack Balance adds the yield to a nuclear weapon's name, and the settings may name it without.
                string plain = Regex.Replace(rack, @"\s*\([\d.]+[kM]t\)$", "");
                bool Listed(string name) => limits.Super.Contains(name) || limits.Never.Contains(name);
                station.Options.Add(new Option
                {
                    Mount = mount,
                    Name = Listed(rack) ? rack : Listed(plain) ? plain : info.weaponName ?? rack,
                    Rounds = Math.Max(1, mount.ammo) * Math.Max(1, set.hardpoints.Count),
                    Price = info.costPerRound,
                    AirMissile = aces.IsAirMissile(info),
                    Radar = aces.IsRadarMissile(info),
                    Gun = info.gun,
                    AntiAir = info.effectiveness.antiAir > 0f
                });
            }
            return station;
        }

        private static void Report(Exception ex) => log.LogError($"Left this choice to NO Aces High: {ex}");
    }
}
