using HarmonyLib;

namespace ModpackBalance
{
    /// <summary>
    /// Two faults of the KF-21's mod. It writes its own radar signature back each time a KF-21 appears or is picked in the
    /// hangar. And like the J-16's mod it switches the light of every burnt-out flare in the game back on.
    /// </summary>
    internal static class Boramae
    {
        internal const string Key = "KF21_Boramae";

        private const string Mod = "KF21_Compat035";

        private static Settings settings;

        internal static void Patch(Harmony harmony, Settings chosen)
        {
            settings = chosen;
            OtherMods.Try(harmony, "KF-21 flare lights", Mod, "Patches", "OnIRFlareUpdate", prefix: AccessTools.Method(typeof(Flankers), nameof(Flankers.Skip)));
            OtherMods.Try(harmony, "KF-21 radar signature", Mod, "KF21Compat035Plugin", "EnsurePatched", postfix: AccessTools.Method(typeof(Boramae), nameof(AfterSetup)));
        }

        /// <summary>Its mod has just asked for the list too, so this never loads it early.</summary>
        private static void AfterSetup()
        {
            if (Encyclopedia.i != null) KeepSignature(Encyclopedia.i);
        }

        internal static void KeepSignature(Encyclopedia book)
        {
            AircraftDefinition jet = book.aircraft == null ? null : Flankers.Find(book, Key);
            if (jet != null && settings.RadarCrossSection.TryGetValue(Key, out float ours)) jet.radarSize = ours;
        }
    }
}
