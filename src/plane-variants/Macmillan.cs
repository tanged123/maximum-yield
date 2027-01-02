using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using BepInEx.Bootstrap;
using HarmonyLib;
using MaximumYield.Shared;

namespace PlaneVariants;

/// <summary>
/// Macmillan's mods know their aircraft by key, in dozens of places: flight controls, damage, landing gear, cockpit. A copy has another key,
/// so none of that would work on it. Here each of those places is told the original's key instead. Price, rank and the game's own list
/// keep the copy's.
/// </summary>
internal static class Macmillan
{
    private const string Shared = "local.mae.aircraft.v1.", Handling = "local.macmillan.albastru.electrice.handling";

    /// <summary>What his mods do per aircraft, in tables that all of them share. Not "prices", which would undo ours.</summary>
    private static readonly string[] tables = { "prefabs", "panels", "sessions" };

    private static readonly FieldInfo jsonKey = Methods.Field(typeof(UnitDefinition), nameof(UnitDefinition.jsonKey));
    private static readonly FieldReads key = new FieldReads(jsonKey);
    private static readonly Dictionary<string, string> originals = new Dictionary<string, string>();

    /// <summary>What a place that asks for an aircraft's key gets to hear.</summary>
    internal static string Original(string key) => key != null && originals.TryGetValue(key, out string original) ? original : key;

    /// <param name="plugin">The id of the original's mod.</param>
    /// <param name="except">Methods, as Class.Method, that must see the copy for what it is.</param>
    /// <returns>The mod's code, or null if it isn't installed.</returns>
    internal static Assembly Adopt(Harmony harmony, string plugin, Variant variant, params string[] except)
    {
        if (!Chainloader.PluginInfos.TryGetValue(plugin, out BepInEx.PluginInfo info) || info.Instance == null) return null;
        Assembly mod = info.Instance.GetType().Assembly;
        Adopt(harmony, mod, variant, except);
        return mod;
    }

    /// <returns>How many methods now take the copy for its original.</returns>
    internal static int Adopt(Harmony harmony, Assembly mod, Variant variant, params string[] except)
    {
        originals[variant.Key] = variant.From;
        var readers = Readers(mod).Where(method => !except.Contains(method.DeclaringType.Name + "." + method.Name)).ToList();
        // The links between parts are made by whichever of his mods came first.
        if (AppDomain.CurrentDomain.GetData(Shared + "linkState") is Delegate links && links.Method.DeclaringType.Assembly != mod && key.Has(links.Method)) readers.Add(links.Method);
        var translate = new HarmonyMethod(typeof(Macmillan), nameof(Translate));
        foreach (MethodBase method in readers) harmony.Patch(method, transpiler: translate);
        return readers.Count;
    }

    /// <summary>The same for one method of a mod that isn't his.</summary>
    internal static void Answer(Harmony harmony, MethodBase method, Variant variant)
    {
        if (!key.Has(method)) throw new InvalidOperationException($"{method.Name} no longer asks for the key");
        originals[variant.Key] = variant.From;
        harmony.Patch(method, transpiler: new HarmonyMethod(typeof(Macmillan), nameof(Translate)));
    }

    /// <summary>Enters the copy wherever his mods look an aircraft up in a table. They fill those at their start, so this comes later.</summary>
    internal static void Enter(Variant variant)
    {
        foreach (string table in tables) Same(AppDomain.CurrentDomain.GetData(Shared + table) as IDictionary, variant);
        Patch handling = Harmony.GetPatchInfo(Methods.Of(typeof(ControlsFilter.FlyByWire), "Filter"))?.Postfixes.FirstOrDefault(patch => patch.owner == Handling);
        Type airframes = handling?.PatchMethod.DeclaringType.Assembly.GetType("Macmillan.Handling.Airframes");
        var map = (airframes == null ? null : AccessTools.Field(airframes, "Map"))?.GetValue(null) as IDictionary;
        if (!Same(map, variant)) Plugin.Log?.LogWarning($"{variant.Name}: his flight controls don't know the {variant.From}, so it flies with the game's own");
    }

    private static bool Same(IDictionary table, Variant variant)
    {
        if (table == null || !table.Contains(variant.From)) return false;
        table[variant.Key] = table[variant.From];
        return true;
    }

    /// <summary>All methods that read an aircraft's key. What fills the game's list is left out: to it, the copy is another aircraft.</summary>
    private static IEnumerable<MethodBase> Readers(Assembly mod) => key.In(mod).Where(method => method.GetParameters().All(one => one.ParameterType != typeof(Encyclopedia)));

    private static IEnumerable<CodeInstruction> Translate(IEnumerable<CodeInstruction> code)
    {
        foreach (CodeInstruction one in code)
        {
            yield return one;
            if (one.LoadsField(jsonKey)) yield return new CodeInstruction(OpCodes.Call, Methods.Of(typeof(Macmillan), nameof(Original)));
        }
    }
}
