using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;

namespace RapidDragon
{
    /// <summary>Which planes find pallets in their cargo list.</summary>
    internal static class Carriers
    {
        /// <summary>
        /// Cargo planes with a hold that is high and wide enough and a ramp to drop from. Helicopters and tiltrotors stay out: they fly too
        /// low and too slowly for a drop that needs 1,500 m, and cost less than two boxes. The KC-75 and AC-75 have no hold.
        /// </summary>
        internal static readonly HashSet<string> Planes = new HashSet<string> { "CargoJet1", "Aryx_CargoPlane1", "jp_superheavy_ground_test", "C31F_Transport" };

        private static UnitDefinition plane;

        /// <summary>Whether this plane may load the pallet. Modpack Balance adds its rules on nations and strength here.</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static bool Allows(AircraftDefinition plane, WeaponMount pallet) => Planes.Contains(plane.jsonKey);

        internal static void Patch(Harmony harmony)
        {
            harmony.Patch(AccessTools.Method(typeof(CargoManagerUI), "FilterList"), prefix: new HarmonyMethod(typeof(Carriers), nameof(BeforeList)));
            harmony.Patch(AccessTools.Method(typeof(CargoManagerUI), "GetUnitsThatFit"), postfix: new HarmonyMethod(typeof(Carriers), nameof(AfterFits)));
            harmony.Patch(AccessTools.Method(AccessTools.TypeByName("NuclearOption.MissionEditorScripts.InventoryInspector"), "CreatePossibleSupplyList"),
                postfix: new HarmonyMethod(typeof(Carriers), nameof(AfterSupplies)));
        }

        /// <summary>The C-31F hides all cargo that isn't on a list of its own, so the pallets are put on it.</summary>
        internal static void AddToC31()
        {
            if (AccessTools.TypeByName("C31Mod.Cargo")?.GetField("Catalogue", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(null) is ICollection<string> list)
                foreach (string key in Pallets.Keys.Where(key => !list.Contains(key))) list.Add(key);
        }

        /// <summary>The game's list goes by the size of the hold alone, so remember whose hold it is.</summary>
        internal static void BeforeList(UnitCargo ___unitCargo) => plane = ___unitCargo != null ? ___unitCargo.GetAircraft()?.definition : null;

        internal static void AfterFits(List<UnitDefinition> outList) => outList.RemoveAll(unit => Pallets.TryGet(unit, out Pallet pallet) && !(plane is AircraftDefinition known && Allows(known, pallet.Rack)));

        /// <summary>The mission editor stocks ships and depots with units that drive out. A pallet can't.</summary>
        internal static void AfterSupplies(List<UnitDefinition> __result) => __result.RemoveAll(unit => Pallets.TryGet(unit, out _));
    }
}
