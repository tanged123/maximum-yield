using System;
using HarmonyLib;

namespace RapidDragon
{
    internal static class Hooks
    {
        private static bool failed;

        internal static void Patch(Harmony harmony)
        {
            harmony.Patch(DropSystem.Registered, postfix: new HarmonyMethod(typeof(Hooks), nameof(AfterRegister)));
            harmony.Patch(DropSystem.Named, postfix: new HarmonyMethod(typeof(Hooks), nameof(AfterNames)));
            harmony.Patch(AccessTools.Method(typeof(WeaponMount), nameof(WeaponMount.Initialize)), postfix: new HarmonyMethod(typeof(Hooks), nameof(AfterInitialize)));
        }

        /// <summary>The pack registers in two steps, after every scene. Ours come behind the second, so that the order is the same for all players.</summary>
        internal static void AfterRegister(Encyclopedia enc, bool coldOnly)
        {
            if (coldOnly) Try(() => Racks.Register(enc));
        }

        internal static void AfterNames(Encyclopedia enc, bool legacyOnly)
        {
            if (!legacyOnly) Try(() => Racks.Name(enc));
        }

        /// <summary>The game takes a rack's price, mass and name from its missile, as if a pallet were a single one.</summary>
        internal static void AfterInitialize(WeaponMount __instance) => Racks.SetNumbers(__instance);

        /// <summary>A fault here must not stop the weapon pack's own work, which the hooks follow.</summary>
        private static void Try(Action step)
        {
            if (failed) return;
            try
            {
                step();
            }
            catch (Exception e)
            {
                failed = true;
                Plugin.Log?.LogError("Rapid Dragon stopped: " + e);
            }
        }
    }
}
