using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;

namespace CourierFixes;

/// <summary>
/// The Courier's bay already is the game's own cargo bay, 6.1 x 4.1 x 32 m for 200 t. Its mod lays an organizer over it
/// that covers the cargo screen and places the load by hand. This takes those patches off again, so what is left is the
/// game's own loading, packing, dropping and unloading.
/// </summary>
internal static class Cargo
{
    private const string Runtime = "Japensou.NuclearOption.Superheavy.SuperheavySpatialCargoRuntime";
    private const string Manifest = "Japensou.NuclearOption.Superheavy.CourierManifest";

    /// <summary>The widest load that clears the sides of the ramp, by the mod's own rule. The bay itself is wider.</summary>
    internal const float RampWidth = 5f;

    /// <summary>Returns what went wrong, or null. Without the Courier there is nothing to do.</summary>
    internal static string Install(Harmony harmony)
    {
        if (AccessTools.TypeByName(Runtime) == null) return null;
        var missing = new List<string>();
        // The organizer over the cargo screen.
        TakeOff(typeof(CargoManagerUI), "Initialize", Runtime + "+DeliveryPanel", 1);
        // Saved deck plans. Every other patch of the organizer only acts on a bay that has one.
        TakeOff(typeof(UnitCargo), nameof(UnitCargo.SpawnFromLoadout), Manifest + "+Restore", 2);

        MethodInfo fits = AccessTools.DeclaredMethod(typeof(CargoManagerUI), nameof(CargoManagerUI.AllowedAndFits));
        if (fits == null) missing.Add("the game's fit test");
        else harmony.Patch(fits, postfix: new HarmonyMethod(typeof(Cargo), nameof(AfterFits)));
        return missing.Count == 0 ? null : "not found: " + string.Join(", ", missing);

        void TakeOff(Type type, string method, string owner, int expected)
        {
            MethodInfo target = AccessTools.DeclaredMethod(type, method);
            int removed = 0;
            foreach (MethodInfo patch in target == null ? new List<MethodInfo>() : Patches(target).Where(patch => patch.DeclaringType?.FullName == owner).ToList())
            {
                harmony.Unpatch(target, patch);
                removed++;
            }
            if (removed != expected) missing.Add($"{owner.Substring(owner.LastIndexOf('.') + 1)} on {type.Name}.{method}");
        }
    }

    private static IEnumerable<MethodInfo> Patches(MethodBase target)
    {
        Patches info = Harmony.GetPatchInfo(target);
        return info == null
            ? Enumerable.Empty<MethodInfo>()
            : info.Prefixes.Concat(info.Postfixes).Concat(info.Finalizers).Concat(info.Transpilers).Select(patch => patch.PatchMethod);
    }

    /// <summary>The cargo list and the loadout check both ask this, knowing only the bay's size.</summary>
    private static void AfterFits(CargoLimits cargo, UnitDefinition item, ref bool __result)
    {
        if (__result && item.width > RampWidth && IsCourierBay(cargo.dimensions.x, cargo.dimensions.z)) __result = false;
    }

    internal static bool IsCourierBay(float width, float length) => Math.Abs(width - 6.1f) < 0.02f && Math.Abs(length - 31.98f) < 0.02f;
}
