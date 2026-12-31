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
        private static ManualLogSource log;
        private static Battlefield field;
        private static Func<FactionHQ, GlobalPosition, Vector3> fromBase;
        private static MethodInfo sideFor;
        private static FieldInfo placement;

        internal static void Apply(Harmony harmony, Assembly aces, ManualLogSource logger)
        {
            log = logger;
            Type spawner = aces.GetType("NOAcesHigh.AceSpawner", true);
            Type vector = typeof(Vector3).MakeByRefType(), number = typeof(float).MakeByRefType();
            field = new Battlefield(aces);
            fromBase = Battlefield.Call<Func<FactionHQ, GlobalPosition, Vector3>>(spawner, "DirectionToNearestBase", typeof(FactionHQ), typeof(GlobalPosition));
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
                if (!field.Half(out Spot half)) return;
                var player = new Spot(anchor.x, anchor.z);
                var planned = new Spot(anchor.x + dir.x * distance, anchor.z + dir.z * distance);
                if (EntryPoint.Within(planned, EntryPoint.Inside(half))) return;
                float fair = Math.Min(EntryPoint.Fair, distance);
                List<KeepClear> others = field.Of(hunted, fair);
                others.Add(new KeepClear(player, fair));
                Spot spot = EntryPoint.Choose(player, planned, half, others);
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
    }
}
