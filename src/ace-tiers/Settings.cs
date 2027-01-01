using System;
using System.Collections.Generic;
using System.Linq;
using BepInEx.Configuration;

namespace AceTiers
{
    internal sealed class Settings
    {
        private readonly ConfigEntry<string>[] jets = new ConfigEntry<string>[3];
        private readonly ConfigEntry<int>[] missiles = new ConfigEntry<int>[3];
        private readonly ConfigEntry<float>[] price = new ConfigEntry<float>[2];
        private readonly ConfigEntry<string> super, bossMissiles, heldBack, never;
        private readonly ConfigEntry<bool> laterBosses, attackersFightOn, wingmenToo, ownIntros, sewnEmblems;
        private readonly ConfigEntry<int> mostDrones;

        internal Settings(ConfigFile config)
        {
            const string lists = "Aircraft keys, separated by commas. Ones that are not installed or not ticked in NO Aces High are skipped.";
            jets[0] = config.Bind("Jets", "Tier 1", UnitTables.Jets[0], "Ordinary fighters. " + lists);
            jets[1] = config.Bind("Jets", "Tier 2", UnitTables.Jets[1], "Advanced and elite jets. " + lists);
            jets[2] = config.Bind("Jets", "Tier 3", UnitTables.Jets[2], "Bosses. " + lists);

            missiles[0] = config.Bind("Weapons", "Tier 1 Missiles", 6, "Most air-to-air missiles one ace carries.");
            missiles[1] = config.Bind("Weapons", "Tier 2 Missiles", 12, "Most air-to-air missiles one ace carries.");
            missiles[2] = config.Bind("Weapons", "Tier 3 Missiles", 16, "Most air-to-air missiles one ace carries, besides super weapons.");
            price[0] = config.Bind("Weapons", "Tier 1 Price Limit", 3f, "Millions per missile. Modpack Balance uses the same limits for ordinary aircraft.");
            price[1] = config.Bind("Weapons", "Tier 2 Price Limit", 4.9f, "Millions per missile. From 5 on it counts as a super weapon.");
            heldBack = config.Bind("Weapons", "Not On Tier 1", "AAM-36 Scimitar, AIM-54C, AIM-120D, AIM-174B, Derby, AAM-4, PL-15E, PL-16E, PL-17E, R-77-1", "The best ordinary missiles, by the name the hangar shows.");
            bossMissiles = config.Bind("Weapons", "Boss Missiles", "AAM-I, Darkfire", "Missiles that only tier 3 carries, wingmen included.");
            super = config.Bind("Weapons", "Super Weapons", "ADMM Pod, Electromagnetic Launcher, Arclight EML, Tactical Laser System, Z.O.E. Tactical Laser System, Zoisite TLS Pod, Tactical Laser (TLS), Weapon UAV (PLSL), MSTM Multi-Role, MSTM Multi-Role Missile, LSWM", "Weapons that only the leader of a tier 3 squadron carries, and both pilots of a named pair.");
            wingmenToo = config.Bind("Weapons", "Super Weapons For Wingmen", false, "Gives them to every pilot of a tier 3 squadron.");
            never = config.Bind("Weapons", "Never", "UAV-45 Malgebolg, AGR-18 Lynchpin AA, AGR-24 Kingpin AA, AIR-2 Genie, AAM-45N Sabre", "Weapons that no ace gets from this plugin. Nuclear ones are always left out.");

            laterBosses = config.Bind("Squadrons", "No Boss First", true, "The first squadron of a mission is never tier 3, hand-made and returning squadrons included. One you call yourself always comes.");
            attackersFightOn = config.Bind("Squadrons", "Attackers Fight On", true, "An ace that has used up its ground weapons stays and fights while it has two air-to-air missiles or more. Off: it leaves at once.");
            ownIntros = config.Bind("Squadrons", "Own Intros", true, "Squadrons with an intro of their own (intro.json) show that one, all others one of the plugin's. Off: NO Aces High picks one of its own. Multiplayer always has those.");
            mostDrones = config.Bind("Squadrons", "Most Drones At Once", 24, new ConfigDescription("Drones that a squadron of motherships has in the air together. Each costs as much as one more aircraft in the battle. Below 30 frames a second it is 12 at most.", new AcceptableValueRange<int>(4, 32)));
            sewnEmblems = config.Bind("Squadrons", "Sewn Emblems", true, "Squadrons without an emblem of their own wear a sewn patch with their name, and their jets are painted to match it. Off: the flat badge and the paint that NO Aces High makes. Counts from the next squadron on.");
        }

        internal bool AttackersFightOn => attackersFightOn.Value;
        internal bool OwnIntros => ownIntros.Value;
        internal int MostDrones => mostDrones.Value;
        internal bool SewnEmblems => sewnEmblems.Value;
        internal bool LaterBosses => laterBosses.Value;

        internal string[] Jets(int tier) => Split(jets[tier - 1].Value).ToArray();

        internal WeaponLimits Limits(int tier, bool boss)
        {
            var limits = new WeaponLimits { MostMissiles = missiles[tier - 1].Value, Best = tier > 1 };
            if (tier < 3) limits.HighestPrice = price[tier - 1].Value;
            limits.Never.UnionWith(Split(never.Value));
            if (tier == 1) limits.Never.UnionWith(Split(heldBack.Value));
            if (tier < 3) limits.Never.UnionWith(Split(bossMissiles.Value));
            (tier == 3 && (boss || wingmenToo.Value) ? limits.Super : limits.Never).UnionWith(Split(super.Value));
            return limits;
        }

        private static IEnumerable<string> Split(string text) =>
            text.Split(',').Select(part => part.Trim()).Where(part => part.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase);
    }
}
