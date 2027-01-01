using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace DroneOrders;

/// <summary>
/// The FQ-20A flies on a data link, which its mod lets jammers cut. Without it the drone does what it was told last, and an
/// order in between is lost.
/// </summary>
internal static class Jammed
{
    private static System.Type link;
    private static FieldInfo cut, number;

    internal static void Install(Harmony harmony)
    {
        number = Mothership.Field("Drone", "Number");
        link = AccessTools.TypeByName("JpT.NuclearOption.VortexConventional.Fq20Jamming");
        if (link == null) return;
        cut = AccessTools.DeclaredField(link, "interrupted") ?? throw new System.MissingFieldException("Fq20Jamming", "interrupted");
        harmony.Patch(Mothership.Method("Flight", "Do"), prefix: new HarmonyMethod(typeof(Jammed), nameof(BeforeDo)) { priority = Priority.First });
    }

    /// <summary>Whether this drone can't hear anybody just now.</summary>
    internal static bool Cuts(Aircraft drone) =>
        cut != null && drone != null && drone.GetComponent(link) is Component its && its != null && (bool)cut.GetValue(its);

    private static bool BeforeDo(Component __instance, object d)
    {
        Aircraft drone = Fleet.Craft(d);
        if (!Cuts(drone)) return true;
        if (Fleet.Mother(__instance) is Aircraft leader && leader != null && leader.Player != null) Fleet.Report(__instance, $"Hammerhead {number.GetValue(d)}: link jammed, order not received");
        return false;
    }
}
