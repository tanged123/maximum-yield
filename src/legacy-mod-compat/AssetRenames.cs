using System;
using System.Collections.Generic;
using Blueprinter;
using HarmonyLib;

namespace LegacyModCompat
{
    /// <summary>Redirects game assets that 0.35 renamed or removed to their closest 0.35 equivalent.</summary>
    [HarmonyPatch(typeof(PatchRunner), "ResolvePatchSource")]
    internal static class AssetRenames
    {
        /// <summary>Unity bundle names of the mods this plugin covers; other mods are not touched.</summary>
        private static readonly HashSet<string> Bundles = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "1509_shippack1", "1509_palafighter1", "kestrel", "a10e", "ah31_kukri", "multi - missile", "gunmageddon",
            "gen_groudexv1", "mig-21", "su25", "pwmk1", "jf17mod",
        };

        private static readonly Dictionary<string, string> Renamed = new Dictionary<string, string>
        {
            // Impact effects
            ["groundHit_20mm"] = "cannonHit_20mm_dirt",
            ["cannonHit_100mm_dusty"] = "cannonHit_100mm_dirt",
            ["ShellSplash_10kg"] = "cannonHit_100mm_water",
            ["ShellSplash_1kg"] = "cannonHit_50mm_water",
            ["waterImpactSmall"] = "waterSplashSmall",
            ["bulletDust_small"] = "bulletHit_dirt",
            ["bulletHit_small"] = "bulletHit_armour",
            ["cannonHit_50mm_dusty"] = "cannonHit_50mm_dirt",
            ["railgunHit_dusty"] = "railgunHit_dirt",
            // Materials (the red and yellow smoke trails no longer exist, so the plain one is used)
            ["smokeRibbonScatter_red"] = "smokeRibbonScatter",
            ["smokeRibbonScatter_yellow"] = "smokeRibbonScatter",
            ["Multirole1_canopy_int"] = "Multirole1_glass_int",
            ["engineglow_blue"] = "softGlow",
            // Icons
            ["weaponIcon_radarContainer1"] = "weaponicon_radarJammer",
            // Sounds
            ["bulletImpact1"] = "bulletImpact_armour1",
            ["afterburner"] = "Jet_Common_Afterburner",
            ["radarblip1"] = "radarblip_detected",
        };

        /// <summary>Missile warheads used the shell splashes too; the game's own missiles now use these.</summary>
        private static readonly Dictionary<string, string> RenamedOnWarheads = new Dictionary<string, string>
        {
            ["ShellSplash_1kg"] = "WaterSurfaceExplosion_1kg",
            ["ShellSplash_10kg"] = "WaterSurfaceExplosion_10kg",
        };

        // Unity 6 renamed this type, so the old name no longer resolves.
        private const string OldPhysicsMaterial = "UnityEngine.PhysicMaterial";
        private const string NewPhysicsMaterial = "UnityEngine.PhysicsMaterial, UnityEngine.PhysicsModule";

        private static void Prefix(LoadedBundle ownerBundle, AssetPatch patch)
        {
            AssetRef asset = patch?.GameAsset?.asset;
            if (asset == null || ownerBundle == null || !Bundles.Contains(ownerBundle.bundleName)) return;
            if (!string.IsNullOrEmpty(patch.SourceBundle)) return;

            if (asset.name != null
                && ((IsForWarhead(patch) && RenamedOnWarheads.TryGetValue(asset.name, out string current))
                    || Renamed.TryGetValue(asset.name, out current)))
                asset.name = current;
            if (asset.type != null && asset.type.Split(',')[0].Trim() == OldPhysicsMaterial)
                asset.type = NewPhysicsMaterial;
        }

        private static bool IsForWarhead(AssetPatch patch) =>
            patch.PatchLocations != null && patch.PatchLocations.Count > 0
            && patch.PatchLocations.TrueForAll(l => l.memberPath != null && l.memberPath.StartsWith("warhead.", StringComparison.Ordinal));
    }
}
