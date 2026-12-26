using System.Reflection;
using HarmonyLib;

namespace VanillaWeapons;

/// <summary>
/// The Su-35S comes with rules of its own for two things. Its R-27ER turns towards whoever jams it and keeps its lock through
/// jamming, which no other semi-active missile in the game does. Its flares confuse heat-seeking missiles more than any other
/// aircraft's. Its cockpit screens, voice and warning tones are not touched.
/// </summary>
internal static class FlankerWeapons
{
    private const string PatchClass = "Su35SMod.Su35SPlugin";

    internal static void UseGameJamming(Harmony harmony, Assembly mod) =>
        ModPatches.RemoveFrom(harmony, mod, PatchClass,
            (AccessTools.DeclaredMethod(typeof(SARHSeeker), "SARHSeeker_OnJam"), "OnR27ErSarhJamPostfix"),
            (AccessTools.DeclaredMethod(typeof(SARHSeeker), "GetTrackingStrength"), "OnR27ErGetTrackStrengthPostfix"));

    internal static void UseGameFlares(Harmony harmony, Assembly mod) =>
        ModPatches.RemoveFrom(harmony, mod, PatchClass,
            (AccessTools.DeclaredMethod(typeof(IRFlare), "LaunchFlare"), "OnSu35IrFlareLaunchPostfix"),
            (AccessTools.DeclaredMethod(typeof(IRSeeker), "IRSeeker_OnTargetFlare"), "OnSu35IrSeekerFlarePrefix"));
}
