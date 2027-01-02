using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;

namespace ModpackBalance
{
    /// <summary>
    /// Changes to the code of other mods, for what is not in a unit definition. If such a mod is missing,
    /// or a new version looks different, its part is skipped and the rest of this mod still works.
    /// </summary>
    internal static class OtherMods
    {
        private const float F35Cap = 0.05f;

        private static float perRack;
        private static bool baysFilled;

        internal static void Patch(Harmony harmony, Settings settings)
        {
            perRack = settings.F35PerWeapon;
            if (settings.F35ExternalWeapons)
                Try(harmony, "F-35A radar cross section cap", "F35A.Vector", "Driver", "Signature", transpiler: AccessTools.Method(typeof(OtherMods), nameof(UncapSignature)));
            if (settings.F35KeepInside)
                Try(harmony, "F-35A weapon bays", "F35A.Vector", "Driver", "KeepInside", postfix: AccessTools.Method(typeof(F35Bays), nameof(F35Bays.AfterKeepInside)));
            if (settings.MoreDrones) PatchTransport(harmony);
            Try(harmony, "missile pallets in cargo holds", "RapidDragon", "Carriers", "Allows", postfix: AccessTools.Method(typeof(LoadoutHooks), nameof(LoadoutHooks.AfterAllows)));
            if (settings.Phantom)
                Try(harmony, "F-4E side effects", "F4PhantomMod", "F4Loader", "CreateAndRegisterF4Phantom",
                    prefix: AccessTools.Method(typeof(Phantom), nameof(Phantom.BeforeCreate)), postfix: AccessTools.Method(typeof(Phantom), nameof(Phantom.AfterCreate)));
            if (settings.ClearNames)
                Try(harmony, "names in Equalizer's settings", "EqualizerMod", "EqualizerLogic", "ScanAircraft", prefix: AccessTools.Method(typeof(UnitNames), nameof(UnitNames.BeforeScan)));
            if (settings.ClearNames)
                Try(harmony, "Undertow's railgun shell in the encyclopedia", "Undertow", "EncyclopediaShowcase", "Start",
                    prefix: AccessTools.Method(typeof(NuclearNames), nameof(NuclearNames.BeforeShowcase)), postfix: AccessTools.Method(typeof(NuclearNames), nameof(NuclearNames.AfterShowcase)));
            if (settings.Flankers) Flankers.PatchFlares(harmony);
            if (settings.Boramae) Boramae.Patch(harmony, settings);
            if (settings.Lansha) Lansha.Patch(harmony);
            Try(harmony, "Centurion's rule for its jamming pods", "Centurion", "BayLoadoutRule", "OffersWingPods", postfix: AccessTools.Method(typeof(OtherMods), nameof(OnlyWingPods)));
            if (settings.NuclearDrone) PatchNuclearDrone(harmony);
            if (settings.FullMissileWarning)
                Try(harmony, "PL missile warning", "ErogeWeaponPack", "PackTerminalWarning", "RadarWarningRange", prefix: AccessTools.Method(typeof(OtherMods), nameof(NoHiddenRange)));
        }

        private static void PatchNuclearDrone(Harmony harmony)
        {
            const string mod = "VortexConventional";
            MethodInfo badge = AccessTools.Method(typeof(NuclearDrone), nameof(NuclearDrone.NoBadge));
            if (!Try(harmony, "FQ-20AN", mod, "AnBay", "Configure", prefix: AccessTools.Method(typeof(NuclearDrone), nameof(NuclearDrone.BeforeConfigure)))) return;
            Try(harmony, "FQ-20AN after its pilot leaves", mod, "Fq20FlightControl", "TryHandOffToAi", prefix: AccessTools.Method(typeof(NuclearDrone), nameof(NuclearDrone.BeforeHandOff)));
            Try(harmony, "FQ-20AN name in the hangar's list", mod, "AnBadge", "BindTile", prefix: badge);
            Try(harmony, "FQ-20AN name in the hangar", mod, "AnBadge", "BindTitle", prefix: badge);
        }

        /// <summary>The C-31F gets more drones only if its own drop bays accept them.</summary>
        private static void PatchTransport(Harmony harmony)
        {
            const string mod = "C31";
            DroneBays.TransportReady = Try(harmony, "C-31F drones", mod, "Payload", "IsDropKey", postfix: Drone(nameof(DroneBays.AcceptDrone)));
            if (!DroneBays.TransportReady) return;
            Try(harmony, "C-31F drone names", mod, "Payload", "Caption", postfix: Drone(nameof(DroneBays.NameDrone)));
            if (Try(harmony, "C-31F bay display", mod, "Payload", "Remaining", postfix: Drone(nameof(DroneBays.NoteRow))))
                Try(harmony, "C-31F bay display labels", mod, "C31Displays", "RefreshConfiguration", transpiler: Drone(nameof(DroneBays.LabelDrone)));
        }

        private static MethodInfo Drone(string name)
        {
            return AccessTools.Method(typeof(DroneBays), name);
        }

        /// <summary>
        /// The J-36's mod fills its weapon bays only when somebody opens the hangar. Asking it earlier lets the ready-made
        /// loadouts use the bays, for AI pilots too.
        /// </summary>
        internal static void FillBays(Encyclopedia book)
        {
            const string aircraft = "Eroge_J36_Yulong";
            try
            {
                Aircraft jet = book.aircraft.FirstOrDefault(definition => definition != null && definition.jsonKey == aircraft)?.unitPrefab?.GetComponent<Aircraft>();
                if (jet == null || baysFilled) return;
                baysFilled = true;
                MethodInfo fill = Find("Eroge.J36", "J36StockBayLoadouts", "Available");
                if (fill == null)
                {
                    Plugin.Log.LogInfo("J-36 weapon bays: filled by its mod when the hangar opens.");
                    return;
                }
                HardpointSet[] stations = jet.weaponManager.hardpointSets;
                foreach (HardpointSet station in stations) fill.Invoke(null, new object[] { station });
                Plugin.Log.LogInfo($"J-36 weapon bays: {stations.Count(station => station.name.EndsWith("bay", StringComparison.Ordinal) && station.weaponOptions.Count > 0)} filled.");
            }
            catch (Exception ex)
            {
                Plugin.Log.LogWarning($"J-36 weapon bays: not filled yet. {ex.GetBaseException().Message}");
            }
        }

        /// <summary>Patches one method and says whether that worked.</summary>
        internal static bool Try(Harmony harmony, string what, string assembly, string type, string method,
            MethodInfo prefix = null, MethodInfo postfix = null, MethodInfo transpiler = null)
        {
            try
            {
                MethodInfo target = Find(assembly, type, method);
                if (target == null)
                {
                    Plugin.Log.LogInfo($"{what}: not changed, its mod is missing or has a different version.");
                    return false;
                }
                harmony.Patch(target,
                    prefix: prefix == null ? null : new HarmonyMethod(prefix),
                    postfix: postfix == null ? null : new HarmonyMethod(postfix),
                    transpiler: transpiler == null ? null : new HarmonyMethod(transpiler));
                return true;
            }
            catch (Exception ex)
            {
                Plugin.Log.LogWarning($"{what}: not changed. {ex.GetBaseException().Message}");
                return false;
            }
        }

        private static MethodInfo Find(string assembly, string type, string method)
        {
            return AppDomain.CurrentDomain.GetAssemblies()
                .Where(loaded => loaded.GetName().Name.StartsWith(assembly, StringComparison.Ordinal))
                .SelectMany(AccessTools.GetTypesFromAssembly)
                .Where(candidate => candidate.Name == type)
                .Select(candidate => candidate.GetMethod(method, BindingFlags.Static | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
                .FirstOrDefault(found => found != null);
        }

        /// <summary>
        /// The mod computes min(cap, 0.001 + racks + damage), and MountRcs gives a rack's share from the size of what hangs on
        /// it: 0.001 to 0.005. This lifts the cap and gives every rack at least our own share.
        /// </summary>
        private static IEnumerable<CodeInstruction> UncapSignature(IEnumerable<CodeInstruction> instructions)
        {
            List<CodeInstruction> code = instructions.ToList();
            List<CodeInstruction> cap = code.Where(line => Loads(line, F35Cap)).ToList();
            List<int> rack = Enumerable.Range(0, code.Count).Where(i => code[i].operand is MethodInfo called && called.Name == "MountRcs" && called.ReturnType == typeof(float)).ToList();
            if (cap.Count != 1 || rack.Count != 1) throw new InvalidOperationException("Its formula has changed.");
            cap[0].operand = float.MaxValue;
            code.Insert(rack[0] + 1, CodeInstruction.Call(typeof(OtherMods), nameof(AtLeastOurs)));
            return code;
        }

        private static float AtLeastOurs(float rack) => Math.Max(rack, perRack);

        private static bool Loads(CodeInstruction line, float number)
        {
            return line.opcode == OpCodes.Ldc_R4 && line.operand is float value && value == number;
        }

        /// <summary>
        /// The Centurion's mod blocks every station that offers its jamming pods until the Centurion's radar dome is aboard. The
        /// J-16's mod hangs every mount in the game on its pylons, those pods too, so all five were blocked for good, for AI
        /// pilots as well. The Centurion's own station offers nothing but the pods.
        /// </summary>
        internal static void OnlyWingPods(HardpointSet set, ref bool __result)
        {
            if (__result) __result = set.weaponOptions.Count(mount => mount != null) == 1;
        }

        /// <summary>Null means "not a missile with a hidden warning" to the weapon pack.</summary>
        private static bool NoHiddenRange(ref float? __result)
        {
            __result = null;
            return false;
        }
    }
}
