using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection.Emit;
using HarmonyLib;
using UnityEngine;

namespace ModpackBalance
{
    /// <summary>
    /// Offers more of the installed drones on aircraft that already launch the Q-4D from a bay or pylon. The FQ-102 Hydra
    /// was made to hang below a wing, so on these aircraft it takes the place and the release of the Q-4D instead.
    /// </summary>
    internal static class DroneBays
    {
        internal const string Transport = "C31F_Transport";

        /// <summary>The other Q-4D types. They have the same shape and rail as the game's own two.</summary>
        internal static readonly string[] Hammerheads =
        {
            "Aryx_UCAV1_internal_Fighter", "Aryx_UCAV1_internal_Strike", "Aryx_UCAV1_internal_EWAR", "baanish_ucav1_karambit6"
        };

        /// <summary>One Hydra on a wing pylon.</summary>
        internal static readonly string[] Hydras = { "P_MiniDrone1_single_A2A", "P_MiniDrone1_single_A2G" };

        /// <summary>
        /// The aircraft, and the Q-4D racks that mark its drone stations. The first rack tells where a drone hangs. The
        /// bomber mods make their own copies of every Q-4D type, so those aircraft only miss the Hydra.
        /// </summary>
        internal static readonly Dictionary<string, string[]> Carriers = new Dictionary<string, string[]>
        {
            [Transport] = new[] { "UCAV1_internal_A2A" },
            ["Aryx_CargoPlane1"] = new[] { "UCAV1_internal_A2A" },
            ["baanish_centurion"] = new[] { "baanish_centurion_q4d_a2a_forward", "baanish_centurion_q4d_a2a_aft" },
            ["baanish_praetor"] = new[] { "baanish_centurion_q4d_a2a_forward" }
        };

        /// <summary>The start of the keys of the Q-4D classes that the C-75 Mothership mod adds.</summary>
        private const string MothershipClass = "Msp_UCAV1_";

        /// <summary>
        /// From where a Q-4D hangs to where a Hydra must hang so that both have the same centre, in metres. Measured from
        /// their models: from its own origin the Q-4D reaches 0.61 to 2.83 up, and the Hydra 0.20 to 1.65.
        /// </summary>
        internal static readonly Vector3 HydraOffset = new Vector3(0f, 0.8f, -0.63f);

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
                if (!Carriers.TryGetValue(definition.jsonKey, out string[] racks)) continue;
                if (definition.jsonKey == Transport && !TransportReady) continue;
                if (!definition.unitPrefab.TryGetComponent(out Aircraft aircraft) || aircraft.weaponManager == null) continue;
                bool ownCopies = racks[0] != "UCAV1_internal_A2A";
                foreach (HardpointSet station in aircraft.weaponManager.hardpointSets)
                    if (station?.weaponOptions != null && station.weaponOptions.Any(mount => mount != null && racks.Contains(mount.jsonKey)))
                        added += AddOptions(station.weaponOptions, ownCopies ? Hydras : Hammerheads.Concat(Hydras));
            }
            return added;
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
        internal static bool ComesBack(string key) => key != null && key.StartsWith(MothershipClass, StringComparison.Ordinal);

        /// <summary>
        /// Whether a station has drones that come back aboard, and this is one of another mod that would be lost. The
        /// Mothership only takes the game's own Q-4D back, and it has a class for each of the others' jobs.
        /// </summary>
        internal static bool IsLeftOut(WeaponMount[] options, WeaponMount mount)
        {
            return IsAdded(mount.jsonKey) && options.Any(other => ComesBack(other.jsonKey));
        }

        /// <summary>Runs before MountedUnit.AttachToHardpoint, which notes the position that a reload returns to.</summary>
        internal static void BeforeAttach(MountedUnit __instance, Aircraft aircraft, WeaponMount mount)
        {
            if (aircraft == null || mount == null || !Hydras.Contains(mount.jsonKey)) return;
            string key = aircraft.definition != null ? aircraft.definition.jsonKey : null;
            if (key == null || !Carriers.TryGetValue(key, out string[] racks)) return;
            if (!Encyclopedia.WeaponLookup.TryGetValue(racks[0], out WeaponMount rack) || rack == null || rack.prefab == null) return;
            MountedUnit model = rack.prefab.GetComponentInChildren<MountedUnit>(true);
            if (model == null) return;

            HideWingPylon(__instance.transform);
            __instance.transform.localPosition = model.transform.localPosition + HydraOffset;
            CopyRelease(model, __instance);
        }

        internal static void CopyRelease(MountedUnit from, MountedUnit to)
        {
            RailLength(to) = RailLength(from);
            RailSpeed(to) = RailSpeed(from);
            RailDelay(to) = RailDelay(from);
        }

        private static void HideWingPylon(Transform drone)
        {
            foreach (MeshRenderer part in drone.parent.GetComponentsInChildren<MeshRenderer>(true))
                if (!part.transform.IsChildOf(drone)) part.enabled = false;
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
            return Hammerheads.Contains(key) || Hydras.Contains(key);
        }
    }
}
