using System;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace HuntsmanFixes;

/// <summary>
/// The FR-80's TOW countermeasure only ever deploys: the mod cuts the line on Shift + its own deploy key and nowhere
/// else. With this, pressing the game's countermeasures key again while the decoy is out cuts it, exactly as
/// Shift + that key does (automatic deployment then waits until the missiles are gone).
/// </summary>
internal static class TowCut
{
    // Under half a second of payout. A press this early was meant to deploy, but the automatic deployment got there
    // first, or it is a bounce. Cutting then would throw a decoy away.
    private const float MinPaidOutM = 20f;

    private static PropertyInfo towed, pilotCut;
    private static FieldInfo paidOut, aircraft;
    private static MethodInfo cut;

    /// <summary>Finds what the cut needs in the mod; throws if a version renamed it, so the patch is left out.</summary>
    internal static void Prepare()
    {
        Type driver = AccessTools.TypeByName("NukeOps.NX.EchoDecoyDriver") ?? throw new MissingMemberException("EchoDecoyDriver");
        towed = AccessTools.Property(driver, "IsTowed");
        pilotCut = AccessTools.Property(driver, "PilotCut");
        paidOut = AccessTools.Field(driver, "cableLenM");
        aircraft = AccessTools.Field(driver, "Aircraft");
        cut = AccessTools.Method(driver, "Cut", new[] { typeof(string) });
        if (towed == null || pilotCut?.GetSetMethod(true) == null || paidOut == null || aircraft == null || cut == null)
            throw new MissingMemberException("EchoDecoyDriver's tow members");
    }

    /// <summary>
    /// Before EchoStation.Fire, which runs every physics step while the key is held; the mod's own "pressed" flag
    /// clears on release, so one press does one thing.
    /// </summary>
    internal static bool BeforeFire(MonoBehaviour ___driver, ref bool ___pressed)
    {
        if (___pressed || ___driver == null || !Plugin.PressAgainCuts.Value)
            return true;
        // Only the player's own aircraft: for a joined player the host sees key pulses that are not presses.
        if (!(bool)towed.GetValue(___driver) || !GameManager.IsLocalAircraft((Aircraft)aircraft.GetValue(___driver)))
            return true;

        ___pressed = true;
        if ((float)paidOut.GetValue(___driver) >= MinPaidOutM)
        {
            pilotCut.SetValue(___driver, true);
            cut.Invoke(___driver, new object[] { "pilot" });
        }
        return false;
    }
}
