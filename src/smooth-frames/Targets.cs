using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using BepInEx;
using HarmonyLib;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace SmoothFrames
{
    /// <summary>One measured method and the mod it belongs to.</summary>
    internal sealed class Target
    {
        public MethodBase Method;
        public string Mod, Name;
    }

    /// <summary>Finds the methods that run in every frame.</summary>
    internal static class Targets
    {
        public const string Game = "(the game's own scripts)";

        /// <summary>Methods to time as well, which are called by one of those that <see cref="Find"/> looks for.</summary>
        public static readonly List<MethodBase> Others = new List<MethodBase>();

        internal const BindingFlags Own = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;

        /// <summary>
        /// The game's own work that hides behind one Unity message: what the slow timers call, and the steps of the flight,
        /// ground and detection jobs.
        /// </summary>
        private static readonly (string Type, string[] Methods)[] Inside =
        {
            ("GroundVehicle", new[] { "CheckObstacles" }),
            ("Turret", new[] { "DatalinkTargetSearch", "FireSupportTargetSearch" }),
            ("FireControl", new[] { "HQTargetAssessment", "DistributeTurretTargets" }),
            ("Unit", new[] { "UpdateGridNow" }),
            ("Pilot", new[] { "SlowCheck_10s", "SlowCheck_5s", "SlowCheck_2s", "SlowCheck_1s" }),
            ("CombatAI", new[] { "ChooseHQTarget" }),
            ("ShipAI", new[] { "UpdateUnitGroupState", "ShipAI_DelayedUpdate" }),
            ("FactionHQ", new[] { "TryGetNearestGroundEnemy", "GetTargetsWithinRange", "GetTargetsWithinCone", "DeployUnits" }),
            ("Airbase", new[] { "ControlAircraft" }),
            ("DamageParticles", new[] { "SlowUpdate" }),
            ("JetNozzle", new[] { "SlowUpdate" }),
            ("Downwash", new[] { "CheckSurface" }),
            ("TargetDetector", new[] { "VisualCheck" }),
            ("Radar", new[] { "RadarCheck" }),
            ("NuclearOption.Jobs.JobManager", new[] { "ScheduleJobs", "PilotAeroInputs", "FinishJobs" }),
            ("NuclearOption.Jobs.AeroJobSettings", new[] { "SetArgs_Update", "FinishJob" }),
            ("NuclearOption.Jobs.ControlJobSettings", new[] { "Schedule", "FinishJob" }),
            ("NuclearOption.Jobs.GroundVehicleJobSettings", new[] { "Schedule_1", "Schedule_2", "FinishJob" }),
            ("NuclearOption.Jobs.WaterJobsSettings", new[] { "Schedule_1", "Schedule_2", "FinishJob" }),
            ("NuclearOption.Jobs.DetectorManager", new[] { "Schedule", "FinishJob" }),
        };

        private static readonly HashSet<string> Messages = new HashSet<string>
        {
            "Update", "LateUpdate", "FixedUpdate", "OnGUI", "OnPreCull", "OnPreRender", "OnPostRender", "OnRenderObject",
            "OnWillRenderObject", "OnRenderImage", "OnAnimatorMove", "OnAnimatorIK", "OnTriggerStay", "OnCollisionStay",
        };

        /// <summary>
        /// Every mod's and the game's Unity messages, the mods' coroutines and drawing steps, the methods they
        /// listen to the renderer with, and their changes to the game's methods.
        /// </summary>
        public static List<Target> Find()
        {
            var found = new Dictionary<MethodBase, Target>();
            Dictionary<Assembly, string> mods = Mods();
            foreach (KeyValuePair<Assembly, string> mod in mods)
                foreach (Type type in TypesOf(mod.Key))
                    foreach (MethodInfo method in MethodsOf(type, mod.Value != Game)) Add(method, null);

            foreach (MethodBase method in Others) Add(method, null);
            foreach ((string type, string[] names) in Inside)
                foreach (string name in names)
                    foreach (MethodInfo method in typeof(Unit).Assembly.GetType(type)?.GetMethods(Own).Where(m => m.Name == name) ?? Enumerable.Empty<MethodInfo>()) Add(method, null);
            foreach (MethodBase patched in Harmony.GetAllPatchedMethods().ToList())
            {
                HarmonyLib.Patches patches = Harmony.GetPatchInfo(patched);
                if (patches == null) continue;
                foreach (Patch patch in patches.Prefixes.Concat(patches.Postfixes).Concat(patches.Finalizers))
                    Add(patch.PatchMethod, $" on {patched.DeclaringType?.Name}.{patched.Name}");
            }
            foreach (Type source in new[] { typeof(RenderPipelineManager), typeof(Camera), typeof(Canvas), typeof(Application) })
                foreach (FieldInfo field in source.GetFields(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic))
                    if (Is(field.FieldType, typeof(Delegate)) && field.GetValue(null) is Delegate listeners)
                        foreach (Delegate listener in listeners.GetInvocationList()) Add(listener.Method, $" at {source.Name}.{field.Name}");
            return found.Values.ToList();

            void Add(MethodBase method, string where)
            {
                if (method?.DeclaringType == null || found.ContainsKey(method) || !mods.TryGetValue(method.DeclaringType.Assembly, out string mod)) return;
                if (method.IsAbstract || method.ContainsGenericParameters || method.IsGenericMethod || method.DeclaringType.IsGenericType) return;
                try { if (method.GetMethodBody() == null) return; }
                catch (Exception) { return; }
                found.Add(method, new Target { Method = method, Mod = mod, Name = $"{method.DeclaringType.FullName}.{method.Name}{where}" });
            }
        }

        /// <summary>The game's assembly and every assembly that isn't the game's, Unity's or BepInEx's, with the name of its mod.</summary>
        internal static Dictionary<Assembly, string> Mods()
        {
            var mods = new Dictionary<Assembly, string>();
            foreach (Assembly assembly in AppDomain.CurrentDomain.GetAssemblies())
            {
                if (assembly.IsDynamic || assembly == typeof(Targets).Assembly) continue;
                string name = assembly.GetName().Name;
                if (name == "Assembly-CSharp") mods[assembly] = Game;
                if (assembly.Location.StartsWith(Paths.ManagedPath, StringComparison.OrdinalIgnoreCase) ||
                    assembly.Location.StartsWith(Paths.BepInExAssemblyDirectory, StringComparison.OrdinalIgnoreCase) ||
                    !assembly.GetReferencedAssemblies().Any(r => r.Name.StartsWith("UnityEngine"))) continue;
                BepInPlugin plugin = TypesOf(assembly).Where(t => Is(t, typeof(BaseUnityPlugin)))
                    .Select(t => t.GetCustomAttribute<BepInPlugin>()).FirstOrDefault(p => p != null);
                mods[assembly] = plugin?.Name ?? name;
            }
            return mods;
        }

        /// <summary>Like Type.IsAssignableFrom, which overflows Mono's stack for a type in one of the mods.</summary>
        internal static bool Is(Type type, Type wanted)
        {
            for (; type != null; type = type.BaseType)
                if (type == wanted) return true;
            return false;
        }

        internal static IEnumerable<Type> TypesOf(Assembly assembly)
        {
            try { return assembly.GetTypes(); }
            catch (ReflectionTypeLoadException e) { return e.Types.Where(t => t != null); }
        }

        private static IEnumerable<MethodInfo> MethodsOf(Type type, bool mod)
        {
            MethodInfo[] methods;
            bool component, drawing, coroutine;
            try
            {
                component = Is(type, typeof(MonoBehaviour));
                drawing = mod && (Is(type, typeof(ScriptableRenderPass)) || Is(type, typeof(ScriptableRendererFeature)));
                coroutine = mod && type.IsNested && type.Name.Contains(">d__") && type.GetField("<>2__current", Own) != null;
                if (!component && !drawing && !coroutine) yield break;
                methods = type.GetMethods(Own);
            }
            catch (Exception) { yield break; } // needs a type that isn't there
            foreach (MethodInfo method in methods)
                if (component && Messages.Contains(method.Name) || drawing && method.IsVirtual && method.Name != "Dispose" || coroutine && method.Name == "MoveNext")
                    yield return method;
        }
    }
}
