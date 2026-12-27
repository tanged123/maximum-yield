using System;
using System.Runtime.CompilerServices;
using HarmonyLib;
using NuclearOption.Networking;

namespace ModpackBalance
{
    /// <summary>
    /// Keeps players out of units that only the computer should control. The Submarine Pack builds its boats as aircraft and
    /// offers them in every hangar near deep water. Its own boats, NOWT's submarine hunts and boats placed in a mission do not
    /// come out of a hangar, so they still appear.
    /// </summary>
    internal static class AiOnly
    {
        /// <summary>The last list of each hangar, and that list without the boats. The game asks for it many times a second.</summary>
        private static readonly ConditionalWeakTable<AircraftDefinition[], AircraftDefinition[]> filtered =
            new ConditionalWeakTable<AircraftDefinition[], AircraftDefinition[]>();

        private static bool listingForPlayer;

        internal static void Install(Harmony harmony)
        {
            // The pack puts its boats back into the hangars' lists, so the answers are filtered, after everyone else.
            harmony.Patch(AccessTools.DeclaredMethod(typeof(Hangar), nameof(Hangar.GetAvailableAircraft)),
                postfix: new HarmonyMethod(typeof(AiOnly), nameof(AfterGetAvailableAircraft)) { priority = Priority.Last });
            harmony.Patch(AccessTools.DeclaredMethod(typeof(Hangar), nameof(Hangar.CanSpawnAircraft)),
                postfix: new HarmonyMethod(typeof(AiOnly), nameof(AfterCanSpawnAircraft)) { priority = Priority.Last });

            // The hangar's list of aircraft to buy.
            harmony.Patch(AccessTools.DeclaredMethod(typeof(AircraftInventoryMenu), nameof(AircraftInventoryMenu.Initialize)),
                prefix: new HarmonyMethod(typeof(AiOnly), nameof(BeforeList)), finalizer: new HarmonyMethod(typeof(AiOnly), nameof(AfterList)));
            harmony.Patch(AccessTools.DeclaredMethod(typeof(UnitDefinition), nameof(UnitDefinition.NotAllowed)),
                postfix: new HarmonyMethod(typeof(AiOnly), nameof(AfterNotAllowed)));

            // The host refuses too, whatever a player's own game offers.
            harmony.Patch(AccessTools.DeclaredMethod(typeof(FactionHQ), nameof(FactionHQ.RequestReservedAirframe)),
                prefix: new HarmonyMethod(typeof(AiOnly), nameof(BeforeRequest)));
            harmony.Patch(AccessTools.DeclaredMethod(typeof(Player), Purchase),
                prefix: new HarmonyMethod(typeof(AiOnly), nameof(BeforePurchase)));
        }

        /// <summary>The body of Player.CmdPurchaseAirframe on the host. The network library makes up the number.</summary>
        internal static string Purchase =>
            AccessTools.GetMethodNames(typeof(Player)).Find(name => name.StartsWith("UserCode_CmdPurchaseAirframe", StringComparison.Ordinal));

        internal static bool Is(UnitDefinition unit)
        {
            return unit is AircraftDefinition && unit.jsonKey != null && UnitTables.AiOnly.ContainsKey(unit.jsonKey);
        }

        private static void AfterGetAvailableAircraft(ref AircraftDefinition[] __result)
        {
            if (__result != null) __result = filtered.GetValue(__result, Without);
        }

        private static AircraftDefinition[] Without(AircraftDefinition[] list)
        {
            return Array.Exists(list, Is) ? Array.FindAll(list, aircraft => !Is(aircraft)) : list;
        }

        private static void AfterCanSpawnAircraft(AircraftDefinition definition, ref bool __result)
        {
            if (__result && Is(definition)) __result = false;
        }

        private static void BeforeList()
        {
            listingForPlayer = true;
        }

        private static void AfterList()
        {
            listingForPlayer = false;
        }

        /// <summary>Only for the hangar's list: the encyclopedia, the mission editor and the test range ask this too.</summary>
        private static void AfterNotAllowed(UnitDefinition __instance, ref bool __result)
        {
            if (listingForPlayer && Is(__instance)) __result = true;
        }

        private static bool BeforeRequest(AircraftDefinition aircraftDefinition)
        {
            return !Is(aircraftDefinition);
        }

        private static bool BeforePurchase(AircraftDefinition aircraftDef)
        {
            return !Is(aircraftDef);
        }
    }
}
