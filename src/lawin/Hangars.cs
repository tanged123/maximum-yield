using System.Linq;
using HarmonyLib;

namespace Lawin;

/// <summary>Offers the Lawin wherever the T/A-30 Compass is offered. Airfield Limits then has its own say.</summary>
internal static class Hangars
{
    private static readonly AccessTools.FieldRef<Hangar, AircraftDefinition[]> Available =
        AccessTools.FieldRefAccess<Hangar, AircraftDefinition[]>("availableAircraft");

    internal static void BeforeAddHangar(Hangar hangar)
    {
        AircraftDefinition ours = Plugin.Built;
        if (ours == null || hangar == null) return;
        AircraftDefinition[] offered = Available(hangar);
        if (offered == null || offered.Contains(ours) || !offered.Any(aircraft => aircraft != null && aircraft.jsonKey == Striker.CompassKey)) return;
        Available(hangar) = offered.Append(ours).ToArray();
    }
}
