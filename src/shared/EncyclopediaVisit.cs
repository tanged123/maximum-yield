using System;
using HarmonyLib;
using NuclearOption.Networking;
using NuclearOption.SceneLoading;
using UnityEngine.SceneManagement;

namespace MaximumYield.Shared;

/// <summary>
/// Tells when the player opens the encyclopedia and when they leave it. Whoever pages through it sees more paint schemes in ten minutes
/// than in a whole mission, and mods tend to keep every one. What is let go of on leaving is freed right away: the game
/// throws out everything that nothing refers to any more as the last step of loading a scene, and this runs just before.
/// At that moment the old scene and its aircraft are gone. Each plugin that includes this code has its own copy.
/// </summary>
internal static class EncyclopediaVisit
{
    private static Action entered, left;
    private static Action<Exception> failed;

    internal static bool Inside { get; private set; }

    internal static void Install(Harmony harmony, Action whenEntered, Action whenLeft, Action<Exception> whenFailed)
    {
        entered = whenEntered;
        left = whenLeft;
        failed = whenFailed;
        harmony.Patch(AccessTools.DeclaredMethod(typeof(NetworkManagerNuclearOption), "MemoryCleanup") ?? throw new MissingMethodException(nameof(NetworkManagerNuclearOption), "MemoryCleanup"),
            new HarmonyMethod(AccessTools.DeclaredMethod(typeof(EncyclopediaVisit), nameof(BeforeCleanup))));
    }

    private static void BeforeCleanup()
    {
        try
        {
            Scene scene = SceneManager.GetActiveScene();
            string encyclopedia = MapLoader.i.Encyclopedia;
            Arrived(scene.path == encyclopedia || string.Equals(scene.name, encyclopedia, StringComparison.OrdinalIgnoreCase));
        }
        catch (Exception problem)
        {
            failed(problem);
        }
    }

    /// <summary>A scene has just been loaded.</summary>
    internal static void Arrived(bool encyclopedia)
    {
        if (encyclopedia == Inside) return;
        Inside = encyclopedia;
        if (encyclopedia) entered();
        else left();
    }
}
