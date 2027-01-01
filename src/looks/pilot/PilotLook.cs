using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;

namespace Looks.Pilot;

/// <summary>
/// The body that Client Effects &amp; Weather shows to whoever looks out of a cockpit. It always sits as in the game's own aircraft and
/// takes hold only of controls that are on the game's lists. Many mods sit their pilot elsewhere or move their own stick, and there the
/// hands hung in the air. Here the body moves to the eye, the hands find the mod's own controls, and a hand without any rests on its thigh.
/// </summary>
internal sealed class PilotLook : Look
{
    private const string Runtime = "BoscaliSummer.Modules.Immersion.Runtime.CockpitPilot", Visuals = "BoscaliSummer.Modules.Immersion.Visuals.CockpitPilotRig";

    private static PilotLook look;

    private readonly Part part;
    private Harmony harmony;
    private Body body;

    internal PilotLook() => part = new Part(this, "body");

    internal override string Name => "First-person pilot";

    internal override string Folder => "pilot";

    internal override IReadOnlyList<Switch> Switches { get; } = new[]
    {
        new Switch(Switch.Fixes, "First-person pilot", "Seats the pilot's body from Client Effects & Weather below the eye, with the hands on the controls."),
    };

    internal override void Start(Harmony harmony, Assembly mod) => this.harmony = harmony;

    /// <summary>That mod unpacks this part of itself while it starts, so it isn't there earlier.</summary>
    internal override void ModsPainted()
    {
        Type pilot = AccessTools.TypeByName(Runtime), rig = AccessTools.TypeByName(Visuals);
        if (pilot == null || rig == null)
        {
            Say("has nothing to do, no mod draws one");
            return;
        }
        body = new Body(pilot, rig, Say);
        look = this;
        try
        {
            harmony.Patch(Find.Method(pilot, "Bind"), postfix: Find.Own(typeof(PilotLook), nameof(AfterBind)));
            harmony.Patch(Find.Method(pilot, "BindControls"), postfix: Find.Own(typeof(PilotLook), nameof(AfterControls)));
            harmony.Patch(Find.Method(pilot, "ThrottleOnRight"), postfix: Find.Own(typeof(PilotLook), nameof(AfterSide)));
            harmony.Patch(Find.Method(rig, "Pose"), postfix: Find.Own(typeof(PilotLook), nameof(AfterPose)));
        }
        catch
        {
            harmony.UnpatchSelf();
            throw;
        }
        Say("sits below the eye, hands on the controls");
    }

    private static void AfterBind(object __instance, bool __result)
    {
        if (__result) look.part.Do(() => look.body.Sit(__instance));
    }

    private static void AfterControls(object __instance) => look.part.Do(() => look.body.TakeControls(__instance));

    private static void AfterSide(object __instance, Array throttles, ref bool __result)
    {
        bool right = __result;
        look.part.Do(() => right = look.body.ThrottleOnRight(__instance, throttles, right));
        __result = right;
    }

    private static void AfterPose(object __instance, bool motion)
    {
        if (motion) look.part.Do(() => look.body.RestIdleHands(__instance));
    }
}
