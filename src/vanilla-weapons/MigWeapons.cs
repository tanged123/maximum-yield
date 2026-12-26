using System.Reflection;
using HarmonyLib;

namespace VanillaWeapons;

/// <summary>
/// The MiG-29 and the MiG-29SMT come with the same code of their own for weapons, each in its own plugin and namespace.
/// Their missiles themselves use the game's seekers. The gauges and screens in the cockpit are not touched.
/// </summary>
internal static class MigWeapons
{
    /// <summary>
    /// Stops the classes that draw over the screen before they work anything out. They draw nothing then, and the helmet
    /// sight's key no longer picks targets.
    /// </summary>
    internal static void UseGameSights(Harmony harmony, Assembly mod)
    {
        string space = Space(mod);
        MethodInfo aim = ModPatches.MethodIn(mod, space + "AimCues", "LateUpdate"), helmet = ModPatches.MethodIn(mod, space + "HelmetSight", "Update"),
            semiActive = ModPatches.MethodIn(mod, space + "R27RCue", "Update"), beam = ModPatches.MethodIn(mod, space + "Threats", "Run"),
            // Only the SMT carries the R-77.
            active = mod.GetType(space + "R77Cue") == null ? null : ModPatches.MethodIn(mod, space + "R77Cue", "Update");
        var skip = new HarmonyMethod(typeof(MigWeapons), nameof(Skip));
        foreach (MethodInfo update in new[] { aim, helmet, semiActive, active })
            if (update != null) harmony.Patch(update, prefix: skip);
        harmony.Patch(beam, prefix: new HarmonyMethod(typeof(MigWeapons), nameof(NoBeamCheck)));
    }

    /// <summary>
    /// The mod fires eight pairs of chaff per press and replaces the game's sums for what chaff does to a missile, for
    /// missiles that chase a MiG. It also keeps an R-27R flying that was fired at nothing.
    /// </summary>
    internal static void UseGameChaff(Harmony harmony, Assembly mod)
    {
        string space = Space(mod);
        ModPatches.Remove(harmony, mod,
            (AccessTools.DeclaredMethod(typeof(ChaffEjector), "Fire"), space + "ChaffProgrammePatch"),
            (AccessTools.DeclaredMethod(typeof(SARHSeeker), "SARHSeeker_OnChaff"), space + "ChaffSarhPatch"),
            (AccessTools.DeclaredMethod(typeof(ARHSeeker), "ARHSeeker_OnChaff"), space + "ChaffArhPatch"),
            (AccessTools.DeclaredMethod(typeof(ARHSeeker), "DatalinkMode"), space + "ChaffDatalinkPatch"),
            (AccessTools.DeclaredMethod(typeof(ARHSeeker), "TerminalMode"), space + "ChaffTerminalPatch"),
            (AccessTools.DeclaredMethod(typeof(SARHSeeker), "Seek"), space + "R27RNoTarget"));
    }

    private static string Space(Assembly mod) => mod.GetName().Name + ".";

    private static bool Skip() => false;

    /// <summary>
    /// Threats also plays the cockpit's radar warning tones, so only its second half has to go. That half waits for this time.
    /// </summary>
    private static void NoBeamCheck(ref float ___nextCheck) => ___nextCheck = float.PositiveInfinity;
}
