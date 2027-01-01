using System;
using System.Reflection;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;

namespace CarrierFixes;

/// <summary>Carrier handling fixes for modded ships and jets that leave their authors' files untouched.</summary>
[BepInPlugin("tanged123.carrierfixes", "Carrier Fixes", "1.12.2")]
[BepInDependency("Aryx_NavalInterceptor1", BepInDependency.DependencyFlags.SoftDependency)]
[BepInDependency("vector2080.fs12", BepInDependency.DependencyFlags.SoftDependency)]
[BepInDependency("reasonix.j20.single-dll", BepInDependency.DependencyFlags.SoftDependency)]
public sealed class Plugin : BaseUnityPlugin
{
    internal static ManualLogSource Log;
    internal static ConfigEntry<bool> SolidCatapultBoxes;
    internal static ConfigEntry<bool> CalmCatapultPilots;
    internal static ConfigEntry<bool> HookUpOnDeck;
    internal static ConfigEntry<bool> WholeF35Outside;
    internal static ConfigEntry<bool> StrongerJ36Gear;
    internal static ConfigEntry<bool> SturdyGear;
    internal static ConfigEntry<bool> HoldJointsWhenFar;
    internal static ConfigEntry<bool> RestStowedHook;
    internal static ConfigEntry<bool> LightsOnHull;
    internal static ConfigEntry<bool> LogGearBreaks;
    internal static ConfigEntry<bool> WeighPartsInPlace;
    internal static ConfigEntry<bool> HoldFurtherBack;
    internal static ConfigEntry<bool> LiftPartsInPlace;
    internal static ConfigEntry<bool> LogBalance;

    private void Awake()
    {
        SolidCatapultBoxes = Config.Bind("Catapults", "Stop catapults breaking landing gear", true,
            "Switches off the invisible box around each catapult's start on the Type 004 and Charles de Gaulle, which wheels hit as if it were a half-metre step. Applies to carriers that appear after the change.");
        CalmCatapultPilots = Config.Bind("Catapults", "AI pilots launch despite scratches", true,
            "On carriers with the FS-41 mod's catapults, AI pilots no longer eject on deck because of light damage or a small lost part. Badly damaged jets and broken landing gear are still given up.");
        HookUpOnDeck = Config.Bind("F-35A", "Start with the hook up", true,
            "Keeps the F-35A's arrestor hook up when it spawns on a deck or runway, so it does not drag and spark. It still comes down for landing.");
        WholeF35Outside = Config.Bind("F-35A", "Show nose gear and canopy from outside", true,
            "Shows the nose gear and canopy glass of an F-35A that nobody has sat in, such as in the encyclopedia or flown by the AI. Applies to aircraft that appear after the change.");
        StrongerJ36Gear = Config.Bind("J-36", "Stronger landing gear", true,
            "Lets the J-36's landing gear compress 0.4 m before it breaks, instead of 0.2 m, so it survives touchdowns as hard as the game's own jets do. Applies to aircraft that spawn after the change.");
        SturdyGear = Config.Bind("MiG-29 and A-10E", "Stronger landing gear", true,
            "Makes the landing gear of the MiG-29, MiG-29SMT and A-10E stiffer and lets it compress further before it breaks, so a rough take-off or landing no longer snaps it off. Applies to aircraft that spawn after the change.");
        LiftPartsInPlace = Config.Bind("MiG-29", "Lift where the wings are", true,
            "Stops AI-flown MiG-29s and Su-34s far from the camera flipping onto their backs just after take-off, and keeps the Su-35S, F-22E, KRB-67A, F-16XL and ADFX-02 as steady there as they are nearby. Applies to aircraft that spawn after the change.");
        HoldJointsWhenFar = Config.Bind("Cutscenes", "Keep aircraft whole while the camera is far away", true,
            "Stops undamaged parts breaking off aircraft more than 22 km from the camera, such as yours during the Aces High intro and the aces just after it. Hits still break parts.");
        RestStowedHook = Config.Bind("Tail hook", "Stop raised hooks sparking", true,
            "Stops a tail hook that is up from throwing sparks while its aircraft taxis.");
        LightsOnHull = Config.Bind("Charles de Gaulle", "Lights on the hull", true,
            "Puts the red and green navigation lights on the ship's bow and island. Without it, two of them hang in the air beside it. Takes effect when the game starts.");
        WeighPartsInPlace = Config.Bind("MiG-21K", "Weigh parts where they are", true,
            "Stops the MiG-21K tipping back onto its tail in the encyclopedia and when flown by the AI far from the camera. Applies to aircraft that appear after the change.");
        HoldFurtherBack = Config.Bind("MiG-21K", "Main wheels carry it further back", true,
            "Stops the MiG-21K falling back onto its tail in the hangar and on the ground when it carries missiles or bombs. Applies to aircraft that appear after the change.");
        LogGearBreaks = Config.Bind("Log", "Log broken landing gear", true,
            "Writes one line when a wheel of your own aircraft breaks, saying what it was standing on. Also for any MiG-29 or A-10E, whose gear this plugin makes stronger, and for AI jets on their way to a catapult.");
        LogBalance = Config.Bind("Log", "Check balance over the wheels", true,
            "Writes to the log at the menu which aircraft have the least weight on the nose wheel, with a warning for any that would sit on its tail, and which are steady near the camera but not far from it. Takes effect when the game starts.");

        Apply(new Harmony("tanged123.carrierfixes"), Logger);
    }

    internal static void Apply(Harmony harmony, ManualLogSource log)
    {
        Log = log;
        Patch(typeof(LandingGear), nameof(LandingGear), "BreakWheel", typeof(GearLog), prefix: nameof(GearLog.BeforeBreak));
        Patch(typeof(LandingGear), nameof(LandingGear), "Awake", typeof(GearLimit), postfix: nameof(GearLimit.AfterAwake));
        Patch(typeof(LandingGear), nameof(LandingGear), "Awake", typeof(WheelPlace), postfix: nameof(WheelPlace.AfterAwake));
        Patch(typeof(Aircraft), nameof(Aircraft), "LocalSimFixedUpdate", typeof(JointHold), postfix: nameof(JointHold.AfterLocalSimStep));
        Patch(typeof(TailHook), nameof(TailHook), "FixedUpdate", typeof(StowedHook), postfix: nameof(StowedHook.AfterStep));
        Patch(typeof(AeroPart), nameof(AeroPart), "ApplyDamage", typeof(JointHold), postfix: nameof(JointHold.AfterDamage));
        Patch(typeof(Aircraft), nameof(Aircraft), "Awake", typeof(PartWeights), postfix: nameof(PartWeights.AfterAwake));
        Patch(typeof(Aircraft), nameof(Aircraft), "Awake", typeof(PartLift), postfix: nameof(PartLift.AfterAwake));
        if (LogBalance.Value)
            Patch(typeof(Encyclopedia), nameof(Encyclopedia), "AfterLoad", typeof(WheelBalance), postfix: nameof(WheelBalance.AfterLoad));
        Patch(AccessTools.TypeByName("Aryx_NavalInterceptor1.AryxAircraftCatapult"), "Aryx catapult", "Start",
            typeof(CatapultBox), postfix: nameof(CatapultBox.AfterStart));
        Type onTheWay = AccessTools.TypeByName("Aryx_NavalInterceptor1.AryxAIPilotCatapultTaxiState");
        Type onCatapult = AccessTools.TypeByName("Aryx_NavalInterceptor1.AryxAIPilotCatapultTakeoffState");
        Patch(onTheWay, "Aryx pilots taxiing", "Taxi_OnTakeDamage", typeof(CatapultPilot), prefix: nameof(CatapultPilot.BeforeDamage));
        Patch(onTheWay, "Aryx pilots taxiing", "FixedUpdateState", typeof(CatapultPilot), transpiler: nameof(CatapultPilot.AskOnlyWhatMatters));
        Patch(onTheWay, "Aryx pilots taxiing", "Disembark", typeof(CatapultPilot), prefix: nameof(CatapultPilot.BeforeLeavingOnTheWay));
        Patch(onCatapult, "Aryx pilots on the catapult", "Takeoff_OnTakeDamage", typeof(CatapultPilot), prefix: nameof(CatapultPilot.BeforeDamage));
        Patch(onCatapult, "Aryx pilots on the catapult", "FixedUpdateState", typeof(CatapultPilot), transpiler: nameof(CatapultPilot.AskOnlyWhatMatters));
        Patch(onCatapult, "Aryx pilots on the catapult", "Disembark", typeof(CatapultPilot), prefix: nameof(CatapultPilot.BeforeLeavingOnCatapult));
        Patch(AccessTools.TypeByName("Vector2080.Driver"), "F-35A", "MoveHook",
            typeof(DeckHook), prefix: nameof(DeckHook.BeforeMoveHook));
        Patch(AccessTools.TypeByName("Vector2080.Driver"), "F-35A", "Start",
            typeof(CockpitView), postfix: nameof(CockpitView.AfterStart));
        Patch(AccessTools.TypeByName("Reasonix.J20.AeroControl.NativeAssemblyContacts025"), "J-20", "Refresh",
            typeof(J20Contacts), prefix: nameof(J20Contacts.BeforeRefresh));
        Patch(AccessTools.TypeByName("Teton.Runtime.R91Lighting"), "Charles de Gaulle", "Configure",
            typeof(ShipLights), postfix: nameof(ShipLights.AfterFitting));

        void Patch(Type type, string name, string method, Type owner, string prefix = null, string postfix = null, string transpiler = null)
        {
            try
            {
                if (type == null)
                {
                    log.LogInfo($"{name} is not installed; its fix is not needed.");
                    return;
                }
                MethodInfo target = type == typeof(Encyclopedia)
                    ? AccessTools.DeclaredMethod(type, method, Type.EmptyTypes) // It has a static one of the same name.
                    : AccessTools.DeclaredMethod(type, method);
                if (target == null)
                {
                    log.LogWarning($"{name}: {method} not found in this version; that fix is off.");
                    return;
                }
                harmony.Patch(target,
                    prefix == null ? null : new HarmonyMethod(owner, prefix),
                    postfix == null ? null : new HarmonyMethod(owner, postfix),
                    transpiler == null ? null : new HarmonyMethod(owner, transpiler));
                log.LogInfo($"{name}: patched {method}");
            }
            catch (Exception e)
            {
                log.LogWarning($"{name}: {method} could not be patched; that fix is off: {e.Message}");
            }
        }
    }
}
