using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using HarmonyLib;

namespace CarrierFixes;

/// <summary>
/// Aryx's AI pilots leave their jet on the deck at the first damage of any kind to the cockpit, and at the first lost part,
/// however small. Now only damage and losses that matter for flying count. Broken landing gear always does. When a pilot
/// does leave, the log says why.
/// </summary>
internal static class CatapultPilot
{
    /// <summary>What a bump on deck leaves of the cockpit's 100 hit points, at least.</summary>
    private const float SoundCockpit = 50f;

    /// <summary>Above this, damage of any kind is a scratch, such as from a shell that fell far away.</summary>
    private const float ScratchedCockpit = 90f;

    /// <summary>How much of an aircraft's weight, and of its wing area, may be missing.</summary>
    private const float SmallLoss = 0.03f;

    private const float FullCockpit = 100f;

    private sealed class Story
    {
        internal bool GivenUp;
        internal string LastDamage = "";
        internal float LostShare;
        internal bool LossMatters;
    }

    private static readonly ConditionalWeakTable<Aircraft, Story> stories = new ConditionalWeakTable<Aircraft, Story>();

    internal static bool IsLaunching(Aircraft aircraft) =>
        aircraft.pilots?.Length > 0 && aircraft.pilots[0]?.currentState?.GetType().Name.StartsWith("AryxAIPilotCatapult") == true;

    /// <summary>For both pilot states: on the way to the catapult, and on it.</summary>
    internal static bool BeforeDamage(UnitPart.OnApplyDamage __0, Aircraft ___aircraft)
    {
        bool carriesOn = Plugin.CalmCatapultPilots.Value && IsLight(__0);
        Story story = stories.GetOrCreateValue(___aircraft);
        bool isFirst = story.LastDamage == "";
        story.LastDamage = $"impact {__0.impactDamage:0.#}, pierce {__0.pierceDamage:0.#}, blast {__0.blastDamage:0.#}, fire {__0.fireDamage:0.#}";
        if (isFirst || !carriesOn)
            Plugin.Log.LogInfo($"{Describe(___aircraft)} was damaged before its launch and {(carriesOn ? "carries on" : "is given up")}: "
                + $"{story.LastDamage}, cockpit at {__0.hitPoints:0}");
        return !carriesOn;
    }

    internal static bool IsLight(UnitPart.OnApplyDamage damage)
    {
        if (damage.detached) return false;
        bool isBump = damage.pierceDamage <= 0f && damage.blastDamage <= 0f && damage.fireDamage <= 0f;
        return damage.hitPoints >= (isBump ? SoundCockpit : ScratchedCockpit);
    }

    /// <summary>
    /// Both states also ask every step whether the cockpit has its full hit points and whether any part is off.
    /// Those questions go through this class instead.
    /// </summary>
    internal static IEnumerable<CodeInstruction> AskOnlyWhatMatters(IEnumerable<CodeInstruction> instructions, MethodBase __originalMethod)
    {
        List<CodeInstruction> code = instructions.ToList();
        FieldInfo hitPoints = AccessTools.Field(typeof(UnitPart), nameof(UnitPart.hitPoints));
        MethodInfo detachedRatio = AccessTools.Method(typeof(PartDamageTracker), nameof(PartDamageTracker.GetDetachedRatio));
        int found = 0;
        for (int i = 0; i < code.Count; i++)
        {
            if (code[i].Calls(detachedRatio))
            {
                code[i].opcode = OpCodes.Call;
                code[i].operand = AccessTools.Method(typeof(CatapultPilot), nameof(LostShare));
                found++;
            }
            else if (i > 0 && code[i].LoadsConstant(FullCockpit) && code[i - 1].LoadsField(hitPoints))
            {
                code[i].opcode = OpCodes.Call;
                code[i].operand = AccessTools.Method(typeof(CatapultPilot), nameof(NeededCockpit));
            }
        }
        if (found == 0)
            Plugin.Log.LogWarning($"Aryx pilots: {__originalMethod.DeclaringType?.Name} no longer looks at lost parts the way it did; it is left as it is.");
        return code;
    }

    internal static float NeededCockpit() => Plugin.CalmCatapultPilots.Value ? SoundCockpit : FullCockpit;

    /// <summary>The share of parts that are off, or 0 if they don't matter.</summary>
    internal static float LostShare(PartDamageTracker tracker)
    {
        float share = tracker.GetDetachedRatio();
        if (share <= 0f || !Plugin.CalmCatapultPilots.Value) return share;
        Aircraft aircraft = trackedAircraft(tracker);
        Story story = stories.GetOrCreateValue(aircraft);
        if (story.LostShare != share)
        {
            story.LostShare = share;
            story.LossMatters = Matters(aircraft.GetAllParts());
            Plugin.Log.LogInfo($"{Describe(aircraft)} lost {LostParts(aircraft)} before its launch and {(story.LossMatters ? "is given up" : "carries on")}");
        }
        return story.LossMatters ? share : 0f;
    }

    private static readonly AccessTools.FieldRef<PartDamageTracker, Aircraft> trackedAircraft =
        AccessTools.FieldRefAccess<PartDamageTracker, Aircraft>("aircraft");

    internal static bool Matters(List<UnitPart> parts)
    {
        float weight = 0f, wing = 0f, lostWeight = 0f, lostWing = 0f;
        foreach (UnitPart part in parts)
        {
            if (part == null) continue;
            float area = part is AeroPart surface ? surface.WingArea : 0f;
            weight += part.mass;
            wing += area;
            if (!part.IsDetached()) continue;
            lostWeight += part.mass;
            lostWing += area;
        }
        return lostWeight > weight * SmallLoss || lostWing > wing * SmallLoss;
    }

    internal static void BeforeLeavingOnTheWay(Aircraft ___aircraft, float ___activeTaxiTimer, float ___wrongWayTimer, float ___stationaryTimer) =>
        ReportLeaving(___aircraft, $"; {___activeTaxiTimer:0} s to this point, {___wrongWayTimer:0} s the wrong way, {___stationaryTimer:0} s standing");

    internal static void BeforeLeavingOnCatapult(Aircraft ___aircraft) => ReportLeaving(___aircraft, "");

    /// <summary>The state calls this every step until the jet stands still.</summary>
    private static void ReportLeaving(Aircraft aircraft, string taxiing)
    {
        Story story = stories.GetOrCreateValue(aircraft);
        if (story.GivenUp) return;
        story.GivenUp = true;
        Plugin.Log.LogInfo($"{Describe(aircraft)} is given up before its launch: cockpit at {aircraft.cockpit.hitPoints:0}, "
            + $"last damage {(story.LastDamage == "" ? "none" : story.LastDamage)}, parts off: {LostParts(aircraft)}{taxiing}. "
            + "If none of this explains it, a \"Gear broke\" line above does.");
    }

    private static string LostParts(Aircraft aircraft)
    {
        string[] lost = aircraft.GetAllParts().Where(part => part != null && part.IsDetached()).Select(part => $"{part.name} ({part.mass:0} kg)").ToArray();
        return lost.Length == 0 ? "none" : string.Join(", ", lost);
    }

    private static string Describe(Aircraft aircraft) => $"{aircraft.definition.unitName} on {ShipOf(aircraft)}";

    private static string ShipOf(Aircraft aircraft)
    {
        Hangar hangar = aircraft.NetworkspawningHangar;
        return hangar == null ? "a deck" : hangar.transform.root.name;
    }
}
