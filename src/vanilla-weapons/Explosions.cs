using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using HarmonyLib;
using UnityEngine;

namespace VanillaWeapons;

/// <summary>
/// Gives an ordinary warhead the game's own explosion for its size when it goes off. The game has one set for each size, and
/// the warheads here are the game's missiles and bombs that carry them.
/// <para>It works on the missile that is exploding, because several mods only fit their explosions after they are launched.</para>
/// </summary>
internal static class Explosions
{
    /// <summary>From this yield in kg on, warheads are nuclear. The smallest modded one has 200 t.</summary>
    private const float Nuclear = 100000f;

    /// <summary>Below this yield in kg it isn't a warhead: empty drop tanks, cluster bomb shells and solid rounds.</summary>
    private const float Smallest = 2f;

    /// <summary>
    /// Above this yield the game's blast damage comes from the explosion itself and always counts with the warhead's own
    /// yield. Below it, a big explosion adds a blast of its own, so making it smaller would change the damage.
    /// </summary>
    private const float BlastIsInExplosion = 200f;

    /// <summary>Special on purpose: the ADF-01's fuel-air bomb, the Aerial Fleet's Nimbus and the F-4's napalm.</summary>
    private static readonly string[] Special = { "ADF01F_FAEB", "P1112_Nimbus", "F4E_Napalm" };

    /// <summary>The game's small effects, which mods use for cluster bombs and hits without an explosion.</summary>
    private static readonly string[] Small = { "fragments_", "waterSplash", "bulletHit_", "cannonHit_", "airburst_", "railgunHit_", "ShellSplash_", "explosion_ufo" };

    private static readonly Regex Size = new Regex(@"^(?:WaterSurfaceE|UnderwaterE|e)xplosion_(\d+)(kg|kt)(?:_[a-z]+)*$", RegexOptions.CultureInvariant);

    private static readonly HashSet<string> reported = new HashSet<string>();

    internal static void Install(Harmony harmony) =>
        harmony.Patch(AccessTools.DeclaredMethod(typeof(Missile.Warhead), nameof(Missile.Warhead.Detonate)),
            prefix: new HarmonyMethod(typeof(Explosions), nameof(UseGameExplosions)) { priority = Priority.First });

    /// <summary>The game's missile or bomb whose explosions fit this yield. Bombs burst smaller in the air.</summary>
    internal static string Model(float yield, bool bomb) =>
        yield < 6f ? "SAM_IR1"
        : yield <= 40f ? "AAM1"
        : yield <= 200f ? (bomb ? "bomb_125_1" : "AGM_heavy")
        : yield < 2000f ? (bomb ? "bomb500" : "AShM1")
        : yield < Nuclear ? "bomb_demolition"
        : yield < 5e6f ? "nuclearBomb1"
        : yield < 7e7f ? "CruiseMissile20kt"
        : "nuclearBomb1_strategic";

    /// <summary>
    /// Whether a warhead's explosion should make way for the model's. Both are names, null for none. Missing ones, other
    /// mods' own and too small ones go; so do too large ones where that leaves the damage as it is.
    /// </summary>
    internal static bool Replace(string effect, string model, float yield)
    {
        if (model == null || yield < Smallest || effect == model) return false;
        if (effect == null) return true;
        if (StartsWithAny(effect, Small)) return false;
        if (!TrySize(effect, out float size)) return yield < Nuclear;
        if (!TrySize(model, out float fitting)) return false;
        return size < fitting || (size > fitting && size < Nuclear && yield > BlastIsInExplosion);
    }

    /// <summary>A warhead with one special explosion is left alone as a whole, also where it has none.</summary>
    internal static bool IsSpecial(IEnumerable<string> effects) => effects.Any(effect => effect != null && StartsWithAny(effect, Special));

    private static bool StartsWithAny(string effect, string[] starts) => starts.Any(start => effect.StartsWith(start, StringComparison.Ordinal));

    private static bool TrySize(string effect, out float kilograms)
    {
        Match match = Size.Match(effect);
        kilograms = match.Success ? float.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture) * (match.Groups[2].Value == "kt" ? 1e6f : 1f) : 0f;
        return match.Success;
    }

    private static string NameOf(GameObject effect) => effect ? effect.name : null;

    private static void UseGameExplosions(Rigidbody rb, bool armed, float blastYield, ref GameObject ___airEffect,
        ref GameObject ___armorEffect, ref GameObject ___terrainEffect, ref GameObject ___waterSurfaceEffect, ref GameObject ___underwaterEffect)
    {
        // Without a missile it is a copy of one of the game's own warheads, as the Mk.1 Fixes uses. It fits already.
        if (!armed || blastYield < Smallest || !rb) return;
        try
        {
            if (IsSpecial(new[] { ___airEffect, ___armorEffect, ___terrainEffect, ___waterSurfaceEffect, ___underwaterEffect }.Select(NameOf))) return;
            Missile missile = rb.GetComponent<Missile>();
            WeaponInfo info = missile == null ? null : missile.GetWeaponInfo();
            string key = Model(blastYield, info != null && (info.bomb || info.glideBomb));
            if (!Encyclopedia.Lookup.TryGetValue(key, out UnitDefinition definition)) return;
            var model = Traverse.Create(definition.unitPrefab.GetComponent<Missile>()).Field("warhead");

            var changes = new List<string>();
            Fit(ref ___airEffect, "airEffect", "air");
            Fit(ref ___armorEffect, "armorEffect", "armour");
            Fit(ref ___terrainEffect, "terrainEffect", "ground");
            Fit(ref ___waterSurfaceEffect, "waterSurfaceEffect", "sea");
            Fit(ref ___underwaterEffect, "underwaterEffect", "under water");
            if (changes.Count > 0 && reported.Add(rb.name)) Plugin.Log.LogInfo($"{rb.name} ({blastYield:0.#} kg): the game's explosions, {string.Join(", ", changes)}");

            void Fit(ref GameObject effect, string field, string place)
            {
                GameObject fitting = model.Field(field).GetValue<GameObject>();
                string before = NameOf(effect);
                if (!Replace(before, NameOf(fitting), blastYield)) return;
                effect = fitting;
                changes.Add($"{place} {before ?? "none"} -> {fitting.name}");
            }
        }
        catch (Exception e)
        {
            // The missile still has to go off.
            if (reported.Add("error")) Plugin.Log.LogError($"Could not fit the game's explosions: {e}");
        }
    }
}
