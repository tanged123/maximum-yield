using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection.Emit;
using BepInEx.Bootstrap;
using HarmonyLib;
using UnityEngine;

namespace ModpackBalance
{
    /// <summary>
    /// Offers more of the installed drones on aircraft that already launch the Q-4D from a bay or pylon, and on the B-75. The FQ-102 Hydra
    /// was made to hang below a wing, so on these aircraft it takes the place and the release of the Q-4D instead.
    /// </summary>
    internal static class DroneBays
    {
        internal const string Transport = "C31F_Transport", Praetor = "baanish_praetor", Mercator75 = "JP_B75", Mercator = "CargoJet1";

        /// <summary>The other Q-4D types. They have the same shape and rail as the game's own two.</summary>
        internal static readonly string[] Hammerheads =
        {
            "Aryx_UCAV1_internal_Fighter", "Aryx_UCAV1_internal_Strike", "Aryx_UCAV1_internal_EWAR", "baanish_ucav1_karambit6"
        };

        /// <summary>
        /// Baanish Armory's two new ones. They are aircraft types of their own, which fly by their own rules: no carrier can
        /// take them back and they follow no orders.
        /// </summary>
        internal static readonly string[] Independent = { "baanish_q4l_beacon", "baanish_q4d_volley" };

        /// <summary>One Hydra on a wing pylon.</summary>
        internal static readonly string[] Hydras = { "P_MiniDrone1_single_A2A", "P_MiniDrone1_single_A2G" };

        /// <summary>Two Hydras one above the other, which their mod gives the C-75. Its arm can only put a drone back where one hangs alone.</summary>
        internal static readonly string[] HydraPairs = { "P_MiniDrone1_internalx2_A2A", "P_MiniDrone1_internalx2" };

        /// <summary>The air-launched version of the MQ-53 Mantis, from our Mantis plugin. Its racks are the Q-4D's, so it hangs where that does.</summary>
        internal static readonly string[] Mantises = { "MY_MQ53L_AGM", "MY_MQ53L_AGR" };

        /// <summary>The C-75's and B-75's drones hang where the game put its own Q-4D.</summary>
        private const string GameRack = "UCAV1_internal_A2A";

        /// <summary>Whether Hydras can come back aboard: Drone Orders teaches the Mothership's arms that from 1.3.0 on.</summary>
        internal static Func<bool> HydrasReturn = () =>
            Chainloader.PluginInfos.TryGetValue("tanged123.droneorders", out BepInEx.PluginInfo orders) && orders.Metadata.Version >= new Version(1, 3, 0);

        /// <summary>The same for the Mantis, from 1.3.7 on. It is offered only where it can come back.</summary>
        internal static Func<bool> MantisesReturn = () =>
            Chainloader.PluginInfos.TryGetValue("tanged123.droneorders", out BepInEx.PluginInfo orders) && orders.Metadata.Version >= new Version(1, 3, 7);

        /// <summary>
        /// The aircraft, and the Q-4D racks that mark its drone stations. The first rack tells where a drone hangs. The
        /// bomber mods make their own copies of every Q-4D type, so those aircraft only miss the Hydra.
        /// </summary>
        internal static readonly Dictionary<string, string[]> Carriers = new Dictionary<string, string[]>
        {
            [Transport] = new[] { "UCAV1_internal_A2A" },
            ["Aryx_CargoPlane1"] = new[] { "UCAV1_internal_A2A" },
            ["baanish_centurion"] = new[] { "baanish_centurion_q4d_a2a_forward", "baanish_centurion_q4d_a2a_aft" },
            [Praetor] = new[] { "baanish_centurion_q4d_a2a_forward" }
        };

        /// <summary>In the keys of the Q-4D classes that the C-75 Mothership mod adds, and of every rack made of them.</summary>
        private const string MothershipClass = "Msp_UCAV1_";

        /// <summary>Those classes. It adds them to the C-75 itself.</summary>
        internal static readonly string[] Classes =
        {
            "GroundStrike", "RadarHunter", "ShipKiller", "Swarm", "Hive", "Interceptor", "Gunfighter", "Jammer", "Guardian", "Scout", "Decoy"
        };

        /// <summary>The game's own two, which come back aboard as well.</summary>
        internal static readonly string[] Stock = { "UCAV1_internal_A2A", "UCAV1_internal_A2G" };

        /// <summary>
        /// The B-75's bays, and how far its mod raised their hardpoints above the C-75's, in metres. A drone hangs that much
        /// lower, where it does in the C-75.
        /// </summary>
        internal static readonly Dictionary<string, float> RaisedBays = new Dictionary<string, float>
        {
            ["Fwd Left Bay"] = 3.15f, ["Fwd Right Bay"] = 3.15f, ["Aft Left Bay"] = 3.89f, ["Aft Right Bay"] = 3.89f
        };

        /// <summary>
        /// From where a Q-4D hangs to where a Hydra must hang so that both have the same centre, in metres. Measured from
        /// their models: from its own origin the Q-4D reaches 0.61 to 2.83 up, and the Hydra 0.20 to 1.65.
        /// </summary>
        internal static readonly Vector3 HydraOffset = new Vector3(0f, 0.8f, -0.63f);

        /// <summary>
        /// The same where the Mothership's arm takes it back. It hangs a little lower and further ahead there, so that the bar on
        /// its back is at the height of a Q-4D's. Drone Orders (Hydras.Shift) has the same number.
        /// </summary>
        internal static readonly Vector3 HydraSeat = new Vector3(0f, 0.55f, -0.45f);

        private static readonly AccessTools.FieldRef<MountedUnit, float> RailLength = AccessTools.FieldRefAccess<MountedUnit, float>("railLength");
        private static readonly AccessTools.FieldRef<MountedUnit, float> RailSpeed = AccessTools.FieldRefAccess<MountedUnit, float>("railSpeed");
        private static readonly AccessTools.FieldRef<MountedUnit, float> RailDelay = AccessTools.FieldRefAccess<MountedUnit, float>("railDelay");

        /// <summary>The C-31F's own code only releases the drones it knows, so without its patches it gets no others.</summary>
        internal static bool TransportReady;

        private static WeaponMount shown;

        /// <summary>
        /// Adds the missing drones to the drone stations and returns how many. Safe to repeat: mods finish their aircraft
        /// at different times while the game loads.
        /// </summary>
        internal static int AddOptions(Encyclopedia book)
        {
            int added = 0;
            foreach (AircraftDefinition definition in book.aircraft.Where(a => a != null && a.jsonKey != null && a.unitPrefab != null))
            {
                if (definition.jsonKey == Mercator75) added += AddToRaisedBays(definition);
                if (definition.jsonKey == Mercator) added += AddToMercator(definition);
                if (!Carriers.TryGetValue(definition.jsonKey, out string[] racks)) continue;
                if (definition.jsonKey == Transport && !TransportReady) continue;
                if (!definition.unitPrefab.TryGetComponent(out Aircraft aircraft) || aircraft.weaponManager == null) continue;
                bool ownCopies = racks[0] != "UCAV1_internal_A2A";
                foreach (HardpointSet station in aircraft.weaponManager.hardpointSets)
                    if (station?.weaponOptions != null && station.weaponOptions.Any(mount => mount != null && racks.Contains(mount.jsonKey)))
                        added += AddOptions(station.weaponOptions, Wanted(definition.jsonKey, ownCopies));
            }
            return added;
        }

        /// <summary>The Mothership's classes only go where Drone Orders has given the bays an arm to take them back.</summary>
        private static IEnumerable<string> Wanted(string carrier, bool ownCopies)
        {
            IEnumerable<string> keys = ownCopies ? Hydras : Hammerheads.Concat(Hydras);
            return carrier == Transport || carrier == Praetor ? Returning().Concat(keys).Concat(ReturningMantises()) : keys;
        }

        /// <summary>The keys of the Mothership's classes; none without that mod.</summary>
        internal static IEnumerable<string> Returning() => Classes.Select(name => MothershipClass + name).Where(Encyclopedia.WeaponLookup.ContainsKey);

        private static IEnumerable<string> ReturningHydras() => HydrasReturn() ? Hydras : Enumerable.Empty<string>();

        internal static IEnumerable<string> ReturningMantises() => Returning().Any() && MantisesReturn() ? Mantises : Enumerable.Empty<string>();

        /// <summary>The C-75 has every Q-4D that comes back already, in its two drop bays. Its pods are made for the Q-4D alone.</summary>
        private static int AddToMercator(AircraftDefinition definition)
        {
            if (!Returning().Any() || !definition.unitPrefab.TryGetComponent(out Aircraft aircraft) || aircraft.weaponManager == null) return 0;
            return aircraft.weaponManager.hardpointSets.Where(station => station?.weaponOptions != null && station.weaponOptions.Any(mount => mount != null && mount.jsonKey == GameRack))
                .Sum(station => AddOptions(station.weaponOptions, ReturningHydras().Concat(ReturningMantises())));
        }

        private static int AddToRaisedBays(AircraftDefinition definition)
        {
            if (!Returning().Any() || !definition.unitPrefab.TryGetComponent(out Aircraft aircraft) || aircraft.weaponManager == null) return 0;
            return aircraft.weaponManager.hardpointSets.Where(station => station?.weaponOptions != null && station.name != null && RaisedBays.ContainsKey(station.name))
                .Sum(station => AddOptions(station.weaponOptions, Stock.Concat(Returning()).Concat(ReturningHydras()).Concat(ReturningMantises())));
        }

        private static int AddOptions(List<WeaponMount> options, IEnumerable<string> keys)
        {
            int added = 0;
            foreach (string key in keys)
            {
                if (!Encyclopedia.WeaponLookup.TryGetValue(key, out WeaponMount drone) || drone == null) continue;
                if (options.Any(mount => mount != null && mount.jsonKey == key)) continue;
                options.Add(drone);
                added++;
            }
            return added;
        }

        /// <summary>Whether this drone comes back aboard the aircraft that launched it, which only the C-75 Mothership mod makes possible.</summary>
        internal static bool ComesBack(string key) => key != null && key.Contains(MothershipClass);

        /// <summary>
        /// Whether a station has drones that come back aboard, and this is one of another mod that would be lost. The
        /// Mothership only takes the game's own Q-4D back, and it has a class for each of the others' jobs. Drone Orders adds the Hydra.
        /// </summary>
        internal static bool IsLeftOut(WeaponMount[] options, WeaponMount mount)
        {
            // The bomber mods' own copies have the other mods' keys inside theirs.
            string key = mount.jsonKey ?? "";
            return (Hydras.Contains(key) && !HydrasReturn() || HydraPairs.Contains(key) || Hammerheads.Concat(Independent).Any(other => key.Contains(other))) && options.Any(other => ComesBack(other.jsonKey));
        }

        /// <summary>Runs before MountedUnit.AttachToHardpoint, which notes the position that a reload returns to.</summary>
        internal static void BeforeAttach(MountedUnit __instance, Aircraft aircraft, Hardpoint hardpoint, WeaponMount mount)
        {
            string key = aircraft != null && aircraft.definition != null ? aircraft.definition.jsonKey : null;
            if (key == null || mount == null) return;
            bool hydra = Hydras.Contains(mount.jsonKey), likeQ4D = ComesBack(mount.jsonKey) || Mantises.Contains(mount.jsonKey);
            if (hydra && (key == Mercator || key == Mercator75)) Hang(__instance, GameRack, HydraSeat);
            if (key == Mercator75 && (hydra || likeQ4D || Stock.Contains(mount.jsonKey)))
            {
                HardpointSet bay = aircraft.weaponManager.hardpointSets.FirstOrDefault(station => station != null && station.hardpoints.Contains(hardpoint));
                if (bay?.name != null && RaisedBays.TryGetValue(bay.name, out float raised)) __instance.transform.localPosition += Vector3.down * raised;
                return;
            }
            // Every other Q-4D hangs in the C-75's bays as in the C-31F's. The Praetor has places of its own for them.
            if (!hydra && !(key == Praetor && likeQ4D)) return;
            if (!Carriers.TryGetValue(key, out string[] racks)) return;
            bool returns = (key == Transport || key == Praetor) && Returning().Any() && HydrasReturn();
            Hang(__instance, racks[0], !hydra ? Vector3.zero : returns ? HydraSeat : HydraOffset);
        }

        /// <summary>Puts a drone where this rack has its Q-4D, and lets it go the same way.</summary>
        private static void Hang(MountedUnit drone, string rackKey, Vector3 offset)
        {
            if (!Encyclopedia.WeaponLookup.TryGetValue(rackKey, out WeaponMount rack) || rack == null || rack.prefab == null) return;
            MountedUnit model = rack.prefab.GetComponentInChildren<MountedUnit>(true);
            if (model == null) return;
            if (offset != Vector3.zero) HideWingPylon(drone.transform);
            drone.transform.localPosition = model.transform.localPosition + offset;
            CopyRelease(model, drone);
        }

        internal static void CopyRelease(MountedUnit from, MountedUnit to)
        {
            RailLength(to) = RailLength(from);
            RailSpeed(to) = RailSpeed(from);
            RailDelay(to) = RailDelay(from);
        }

        /// <summary>
        /// The pylon would hang in the air below the drone. Taken out of the scene rather than not drawn: the F-4E mod switches
        /// the drawing of every mount's parts back on, on all aircraft.
        /// </summary>
        internal static void HideWingPylon(Transform drone)
        {
            foreach (MeshRenderer part in drone.parent.GetComponentsInChildren<MeshRenderer>(true))
                if (!part.transform.IsChildOf(drone) && !drone.IsChildOf(part.transform)) part.gameObject.SetActive(false);
        }

        // Patches to the C-31F's own code, which has its own feed for the drop bays.

        internal static void AcceptDrone(string key, ref bool __result)
        {
            __result = __result || IsAdded(key);
        }

        /// <summary>The C-31F stores four drones per bay.</summary>
        internal static void NameDrone(WeaponMount item, ref string __result)
        {
            if (item != null && IsAdded(item.jsonKey)) __result = item.mountName + " x4";
        }

        internal static void NoteRow(Aircraft carrier, int row)
        {
            shown = carrier.weaponManager.hardpointSets[row].mount.WeaponMount;
        }

        /// <summary>Its cockpit display calls every load it doesn't know "DEMO", for demolition bombs.</summary>
        internal static IEnumerable<CodeInstruction> LabelDrone(IEnumerable<CodeInstruction> instructions)
        {
            List<CodeInstruction> code = instructions.ToList();
            List<int> labels = Enumerable.Range(0, code.Count).Where(i => code[i].opcode == OpCodes.Ldstr && (string)code[i].operand == "DEMO").ToList();
            if (labels.Count != 1) throw new InvalidOperationException("Its cockpit display has changed.");
            code.Insert(labels[0] + 1, new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(DroneBays), nameof(Label))));
            return code;
        }

        private static string Label(string otherwise)
        {
            return shown != null && IsAdded(shown.jsonKey) ? ShortName(shown.mountName) : otherwise;
        }

        /// <summary>"FQ-102 Hydra (A2A)" is "HYDRA A2A" and "Q-4D (Strike)" is "Q-4D STRIKE".</summary>
        internal static string ShortName(string name)
        {
            return name.Replace("FQ-102 ", "").Replace("(", "").Replace(")", "").ToUpperInvariant();
        }

        private static bool IsAdded(string key)
        {
            return Hammerheads.Contains(key) || Hydras.Contains(key) || Mantises.Contains(key) || ComesBack(key);
        }
    }
}
