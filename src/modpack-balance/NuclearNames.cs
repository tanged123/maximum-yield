using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using HarmonyLib;
using UnityEngine;

namespace ModpackBalance
{
    /// <summary>
    /// Every nuclear weapon shows its yield in its name, written as the game writes its own: "B61 (340kt)", "B83 (1.2Mt)",
    /// "SLB-36 (3x 150kt)". The yield is the one the game uses for the blast, read from the missile, so a new weapon gets
    /// it without a line here and a changed one keeps up. The game's own names already have this form and stay as they are.
    /// Only the names that players see change. The short name stays, because mods look their weapons up by it.
    /// </summary>
    internal static class NuclearNames
    {
        /// <summary>From here on a warhead counts as nuclear even if its mod doesn't say so. In kg of TNT, as in NOWT's encyclopedia.</summary>
        private const float Smallest = 1e5f;

        /// <summary>The game gives a blast up to this strength no yield of its own. The explosion's own yield counts then. In kg of TNT.</summary>
        private const float LeftToEffect = 200f;

        /// <summary>Missiles that release several warheads, by key: how many, and the warhead's key.</summary>
        private static readonly Dictionary<string, (int Count, string Warhead)> Several = new Dictionary<string, (int, string)>
        {
            { "UT_Strat_SLB36", (3, "UT_Strat_SLB36_RV") },
            { "LV_Bulava", (3, "LV_MIRV_RV_Nuke") },
            { "LV_Trident_D5", (4, "LV_MIRV_RV_Nuke") },
            { "LV_Sturgeon", (6, "LV_MIRV_RV_Nuke") },
            { "LV_Trident_LE", (5, "LV_MIRV_RV_Nuke") },
            { "LV_Sineva", (3, "LV_MIRV_RV_Nuke") },
            { "LV_M51", (4, "LV_MIRV_RV_Nuke") },
            { "LV_Orion_U", (5, "LV_MIRV_RV_Nuke") },
            { "LV_Orion_S", (5, "LV_MIRV_RV_Nuke") },
        };

        /// <summary>Weapons whose blast is in their mod's code, while the entry in the game's list says 0. In kg of TNT.</summary>
        private static readonly Dictionary<string, float> InCode = new Dictionary<string, float> { { Shell, 5e7f } };

        /// <summary>Undertow's nuclear railgun shell. Its picture in the encyclopedia is found by the mod's own name.</summary>
        private const string Shell = "UT_K99B_Shell_NUC";

        /// <summary>Clearer names for some, by the name without its yield.</summary>
        private static readonly Dictionary<string, string> Clearer = new Dictionary<string, string>
        {
            { "R-30 BULAVA", "R-30 Bulava" },
            { "R-30M BULAVA-U", "R-30M Bulava-U" },
            { "R-29RMU2 SINEVA", "R-29RMU2 Sineva" },
            { "R-39 STURGEON", "R-39 Sturgeon" },
            { "R-39UTTH BARK", "R-39UTTH Bark" },
            { "UGM-133 TRIDENT II D5", "UGM-133 Trident II D5" },
            { "TRIDENT II D5LE", "UGM-133 Trident II D5LE" },
            { "UGM-133 TRIDENT III", "UGM-133 Trident III" },
            { "ORION N", "Orion N" },
            { "ORION N / SHIP", "Orion N, ship version" },
            { "9M730 BUREVESTNIK", "9M730 Burevestnik" },
            { "2M39 POSEIDON", "2M39 Poseidon" },
            { "MIRV RV (NUC)", "MIRV RV" },
            { "DCB-N15 nuclear depth bomb", "DCB-N15" },
            { "155 mm tactical shell", "155 mm Tactical Shell" },
        };

        /// <summary>The same by key, for two weapons that share a name.</summary>
        private static readonly Dictionary<string, string> ClearerByKey = new Dictionary<string, string>
        {
            { "JP_AC75_Shell155N", "155 mm Nuclear Artillery" }, // as on the gun; the Courier has the 155 mm Tactical Shell
        };

        private static readonly Regex OwnYield = new Regex(@"\s*\((?:\d+x )?\d+(?:\.\d+)?\s*[km]t\)|\s+\d+(?:\.\d+)?\s*[km]t(?=\s|$)", RegexOptions.IgnoreCase);

        /// <summary>What a rack adds to the weapon's name: " x8 (rotary)", " ×4", " (x1)", " (6 rounds)".</summary>
        private static readonly Regex Rack = new Regex(@"^(?:\[LEVIATHAN\] )?(?<name>.*?)\s*(?<rest>(?:\s[x×]\s*\d+)?(?:\s+\([^()]*\))*)$");

        private static readonly AccessTools.FieldRef<Missile, float> Blast = AccessTools.FieldRefAccess<Missile, float>("blastYield");
        private static readonly AccessTools.FieldRef<Missile, Missile.Warhead> Charge = AccessTools.FieldRefAccess<Missile, Missile.Warhead>("warhead");
        private static readonly AccessTools.FieldRef<Missile.Warhead, GameObject> InAir = AccessTools.FieldRefAccess<Missile.Warhead, GameObject>("airEffect");
        private static readonly AccessTools.FieldRef<Shockwave, float> EffectYield = AccessTools.FieldRefAccess<Shockwave, float>("yieldKilotons");
        private static readonly AccessTools.FieldRef<Gun, MissileDefinition> ShellOf = AccessTools.FieldRefAccess<Gun, MissileDefinition>("guidedProjectile");

        /// <summary>The names that the mods gave, by the name shown now, both as <see cref="Loadouts.PlainName"/> gives them.</summary>
        private static readonly Dictionary<string, List<string>> given = new Dictionary<string, List<string>>();

        /// <summary>Weapons built into units, looked up again only when units were added.</summary>
        private static WeaponInfo[] builtIn = new WeaponInfo[0];
        private static readonly Dictionary<WeaponInfo, Missile> shells = new Dictionary<WeaponInfo, Missile>();
        private static int searched;

        private static string shellName;

        /// <summary>The name that the weapon tables know a weapon by. Expects and returns a name without the rack's quantity.</summary>
        internal static string GivenByMod(string baseName)
        {
            // The first one counts, which is the weapon's own name. Racks shorten it.
            return given.TryGetValue(baseName, out List<string> names) ? names[0] : baseName;
        }

        /// <summary>
        /// Every name that the mod gave the weapon: one on the weapon, a shorter one on its rack. Both now show the same name,
        /// but a rule may stand under either.
        /// </summary>
        internal static IEnumerable<string> AllGivenByMod(string baseName)
        {
            return given.TryGetValue(baseName, out List<string> names) ? names : Enumerable.Repeat(baseName, 1);
        }

        /// <summary>Names what the game has by now and returns how many texts changed. Safe to repeat.</summary>
        internal static int Apply(Encyclopedia book)
        {
            FindBuiltIn(book);
            int changed = 0;
            foreach (MissileDefinition missile in Listed(book.missiles))
            {
                Missile body = Body(missile.unitPrefab);
                string yield = YieldOf(missile.jsonKey, body, body != null ? body.GetWeaponInfo() : null, book);
                if (yield == null) continue;
                string name = missile.jsonKey != null && ClearerByKey.TryGetValue(missile.jsonKey, out string clearer) ? $"{clearer} ({yield})" : Named(missile.unitName, yield);
                if (missile.unitName != name) changed++;
                if (missile.jsonKey == Shell && missile.unitName != name) shellName = missile.unitName;
                missile.unitName = name;
                if (body == null) continue;
                body.unitName = missile.unitName;
                changed += Name(body.GetWeaponInfo(), yield);
            }
            foreach (WeaponInfo info in builtIn) changed += Name(info, YieldOf(info, book));
            foreach (WeaponMount mount in Listed(book.weaponMounts))
            {
                string yield = mount.Cargo ? null : YieldOf(mount.info, book);
                if (yield == null) continue;
                changed += Name(mount.info, yield);
                changed += Change(ref mount.mountName, yield);
            }
            return changed;
        }

        /// <summary>The weapon's yield as in its name, such as "340kt" or "3x 150kt". Null if it isn't nuclear.</summary>
        internal static string YieldOf(WeaponInfo info, Encyclopedia book)
        {
            if (info == null) return null;
            Missile body = Body(info.weaponPrefab);
            if (body == null) shells.TryGetValue(info, out body);
            return body == null ? null : YieldOf(body.definition != null ? body.definition.jsonKey : null, body, info, book);
        }

        private static string YieldOf(string key, Missile body, WeaponInfo info, Encyclopedia book)
        {
            if (key != null && Several.TryGetValue(key, out var several))
            {
                MissileDefinition warhead = Listed(book.missiles).FirstOrDefault(missile => missile.jsonKey == several.Warhead);
                Missile single = warhead != null ? Body(warhead.unitPrefab) : null;
                if (single != null) return $"{several.Count}x {Text(Blast(single))}";
            }
            if (key != null && InCode.TryGetValue(key, out float coded)) return Text(coded);
            if (body == null) return null;
            bool nuclear = info != null && info.nuclear;
            float yield = Blast(body);
            if (nuclear && yield <= LeftToEffect) yield = OfEffect(body);
            return yield > 0f && (nuclear || yield >= Smallest) ? Text(yield) : null;
        }

        private static float OfEffect(Missile body)
        {
            Missile.Warhead charge = Charge(body);
            GameObject effect = charge != null ? InAir(charge) : null;
            Shockwave wave = effect != null ? effect.GetComponentsInChildren<Shockwave>(true).FirstOrDefault() : null;
            return wave != null ? EffectYield(wave) * 1e6f : 0f;
        }

        /// <summary>"0.5kt", "20kt", "1.2Mt", from kg of TNT.</summary>
        internal static string Text(float kilograms)
        {
            // Three digits, because 9 Mt is 8999999488 kg to the game.
            double kilotons = double.Parse((kilograms / 1e6).ToString("G3", CultureInfo.InvariantCulture), CultureInfo.InvariantCulture);
            return kilotons < 1000 ? kilotons.ToString("0.#####", CultureInfo.InvariantCulture) + "kt" : (kilotons / 1000).ToString("0.##", CultureInfo.InvariantCulture) + "Mt";
        }

        /// <summary>Puts the yield behind the weapon's name and in front of the rack's quantity, in place of the yield that a mod wrote.</summary>
        internal static string Named(string name, string yield)
        {
            string plain = OwnYield.Replace(name ?? "", "").Trim();
            if (Clearer.TryGetValue(plain, out string clearer)) return $"{clearer} ({yield})";
            Match rack = Rack.Match(plain);
            string weapon = rack.Groups["name"].Value;
            return $"{(Clearer.TryGetValue(weapon, out clearer) ? clearer : weapon)} ({yield}){rack.Groups["rest"].Value}";
        }

        private static int Name(WeaponInfo info, string yield)
        {
            return info != null && yield != null ? Change(ref info.weaponName, yield) : 0;
        }

        private static int Change(ref string text, string yield)
        {
            if (string.IsNullOrEmpty(text)) return 0;
            string name = Named(text, yield), before = Loadouts.PlainName(text), now = Loadouts.PlainName(name);
            if (!given.TryGetValue(now, out List<string> names)) given[now] = names = new List<string>();
            if (!names.Contains(before) && (names.Count == 0 || before != now)) names.Add(before);
            if (text == name) return 0;
            text = name;
            return 1;
        }

        private static void FindBuiltIn(Encyclopedia book)
        {
            UnitDefinition[] units = Listed(book.aircraft).Cast<UnitDefinition>().Concat(Listed(book.ships)).Concat(Listed(book.vehicles)).Concat(Listed(book.buildings)).ToArray();
            WeaponMount[] mounts = Listed(book.weaponMounts).ToArray();
            if (searched == units.Length + mounts.Length) return;
            searched = units.Length + mounts.Length;
            Weapon[] weapons = units.Select(unit => unit.unitPrefab).Concat(mounts.Where(mount => mount.info != null && mount.info.gun).Select(mount => mount.prefab))
                .Where(prefab => prefab != null).SelectMany(prefab => prefab.GetComponentsInChildren<Weapon>(true)).Where(weapon => weapon.info != null).ToArray();
            shells.Clear();
            foreach (Gun gun in weapons.OfType<Gun>().Where(gun => ShellOf(gun) != null))
                if (Body(ShellOf(gun).unitPrefab) is Missile shell && shell != null) shells[gun.info] = shell;
            builtIn = weapons.Select(weapon => weapon.info).Distinct().ToArray();
        }

        private static Missile Body(GameObject prefab)
        {
            return prefab != null && prefab.TryGetComponent(out Missile missile) ? missile : null;
        }

        private static IEnumerable<T> Listed<T>(List<T> units) where T : Object
        {
            return (units ?? new List<T>()).Where(unit => unit != null);
        }

        /// <summary>Undertow reads which shell to draw from its name, so it sees its own one while it does that.</summary>
        internal static void BeforeShowcase(Component __instance, out string __state)
        {
            UnitDefinition shell = __instance.TryGetComponent(out Missile missile) ? missile.definition : null;
            __state = shell != null && shell.jsonKey == Shell ? shell.unitName : null;
            if (__state != null) shell.unitName = shellName ?? __state;
        }

        internal static void AfterShowcase(Component __instance, string __state)
        {
            if (__state != null && __instance.TryGetComponent(out Missile missile)) missile.definition.unitName = __state;
        }
    }
}
