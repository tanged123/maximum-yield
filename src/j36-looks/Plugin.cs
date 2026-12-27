using System;
using System.IO;
using System.Linq;
using BepInEx;
using BepInEx.Logging;
using Blueprinter;
using HarmonyLib;
using MaximumYield.Shared;

namespace J36Looks;

/// <summary>A smoother skin for the J-36 Yulong, without rivets and zigzag joints. The mod's files are not touched.</summary>
[BepInPlugin(Guid, "J-36 Looks", "1.0.1")]
[BepInDependency("com.nikkorap.blueprinter")]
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
        WhenModsAreIn(() => Begin(folder));
    }

    /// <summary>
    /// The J-36 is added by Blueprinter, which is still at work while the battle behind the main menu loads. That battle counts as a
    /// mission too, so waiting only for the first mission would look for the J-36 before it exists.
    /// </summary>
    internal static void WhenModsAreIn(Action then)
    {
        if (Api.CurrentState == Api.State.Ready)
        {
            then();
            return;
        }
        void Changed(Api.State state)
        {
            if (state != Api.State.Ready) return;
            Api.StateChanged -= Changed;
            then();
        }
        Api.StateChanged += Changed;
    }

    internal static void Begin(string folder)
    {
        var harmony = new Harmony(Guid);
        try
        {
            if (!Skin.Installed)
            {
                Log.LogInfo("No J-36 installed");
                return;
            }
            Skin.Install(harmony);
            MissionLoading.Prepare(harmony, Skin.Steps(folder), line => Log.LogInfo("J-36 skin " + line),
                problem => Log.LogWarning($"The J-36 keeps its own skin: {problem}"));
            Log.LogInfo("J-36 found, its skin changes when the next mission loads");
        }
        catch (Exception problem)
        {
            harmony.UnpatchSelf();
            Log.LogWarning($"The J-36 keeps its own skin: {problem}");
        }
    }
}
