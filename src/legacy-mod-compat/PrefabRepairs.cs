using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using NuclearOption.SavedMission;
using UnityEngine;
using UnityEngine.Experimental.Rendering;

namespace LegacyModCompat
{
    /// <summary>Fills in prefab fields that 0.35 added or renamed, borrowing sounds and icons from a vanilla aircraft.</summary>
    internal static class PrefabRepairs
    {
        private sealed class AircraftFix
        {
            public string JsonKey;
            /// <summary>Prefab name of the vanilla aircraft whose 3D HUD and warnings are borrowed, and its sounds.</summary>
            public string Donor;
            /// <summary>Another vanilla aircraft for the engine sounds and settings, when Donor has a different kind of engine.</summary>
            public string EngineDonor;
            /// <summary>The mod's 0.34 default loadout, one weapon mount asset name per hardpoint set.</summary>
            public string[] DefaultLoadout;
            /// <summary>
            /// What the AI flies with. The 0.34 lists no longer load, and an aircraft without any flies unarmed.
            /// </summary>
            public AiLoadout[] AiLoadouts = Array.Empty<AiLoadout>();
            /// <summary>Game weapons that a station should offer besides the mod's own, by station number and mount key.</summary>
            public Dictionary<int, string[]> ExtraWeapons = new Dictionary<int, string[]>();
            /// <summary>Its rudders or flaps ask for 20 or more solver steps too, although they have an anchor.</summary>
            public bool SoftSurfaces;
        }

        private sealed class AiLoadout
        {
            public string Name;
            public float Fuel;
            public string[] Mounts;
        }

        private static readonly AircraftFix[] AircraftFixes =
        {
            new AircraftFix
            {
                JsonKey = "1509_palafighter1",
                Donor = "Fighter1",
                DefaultLoadout = new[]
                {
                    "1509_25mm_Internal", "AGM_heavy_double", "AAM2_double", "AAM1_single", "AAM1_single", "AAM2_single",
                },
            },
            new AircraftFix
            {
                JsonKey = "kestrel",
                Donor = "SmallFighter1",
                DefaultLoadout = new[] { "gun_20mm_internal_500", "AAM2_double_internal", "AAM1_double", null },
            },
            new AircraftFix
            {
                JsonKey = "A10E_Thunderbolt",
                Donor = "trainer",
                EngineDonor = "CargoJet1",
                DefaultLoadout = new[]
                {
                    "A10E_gau8_1150", "AGM_heavy_single", "AGM_heavy_double", "Rocket2_4Podx3",
                    "AGM1_triple", "AAM3_double", "AAM3_double", "AGM_heavy_single",
                },
                // The mod's own three, unchanged.
                AiLoadouts = new[]
                {
                    new AiLoadout
                    {
                        Name = "All AGM", Fuel = 0.3f,
                        Mounts = new[]
                        {
                            "A10E_gau8_1150", "AGM_heavy_single", "AGM1_triple", "AGM_heavy_triple",
                            "AGM1_triple", "AAM3_double", "AGM_scanner1_double_compact", "AGM_heavy_single",
                        },
                    },
                    new AiLoadout
                    {
                        Name = "Kingpins", Fuel = 0.3f,
                        Mounts = new[]
                        {
                            "A10E_gau8_1150", "Rocket2_4Pod", "AGM1_triple", "Rocket2_4Podx3",
                            "AGM1_triple", "AAM3_double", "AGM_scanner1_double_compact", "Rocket2_4Pod",
                        },
                    },
                    new AiLoadout
                    {
                        Name = "Mixed bombing", Fuel = 0.3f,
                        Mounts = new[]
                        {
                            "A10E_gau8_1150", "bomb_penetrator1", "bomb_500_single", "bomb_glide1_triple",
                            "AGM1_triple", "AAM3_double", "AGM_scanner1_double_compact", "bomb_penetrator1",
                        },
                    },
                },
            },
            new AircraftFix
            {
                JsonKey = "AH31_Kukri",
                Donor = "AttackHelo1",
                DefaultLoadout = new[]
                {
                    "gun_20mmHE_1100_turret_kukri", "AGM1_quad", "RocketPod1_single", "IRMS1_single", "IRMS1_single",
                },
                // The mod has none, so these are ours: vanilla weapons and the mod's own turrets.
                AiLoadouts = new[]
                {
                    new AiLoadout
                    {
                        Name = "Anti-armour", Fuel = 0.5f,
                        Mounts = new[] { "gun_20mmHE_1100_turret_kukri", "AGM1_quad", "RocketPod1_single", "IRMS1_single", "IRMS1_single" },
                    },
                    new AiLoadout
                    {
                        Name = "Close support", Fuel = 0.5f,
                        Mounts = new[] { "gun_12.7mm_irm_turret_kukri", "RocketPod1_triple", "AGM1_double_compact", "IRMS1_single", "IRMS1_single" },
                    },
                },
            },
            new AircraftFix
            {
                JsonKey = "MiG21K",
                Donor = "Fighter1",
                DefaultLoadout = new[] { "gun_23mm_external", "AAM1_double", "AAM2_single", "AAM3_double" },
                // The mod's own. Its two nuclear ones are left out: a cheap fighter shouldn't start a nuclear war by itself.
                // Three racks it names aren't on its pylons, so the nearest that are take their place.
                AiLoadouts = new[]
                {
                    new AiLoadout
                    {
                        Name = "Balanced A2A", Fuel = 0.75f,
                        Mounts = new[] { "gun_23mm_external", "AAM1_double", "AAM2_single", "AAM3_double" },
                    },
                    new AiLoadout
                    {
                        Name = "Balanced A2G", Fuel = 0.75f,
                        Mounts = new[] { "gun_23mm_external", "AGM1_double", "bomb_125_double_line", "bomb_250_single" },
                    },
                    new AiLoadout
                    {
                        Name = "AGM", Fuel = 0.75f,
                        Mounts = new[] { "gun_23mm_external", "AGM_heavy_single", "AGM1_double_line", "AGM1_double" },
                    },
                    new AiLoadout
                    {
                        Name = "Bullet Hell", Fuel = 0.75f,
                        Mounts = new[] { "gun_23mm_external", "AAM2_double", "gun_20mm_pod", "gun_20mm_pod" },
                    },
                    new AiLoadout
                    {
                        Name = "Heavy Bombs", Fuel = 0.7f,
                        Mounts = new[] { "gun_23mm_external", "bomb_penetrator1", "bomb_500_single", "bomb_250_single" },
                    },
                },
            },
            // Only a player can fly it: no computer pilot knows its hover controls, so it has no AI loadouts.
            new AircraftFix
            {
                JsonKey = "PWMK1",
                Donor = "Multirole1",
                SoftSurfaces = true, // its four rudders have 24, its other surfaces 6
                DefaultLoadout = new[] { "gun_27mm_internal", "mount_RG_single", "mount_BML", "mount_RAM45D" },
            },
            new AircraftFix
            {
                JsonKey = "Su25_Frogfoot",
                Donor = "trainer",
                EngineDonor = "CargoJet1",
                DefaultLoadout = new[]
                {
                    "gun_ammo_35mm_720", "AGM_heavy_single", "bomb_250_single", "bomb_500_single", "bomb_500_single",
                    "AAM3_double", "AAM3_double",
                },
                // The mod offers bombs, one rocket pod and a single guided missile. These are what the A-10E has.
                ExtraWeapons = new Dictionary<int, string[]>
                {
                    [1] = new[] { "RocketPod1_single", "RocketPod1_triple", "AGM1_triple", "AGM_heavyx2", "bomb_250_triple", "bomb_500_double" },
                    [2] = new[] { "RocketPod1_single", "RocketPod1_triple", "AGM1_triple", "AGM_heavy_single", "bomb_250_triple" },
                    [3] = new[] { "RocketPod1_single", "AGM1_triple", "AGM_heavy_single", "bomb_250_single" },
                    [4] = new[] { "RocketPod1_single", "AGM1_single", "AGM_heavy_single", "bomb_250_single", "ECMPod1" },
                    [5] = new[] { "AAM3_single", "RocketPod1_single", "ECMPod1" },
                    [6] = new[] { "AAM3_single", "RocketPod1_single", "ECMPod1" },
                },
                // The mod's own, without the two that leave the inner pylons empty.
                AiLoadouts = new[]
                {
                    new AiLoadout
                    {
                        Name = "All AGM", Fuel = 0.3f,
                        Mounts = new[] { "gun_ammo_35mm_720", "AGM_heavy_single", "bomb_250_single", "bomb_500_single", "bomb_500_single", "AAM3_double", "AAM3_double" },
                    },
                    new AiLoadout
                    {
                        Name = "Kingpins", Fuel = 0.3f,
                        Mounts = new[] { "gun_ammo_35mm_720", "Rocket2_4Pod", "bomb_250_single", "bomb_500_single", "bomb_500_single", "AAM3_double", "AAM3_double" },
                    },
                    new AiLoadout
                    {
                        Name = "Mixed bombing", Fuel = 0.3f,
                        Mounts = new[] { "gun_ammo_35mm_720", "bomb_250_single", "bomb_500_single", "bomb_500_single", "bomb_500_single", "AAM3_double", "AAM3_double" },
                    },
                },
            },
        };

        /// <summary>
        /// Flare resistance of Multi-Missile's heat seekers. 0.35 renamed the setting, so the mod's own numbers, repeated
        /// here, are lost and the missiles would chase every flare. The game's own AAM1 has 2.1.
        /// </summary>
        private static readonly Dictionary<string, float> FlareRejection = new Dictionary<string, float>
        {
            ["aim_9m_addon"] = 2.4f,
            ["aim_9x_sidewinder"] = 4f,
            ["aim_9z_windwinder"] = 5.5f,
            ["aim_twoiris"] = 4.5f,
            ["k_30"] = 1.4f,
        };

        /// <summary>Key prefix used by both of phoenix15099's mods (ShipPack and KR-33).</summary>
        private const string PhoenixPrefix = "1509_";

        /// <summary>Key prefixes of the covered mods' own ships and vehicles. "Gen_" is General's GroundEx1.</summary>
        private static readonly string[] SurfaceUnitPrefixes = { PhoenixPrefix, "Gen_" };

        /// <summary>Key prefixes and suffix of the covered mods' own weapon mounts.</summary>
        private static readonly string[] MountPrefixes = { PhoenixPrefix, "A10E_", "mig21k_", "pwmk1_" };
        private const string KukriSuffix = "_kukri";

        /// <summary>
        /// GroundEx1 lists the Antlion's wreck as map scenery, but it is plain debris without a <see cref="Unit"/>. The
        /// game registers every listed prefab with the network at mission start and stops at the first that can't be.
        /// </summary>
        private const string AntlionWreck = "Gen_Antlion_Wreck";

        /// <summary>
        /// The small drone the ADF-11F launches. It is a copy of the game's Hammerhead with a new body and without its
        /// light switch, so the glows of the Hammerhead's lights stayed on where its larger wings and gear would be.
        /// </summary>
        private const string WeaponUav = "ADF11F_WeaponUAV";
        private static readonly string[] HammerheadGlows = { "navlight_L_effects", "navlight_R_effects", "gearLight_F_effects" };

        public static void Run()
        {
            Delist(AntlionWreck);
            Attempt(WeaponUav, RemoveStrayGlows);
            Attempt("the Antlion's height", LowerAntlion);

            foreach (AircraftFix fix in AircraftFixes)
            {
                if (!Encyclopedia.Lookup.TryGetValue(fix.JsonKey, out UnitDefinition unit)) continue;
                Attempt(fix.JsonKey, () => RepairAircraft((AircraftDefinition)unit, fix));
            }

            foreach (KeyValuePair<string, float> missile in FlareRejection)
            {
                if (!Encyclopedia.Lookup.TryGetValue(missile.Key, out UnitDefinition unit)) continue;
                Attempt(missile.Key, () => RepairSeeker(unit.unitPrefab.GetComponent<IRSeeker>(), missile.Value));
            }

            foreach (KeyValuePair<string, UnitDefinition> entry in Encyclopedia.Lookup)
            {
                if (!SurfaceUnitPrefixes.Any(p => entry.Key.StartsWith(p, StringComparison.Ordinal)) || !entry.Value.unitPrefab) continue;
                Attempt(entry.Key, () =>
                {
                    RepairRearmers(entry.Value.unitPrefab);
                    RepairGuns(entry.Value.unitPrefab);
                });
            }

            // Some ship of another mod has the same broken link, and its Rearmer.Awake throws when it spawns.
            foreach (ShipDefinition ship in Encyclopedia.i.ships)
            {
                if (!ship || !ship.unitPrefab) continue;
                if (RepairRearmers(ship.unitPrefab)) Plugin.Log.LogInfo($"Reconnected the supplies of {ship.jsonKey}");
                int unpainted = ship.unitPrefab.GetComponentsInChildren<ShipPart>(true).Count(ForgetMissingPaint);
                if (unpainted > 0) Plugin.Log.LogInfo($"{unpainted} parts of {ship.jsonKey} no longer paint damage on models that are missing");
            }

            Attempt("threat screens", RepairThreatScreens);

            foreach (KeyValuePair<string, WeaponMount> entry in Encyclopedia.WeaponLookup)
            {
                if (!MountPrefixes.Any(p => entry.Key.StartsWith(p, StringComparison.Ordinal))
                    && !entry.Key.EndsWith(KukriSuffix, StringComparison.Ordinal)) continue;
                if (!entry.Value.prefab) continue;
                Attempt(entry.Key, () => RepairGuns(entry.Value.prefab));
            }
        }

        /// <summary>
        /// Takes scenery that isn't a unit out of the game's lists. Vehicles that leave it behind when they die point at the
        /// prefab themselves. IndexLookup keeps it, because the numbers of all later entries depend on it.
        /// </summary>
        private static void RemoveStrayGlows()
        {
            if (!Encyclopedia.Lookup.TryGetValue(WeaponUav, out UnitDefinition unit)) return;
            int removed = 0;
            foreach (Transform child in unit.unitPrefab.GetComponentsInChildren<Transform>(true))
            {
                if (!HammerheadGlows.Contains(child.name) || !child.gameObject.activeSelf) continue;
                child.gameObject.SetActive(false);
                removed++;
            }
            Plugin.Log.LogInfo($"Switched off {removed} stray lights of {WeaponUav}");
        }

        private static void Delist(string key)
        {
            if (!Encyclopedia.Lookup.TryGetValue(key, out UnitDefinition found) || !(found is SceneryDefinition scenery)) return;
            if (scenery.unitPrefab && scenery.unitPrefab.GetComponent<Unit>()) return;
            Encyclopedia.i.scenery.Remove(scenery);
            Encyclopedia.Lookup.Remove(key);
            Plugin.Log.LogInfo($"Took {key} off the scenery list, because it isn't a unit");
        }

        /// <summary>
        /// The Antlion's wheels reach 3.71 m below its middle, but its definition says 4.5 m. The game puts a vehicle that
        /// stands still that far above the ground, so the Antlion hung 0.8 m in the air until it drove off.
        /// </summary>
        private static void LowerAntlion()
        {
            const float wrong = 4.5f, wheelsDown = 3.71f;
            if (!Encyclopedia.Lookup.TryGetValue("Gen_Antlion", out UnitDefinition antlion)) return;
            if (!Mathf.Approximately(antlion.spawnOffset.y, wrong)) return;
            antlion.spawnOffset.y = wheelsDown;
        }

        private static void Attempt(string name, Action repair)
        {
            try
            {
                repair();
                Plugin.Log.LogInfo($"Checked {name}");
            }
            catch (Exception ex)
            {
                Plugin.Log.LogError($"Repair of {name} failed: {ex}");
            }
        }

        // ---- Ships and emplacements ----

        /// <summary>0.35 renamed Rearmer.Unit to attachedUnit, so the link was lost and Rearmer.Awake would throw.</summary>
        /// <returns>Whether anything needed repair.</returns>
        private static bool RepairRearmers(GameObject prefab)
        {
            bool repaired = false;
            foreach (Rearmer rearmer in prefab.GetComponentsInChildren<Rearmer>(true))
            {
                if (rearmer.attachedUnit) continue;
                rearmer.attachedUnit = rearmer.GetComponentInParent<Unit>(true);
                repaired = true;
            }
            return repaired;
        }

        /// <summary>
        /// Two missile turrets of the ShipPack's battleships show their damage on models that aren't in the mod. The game fails there
        /// on every hit. The blast wave that hit the turret then starts over with it in every frame, and never reaches what comes
        /// after it on its list.
        /// </summary>
        /// <returns>Whether anything was missing.</returns>
        internal static bool ForgetMissingPaint(ShipPart part)
        {
            DamageMaterial paint = Get<DamageMaterial>(part, "damageMaterial");
            return paint?.renderers != null && paint.renderers.RemoveAll(renderer => !renderer) > 0;
        }

        /// <summary>0.35 added a separate effect for hitting concrete.</summary>
        private static void RepairGuns(GameObject prefab)
        {
            foreach (Gun gun in prefab.GetComponentsInChildren<Gun>(true))
            {
                GameObject ground = Get<GameObject>(gun, "impactEffectGround");
                if (!ground || Get<GameObject>(gun, "impactEffectConcrete")) continue;
                Set(gun, "impactEffectConcrete", FindConcreteVariant(ground) ?? ground);
            }
        }

        private static readonly Dictionary<GameObject, GameObject> ConcreteVariants = new Dictionary<GameObject, GameObject>();

        private static GameObject FindConcreteVariant(GameObject ground)
        {
            if (ConcreteVariants.TryGetValue(ground, out GameObject known)) return known;
            GameObject found = null;
            if (ground.name.EndsWith("_dirt", StringComparison.Ordinal))
            {
                string name = ground.name.Substring(0, ground.name.Length - "_dirt".Length) + "_concrete";
                found = Resources.FindObjectsOfTypeAll<GameObject>()
                    .FirstOrDefault(go => go.name == name && !go.transform.parent && !go.scene.IsValid());
            }
            return ConcreteVariants[ground] = found;
        }

        // ---- Missiles ----

        private static void RepairSeeker(IRSeeker seeker, float flareRejection)
        {
            if (Get<object>(seeker, "flareRejectionBase") is float current && current > 0f) return;
            Set(seeker, "flareRejectionBase", flareRejection);
            // Zero extra keeps the old behaviour: the same resistance for the whole flight.
            Set(seeker, "flareRejectionExtra", 0f);
            Set(seeker, "extraRejectionStartTime", 5f);
            Set(seeker, "extraRejectionEndTime", 10f);
        }

        // ---- Aircraft ----

        /// <summary>
        /// From this many solver steps on, <see cref="AeroPart.CreateJoints"/> makes a sprung hinge instead of a rigid
        /// joint, and reads the number as the hinge's stiffness. Aircraft made for that use thousands, and an anchor.
        /// </summary>
        private const int HingeFromIterations = 20;

        /// <summary>
        /// The MiG-21K and the Kukri ask for 20 or 30 steps to get a firmer joint. On 0.35 that made very soft hinges, so
        /// the MiG's whole tail bent and shook, and the Kukri's tail rotor, bays and shoulders hang on hinges too. Just
        /// below the limit they are rigid.
        /// </summary>
        private static void RepairJoints(Aircraft aircraft, bool softSurfaces)
        {
            int repaired = 0;
            foreach (AeroPart part in aircraft.GetComponentsInChildren<AeroPart>(true))
            {
                if (part.Joints == null) continue;
                foreach (PartJoint joint in part.Joints)
                {
                    if (joint.anchor && !softSurfaces || joint.solverIterations < HingeFromIterations) continue;
                    joint.solverIterations = HingeFromIterations - 1;
                    repaired++;
                }
            }
            if (repaired > 0) Plugin.Log.LogInfo($"Made {repaired} soft joints of {aircraft.name} rigid");
        }

        private static void RepairAircraft(AircraftDefinition definition, AircraftFix fix)
        {
            // First, because it needs nothing from the vanilla aircraft below.
            RepairJoints(definition.unitPrefab.GetComponent<Aircraft>(), fix.SoftSurfaces);

            AircraftDefinition donorDefinition = FindVanilla(fix.Donor);

            Aircraft aircraft = definition.unitPrefab.GetComponent<Aircraft>();
            Aircraft donor = donorDefinition.unitPrefab.GetComponent<Aircraft>();
            Aircraft engineDonor = fix.EngineDonor == null ? donor : FindVanilla(fix.EngineDonor).unitPrefab.GetComponent<Aircraft>();

            RepairFlightAudio(aircraft, engineDonor);
            RepairTurbojets(aircraft, engineDonor);
            RepairTurbofans(aircraft, engineDonor);
            RepairTurbines(aircraft, engineDonor);
            RepairAfterburners(aircraft, engineDonor);
            RepairGuns(aircraft.gameObject);
            RepairCanopyGlass(aircraft, donor);
            RepairWarningLights(aircraft, donor);
            AddWeapons(aircraft, fix);
            RepairParameters(definition.aircraftParameters, donorDefinition.aircraftParameters, aircraft, fix);
        }

        private static void AddWeapons(Aircraft aircraft, AircraftFix fix)
        {
            HardpointSet[] sets = aircraft.weaponManager.hardpointSets;
            foreach (KeyValuePair<int, string[]> station in fix.ExtraWeapons)
            {
                if (station.Key >= sets.Length) continue;
                List<WeaponMount> options = sets[station.Key].weaponOptions;
                foreach (string key in station.Value)
                {
                    if (options.Any(m => m && m.jsonKey == key)) continue;
                    if (Encyclopedia.WeaponLookup.TryGetValue(key, out WeaponMount mount)) options.Add(mount);
                    else Plugin.Log.LogWarning($"{fix.JsonKey}: the game has no weapon {key}");
                }
            }
        }

        internal static AircraftDefinition FindVanilla(string prefabName)
        {
            AircraftDefinition found = Encyclopedia.i.aircraft
                .FirstOrDefault(a => a && a.unitPrefab && a.unitPrefab.name == prefabName);
            return found ? found : throw new InvalidOperationException($"vanilla aircraft {prefabName} not found");
        }

        private static readonly string[] FlightAudioSources =
        {
            "turbineAirAudio", "intakeAirAudio", "intakeAirDistantAudio",
            "exhaustAirMaxAudio", "exhaustAirMinAudio", "exhaustAirDistantAudio",
        };

        private static readonly string[] FlightAudioSettings =
        {
            "turbineAirInteriorSound", "turbineAirExteriorSound", "turbineAirBasePitch", "turbineAirPitchRange", "flightSoundVolume",
        };

        private static void RepairFlightAudio(Aircraft aircraft, Aircraft donor)
        {
            if (Get<AudioSource>(aircraft, "distantAudio") || Get<AudioSource>(aircraft, "turbineAirAudio")) return;
            if (!(bool)Get<object>(donor, "useDirectionalAudio"))
            {
                // Helicopters have one far-away sound instead of separate ones for front and back.
                Set(aircraft, "distantAudio", CloneSource(Get<AudioSource>(donor, "distantAudio"), aircraft.gameObject));
                CopyFields(donor, aircraft, "flightSoundVolume");
                return;
            }
            foreach (string field in FlightAudioSources)
                Set(aircraft, field, CloneSource(Get<AudioSource>(donor, field), aircraft.gameObject));
            CopyFields(donor, aircraft, FlightAudioSettings);
            Set(aircraft, "nozzles", aircraft.GetComponentsInChildren<JetNozzle>(true));
            Set(aircraft, "useDirectionalAudio", true);
        }

        private static readonly string[] TurbojetAudioSettings =
        {
            "interiorSpoolSound", "exteriorSpoolSound", "turbineAudioBasePitch", "turbineAudioPitchRange", "turbineAudioVolume",
        };

        private static void RepairTurbojets(Aircraft aircraft, Aircraft donor)
        {
            Turbojet donorJet = donor.GetComponentInChildren<Turbojet>(true);
            foreach (Turbojet jet in aircraft.GetComponentsInChildren<Turbojet>(true))
            {
                if (Get<AudioSource>(jet, "turbineSpoolAudio")) continue;
                foreach (string field in new[] { "turbineSpoolAudio", "turbineIntakeAudio" })
                    Set(jet, field, CloneSource(Get<AudioSource>(donorJet, field), jet.gameObject));
                CopyFields(donorJet, jet, TurbojetAudioSettings);
            }
        }

        /// <summary>0.35 split the turbofan's one sound in two. The old source is left without a reader and must not keep playing.</summary>
        private static void RepairTurbofans(Aircraft aircraft, Aircraft donor)
        {
            Turbofan[] fans = aircraft.GetComponentsInChildren<Turbofan>(true);
            if (fans.Length == 0) return;
            Turbofan donorFan = donor.GetComponentInChildren<Turbofan>(true);
            foreach (Turbofan fan in fans)
            {
                if (Get<AudioSource>(fan, "turbineSpoolAudio")) continue;
                foreach (string field in new[] { "turbineSpoolAudio", "turbineIntakeAudio" })
                    Set(fan, field, CloneSource(Get<AudioSource>(donorFan, field), fan.gameObject));
                CopyFields(donorFan, fan, TurbojetAudioSettings);
            }
            SilenceUnusedEngineSounds(aircraft);
        }

        private static void SilenceUnusedEngineSounds(Aircraft aircraft)
        {
            var hosts = aircraft.GetComponentsInChildren<Turbofan>(true).Select(f => f.gameObject)
                .Concat(aircraft.GetComponentsInChildren<JetNozzle>(true).Select(n => n.gameObject));
            var used = new HashSet<AudioSource>(aircraft.GetComponentsInChildren<Turbofan>(true)
                .SelectMany(f => new[] { Get<AudioSource>(f, "turbineSpoolAudio"), Get<AudioSource>(f, "turbineIntakeAudio") }));
            foreach (AudioSource source in hosts.SelectMany(h => h.GetComponents<AudioSource>()))
            {
                if (used.Contains(source)) continue;
                source.playOnAwake = false;
                source.volume = 0f;
            }
        }

        /// <summary>0.35 made shaft engines lose power with height through a curve. An empty one means no power at all.</summary>
        private static void RepairTurbines(Aircraft aircraft, Aircraft donor)
        {
            TurbineEngine donorEngine = donor.GetComponentInChildren<TurbineEngine>(true);
            foreach (TurbineEngine engine in aircraft.GetComponentsInChildren<TurbineEngine>(true))
            {
                AnimationCurve curve = Get<AnimationCurve>(engine, "powerAltitudeCurve");
                if (curve == null || curve.length == 0) CopyFields(donorEngine, engine, "powerAltitudeCurve");
            }
        }

        private static readonly string[] AfterburnerAudioSettings = { "interiorSound", "exteriorSound", "afterburnerVolume" };

        private static void RepairAfterburners(Aircraft aircraft, Aircraft donor)
        {
            object donorBurner = donor.GetComponentsInChildren<JetNozzle>(true)
                .SelectMany(n => Get<Array>(n, "afterburners").Cast<object>()).FirstOrDefault();
            if (donorBurner == null) return;
            foreach (JetNozzle nozzle in aircraft.GetComponentsInChildren<JetNozzle>(true))
            {
                foreach (object burner in Get<Array>(nozzle, "afterburners"))
                {
                    if (Get<AudioSource>(burner, "distantSource")) continue;
                    // The old near source is replaced too: 0.35 expects sources that start playing on their own.
                    foreach (string field in new[] { "source", "distantSource" })
                        Set(burner, field, CloneSource(Get<AudioSource>(donorBurner, field), nozzle.gameObject));
                    CopyFields(donorBurner, burner, AfterburnerAudioSettings);
                }
            }
        }

        /// <summary>
        /// 0.35 added a terrain warning lamp and sound. The mods' cockpits have no lamp for it, so an invisible stand-in is
        /// used: the player hears the warning but sees no light.
        /// </summary>
        private static void RepairWarningLights(Aircraft aircraft, Aircraft donor)
        {
            CockpitWarningLights donorLights = donor.GetComponentInChildren<CockpitWarningLights>(true);
            foreach (CockpitWarningLights lights in aircraft.GetComponentsInChildren<CockpitWarningLights>(true))
            {
                if (!Get<AudioClip>(lights, "terrainWarningClip"))
                    CopyFields(donorLights, lights, "terrainWarningClip");
                if (Get<Renderer>(lights, "terrainWarningRenderer")) continue;

                // Use a bare object, so no other script mistakes the stand-in for its own renderer.
                GameObject host = aircraft.GetComponentsInChildren<Transform>(true)
                    .Select(t => t.gameObject).First(go => go.GetComponents<Component>().Length == 1);
                MeshRenderer lamp = host.AddComponent<MeshRenderer>();
                lamp.sharedMaterials = Get<Renderer[]>(lights, "lightRenderers")[0].sharedMaterials;
                lamp.enabled = false;
                Set(lights, "terrainWarningRenderer", lamp);
            }
        }

        private static readonly string[] ThreatScreenSymbols = { "iconPrefab", "pingPrefab", "missilePrefab", "radarUnitPrefab" };

        /// <summary>
        /// The A-10E's cockpit screen has no symbol for missiles and known radars. The game then throws on every radar
        /// warning, inside the radar's own update, and drops the other units' sightings of that update as well.
        /// Checked on every aircraft, because one such screen harms the whole battle.
        /// </summary>
        private static void RepairThreatScreens()
        {
            var screens = new List<KeyValuePair<string, TacScreen>>();
            foreach (AircraftDefinition definition in Encyclopedia.i.aircraft)
            {
                if (!definition || !definition.unitPrefab) continue;
                foreach (Cockpit cockpit in definition.unitPrefab.GetComponentsInChildren<Cockpit>(true))
                {
                    GameObject prefab = Get<GameObject>(cockpit, "tacScreenUIPrefab");
                    TacScreen screen = prefab ? prefab.GetComponent<TacScreen>() : null;
                    if (screen) screens.Add(new KeyValuePair<string, TacScreen>(definition.jsonKey, screen));
                }
            }

            TacScreen donor = screens.Select(s => s.Value)
                .FirstOrDefault(s => ThreatScreenSymbols.All(f => Get<GameObject>(s, f)));
            if (!donor) throw new InvalidOperationException("no aircraft has a complete threat screen");

            GraphicsFormat depthFormat = screens.Select(s => Get<RenderTexture>(s.Value, "renderTexture"))
                .Where(t => t).Select(t => t.depthStencilFormat)
                .FirstOrDefault(f => f != GraphicsFormat.None && SystemInfo.IsFormatSupported(f, GraphicsFormatUsage.Render));
            if (depthFormat == GraphicsFormat.None) Plugin.Log.LogWarning("No cockpit screen has a depth buffer to copy");

            foreach (KeyValuePair<string, TacScreen> screen in screens)
            {
                RepairScreenTexture(screen.Key, Get<RenderTexture>(screen.Value, "renderTexture"), depthFormat);
                string[] missing = ThreatScreenSymbols.Where(f => !Get<GameObject>(screen.Value, f)).ToArray();
                if (missing.Length == 0) continue;
                CopyFields(donor, screen.Value, missing);
                Plugin.Log.LogInfo($"Gave the threat screen of {screen.Key} its missing symbols: {string.Join(", ", missing)}");
            }
        }

        /// <summary>
        /// Unity 6 logs an error in every frame for a camera that draws to a texture without a depth buffer.
        /// The format comes from another aircraft's screen and must work on this graphics card: AMD cards have no
        /// D24_UNorm_S8_UInt, and with it the screen can't be created at all.
        /// </summary>
        private static void RepairScreenTexture(string aircraft, RenderTexture texture, GraphicsFormat depthFormat)
        {
            if (depthFormat == GraphicsFormat.None || !texture || texture.depthStencilFormat != GraphicsFormat.None) return;
            // The format can only change while the texture isn't in use.
            texture.Release();
            texture.depthStencilFormat = depthFormat;
            Plugin.Log.LogInfo($"Gave the cockpit screen of {aircraft} a depth buffer ({depthFormat})");
        }

        private static readonly string[] GlassTextures = { "_Transmission_Roughness", "_Transmission_Strength" };

        /// <summary>The 0.35 canopy shader reads two textures that older canopy materials do not have.</summary>
        private static void RepairCanopyGlass(Aircraft aircraft, Aircraft donor)
        {
            Material from = CanopyGlass(donor).FirstOrDefault();
            if (!from) return;
            foreach (Material glass in CanopyGlass(aircraft))
                foreach (string texture in GlassTextures)
                    if (!glass.GetTexture(texture)) glass.SetTexture(texture, from.GetTexture(texture));
        }

        private static IEnumerable<Material> CanopyGlass(Aircraft aircraft) =>
            aircraft.GetComponentsInChildren<Renderer>(true).SelectMany(r => r.sharedMaterials).Distinct()
                .Where(m => m && GlassTextures.All(m.HasProperty));

        private static readonly string[] RadarWarningFields =
        {
            "radarWarningDetected", "radarWarningNotDetected", "radarWarningTargeted",
            "physicalRadarWarningIconPrefab", "physicalJammingIconPrefab",
        };

        private static void RepairParameters(AircraftParameters parameters, AircraftParameters donor, Aircraft aircraft, AircraftFix fix)
        {
            if (!parameters.physicalHUDExtras) parameters.physicalHUDExtras = donor.physicalHUDExtras;

            RadarWarning donorWarning = donor.HUDExtras.GetComponentInChildren<RadarWarning>(true);
            if (parameters.HUDExtras)
                foreach (RadarWarning warning in parameters.HUDExtras.GetComponentsInChildren<RadarWarning>(true))
                    foreach (string field in RadarWarningFields)
                        if (!Get<UnityEngine.Object>(warning, field))
                            CopyFields(donorWarning, warning, field);

            // 0.35 sounds an alarm at low fuel.
            FuelGauge donorGauge = donor.HUDExtras.GetComponentInChildren<FuelGauge>(true);
            if (parameters.HUDExtras)
                foreach (FuelGauge gauge in parameters.HUDExtras.GetComponentsInChildren<FuelGauge>(true))
                    if (!Get<AudioClip>(gauge, "lowFuelClip"))
                        CopyFields(donorGauge, gauge, "lowFuelClip");

            if (fix.AiLoadouts.Length > 0 && !HasUsableAiLoadout(parameters))
                parameters.StandardLoadouts = fix.AiLoadouts.Select(l => new StandardLoadout
                {
                    Name = l.Name, FuelRatio = l.Fuel, loadout = BuildLoadout(aircraft, fix.JsonKey, l.Mounts),
                }).ToArray();

            // 0.35 replaced the "loadouts" list with DefaultPlayerLoadout.
            if (parameters.DefaultPlayerLoadout == null
                || parameters.DefaultPlayerLoadout.mounts.Count != aircraft.weaponManager.hardpointSets.Length)
                parameters.DefaultPlayerLoadout = BuildLoadout(aircraft, fix.JsonKey, fix.DefaultLoadout);
        }

        private static bool HasUsableAiLoadout(AircraftParameters parameters) =>
            parameters.StandardLoadouts != null
            && parameters.StandardLoadouts.Any(l => l?.loadout != null && l.loadout.mounts.Any(m => m.WeaponMount));

        /// <summary>Weapon mount asset names, one per hardpoint set, to a 0.35 loadout. Missing ones are left empty.</summary>
        private static Loadout BuildLoadout(Aircraft aircraft, string jsonKey, string[] wantedMounts)
        {
            HardpointSet[] sets = aircraft.weaponManager.hardpointSets;
            var mounts = new List<Loadout.Mount>();
            for (int i = 0; i < sets.Length; i++)
            {
                string wanted = i < wantedMounts.Length ? wantedMounts[i] : null;
                WeaponMount mount = wanted == null ? null : sets[i].weaponOptions.FirstOrDefault(m => m && m.name == wanted);
                if (wanted != null && !mount)
                    Plugin.Log.LogWarning($"{jsonKey}: weapon {wanted} is not available on {sets[i].name}, left empty");
                mounts.Add(Loadout.Mount.FromWeaponMountSafe(mount));
            }
            return new Loadout(mounts);
        }

        // ---- Helpers ----

        private static AudioSource CloneSource(AudioSource from, GameObject host)
        {
            AudioSource to = host.AddComponent<AudioSource>();
            to.clip = from.clip;
            to.outputAudioMixerGroup = from.outputAudioMixerGroup;
            to.playOnAwake = from.playOnAwake;
            to.loop = from.loop;
            to.mute = from.mute;
            to.volume = from.volume;
            to.pitch = from.pitch;
            to.priority = from.priority;
            to.panStereo = from.panStereo;
            to.spatialBlend = from.spatialBlend;
            to.spatialize = from.spatialize;
            to.reverbZoneMix = from.reverbZoneMix;
            to.dopplerLevel = from.dopplerLevel;
            to.spread = from.spread;
            to.velocityUpdateMode = from.velocityUpdateMode;
            to.bypassEffects = from.bypassEffects;
            to.bypassListenerEffects = from.bypassListenerEffects;
            to.bypassReverbZones = from.bypassReverbZones;
            to.minDistance = from.minDistance;
            to.maxDistance = from.maxDistance;
            to.rolloffMode = from.rolloffMode;
            if (from.rolloffMode == AudioRolloffMode.Custom)
                to.SetCustomCurve(AudioSourceCurveType.CustomRolloff, from.GetCustomCurve(AudioSourceCurveType.CustomRolloff));
            to.enabled = from.enabled;
            return to;
        }

        private static void CopyFields(object from, object to, params string[] fields)
        {
            foreach (string field in fields) Set(to, field, Get<object>(from, field));
        }

        private static T Get<T>(object target, string field) where T : class => Field(target, field).GetValue(target) as T;

        private static void Set(object target, string field, object value) => Field(target, field).SetValue(target, value);

        private static System.Reflection.FieldInfo Field(object target, string field) =>
            AccessTools.Field(target.GetType(), field)
            ?? throw new MissingFieldException(target.GetType().FullName, field);
    }
}
