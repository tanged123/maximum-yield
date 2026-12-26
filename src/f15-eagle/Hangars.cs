using System.Collections.Generic;
using System.Linq;
using HarmonyLib;

namespace F15Eagle
{
    /// <summary>Offers both aircraft wherever the F-15EX is offered.</summary>
    internal static class Hangars
    {
        private static readonly AccessTools.FieldRef<Hangar, AircraftDefinition[]> Available =
            AccessTools.FieldRefAccess<Hangar, AircraftDefinition[]>("availableAircraft");

        private static readonly List<AircraftDefinition> Ours = new List<AircraftDefinition>();

        internal static void Add(AircraftDefinition aircraft) => Ours.Add(aircraft);

        /// <summary>Runs after the F-15EX has added or removed itself here.</summary>
        internal static void BeforeAddHangar(Hangar hangar)
        {
            if (Ours.Count == 0 || hangar == null) return;
            AircraftDefinition[] offered = Available(hangar);
            if (offered != null) Available(hangar) = With(offered);
        }

        private static AircraftDefinition[] With(AircraftDefinition[] offered)
        {
            bool wanted = offered.Any(aircraft => aircraft != null && aircraft.jsonKey == Eagle.ExKey);
            if (Ours.All(aircraft => offered.Contains(aircraft) == wanted)) return offered;
            return offered.Except(Ours).Concat(wanted ? Ours : Enumerable.Empty<AircraftDefinition>()).ToArray();
        }
    }
}
