using System;
using System.Reflection;
using BepInEx.Bootstrap;
using HarmonyLib;

namespace LegacyModCompat
{
    /// <summary>
    /// Keeps the Cold War Naval Pack's ships on the hull they were made for, the game's Dynamo class destroyer.
    ///
    /// The pack builds its ships on the destroyer or frigate whose length comes closest, and takes any ship without a
    /// Workshop tag for one of the game's. Baanish Industries 0.2.0 adds the Atlas Class Arsenal Ship, a 247 m copy of the
    /// Dynamo, so the 251 m Orlan was built on that: with its magazines, which can blow up, and its missing armour and radar.
    /// </summary>
    internal static class OrlanHull
    {
        internal const string Pack = "no.cwnp.naval", Dynamo = "Destroyer1";

        internal static void Install(Harmony harmony)
        {
            if (!Chainloader.PluginInfos.TryGetValue(Pack, out BepInEx.PluginInfo pack)) return;
            Install(harmony, pack.Instance.GetType().Assembly);
        }

        internal static void Install(Harmony harmony, Assembly pack)
        {
            MethodInfo choice = AccessTools.Method(pack.GetType("ColdWarNaval.Catalog"), "StockShip", new[] { typeof(Encyclopedia), typeof(float) });
            if (choice == null || choice.ReturnType != typeof(ShipDefinition)) throw new MissingMethodException("This Cold War Naval Pack chooses its hulls in another way");
            harmony.Patch(choice, postfix: new HarmonyMethod(typeof(OrlanHull), nameof(Choose)));
        }

        private static void Choose(Encyclopedia __0, ref ShipDefinition __result)
        {
            if (__result == null || __result.jsonKey == Dynamo) return;
            ShipDefinition dynamo = __0.ships.Find(ship => ship != null && ship.jsonKey == Dynamo && ship.unitPrefab != null);
            if (dynamo == null) return;
            Plugin.Log?.LogInfo($"A Cold War Naval Pack ship keeps the game's hull instead of {__result.jsonKey}'s");
            __result = dynamo;
        }
    }
}
