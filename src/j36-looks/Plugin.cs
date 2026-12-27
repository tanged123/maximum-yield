using System;
using System.IO;
using System.Linq;
using BepInEx;
using BepInEx.Logging;
using HarmonyLib;
using MaximumYield.Shared;

namespace J36Looks;

/// <summary>A smoother skin for the J-36 Yulong, without rivets and zigzag joints. The mod's files are not touched.</summary>
[BepInPlugin(Guid, "J-36 Looks", "1.0.0")]
public sealed class Plugin : BaseUnityPlugin
{
    internal const string Guid = "tanged123.j36looks";

    internal static ManualLogSource Log;

    private void Awake()
    {
        Log = Logger;
        if (!Config.Bind("Looks", "Smooth skin", true, "No rivets and fewer, fainter seams on the J-36, in all of its liveries. Off: the mod's own. Takes effect at the next start of the game.").Value) return;
        string folder = Path.GetDirectoryName(Info.Location);
        string[] missing = Skin.Files.Where(file => !File.Exists(Path.Combine(folder, file))).ToArray();
        if (missing.Length > 0)
        {
            Logger.LogWarning("The J-36 keeps its own skin, because these files are missing: " + string.Join(", ", missing));
            return;
        }
        var harmony = new Harmony(Guid);
        try
        {
            Skin.Install(harmony);
            MissionLoading.Prepare(harmony, Skin.Steps(folder), line => Logger.LogInfo("J-36 skin " + line),
                problem => Logger.LogWarning($"The J-36 keeps its own skin: {problem}"));
        }
        catch (Exception problem)
        {
            harmony.UnpatchSelf();
            Logger.LogWarning($"The J-36 keeps its own skin: {problem}");
        }
    }
}
