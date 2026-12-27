using System.Linq;
using HarmonyLib;

namespace Sparrowhawk;

/// <summary>Offers the Sparrowhawk wherever the VT-7 is offered. Airfield Limits then has its own say.</summary>
internal static class Hangars
{
    private static readonly AccessTools.FieldRef<Hangar, AircraftDefinition[]> Available =
        AccessTools.FieldRefAccess<Hangar, AircraftDefinition[]>("availableAircraft");

    internal static void BeforeAddHangar(Hangar hangar)
    {
        AircraftDefinition ours = Plugin.Built;
        if (ours == null || hangar == null) return;
        AircraftDefinition[] offered = Available(hangar);
        if (offered == null || offered.Contains(ours) || !offered.Any(aircraft => aircraft != null && aircraft.jsonKey == Tiltrotor.VagrantKey)) return;
        Available(hangar) = offered.Append(ours).ToArray();
    }
}
