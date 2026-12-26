using System;
using System.Linq;
using System.Reflection;
using HarmonyLib;

namespace VanillaMarkers;

/// <summary>
/// The cockpit screen that shows which pylons still have ammunition. A modded aircraft often keeps the cockpit of the game's
/// aircraft that it was made from, but has more pylons than that one's screen. The game then stops with an error
/// while it sets the screen up, and the screen never changes again. Here the screen gets an empty entry for each pylon that
/// it has no picture for, so the others work.
/// </summary>
internal static class WeaponScreen
{
    private static readonly FieldInfo entries = AccessTools.Field(typeof(PylonIndicator), "pylonElementSets");

    internal static void Install(Harmony harmony, HarmonyMethod before) =>
        harmony.Patch(AccessTools.DeclaredMethod(typeof(PylonIndicator), nameof(PylonIndicator.Start)), prefix: before);

    /// <summary>Returns how many entries were added.</summary>
    internal static int Fit(PylonIndicator screen, WeaponManager weapons)
    {
        if (!(entries.GetValue(screen) is Array old) || weapons == null) return 0;
        // The game looks an entry up by the pylon's number. A pylon can be armed on the ground later, so the empty ones count too.
        int pylons = 1 + (weapons.hardpointSets ?? Array.Empty<HardpointSet>()).Where(set => set?.hardpoints != null).SelectMany(set => set.hardpoints)
            .Where(pylon => pylon != null).Select(pylon => pylon.HardpointIndex).Concat(weapons.HardpointsIndexes.Keys).DefaultIfEmpty(-1).Max();
        if (pylons <= old.Length) return 0;

        Type entry = old.GetType().GetElementType();
        Array all = Array.CreateInstance(entry, pylons);
        Array.Copy(old, all, old.Length);
        for (int i = old.Length; i < pylons; i++) all.SetValue(Empty(entry), i);
        entries.SetValue(screen, all);
        return pylons - old.Length;
    }

    private static object Empty(Type entry)
    {
        object made = Activator.CreateInstance(entry, nonPublic: true);
        foreach (string name in new[] { "pylonImages", "pylonTexts" })
        {
            FieldInfo list = AccessTools.Field(entry, name);
            list.SetValue(made, Array.CreateInstance(list.FieldType.GetElementType(), 0));
        }
        return made;
    }
}
