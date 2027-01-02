using System;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;

namespace PlaneVariants.Su57m;

/// <summary>The Su-57M: new engines with flat nozzles, which are stronger and harder to see on radar, and a better radar.</summary>
internal sealed class StrongFelon : Variant
{
    internal const string Mod = "local.su57.felon";
    private const float Stronger = 1.18f;

    /// <summary>0.003 against the Su-57's 0.01. The F-22E has 0.0012.</summary>
    private const float Signature = 0.3f;

    /// <summary>75 km against the Su-57's 50.</summary>
    private const float RadarReach = 1.5f;

    /// <summary>What was last written to an engine, or null for one that isn't ours.</summary>
    private sealed class Engine
    {
        internal bool Ours;
        internal float Written;
    }

    private static readonly ConditionalWeakTable<Turbojet, Engine> engines = new ConditionalWeakTable<Turbojet, Engine>();
    private static readonly AccessTools.FieldRef<Turbojet, float> thrust = AccessTools.FieldRefAccess<Turbojet, float>("maxThrust");
    private static StrongFelon felon;

    internal override string From => "Su57_Felon";
    internal override string Key => "MY_Su57M";
    internal override string Name => "Su-57M Felon";
    internal override int NetworkId => 1530531414;
    internal override string OwnPaint => "Dark Grey";
    internal override string Summary => "Adds the Su-57M, a stealth fighter with new engines, made from the installed Su-57.";

    internal override void Patch(Harmony harmony)
    {
        felon = this;
        Assembly mod = Macmillan.Adopt(harmony, Mod, this);
        if (mod != null) PatchEngines(harmony, mod);
    }

    internal static void PatchEngines(Harmony harmony, Assembly mod)
    {
        // He sets the thrust anew at every step, so ours comes right after.
        Type his = Array.Find(mod.GetTypes(), type => type.Name == "Su57Engines") ?? throw new TypeLoadException("no Su57Engines");
        harmony.Patch(Methods.Of(his, "RamAirThrustPrefix"), postfix: new HarmonyMethod(typeof(StrongFelon), nameof(AfterThrust)));
    }

    internal override void Change(AircraftDefinition definition, Aircraft aircraft)
    {
        Macmillan.Enter(this);
        definition.code = "Su-57M";
        definition.description = "The Su-57 with its final engines. Their flat nozzles turn up and down for tight turns and hide it from radars behind it, and with 18% more thrust it climbs and turns better and flies faster without "
            + "afterburner. It is much harder to find than the Su-57, and its radar sees half as far again. It takes the Su-57's weapons in the same bays.";
        definition.value = 190f;
        definition.radarSize *= Signature;
        definition.aircraftParameters.rankRequired = 5;
        Equipment.Scale<Turbojet>(aircraft, "maxThrust", Stronger);
        Equipment.Part(aircraft, "fuselage_R").mass += 200f;

        Radar radar = Equipment.Only<Radar>(aircraft);
        RadarParams sees = radar.RadarParameters;
        sees.maxRange *= RadarReach;
        radar.RadarParameters = sees;
    }

    internal override void Stock(Aircraft aircraft, Aircraft original) => Equipment.Offer(aircraft, original);

    private static void AfterThrust(Turbojet __0)
    {
        if (__0 == null) return;
        if (!engines.TryGetValue(__0, out Engine engine)) engines.Add(__0, engine = new Engine { Ours = felon != null && felon.Is(__0.GetComponentInParent<Aircraft>(true)) });
        // He leaves an engine alone that he doesn't know. Without the second test it would grow without end.
        if (!engine.Ours || thrust(__0) == engine.Written) return;
        engine.Written = thrust(__0) *= Stronger;
    }
}
