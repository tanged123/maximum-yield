using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using F15exMtd;
using HarmonyLib;

namespace F15Eagle
{
    /// <summary>
    /// Some of what the F-15EX and its pack do at run time is looked up by the aircraft's name: steadier joints, warning lights,
    /// the start-up animation of the screens, and the flight control tuning. This gives our two aircraft the same, under their own names.
    /// Each piece is separate, and one that no longer fits only costs that piece.
    /// </summary>
    internal static class ExLinks
    {
        /// <summary>Where the pack's plugins share their tables.</summary>
        private const string Shared = "local.mae.aircraft.v1.";

        internal static readonly (string Type, string Method)[] NameChecks =
        {
            ("F15exMtd.F15Joints", "ConfigureLiveJoints"), ("F15exMtd.F15Joints", "AfterJointBreak"), ("F15exMtd.F15LandingGear", "AfterBreakWheel")
        };

        internal static void Install(Harmony harmony)
        {
            Assembly ex = typeof(F15Engines).Assembly;
            foreach ((string type, string method) in NameChecks)
                Try(method, () => harmony.Patch(Find(ex, type, method), transpiler: new HarmonyMethod(typeof(ExLinks), nameof(AcceptBoth))));
            Try("start-up screens", () => harmony.Patch(Find(ex, "MaeIntegrated.EmbeddedStartup", "Affected"), postfix: new HarmonyMethod(typeof(ExLinks), nameof(AlsoAffected))));
            Try("warning lights", () => harmony.Patch(Find(ex, "MaeWarnings.Positions", "For"), prefix: new HarmonyMethod(typeof(ExLinks), nameof(SamePlaces))));
            Try("stores page", () => harmony.Patch(Find(ex, "F15exMtd.F15CockpitDisplays", "BuildRightMfdSms"), postfix: new HarmonyMethod(typeof(StoresPage), nameof(StoresPage.AfterBuild))));
        }

        /// <summary>
        /// Lets the pack finish the F-15EX's prefab now instead of a little later, which it does only once, and enters our
        /// aircraft in its tables. By now all plugins are loaded.
        /// </summary>
        internal static void FinishPrefab(AircraftDefinition ex)
        {
            Try("breakaway surfaces", () => Table<Action<Aircraft>>("prefabs")[Eagle.ExKey](ex.unitPrefab.GetComponent<Aircraft>()));
            Try("warning panel", () => Copy(Table<Action<CockpitWarningLights, Aircraft>>("panels")));
            Try("start-up", () => Copy(Table<Action<BootHandler, PilotPlayerState>>("sessions")));
            foreach (Assembly assembly in AppDomain.CurrentDomain.GetAssemblies())
            {
                // Every plugin of the pack has its own copy of these, and the first one loaded does the work for all.
                Type glass = assembly.GetType("Macmillan.Startup.Glass", false), airframes = assembly.GetType("Macmillan.Handling.Airframes", false);
                if (glass != null) Try("screen layout", () => Copy(Map(glass)));
                if (airframes != null) Try("flight control tuning", () => Tune(Map(airframes)));
            }
        }

        internal static MethodInfo Find(Assembly assembly, string type, string method) =>
            AccessTools.DeclaredMethod(assembly.GetType(type, true), method) ?? throw new MissingMethodException(type, method);

        private static void Try(string what, Action link)
        {
            try
            {
                link();
            }
            catch (Exception ex)
            {
                Plugin.Log.LogWarning($"Our F-15s go without the F-15EX's {what}: {ex.Message}");
            }
        }

        private static Dictionary<string, T> Table<T>(string name) =>
            AppDomain.CurrentDomain.GetData(Shared + name) as Dictionary<string, T> ?? throw new InvalidOperationException($"no shared table {name}");

        private static IDictionary Map(Type type) =>
            (IDictionary)(AccessTools.DeclaredField(type, "Map") ?? throw new MissingFieldException(type.FullName, "Map")).GetValue(null);

        private static void Copy(IDictionary table)
        {
            if (!table.Contains(Eagle.ExKey)) return;
            foreach (Variant variant in Variant.All) table[variant.Key] = table[Eagle.ExKey];
        }

        /// <summary>See <see cref="Variant.Answer"/>.</summary>
        private static void Tune(IDictionary table)
        {
            if (!table.Contains(Eagle.ExKey)) return;
            ConstructorInfo make = table[Eagle.ExKey].GetType().GetConstructors(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
                .FirstOrDefault(constructor => constructor.GetParameters().Length == 18) ?? throw new MissingMethodException("Tune", ".ctor");
            foreach (Variant variant in Variant.All)
                table[variant.Key] = make.Invoke(variant.Answer.Cast<object>().Prepend(Variant.Pull).Prepend(false).ToArray());
        }

        /// <summary>Turns "is not the F-15EX" into "is none of the three".</summary>
        internal static IEnumerable<CodeInstruction> AcceptBoth(IEnumerable<CodeInstruction> code)
        {
            MethodInfo differs = AccessTools.Method(typeof(string), "op_Inequality"), neither = AccessTools.Method(typeof(ExLinks), nameof(IsNeither));
            CodeInstruction[] all = code.ToArray();
            int changed = 0;
            for (int i = 1; i < all.Length; i++)
                if (all[i].Calls(differs) && all[i - 1].opcode == OpCodes.Ldstr && (string)all[i - 1].operand == Eagle.ExKey)
                {
                    all[i].operand = neither;
                    changed++;
                }
            if (changed != 1) throw new InvalidOperationException($"{changed} checks of the name where one was expected");
            return all;
        }

        internal static bool IsNeither(string key, string ex) => key != ex && Variant.Of(key) == null;

        internal static void AlsoAffected(string key, ref bool __result) => __result |= Variant.Of(key) != null;

        internal static void SamePlaces(ref string key)
        {
            if (Variant.Of(key) != null) key = Eagle.ExKey;
        }
    }
}
