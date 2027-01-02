using System.Linq;
using HarmonyLib;

namespace Mantis.Family;

/// <summary>Where the variants can be had. Airfield Limits then has its own say. The air-launched one never stands in a hangar.</summary>
internal static class Hangars
{
    /// <summary>The Medusa, which the game lets fly from carriers and which is wider than the folded MQ-53N; and a bomber that is wider than the RQ-53.</summary>
    private const string Medusa = "EW1", Darkreach = "Darkreach";

    private static readonly AccessTools.FieldRef<Hangar, AircraftDefinition[]> Available = AccessTools.FieldRefAccess<Hangar, AircraftDefinition[]>("availableAircraft");

    internal static void BeforeAddHangar(Hangar hangar)
    {
        AircraftDefinition[] offered = hangar == null ? null : Available(hangar);
        if (offered == null) return;
        bool Offers(string key) => offered.Any(one => one != null && one.jsonKey == key);
        bool sea = Offers(Prototype.Key) || Offers(Medusa) && hangar.GetComponentInParent<Ship>() != null, high = Offers(Darkreach);
        AircraftDefinition[] added = FamilyList.Built.Where(one => (one.jsonKey == FamilyList.Sea && sea || one.jsonKey == FamilyList.High && high) && !Offers(one.jsonKey)).ToArray();
        if (added.Length > 0) Available(hangar) = offered.Concat(added).ToArray();
    }
}
