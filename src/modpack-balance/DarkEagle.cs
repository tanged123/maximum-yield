using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace ModpackBalance
{
    /// <summary>
    /// Gives the Dark Eagle on the Defiant and the Battlecruiser 2000 the warhead numbers of the YJ-17, the lighter Chinese
    /// hypersonic missile. Its author gave it almost no blast, so it took dozens of hits to sink any larger ship.
    /// </summary>
    internal static class DarkEagle
    {
        internal const string Key = "ENC_LRHWDarkEagle";

        /// <summary>The game's Piledriver, which the Dark Eagle is built on.</summary>
        internal const string EffectsFrom = "ballisticMissile1";

        internal const float Blast = 500f;
        internal const float Pierce = 3000f;

        private static readonly AccessTools.FieldRef<Missile, float> BlastOf = AccessTools.FieldRefAccess<Missile, float>("blastYield");
        private static readonly AccessTools.FieldRef<Missile, float> PierceOf = AccessTools.FieldRefAccess<Missile, float>("pierceDamage");
        private static readonly AccessTools.FieldRef<Missile, Missile.Warhead> WarheadOf = AccessTools.FieldRefAccess<Missile, Missile.Warhead>("warhead");
        private static readonly FieldInfo[] Effects = AccessTools.GetDeclaredFields(typeof(Missile.Warhead)).Where(field => field.FieldType == typeof(GameObject)).ToArray();

        /// <summary>Returns 1 if this call changed the missile. Running it again changes nothing.</summary>
        internal static int Apply(Encyclopedia book)
        {
            Missile eagle = Find(book.missiles, Key), donor = Find(book.missiles, EffectsFrom);
            if (eagle == null || donor == null || (BlastOf(eagle) == Blast && PierceOf(eagle) == Pierce)) return 0;

            // Above a yield of 200 the explosion itself deals the blast damage, and the Dark Eagle's small one deals none.
            foreach (FieldInfo effect in Effects) effect.SetValue(WarheadOf(eagle), effect.GetValue(WarheadOf(donor)));
            BlastOf(eagle) = Blast;
            PierceOf(eagle) = Pierce;
            WeaponInfo info = eagle.GetWeaponInfo();
            if (info == null) return 1;
            info.blastDamage = Blast;
            info.pierceDamage = Pierce;
            return 1;
        }

        private static Missile Find(List<MissileDefinition> missiles, string key)
        {
            MissileDefinition found = missiles?.FirstOrDefault(missile => missile != null && missile.jsonKey == key);
            return found != null && found.unitPrefab != null && found.unitPrefab.TryGetComponent(out Missile missile) ? missile : null;
        }
    }
}
