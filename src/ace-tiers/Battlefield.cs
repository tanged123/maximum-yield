using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace AceTiers
{
    /// <summary>The map's size and what aces keep clear of on it, asked of NO Aces High and with its own distances.</summary>
    internal sealed class Battlefield
    {
        private delegate bool MapSize(out Vector2 half);

        private const float ShipCover = 30000f, GroundCover = 15000f, AircraftCover = 6000f;

        private readonly MapSize mapSize;
        private readonly Func<Unit, bool> antiAir;

        internal Battlefield(Assembly aces)
        {
            mapSize = Call<MapSize>(aces.GetType("NOAcesHigh.Encounters", true), "TryGetMapHalfExtents", typeof(Vector2).MakeByRefType());
            antiAir = Call<Func<Unit, bool>>(aces.GetType("NOAcesHigh.AceSpawner", true), "HasAntiAir", typeof(Unit));
        }

        /// <summary>Half the map's size. False while no map is loaded.</summary>
        internal bool Half(out Spot half)
        {
            bool known = mapSize(out Vector2 size);
            half = new Spot(size.x, size.y);
            return known;
        }

        internal static Spot At(Unit unit)
        {
            GlobalPosition at = unit.GlobalPosition();
            return new Spot(at.x, at.z);
        }

        /// <summary>Ships, air defences and aircraft of this side.</summary>
        /// <param name="playerRoom">Metres to stay away from its players.</param>
        internal List<KeepClear> Of(FactionHQ side, float playerRoom)
        {
            var others = new List<KeepClear>();
            foreach (Unit unit in UnitRegistry.allUnits)
            {
                if (unit == null || unit.disabled || unit.NetworkHQ != side) continue;
                float radius;
                if (unit is Ship) radius = ShipCover;
                else if (unit is Aircraft aircraft) radius = aircraft.Player != null ? playerRoom : AircraftCover;
                else if ((unit is GroundVehicle || unit is Building) && antiAir(unit)) radius = GroundCover;
                else continue;
                others.Add(new KeepClear(At(unit), radius));
            }
            return others;
        }

        internal static T Call<T>(Type type, string name, params Type[] parameters) where T : Delegate =>
            (T)Delegate.CreateDelegate(typeof(T), AccessTools.DeclaredMethod(type, name, parameters) ?? throw new MissingMethodException(type.Name, name));
    }
}
