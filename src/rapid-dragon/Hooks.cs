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
            harmony.Patch(AccessTools.Method(typeof(Encyclopedia), nameof(Encyclopedia.SortByValue)), postfix: new HarmonyMethod(typeof(Pallets), nameof(Pallets.SetPrices)));
            Carriers.Patch(harmony);
            Costs.Patch(harmony);
            Drop.Patch(harmony);
            Sight.Patch(harmony, AccessTools.TypeByName("CargoReticleMod.CargoReticle"));
        }

        /// <summary>The pack registers in two steps, after every scene. Ours come behind the second, when all its pallets are there.</summary>
        internal static void AfterRegister(Encyclopedia enc, bool coldOnly)
        {
            if (!coldOnly) return;
            Try(() =>
            {
                Pallets.Register(enc);
                Carriers.AddToC31();
            });
        }

        internal static void AfterNames(Encyclopedia enc, bool legacyOnly)
        {
            if (!legacyOnly) Try(() => Pallets.Name(enc));
        }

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
