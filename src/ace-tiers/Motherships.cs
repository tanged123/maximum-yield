using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using BepInEx.Bootstrap;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

namespace AceTiers
{
    /// <summary>
    /// Lets a squadron fly motherships. The C-75 Mothership mod has a pilot for a computer's drone carrier, but that one works for the
    /// front line: it knows nothing of a squadron's target and goes home at the first damage. NO Aces High in turn steers every ace like
    /// a fighter. Here the mod's pilot flies an ace's carrier from the start, circles short of the squadron's target and launches there.
    /// </summary>
    internal static class Motherships
    {
        internal const string CarrierMod = "c75.mothership", DroneMod = "tanged123.droneorders";

        /// <summary>The large planes that take drones. NO Aces High knows them as transport and bomber, and sends those to bomb something.</summary>
        private static readonly HashSet<string> Types = new HashSet<string> { "C31F_Transport", "jp_bg280_bomber" };

        /// <summary>NO Aces High's formations are made for fighters. A C-31F is 102 m across.</summary>
        private const float Wider = 3f;
        /// <summary>Seconds after a launch in which its places are handed out, and in which the motherships keep together for the intro.</summary>
        private const float Arriving = 40f;
        private const float LowFuel = 0.22f, MoveStation = 6000f, LookEvery = 1f;

        private sealed class Ship
        {
            internal object Encounter;
            internal float Since, Arrived;
            internal int Place;
            internal List<Aircraft> Drones = new List<Aircraft>();
        }

        private static ManualLogSource log;
        private static AcesHigh aces;
        private static Settings settings;
        private static Battlefield field;
        private static Func<Aircraft, Aircraft> targetOf;
        private static Action<Aircraft, string, string> retreat;
        private static Type deck, flight, duty, carrierPilot;
        private static FieldInfo bays, hold, bayDuty, holdDuty, standing, drones, craft;
        private static PropertyInfo usable, loaded, kind;
        private static FieldInfo loading, bayReady, holdReady;
        private static object hunt, escort;
        private static Action<Aircraft> leaveOut;
        private static MethodInfo say;
        private static float wideUntil, nextLook, frame;
        private static bool failed;

        private static readonly Dictionary<Aircraft, Ship> ships = new Dictionary<Aircraft, Ship>();
        private static readonly HashSet<object> launched = new HashSet<object>();
        private static readonly Dictionary<object, HashSet<Aircraft>> swarms = new Dictionary<object, HashSet<Aircraft>>();

        internal static void Apply(Harmony harmony, AcesHigh mod, Settings options, ManualLogSource logger)
        {
            log = logger;
            aces = mod;
            settings = options;
            if (!Chainloader.PluginInfos.TryGetValue(CarrierMod, out BepInEx.PluginInfo carriers) || carriers.Instance == null)
            {
                log.LogInfo("Without the C-75 Mothership mod no squadron brings drones.");
                return;
            }
            field = new Battlefield(mod.Mod);
            Type Find(Assembly from, string name) => from.GetType(name, true);
            Assembly mothership = carriers.Instance.GetType().Assembly;
            deck = Find(mothership, "MercatorStealthPods.Deck");
            flight = Find(mothership, "MercatorStealthPods.Flight");
            carrierPilot = Find(mothership, "MercatorStealthPods.CarrierPilot");
            duty = Find(mothership, "MercatorStealthPods.Deck+Duty");
            Type bay = Find(mothership, "MercatorStealthPods.Deck+Bay"), order = Find(mothership, "MercatorStealthPods.Order");
            bays = Field(deck, "Bays");
            hold = Field(deck, "Hold");
            bayDuty = Field(bay, "Duty");
            loading = Field(bay, "Loading");
            bayReady = Field(bay, "ReadyAt");
            Type stored = Find(mothership, "MercatorStealthPods.Deck+Stored");
            holdDuty = Field(stored, "Duty");
            holdReady = Field(stored, "ReadyAt");
            standing = Field(duty, "Standing");
            drones = Field(flight, "Out");
            craft = Field(Find(mothership, "MercatorStealthPods.Drone"), "Craft");
            usable = Property(bay, "Usable");
            loaded = Property(bay, "Loaded");
            kind = Property(bay, "Kind");
            hunt = Enum.Parse(order, "Hunt");
            escort = Enum.Parse(order, "Escort");

            Type encounters = Find(mod.Mod, "NOAcesHigh.Encounters");
            targetOf = Battlefield.Call<Func<Aircraft, Aircraft>>(encounters, "TargetOf", typeof(Aircraft));
            retreat = Battlefield.Call<Action<Aircraft, string, string>>(encounters, "RetreatMember", typeof(Aircraft), typeof(string), typeof(string));
            say = Method(Find(mod.Mod, "NOAcesHigh.Chatter"), "Say");
            if (say.GetParameters().Length != 8) throw new MissingMethodException("Chatter", "Say");
            harmony.Patch(Method(carrierPilot, "Takes"), postfix: new HarmonyMethod(typeof(Motherships), nameof(NotWhenLeaving)));
            harmony.Patch(Method(carrierPilot, "Decide"), postfix: new HarmonyMethod(typeof(Motherships), nameof(Command)));
            harmony.Patch(Method(Find(mod.Mod, "NOAcesHigh.Roles"), "CannotHunt"), postfix: new HarmonyMethod(typeof(Motherships), nameof(DronesHunt)));
            harmony.Patch(Method(Find(mod.Mod, "NOAcesHigh.Formations"), "Offset"), postfix: new HarmonyMethod(typeof(Motherships), nameof(KeepApart)));
            harmony.Patch(Method(Find(mod.Mod, "NOAcesHigh.PostStall"), "FlyOver"), prefix: new HarmonyMethod(typeof(Motherships), nameof(NotLikeAFighter)));
            harmony.Patch(mod.SpawnInner, prefix: new HarmonyMethod(typeof(Motherships), nameof(Coming)));
            harmony.Patch(Method(encounters, "Tick"), postfix: new HarmonyMethod(typeof(Motherships), nameof(Look)));
            harmony.Patch(Method(encounters, "ResetForMission"), postfix: new HarmonyMethod(typeof(Motherships), nameof(Reset)));
            JoinDroneOrders();
            log.LogInfo("Ace squadrons can fly motherships.");
        }

        /// <summary>Without Drone Orders the drones choose all their targets themselves and count as aircraft of their side.</summary>
        private static void JoinDroneOrders()
        {
            if (!Chainloader.PluginInfos.TryGetValue(DroneMod, out BepInEx.PluginInfo orders) || orders.Instance == null) return;
            Type carried = orders.Instance.GetType().Assembly.GetType("DroneOrders.Carried");
            MethodInfo leave = carried == null ? null : AccessTools.DeclaredMethod(carried, "LeaveOut", new[] { typeof(Aircraft) });
            FieldInfo prey = carried == null ? null : AccessTools.DeclaredField(carried, "Prey");
            if (leave == null || prey == null)
            {
                log.LogWarning("This Drone Orders is older than 1.2.1, so a mothership's drones choose all their targets themselves.");
                return;
            }
            leaveOut = (Action<Aircraft>)Delegate.CreateDelegate(typeof(Action<Aircraft>), leave);
            prey.SetValue(null, (Func<Aircraft, Aircraft, Unit>)Prey);
        }

        private static void Reset()
        {
            ships.Clear();
            swarms.Clear();
            launched.Clear();
            wideUntil = nextLook = 0f;
        }

        // ---------- arriving ----------

        /// <summary>A flight of motherships is meant to hunt, with its drones.</summary>
        private static void DronesHunt(AircraftDefinition a, ref bool __result)
        {
            if (a != null && Types.Contains(a.jsonKey)) __result = false;
        }

        private static void Coming(object def)
        {
            try
            {
                List<string> names = aces.Handmade(def) ? aces.Aircraft(def) : null;
                if (names != null && Encyclopedia.i.aircraft.Any(one => one != null && Types.Contains(one.jsonKey) && names.Contains(one.unitName, StringComparer.OrdinalIgnoreCase)))
                    wideUntil = Time.time + Arriving;
            }
            catch (Exception ex) { Report(ex); }
        }

        private static void KeepApart(ref Vector3 __result)
        {
            if (Time.time < wideUntil) __result = new Vector3(__result.x * Wider, __result.y, __result.z * Wider);
        }

        // ---------- flying ----------

        /// <summary>NO Aces High moves the controls itself for formations, dodging and its manoeuvres. That is for fighters.</summary>
        /// <returns>False while the mothership mod's pilot flies, which leaves the controls to it.</returns>
        private static bool NotLikeAFighter(Aircraft __instance) => ships.Count == 0 || !FlownAsCarrier(__instance);

        private static bool FlownAsCarrier(Aircraft a) => a.pilots != null && a.pilots.Length > 0 && a.pilots[0] != null && carrierPilot.IsInstanceOfType(a.pilots[0].currentState);

        /// <summary>NO Aces High flies its aces off the map in the game's own combat state, so that one has to stay then.</summary>
        private static void NotWhenLeaving(Aircraft a, ref bool __result)
        {
            if (__result && aces.Leaving(a)) __result = false;
        }

        /// <summary>After the mod's pilot has looked where to be and what to launch. It does so every two seconds.</summary>
        private static void Command(Aircraft ___aircraft, ref bool __result, ref GlobalPosition ____station, ref bool ____placed, ref float ____height, ref bool ____behind)
        {
            try
            {
                Aircraft a = ___aircraft;
                if (a == null || a.disabled) return;
                // See Look: the squadron's own way home takes over.
                if (aces.Leaving(a)) { __result = true; return; }
                object encounter = aces.Encounter(a);
                if (aces.Member(encounter, a) == null || aces.Convoy(encounter)) return;
                Ship ship = Of(a, encounter);
                // It doesn't go home by itself: a damaged one fights on, and the others leave as aces do, off the map.
                __result = true;
                if (!HasDrones(a)) { retreat(a, "winchester", "no drones left"); return; }
                if (a.GetFuelLevel() < LowFuel) { retreat(a, "bingo", "low on fuel"); return; }

                if (Time.time - ship.Since < Arriving) ____behind = false;
                ____height = MothershipRules.Height(Ground(a, ____station), ship.Arrived, Time.time - ship.Since < Arriving ? 0 : ship.Place);
                Aircraft target = targetOf(a);
                if (target != null && !target.disabled && field.Half(out Spot half))
                {
                    Spot station = MothershipRules.Station(Battlefield.At(target), Battlefield.At(a), half);
                    if (!____placed || station.To(new Spot(____station.x, ____station.z)) > MoveStation) ____station = new GlobalPosition(station.X, 0f, station.Z);
                    ____placed = true;
                }
                bool near = target != null && !target.disabled && Battlefield.At(target).To(Battlefield.At(a)) < MothershipRules.Reach;
                Launch(a, ship, near);
            }
            catch (Exception ex) { Report(ex); }
        }

        private static float Ground(Aircraft a, GlobalPosition station)
        {
            GlobalPosition at = a.GlobalPosition();
            float highest = 0f;
            for (int i = 0; i <= 6; i++)
            {
                Vector3 above = new GlobalPosition(Mathf.Lerp(at.x, station.x, i / 6f), 9000f, Mathf.Lerp(at.z, station.z, i / 6f)).ToLocalPosition();
                if (Physics.Raycast(above, Vector3.down, out RaycastHit hit, 12000f, (int)PhysicsLayers.StaticsMask | (int)PhysicsLayers.WaterMask))
                    highest = Mathf.Max(highest, hit.point.ToGlobalPosition().y);
            }
            return highest;
        }

        private static Ship Of(Aircraft a, object encounter)
        {
            if (ships.TryGetValue(a, out Ship ship)) return ship;
            ships[a] = ship = new Ship
            {
                Encounter = encounter, Since = Time.time, Arrived = a.GlobalPosition().y,
                Place = ships.Values.Count(other => other.Encounter == encounter)
            };
            leaveOut?.Invoke(a);
            log.LogInfo($"{aces.CallsignInFlight(aces.Member(encounter, a))} is a mothership with {Bays(a).Count(bay => (bool)loaded.GetValue(bay))} drones in its bays.");
            return ship;
        }

        // ---------- the drones ----------

        private static IEnumerable<object> Bays(Aircraft a) =>
            a.GetComponent(deck) is Component its ? ((IEnumerable)bays.GetValue(its)).Cast<object>().Where(bay => (bool)usable.GetValue(bay)) : Enumerable.Empty<object>();

        private static List<object> Held(Aircraft a) =>
            a.GetComponent(deck) is Component its ? ((IEnumerable)hold.GetValue(its)).Cast<object>().ToList() : new List<object>();

        private static List<Aircraft> Out(Aircraft a) =>
            a.GetComponent(flight) is Component its
                ? ((IEnumerable)drones.GetValue(its)).Cast<object>().Select(drone => (Aircraft)craft.GetValue(drone)).Where(drone => drone != null && !drone.disabled).ToList()
                : new List<Aircraft>();

        /// <summary>Aboard, being rearmed or out. An ace with these isn't out of weapons, though it has none of its own.</summary>
        internal static bool HasDrones(Aircraft a) =>
            deck != null && (Bays(a).Any(bay => (bool)loaded.GetValue(bay) || (bool)loading.GetValue(bay) && InTime(bayReady.GetValue(bay))) ||
                Held(a).Any(spare => InTime(holdReady.GetValue(spare))) || Out(a).Count > 0);

        /// <summary>A drone that there are no supplies for is never ready again.</summary>
        private static bool InTime(object readyAt) => !float.IsInfinity((float)readyAt);

        /// <summary>The mod launches from the bays that have a duty, one every three seconds.</summary>
        private static void Launch(Aircraft a, Ship ship, bool near)
        {
            List<Aircraft> flying = ships.Where(other => other.Value.Encounter == ship.Encounter && other.Key != null && !other.Key.disabled && !aces.Leaving(other.Key))
                .OrderBy(other => other.Value.Place).Select(other => other.Key).ToList();
            int may = !near ? 0 : MothershipRules.Share(MothershipRules.Limit(settings.MostDrones, frame), flying.Count, flying.IndexOf(a)) - Out(a).Count;
            int left = may;
            foreach (object bay in Bays(a))
            {
                bool goes = (bool)loaded.GetValue(bay) && left-- > 0;
                object its = goes ? bayDuty.GetValue(bay) ?? Activator.CreateInstance(duty, true) : null;
                if (its != null) standing.SetValue(its, (string)kind.GetValue(bay) == "Msp_UCAV1_Guardian" ? escort : hunt);
                bayDuty.SetValue(bay, its);
            }
            // The mod's call for a volley. Nobody here has missiles for one.
            if (may > 0 && launched.Add(ship.Encounter)) say.Invoke(null, new[] { ship.Encounter, "salvo", aces.Member(ship.Encounter, a), 0.3f, null, false, false, false });
            // Spare drones come up when a bay is free. With a duty they would push loaded ones out of theirs.
            foreach (object spare in Held(a)) holdDuty.SetValue(spare, null);
        }

        /// <summary>Drone Orders asks for each drone that hunts. Some go for the squadron's target together.</summary>
        private static Unit Prey(Aircraft carrier, Aircraft drone)
        {
            if (carrier == null || drone == null || !ships.TryGetValue(carrier, out Ship ship) || aces.Leaving(carrier)) return null;
            Aircraft target = targetOf(carrier);
            if (target == null || target.disabled || !FightsAircraft(drone)) return null;
            if (!swarms.TryGetValue(ship.Encounter, out HashSet<Aircraft> swarm)) swarms[ship.Encounter] = swarm = new HashSet<Aircraft>();
            swarm.RemoveWhere(one => one == null || one.disabled || !FightsAircraft(one));
            return MothershipRules.Joins(swarm, drone) ? target : null;
        }

        private static bool FightsAircraft(Aircraft drone) =>
            drone.weaponStations != null && drone.weaponStations.Any(station => station?.WeaponInfo != null && station.Ammo > 0 && station.WeaponInfo.effectiveness.antiAir > 0f);

        /// <summary>After the mod's own look at its squadrons.</summary>
        private static void Look()
        {
            try
            {
                if (ships.Count == 0) { frame = 0f; return; }
                // Of the real time, which slow motion doesn't change. About the last five seconds.
                frame = Mathf.Lerp(frame, Time.unscaledDeltaTime, Time.unscaledDeltaTime / 5f);
                if (Time.time < nextLook) return;
                nextLook = Time.time + LookEvery;
                foreach (KeyValuePair<Aircraft, Ship> one in ships.ToList())
                {
                    Aircraft a = one.Key;
                    if (a == null || a.disabled)
                    {
                        ships.Remove(one.Key);
                        SendHome(one.Value.Drones);
                        continue;
                    }
                    one.Value.Drones = Out(a);
                    if (aces.Leaving(a) && FlownAsCarrier(a)) a.pilots[0].SwitchState(new AIPilotCombatModes(a));
                }
            }
            catch (Exception ex) { Report(ex); }
        }

        /// <summary>
        /// Without their mothership the drones break off. The mothership mod lets them land on another one that has room. The others
        /// go to an airbase, or are given up where there is none. So each mothership shot down takes its share of the swarm with it.
        /// </summary>
        private static void SendHome(List<Aircraft> orphans)
        {
            int sent = 0;
            foreach (Aircraft drone in orphans)
            {
                if (drone == null || drone.disabled || drone.pilots == null || drone.pilots.Length == 0 || drone.pilots[0] == null) continue;
                drone.pilots[0].SwitchState(new AIPilotLandingState());
                sent++;
            }
            if (sent > 0) log.LogInfo($"A mothership is gone, {sent} of its drones break off.");
        }

        private static void Report(Exception ex)
        {
            if (failed) return;
            failed = true;
            log.LogError($"Motherships may not fight as they should: {ex}");
        }

        private static FieldInfo Field(Type type, string name) => AccessTools.DeclaredField(type, name) ?? throw new MissingFieldException(type.Name, name);
        private static PropertyInfo Property(Type type, string name) => AccessTools.DeclaredProperty(type, name) ?? throw new MissingMemberException(type.Name, name);
        private static MethodInfo Method(Type type, string name) => AccessTools.DeclaredMethod(type, name) ?? throw new MissingMethodException(type.Name, name);
    }
}
