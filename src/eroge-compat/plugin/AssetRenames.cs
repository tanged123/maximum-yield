using System;
using System.Collections.Generic;
using Blueprinter;
using HarmonyLib;

namespace ErogeCompat
{
    /// <summary>Redirects game assets that 0.35 renamed, for the J-36's model file only.</summary>
    [HarmonyPatch(typeof(PatchRunner), "ResolvePatchSource")]
    internal static class AssetRenames
    {
        private const string ModName = "J-36 Yulong";

        private static readonly Dictionary<string, string> Renamed = new Dictionary<string, string>
        {
            ["afterburner"] = "Jet_Common_Afterburner",
            ["compass_turbine"] = "Jet_Common_Turbine",
        };

        // Unity 6 renamed this type, so the old name no longer resolves.
        private const string OldPhysicsMaterial = "UnityEngine.PhysicMaterial";
        private const string NewPhysicsMaterial = "UnityEngine.PhysicsMaterial, UnityEngine.PhysicsModule";

        private static void Prefix(LoadedBundle ownerBundle, AssetPatch patch)
        {
            AssetRef asset = patch?.GameAsset?.asset;
            if (asset == null || ownerBundle?.Manifest?.modName != ModName) return;

            if (asset.name != null && Renamed.TryGetValue(asset.name, out string current))
                asset.name = asset.locator = current;
            if (asset.type != null && asset.type.Split(',')[0].Trim() == OldPhysicsMaterial)
                asset.type = NewPhysicsMaterial;
        }
    }
}
