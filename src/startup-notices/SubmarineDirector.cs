using System.Collections.Generic;
using System.Linq;
using BepInEx.Bootstrap;
using HarmonyLib;
using NuclearOption.Networking;

namespace StartupNotices;

/// <summary>
/// The Submarine Pack's manager of AI submarines asks for the game's network manager on every frame, also while the game
/// is still loading it. The game logs an error each time, about 500 before the main menu. Until the network manager is
/// there no mission can run, so the submarines' manager has nothing to do and waits.
/// <para>To tell AI submarines from players' ones, it also looks for a field Aircraft.Player, which is a property in game
/// 0.35. Each look logs a warning, thousands while a submarine is shown in the encyclopedia, and finds no player.</para>
/// </summary>
internal static class SubmarineDirector
{
    internal const string ModGuid = "ddsd.leviathan";

    internal static void Install(Harmony harmony)
    {
        if (!Chainloader.PluginInfos.TryGetValue(ModGuid, out var mod) || mod.Instance == null) return;
        var pack = mod.Instance.GetType();
        var update = pack.Assembly.GetType("Akula941.FactionSubDirector")?.GetMethod("Update", AccessTools.all);
        if (update == null) LeftAlone("manages its AI submarines");
        else harmony.Patch(update, prefix: new HarmonyMethod(typeof(SubmarineDirector), nameof(IsGameReady)));

        var isAi = pack.GetMethod("IsAiSub", AccessTools.all);
        if (isAi == null) LeftAlone("recognises AI submarines");
        else harmony.Patch(isAi, transpiler: new HarmonyMethod(typeof(SubmarineDirector), nameof(ReadPlayerProperty)));
    }

    private static void LeftAlone(string what) =>
        Plugin.Log.LogInfo($"This Submarine Pack version {what} differently. Left alone.");

    private static bool IsGameReady() => NetworkManagerNuclearOption.IsLoaded;

    private static IEnumerable<CodeInstruction> ReadPlayerProperty(IEnumerable<CodeInstruction> instructions)
    {
        var code = instructions.ToList();
        var reads = code.FindAll(c => c.operand is System.Reflection.MethodInfo { Name: "Get", IsGenericMethod: true } get
            && get.ReturnType == typeof(Player));
        if (reads.Count == 0) LeftAlone("looks up the player");
        foreach (var read in reads) read.operand = AccessTools.Method(typeof(SubmarineDirector), nameof(PlayerOf));
        return code;
    }

    // Takes the place of the pack's reader, so it has the same parameters.
    private static Player PlayerOf(object aircraft, string field) => ((Aircraft)aircraft).Player;
}
