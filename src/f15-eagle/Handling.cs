using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using F15exMtd;
using HarmonyLib;
using UnityEngine;

namespace F15Eagle
{
    /// <summary>
    /// Weight, fuel and flight controls. The F-15EX/MTD balances a little ahead of its main wheels because the canards pull the
    /// nose up. Without them the same balance would make a sluggish aircraft, so the one here sits further aft.
    /// </summary>
    internal static class Handling
    {
        /// <summary>Centre of gravity, metres ahead of the aircraft's origin. The F-15EX has 0.44.</summary>
        private const float Centre = 0f;

        private static readonly HashSet<string> Fore = new HashSet<string> { "fuselage_F", "cockpit", "nose", "intake_L", "intake_R" };
        private static readonly HashSet<string> Aft = new HashSet<string> { "engine_L", "engine_R", "nozzle_L", "nozzle_R", "tail_L", "tail_R", "fuselage_R", "tail" };

        private static readonly AccessTools.FieldRef<UnitPart, float> BaseMass = AccessTools.FieldRefAccess<UnitPart, float>("baseMass");
        private static readonly AccessTools.FieldRef<FuelTank, float> Capacity = AccessTools.FieldRefAccess<FuelTank, float>("fuelCapacity");

        internal static void Apply(Aircraft aircraft, Variant variant)
        {
            MethodInfo centre = AccessTools.Method(typeof(F15Engines).Assembly.GetType("F15exMtd.F15MassAndFuel", true), "CenterZ", new[] { typeof(Aircraft), typeof(AeroPart) })
                ?? throw new MissingMethodException("F15MassAndFuel", "CenterZ");
            float Place(AeroPart part) => (float)centre.Invoke(null, new object[] { aircraft, part });

            KeyValuePair<string, AeroPart>[] parts = Airframe.PartsOf(aircraft).ToArray();
            float[] masses = Balance.Share(
                parts.Select(part => part.Value.mass).ToArray(), parts.Select(part => Place(part.Value)).ToArray(),
                parts.Select(part => Fore.Contains(part.Key) ? 1 : Aft.Contains(part.Key) ? -1 : 0).ToArray(), variant.EmptyMass, Centre, 0.35f);
            for (int i = 0; i < parts.Length; i++) parts[i].Value.mass = BaseMass(parts[i].Value) = masses[i];

            FuelTank[] tanks = aircraft.GetComponentsInChildren<FuelTank>(true);
            float[] places = tanks.Select(tank => Place(tank.GetComponent<AeroPart>())).ToArray();
            float[] fuel = Balance.Share(tanks.Select(tank => Capacity(tank)).ToArray(), places, places.Select(place => place > Centre ? 1 : -1).ToArray(), variant.Fuel, Centre, 0.4f);
            for (int i = 0; i < tanks.Length; i++) Capacity(tanks[i]) = fuel[i];

            object controls = aircraft.GetComponentInChildren<ControlsFilter>(true).GetFlyByWire();
            FieldInfo limit = AccessTools.Field(controls.GetType(), "gLimitPositive") ?? throw new MissingFieldException("FlyByWire", "gLimitPositive");
            limit.SetValue(controls, Variant.Pull);
        }
    }
}
