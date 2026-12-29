using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using HarmonyLib;
using NuclearOption.SavedMission;
using UnityEngine;
using Object = UnityEngine.Object;

namespace ModpackBalance
{
    /// <summary>
    /// A bomber's choice of bombs and missiles for the three bays of the BG-280 Bastion, which its mod only gives the
    /// GBM-500LR and guns. Every weapon comes as one full load per bay. The bays also get short names, and the aircraft gets
    /// ready-made loadouts: without them the AI takes off with empty bays.
    /// </summary>
    internal static class BastionRacks
    {
        internal const string Bastion = "jp_bg280_bomber";

        /// <summary>The bays from front to back, by the mod's name and by ours. They are the first three stations.</summary>
        internal static readonly string[] OldNames = { "Forward Weapons Magazine", "Centre Weapons Magazine", "Aft Weapons Magazine" };
        internal static readonly string[] NewNames = { "Forward Bay", "Centre Bay", "Aft Bay" };
        private const int Centre = 1;

        /// <summary>
        /// The mod's own options that stay out of the lists: the GBM-500LR a second time, 32 instead of 120. Each leads to the full load.
        /// </summary>
        internal static readonly Dictionary<string, string> Replaced = new Dictionary<string, string>
        {
            ["jp_bg280_gbm32"] = "jp_bg280_gbm_magazine1",
            ["jp_bg280_gbm_magazine3_32"] = "jp_bg280_gbm_magazine3"
        };

        /// <summary>The howitzer's 0.5 kt shell. Never offered, whatever the aircraft's other nuclear weapons are.</summary>
        internal const string NuclearShell = "jp_bg280g_155n";

        /// <summary>
        /// The free room in a bay, seen from its hardpoint, in metres: half its width, its floor and its ceiling. Measured on the
        /// mod's model, with a hand's breadth left. The doors slide out of the way, so everything can fall straight down.
        /// </summary>
        internal const float HalfWidth = 2.85f, Floor = -1.7f, Ceiling = 2.03f;

        /// <summary>Half the length of the front and rear bay, and of the longer one between them.</summary>
        internal const float HalfLengthEnds = 4.6f, HalfLengthCentre = 5.8f;

        /// <summary>The most that one bay carries, in tonnes: the full load of GBM-500LR that the mod's author put there.</summary>
        internal const float TonnesEnds = 60f, TonnesCentre = 90f;

        /// <summary>From the hardpoint down to where the top of a weapon is clear of the hull.</summary>
        private const float Clear = -4.05f;

        /// <summary>The space left between two weapons.</summary>
        private static readonly Vector3 Gap = new Vector3(0.12f, 0.1f, 0.15f);

        private const float FallSpeed = 9f;

        internal sealed class Load
        {
            /// <summary>Part of the keys of its racks, which saved loadouts and missions refer to.</summary>
            internal readonly string Name;

            /// <summary>An existing bay rack, whose first weapon is copied.</summary>
            internal readonly string Donor;

            /// <summary>The weapon's body with folded wings, in metres, and its middle seen from its own origin.</summary>
            internal readonly Vector3 Size, Middle;

            /// <summary>Weapons side by side, behind each other and on top of each other.</summary>
            internal readonly Vector3Int Ends, Centre;

            internal Load(string name, string donor, Vector3 low, Vector3 high, Vector3Int ends, Vector3Int centre)
            {
                Name = name;
                Donor = donor;
                Size = high - low;
                Middle = (low + high) / 2f;
                Ends = ends;
                Centre = centre;
            }

            internal Vector3Int Grid(int bay) => bay == BastionRacks.Centre ? Centre : Ends;

            /// <summary>The front and rear bay share a rack, and all three do if the centre one holds no more.</summary>
            internal string Key(int bay) => "mpb_bastion_" + Name + (Grid(bay) == Ends ? "" : "_centre");
        }

        private static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);
        private static Vector3Int N(int across, int along, int layers) => new Vector3Int(across, along, layers);

        /// <summary>
        /// Sizes were measured on the weapons' models. A bay that is not full to the roof keeps the total near that of the
        /// Praetor's four bays. The nuclear ones are only made if the aircraft may carry them, see <see cref="UnitTables.NoNuclear"/>.
        /// </summary>
        internal static readonly Load[] All =
        {
            new Load("pab125", "bomb_125_internalx2", V(-0.103f, -0.101f, -0.834f), V(0.103f, 0.12f, 0.833f), N(8, 3, 5), N(9, 4, 5)),
            new Load("pab250", "bomb_250_internal", V(-0.143f, -0.143f, -1.141f), V(0.143f, 0.157f, 1.11f), N(8, 3, 5), N(10, 4, 5)),
            new Load("pab250lr", "bomb_250_glide_internal", V(-0.142f, -0.137f, -1.141f), V(0.142f, 0.201f, 1.11f), N(8, 3, 5), N(10, 4, 5)),
            new Load("gpo500", "bomb_500_internal", V(-0.21f, -0.21f, -1.367f), V(0.21f, 0.227f, 1.364f), N(8, 3, 4), N(8, 4, 4)),
            new Load("demolition", "bomb_demolition_internal", V(-0.58f, -0.58f, -3.777f), V(0.58f, 0.58f, 4.41f), N(2, 1, 1), N(3, 1, 1)),
            new Load("pab3000lr", "aryx_wep_glidebomb_3000_single_internal", V(-0.482f, -0.453f, -2.049f), V(0.482f, 0.541f, 2.015f), N(4, 2, 1), N(4, 2, 2)),
            new Load("auger", "bomb_penetrator1_internalx2", V(-0.244f, -0.244f, -2.319f), V(0.244f, 0.254f, 2.325f), N(9, 1, 4), N(6, 2, 4)),
            new Load("agm68", "AGM_heavy_internal", V(-0.247f, -0.247f, -1.167f), V(0.247f, 0.247f, 1.304f), N(8, 3, 3), N(8, 4, 3)),
            new Load("arad116", "ARM1_internalx2", V(-0.258f, -0.258f, -2.205f), V(0.258f, 0.258f, 2.237f), N(6, 2, 3), N(6, 2, 3)),
            new Load("agm99", "AShM2_internal_single", V(-0.295f, -0.188f, -1.896f), V(0.295f, 0.182f, 1.893f), N(8, 2, 4), N(8, 2, 6)),
            new Load("ashm300", "AShM1_internal", V(-0.451f, -0.313f, -1.951f), V(0.452f, 0.341f, 1.968f), N(5, 2, 4), N(5, 2, 5)),
            new Load("tusko", "AShM3_internalx2", V(-0.288f, -0.288f, -1.932f), V(0.288f, 0.288f, 1.934f), N(6, 2, 3), N(7, 2, 4)),
            new Load("nemesis", NemesisRacks.Donor, NemesisRacks.Middle - NemesisRacks.Size / 2f, NemesisRacks.Middle + NemesisRacks.Size / 2f, N(4, 1, 3), N(5, 1, 4)),
            new Load("almc450", "CruiseMissile1_internal", V(-0.399f, -0.427f, -2.446f), V(0.399f, 0.29f, 1.985f), N(5, 2, 3), N(5, 2, 3)),
            new Load("piledriver", "BallisticMissile1_internalx2", V(-0.425f, -0.425f, -3.53f), V(0.425f, 0.425f, 3.445f), N(4, 1, 2), N(4, 1, 2)),
            new Load("gpon15", "nuclearBomb1_internal", V(-0.185f, -0.185f, -2.018f), V(0.185f, 0.185f, 1.584f), N(6, 2, 2), N(6, 3, 2)),
            new Load("gpon250", "nuclearBomb1_strategic_internal", V(-0.185f, -0.185f, -2.018f), V(0.185f, 0.185f, 1.584f), N(6, 2, 2), N(6, 3, 2)),
            new Load("alnd4", "CruiseMissile20kt_internalx2", V(-0.478f, -0.333f, -3.21f), V(0.465f, 0.631f, 3.057f), N(3, 1, 2), N(3, 1, 2)),
            new Load("piledriver20kt", "BallisticMissile1_tacNuke_internalx2", V(-0.425f, -0.425f, -3.53f), V(0.425f, 0.425f, 3.445f), N(4, 1, 2), N(4, 1, 2))
        };

        /// <summary>A named loadout: what the three bays hold. The guns and the wings are the same in all of them.</summary>
        internal sealed class Preset
        {
            internal readonly string Name;
            internal readonly string[] Bays;

            /// <summary>The AI flies bombing runs. It can't circle a target, so the gunship is for players.</summary>
            internal readonly bool ForAi;

            internal Preset(string name, bool forAi, params string[] bays)
            {
                Name = name;
                ForAi = forAi;
                Bays = bays;
            }
        }

        /// <summary>The first one is what a player starts with. A bay's weapon is the name of a load, or the key of one of the mod's own guns.</summary>
        internal static readonly Preset[] Presets =
        {
            new Preset("Carpet bombing", true, "gpo500", "gpo500", "gpo500"),
            new Preset("Tank hunting", true, "agm68", "pab250lr", "agm68"),
            new Preset("Cruise missile strike", true, "almc450", "pab250lr", "almc450"),
            new Preset("Anti-ship", true, "arad116", "ashm300", "arad116"),
            new Preset("Gunship", false, "jp_bg280g_30x2", "jp_bg280g_57", "jp_bg280g_155")
        };

        /// <summary>The guns against missiles, by station.</summary>
        private static readonly Dictionary<string, string> Guns = new Dictionary<string, string>
        {
            ["Dorsal Forward Defense"] = "jp_superheavy_ciws35",
            ["Dorsal Aft Defense"] = "jp_superheavy_ciws35",
            ["Sky Sentry 20 mm Flanks"] = "jp_superheavy_ciws20"
        };

        private static readonly AccessTools.FieldRef<Weapon, Hardpoint> HardpointOf = AccessTools.FieldRefAccess<Weapon, Hardpoint>("hardpoint");
        private static readonly AccessTools.FieldRef<BayDoor, float> OpenSpeed = AccessTools.FieldRefAccess<BayDoor, float>("openSpeed");
        private static readonly AccessTools.FieldRef<BayDoor, float> OpenAmount = AccessTools.FieldRefAccess<BayDoor, float>("openAmount");

        /// <summary>The time a bay's next weapon may leave.</summary>
        private static readonly ConditionalWeakTable<BayDoor, StrongBox<float>> nextRelease = new ConditionalWeakTable<BayDoor, StrongBox<float>>();

        /// <summary>The doors open in this many seconds. The mod takes over eight, which is a long wait at bombing speed.</summary>
        internal const float DoorSeconds = 3.5f;
        private const float DoorMargin = 0.1f, Spacing = 0.12f, HoldOpen = 3f;

        internal static void Install(Harmony harmony)
        {
            harmony.Patch(AccessTools.DeclaredMethod(typeof(MountedMissile), nameof(MountedMissile.Fire)),
                prefix: new HarmonyMethod(typeof(BastionRacks), nameof(BeforeFire)), postfix: new HarmonyMethod(typeof(BastionRacks), nameof(AfterFire)));
        }

        /// <summary>
        /// The places of a load in a bay, from the bottom layer up. That is also the order of release, so that nothing falls
        /// onto another weapon. Within a layer it goes from the middle outwards, which keeps the aircraft level.
        /// </summary>
        internal static List<Vector3> Places(Load load, int bay)
        {
            Vector3Int grid = load.Grid(bay);
            Vector3 pitch = load.Size + Gap;
            var places = new List<Vector3>();
            for (int layer = 0; layer < grid.z; layer++)
                foreach (int column in Enumerable.Range(0, grid.x).OrderBy(i => Math.Abs(i - (grid.x - 1) / 2f)))
                    for (int row = 0; row < grid.y; row++)
                        places.Add(new Vector3((column - (grid.x - 1) / 2f) * pitch.x, Floor + load.Size.y / 2f + layer * pitch.y, (row - (grid.y - 1) / 2f) * pitch.z));
            return places;
        }

        /// <summary>How far a weapon falls inside the aircraft before it is let go below the hull.</summary>
        internal static float Fall(Load load, Vector3 place) => place.y + load.Size.y / 2f - Clear;

        /// <summary>
        /// Adds the racks, names and loadouts. Returns how many options were added. Safe to repeat: mods finish their weapons at
        /// different times while the game loads.
        /// </summary>
        internal static int AddOptions(Encyclopedia book)
        {
            AircraftDefinition definition = book.aircraft.FirstOrDefault(a => a != null && a.jsonKey == Bastion);
            if (definition == null || definition.unitPrefab == null || Encyclopedia.WeaponLookup == null || book.IndexLookup == null) return 0;
            if (!definition.unitPrefab.TryGetComponent(out Aircraft aircraft) || aircraft.weaponManager == null) return 0;
            HardpointSet[] stations = aircraft.weaponManager.hardpointSets;
            if (stations == null || stations.Length < NewNames.Length) return 0;
            // A new version of the mod may move its bays. Its own weapons are then all there is, rather than bombs in the wrong place.
            for (int bay = 0; bay < NewNames.Length; bay++)
                if (stations[bay]?.weaponOptions == null || (stations[bay].name != OldNames[bay] && stations[bay].name != NewNames[bay])) return 0;

            int added = 0;
            for (int bay = 0; bay < NewNames.Length; bay++)
            {
                stations[bay].name = NewNames[bay];
                foreach (Load load in All)
                {
                    WeaponMount mount = Find(book, load, bay);
                    if (mount == null || stations[bay].weaponOptions.Contains(mount)) continue;
                    stations[bay].weaponOptions.Add(mount);
                    added++;
                }
                foreach (WeaponMount drones in BastionDrones.Racks(book).Where(drones => !stations[bay].weaponOptions.Contains(drones)))
                {
                    stations[bay].weaponOptions.Add(drones);
                    added++;
                }
            }
            if (added > 0) AddLoadouts(definition.aircraftParameters, stations);
            return added;
        }

        private static WeaponMount Find(Encyclopedia book, Load load, int bay)
        {
            string key = load.Key(bay);
            if (Encyclopedia.WeaponLookup.TryGetValue(key, out WeaponMount known) && known != null) return known;
            if (!Encyclopedia.WeaponLookup.TryGetValue(load.Donor, out WeaponMount donor) || donor == null || donor.prefab == null) return null;
            MountedMissile weapon = donor.prefab.GetComponentInChildren<MountedMissile>(true);
            if (weapon == null || weapon.info == null) return null;
            if (UnitTables.NoNuclear.Contains(Bastion) && Loadouts.IsNuclear(weapon.info)) return null;
            return RackBuilder.Register(book, RackBuilder.Build(key, weapon, load.Middle, Places(load, bay), place => Fall(load, place), FallSpeed));
        }

        /// <summary>Leaves loadouts alone that the mod's author made, should a later version bring some.</summary>
        private static void AddLoadouts(AircraftParameters parameters, HardpointSet[] stations)
        {
            if (parameters == null) return;
            if (Empty(parameters.DefaultPlayerLoadout)) parameters.DefaultPlayerLoadout = Make(Presets[0], stations);
            if (parameters.StandardLoadouts == null || parameters.StandardLoadouts.All(standard => standard == null || Empty(standard.loadout)))
                parameters.StandardLoadouts = Presets.Select(preset => new StandardLoadout
                {
                    Name = preset.Name, disabled = !preset.ForAi, loadout = Make(preset, stations), FuelRatio = 0.6f
                }).ToArray();
        }

        private static bool Empty(Loadout loadout) => loadout == null || loadout.mounts.All(mount => mount.WeaponMount == null);

        private static Loadout Make(Preset preset, HardpointSet[] stations)
        {
            var mounts = new List<Loadout.Mount>();
            for (int i = 0; i < stations.Length; i++)
            {
                string key = null;
                if (i < preset.Bays.Length) key = All.FirstOrDefault(load => load.Name == preset.Bays[i])?.Key(i) ?? preset.Bays[i];
                else if (stations[i]?.name != null) Guns.TryGetValue(stations[i].name, out key);
                WeaponMount mount = key != null ? stations[i].weaponOptions?.FirstOrDefault(option => option != null && option.jsonKey == key) : null;
                mounts.Add(mount != null ? new Loadout.Mount(mount) : Loadout.Mount.Empty);
            }
            return ReadyLoadouts.Copyable(new Loadout(mounts));
        }

        /// <summary>
        /// When a weapon leaves that is fired now. Several can be fired while the doors still open, and they must not all
        /// leave in the moment the doors are.
        /// </summary>
        internal static float ReleaseTime(float now, float openAmount, float openSpeed, float next)
        {
            float doors = openAmount < 1f ? (1f - openAmount) / openSpeed + DoorMargin : 0f;
            return Math.Max(now + doors, next);
        }

        private static void BeforeFire(MountedMissile __instance, out float __state)
        {
            __state = __instance.ammo > 0 && IsOurs(__instance) ? Wait(__instance) : -1f;
            if (__state >= 0f) RackBuilder.RailDelay(__instance) = __state;
        }

        private static void AfterFire(MountedMissile __instance, float __state)
        {
            if (__state >= 0f) KeepOpen(__instance, __state);
        }

        /// <summary>How long a weapon fired now has to wait for its bay's doors and for the one before it; less than 0 without doors.</summary>
        internal static float Wait(Weapon weapon, float spacing = Spacing)
        {
            BayDoor[] doors = HardpointOf(weapon)?.bayDoors;
            if (doors == null) return -1f;
            float now = Time.timeSinceLevelLoad, release = now;
            foreach (BayDoor door in doors)
            {
                if (door == null) continue;
                OpenSpeed(door) = Math.Max(OpenSpeed(door), 1f / DoorSeconds);
                release = ReleaseTime(release, OpenAmount(door), OpenSpeed(door), nextRelease.GetOrCreateValue(door).Value);
            }
            foreach (BayDoor door in doors)
                if (door != null) nextRelease.GetOrCreateValue(door).Value = release + spacing;
            return release - now;
        }

        /// <summary>The game opens the doors for a fixed time. They stay open until this weapon is out.</summary>
        internal static void KeepOpen(Weapon weapon, float seconds)
        {
            foreach (BayDoor door in HardpointOf(weapon).bayDoors)
                if (door != null) door.OpenDoor(seconds + HoldOpen);
        }

        private static bool IsOurs(MountedMissile weapon) => weapon.name.StartsWith("mpb_bastion_", StringComparison.Ordinal);
    }
}
