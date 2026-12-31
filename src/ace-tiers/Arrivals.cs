using System;
using System.Collections.Generic;
using System.Reflection;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

namespace AceTiers
{
    /// <summary>
    /// Lets squadrons appear inside the map. NO Aces High puts them 60 km from the player it hunts, wherever that is, which on a map
    /// 82 km across is mostly outside, and always when the player is.
    /// </summary>
    internal static class Arrivals
    {
        private delegate bool MapSize(out Vector2 half);

        private const float ShipCover = 30000f, GroundCover = 15000f, AircraftCover = 6000f;

        private static ManualLogSource log;
        private static MapSize mapSize;
        private static Func<Unit, bool> antiAir;
        private static Func<FactionHQ, GlobalPosition, Vector3> fromBase;
        private static MethodInfo sideFor;
        private static FieldInfo placement;

        internal static void Apply(Harmony harmony, Assembly aces, ManualLogSource logger)
        {
            log = logger;
            Type spawner = aces.GetType("NOAcesHigh.AceSpawner", true), encounters = aces.GetType("NOAcesHigh.Encounters", true);
            Type vector = typeof(Vector3).MakeByRefType(), number = typeof(float).MakeByRefType();
            mapSize = Call<MapSize>(encounters, "TryGetMapHalfExtents", typeof(Vector2).MakeByRefType());
            antiAir = Call<Func<Unit, bool>>(spawner, "HasAntiAir", typeof(Unit));
            fromBase = Call<Func<FactionHQ, GlobalPosition, Vector3>>(spawner, "DirectionToNearestBase", typeof(FactionHQ), typeof(GlobalPosition));
            sideFor = AccessTools.DeclaredMethod(spawner, "AceSideFor") ?? throw new MissingMethodException("AceSpawner", "AceSideFor");
            placement = AccessTools.DeclaredField(spawner, "Placement") ?? throw new MissingFieldException("AceSpawner", "Placement");
            if (placement.FieldType != typeof((Vector3, bool)?)) throw new MissingFieldException("AceSpawner", "Placement (direction, away)");
            MethodInfo safe = AccessTools.DeclaredMethod(spawner, "SafeSpawn", new[] { typeof(FactionHQ), typeof(GlobalPosition), vector, number })
                ?? throw new MissingMethodException("AceSpawner", "SafeSpawn");
            MethodInfo spawn = AccessTools.DeclaredMethod(spawner, "SpawnInner") ?? throw new MissingMethodException("AceSpawner", "SpawnInner");
            harmony.Patch(safe, postfix: new HarmonyMethod(typeof(Arrivals), nameof(KeepInside)));
            harmony.Patch(spawn, prefix: new HarmonyMethod(typeof(Arrivals), nameof(PlaceHelp)), finalizer: new HarmonyMethod(typeof(Arrivals), nameof(Forget)));
        }

        /// <summary>The mod has chosen direction and distance from the player, clear of the other side's defences.</summary>
        private static void KeepInside(FactionHQ hunted, GlobalPosition anchor, ref Vector3 dir, ref float distance)
        {
            try
            {
                if (!mapSize(out Vector2 size)) return;
                var half = new Spot(size.x, size.y);
                var player = new Spot(anchor.x, anchor.z);
                var planned = new Spot(anchor.x + dir.x * distance, anchor.z + dir.z * distance);
                if (EntryPoint.Within(planned, EntryPoint.Inside(half))) return;
                Spot spot = EntryPoint.Choose(player, planned, half, Others(hunted, player, Math.Min(EntryPoint.Fair, distance)));
                float metres = player.To(spot);
                if (metres < 1f) return;
                dir = new Vector3((spot.X - player.X) / metres, 0f, (spot.Z - player.Z) / metres);
                distance = metres;
                log.LogInfo($"Aces arrive inside the map, {metres / 1000f:0} km from the player" +
                    (EntryPoint.Within(player, half) ? "." : ", who is outside it."));
            }
            catch (Exception ex) { log.LogWarning($"Aces arrive where NO Aces High puts them: {ex}"); }
        }

        /// <summary>
        /// Friendly aces are sent with a fixed distance, and the mod then neither looks for a safe place nor asks <see cref="KeepInside"/>.
        /// They are the only ones sent in one by one (stagger) without a player to hunt. Its test launches with a distance stay as they are.
        /// </summary>
        private static void PlaceHelp(object def, GlobalPosition anchor, object targetPlayer, FactionHQ targetHQ, ref float? distanceOverride, bool stagger)
        {
            try
            {
                if (!stagger || targetPlayer as UnityEngine.Object != null || !(distanceOverride > 0f) || targetHQ == null || placement.GetValue(null) != null) return;
                if (!(sideFor.Invoke(null, new[] { def, targetHQ }) is FactionHQ side)) return;
                Vector3 dir = fromBase(side, anchor);
                float distance = distanceOverride.Value;
                KeepInside(targetHQ, anchor, ref dir, ref distance);
                placement.SetValue(null, ((Vector3, bool)?)(dir, false));
                distanceOverride = distance;
            }
            catch (Exception ex) { log.LogWarning($"Friendly aces arrive where NO Aces High puts them: {ex}"); }
        }

        /// <summary>The mod forgets the direction once it has used it. A launch that fails before that would leave it for the next squadron.</summary>
        private static void Forget() => placement.SetValue(null, null);

        /// <summary>What NO Aces High itself keeps clear of, with the same distances, and more room to every player.</summary>
        private static List<KeepClear> Others(FactionHQ hunted, Spot player, float fair)
        {
            var others = new List<KeepClear> { new KeepClear(player, fair) };
            foreach (Unit unit in UnitRegistry.allUnits)
            {
                if (unit == null || unit.disabled || unit.NetworkHQ != hunted) continue;
                float radius;
                if (unit is Ship) radius = ShipCover;
                else if (unit is Aircraft aircraft) radius = aircraft.Player != null ? fair : AircraftCover;
                else if ((unit is GroundVehicle || unit is Building) && antiAir(unit)) radius = GroundCover;
                else continue;
                GlobalPosition at = unit.GlobalPosition();
                others.Add(new KeepClear(new Spot(at.x, at.z), radius));
            }
            return others;
        }

        private static T Call<T>(Type type, string name, params Type[] parameters) where T : Delegate =>
            (T)Delegate.CreateDelegate(typeof(T), AccessTools.DeclaredMethod(type, name, parameters) ?? throw new MissingMethodException(type.Name, name));
    }
}
