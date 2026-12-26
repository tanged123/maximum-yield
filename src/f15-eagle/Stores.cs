using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using NuclearOption.SavedMission;
using UnityEngine;

namespace F15Eagle
{
    /// <summary>
    /// What they carry. Both have a gun, one missile on each of four rails under the wings, and one heavy pylon under each wing.
    /// The strike version adds the stations of the conformal tanks, the plain one four missiles along the lower edges of the
    /// fuselage. The outermost wing pylons are the F-15EX's alone.
    /// </summary>
    internal static class Stores
    {
        // Station numbers of the plain version, also used by the stores page in the cockpit.
        internal const int Gun = 0, Front = 1, Rear = 2, Inner = 3, Heavy = 4, Outer = 5;

        private static readonly string[] AlongFuselage = { "F15EX_AAM2_single", "F15EX_AAM4_single", "F15EX_AAM1_single" };
        private static readonly string[] UnderWing = { "F15EX_WH_AAM2_double", "F15EX_WH_AAM4_double", "bomb_250_single", "bomb_500_single" };

        /// <summary>Where the model's pylons and racks are on the right side, and how far the aft racks tilt nose down.</summary>
        private static readonly Dictionary<string, (Vector3 Place, float Tilt)> Moved = new Dictionary<string, (Vector3, float)>
        {
            ["HP_CFT_Belly_F"] = (new Vector3(1.735f, -0.945f, 2.26f), 0f), ["HP_CFT_Belly_M"] = (new Vector3(1.735f, -0.945f, -0.24f), 0f),
            ["HP_CFT_Belly_R"] = (new Vector3(1.735f, -0.812f, -2.8f), 4.9f),
            ["HP_CFT_Side_F"] = (new Vector3(2.09f, -0.64f, 1.86f), 0f), ["HP_CFT_Side_M"] = (new Vector3(2.09f, -0.64f, -0.63f), 0f),
            ["HP_CFT_Side_R"] = (new Vector3(2.09f, -0.64f, -3.25f), 0f),
            ["HP_WingInner_"] = (new Vector3(2.41f, 0.018f, 0.53f), 0f), ["HP_WingHeavy_"] = (new Vector3(2.79f, -0.31f, 0.35f), 0f),
            ["HP_WingOuter_"] = (new Vector3(3.17f, 0.018f, 0.53f), 0f),
            // The F-15EX fires from under its belly. The model has the gun's port in the right wing root.
            ["F15EX_VentralGunMuzzle"] = (new Vector3(1.74f, 0.4f, 4.1f), 0f)
        };

        internal static void Apply(Aircraft aircraft, Variant variant)
        {
            WeaponManager weapons = aircraft.GetComponentInChildren<WeaponManager>(true);
            HardpointSet Ex(string name) => weapons.hardpointSets.Single(set => set.name == name);
            HardpointSet[] sets = variant.HasTanks
                ? new[] { Ex("Internal Cannon"), Ex("CFT Belly Fwd/Aft"), Ex("CFT Belly Mid"), Ex("CFT Side"), Ex("Wing Pylon Inner"), Ex("Wing Pylon Heavy"), Ex("Wing Pylon Outer") }
                : Plain(aircraft, Ex);
            for (int i = 0; i < sets.Length; i++)
                foreach (Hardpoint hardpoint in sets[i].hardpoints)
                {
                    hardpoint.HardpointIndex = i;
                    Move(aircraft, hardpoint.transform);
                }
            weapons.hardpointSets = sets;

            foreach (Transform pylon in aircraft.GetComponentsInChildren<Transform>(true).Where(thing => thing.name.StartsWith("OW_Pylon_", StringComparison.Ordinal)).ToArray())
                UnityEngine.Object.DestroyImmediate(pylon.gameObject);

            WeaponMount gun = sets[Gun].weaponOptions.First(option => option != null);
            StandardLoadout[] loadouts = variant.HasTanks ? StrikeLoadouts(gun) : PlainLoadouts(gun);
            AircraftParameters parameters = ((Unit)aircraft).definition is AircraftDefinition definition ? definition.aircraftParameters : throw new InvalidOperationException("no definition");
            parameters.StandardLoadouts = loadouts;
            parameters.DefaultPlayerLoadout = loadouts[0].loadout.Clone();
        }

        private static HardpointSet[] Plain(Aircraft aircraft, Func<string, HardpointSet> ex)
        {
            Dictionary<string, AeroPart> parts = Airframe.PartsOf(aircraft);
            var sets = new HardpointSet[6];
            sets[Gun] = ex("Internal Cannon");
            sets[Front] = Fuselage("Fuselage Front", "intake", new Vector3(1.47f, -0.73f, 2f));
            sets[Rear] = Fuselage("Fuselage Rear", "gearbay", new Vector3(1.37f, -0.74f, -2.1f));
            sets[Inner] = ex("Wing Pylon Inner");
            sets[Heavy] = ex("Wing Pylon Heavy");
            sets[Heavy].weaponOptions = Options(UnderWing);
            sets[Outer] = ex("Wing Pylon Outer");
            return sets;

            HardpointSet Fuselage(string name, string part, Vector3 right) => new HardpointSet
            {
                name = name,
                hardpoints = new List<Hardpoint> { Corner(aircraft, parts[part + "_L"], right, -1), Corner(aircraft, parts[part + "_R"], right, 1) },
                weaponOptions = Options(AlongFuselage),
                precludingHardpointSets = new List<byte>()
            };
        }

        private static StandardLoadout[] PlainLoadouts(WeaponMount gun) => new[]
        {
            Loadout("Air Superiority", gun, "F15EX_AAM2_single", "F15EX_AAM2_single", "F15EX_AAM4_single", null, "F15EX_AAM3_single"),
            Loadout("Long Range Intercept", gun, "F15EX_AAM4_single", "F15EX_AAM4_single", "F15EX_AAM2_single", "F15EX_WH_AAM4_double", "F15EX_AAM3_single"),
            Loadout("Light Strike", gun, "F15EX_AAM2_single", "F15EX_AAM2_single", "F15EX_AAM3_single", "bomb_500_single", "F15EX_AAM3_single")
        };

        /// <summary>The F-15EX's own, without its outermost pylons. Strike comes first, because that is what this one is for.</summary>
        private static StandardLoadout[] StrikeLoadouts(WeaponMount gun) => new[]
        {
            Loadout("Heavy Strike", gun, "F15EX_bomb_250_single", "F15EX_bomb_250_single", "F15EX_bomb_250_single", "F15EX_AAM2_single", "AGM_heavy_single", "F15EX_AAM3_single"),
            Loadout("SEAD / Precision", gun, "F15EX_bomb_250_glide_single", "F15EX_bomb_250_glide_single", "F15EX_bomb_250_glide_single", "F15EX_AAM2_single", "ARM1_single", "F15EX_AAM3_single"),
            Loadout("Anti-Ship Strike", gun, "AAM2_single", null, null, "F15EX_AAM2_single", "AShM1_single", "F15EX_AAM3_single"),
            Loadout("Air Defence", gun, "AAM2_double", null, null, "F15EX_AAM4_single", null, "F15EX_AAM3_single")
        };

        /// <summary>Hangs a station of the F-15EX where the model has it. How it is turned stays, but for the aft racks.</summary>
        private static void Move(Aircraft aircraft, Transform point)
        {
            KeyValuePair<string, (Vector3 Place, float Tilt)> move = Moved.FirstOrDefault(entry => point.name.StartsWith(entry.Key, StringComparison.Ordinal));
            if (move.Key == null) return;
            (Vector3 place, float tilt) = move.Value;
            point.position = aircraft.transform.TransformPoint(point.name.EndsWith("L", StringComparison.Ordinal) ? -place.x : place.x, place.y, place.z);
            if (tilt != 0f) point.rotation = aircraft.transform.rotation * Quaternion.Euler(tilt, 0f, 0f);
        }

        /// <summary>A missile on the lower corner of the fuselage, turned so that it hangs outwards and down.</summary>
        private static Hardpoint Corner(Aircraft aircraft, AeroPart part, Vector3 place, int side)
        {
            var point = new GameObject("F15_Missile_" + part.name) { layer = part.gameObject.layer };
            point.transform.SetParent(part.transform, false);
            point.transform.SetPositionAndRotation(aircraft.transform.TransformPoint(place.x * side, place.y, place.z), aircraft.transform.rotation * Quaternion.Euler(0f, 0f, 45f * side));
            point.transform.localScale = Vector3.one;
            var hardpoint = new Hardpoint
            {
                transform = point.transform, part = part, bayDoors = Array.Empty<BayDoor>(), doorOpenDuration = 0f,
                BuiltInWeapons = Array.Empty<Weapon>(), BuiltInTurrets = Array.Empty<Turret>()
            };
            var pylons = AccessTools.Field(typeof(Hardpoint), "pylonOptions");
            pylons.SetValue(hardpoint, Array.CreateInstance(pylons.FieldType.GetElementType(), 0));
            return hardpoint;
        }

        /// <summary>The first choice is always to leave the station empty.</summary>
        private static List<WeaponMount> Options(IEnumerable<string> keys) => keys.Select(Mount).Prepend(null).ToList();

        private static WeaponMount Mount(string key)
        {
            if (key == null) return null;
            return Encyclopedia.WeaponLookup.TryGetValue(key, out WeaponMount mount) && mount != null ? mount : throw new InvalidOperationException($"no weapon named {key}");
        }

        private static StandardLoadout Loadout(string name, WeaponMount gun, params string[] stations) => new StandardLoadout
        {
            Name = name, disabled = false, FuelRatio = 1f,
            loadout = new Loadout(stations.Select(Mount).Prepend(gun).Select(NuclearOption.SavedMission.Loadout.Mount.FromWeaponMountSafe).ToList())
        };
    }
}
