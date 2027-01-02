using System;
using System.Linq;
using System.Reflection;
using BepInEx.Bootstrap;
using HarmonyLib;

namespace PlaneVariants.J20s;

/// <summary>
/// The J-20S: a J-20A with a second seat, whose pilot leads drones. How many it brings is up to our plugin Drone Orders. The J-20A's mod compares
/// the weight of every part with a list and stops with an error if one differs, so the weight stays and only the fuel pays for the seat.
/// </summary>
internal sealed class TwinSeat : Variant
{
    internal const string Mod = "reasonix.j20.single-dll";

    /// <summary>The mod loads eight more plugins out of its own file. Their names begin like this.</summary>
    private const string Parts = "Reasonix.J20.";

    internal override string From => "J20_NativeMinimum";
    internal override string Key => "MY_J20S";
    internal override string Name => "J-20S Weilong";
    internal override int NetworkId => 1530531419;
    internal override string Summary => "Adds the J-20S, a stealth fighter with two seats that leads more drones, made from the installed J-20A.";

    internal override void Patch(Harmony harmony)
    {
        if (!Chainloader.PluginInfos.TryGetValue(Mod, out BepInEx.PluginInfo info) || info.Instance == null) return; // without the J-20A there is no J-20S
        Patch(harmony, info.Instance.GetType().Assembly, AppDomain.CurrentDomain.GetAssemblies().Where(one => one.GetName().Name.StartsWith(Parts, StringComparison.Ordinal)).ToArray());
    }

    internal int Patch(Harmony harmony, Assembly mod, Assembly[] parts) => parts.Append(mod).Distinct().Sum(one => Macmillan.Adopt(harmony, one, this));

    internal override void Change(AircraftDefinition definition, Aircraft aircraft)
    {
        definition.code = "J-20S";
        definition.description = "The J-20 with a second seat. The pilot in the back leads drones, so it can take off with four light ones or two heavy ones, twice as many as other fighters. "
            + "It flies and fights like the J-20A, from the same bays, with a little less fuel.";
        definition.value = 165f;
        definition.aircraftParameters.rankRequired = 4;
        Equipment.Scale<FuelTank>(aircraft, "fuelCapacity", 0.92f);
    }

    internal override void Stock(Aircraft aircraft, Aircraft original) => Equipment.Offer(aircraft, original);
}
