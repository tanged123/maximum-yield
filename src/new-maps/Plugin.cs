using System;
using System.IO;
using System.Reflection;
using BepInEx;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine.SceneManagement;

namespace NewMaps;

/// <summary>Adds maps to the game's own list. They appear wherever the game lists its maps, and ordinary missions can use them.</summary>
[BepInPlugin(Guid, "New Maps", Version)]
public sealed class Plugin : BaseUnityPlugin
{
    public const string Guid = "tanged123.newmaps";
    public const string Version = "1.0.1";

    internal static new ManualLogSource Logger;

    private void Awake()
    {
        Logger = base.Logger;
        string data = Path.Combine(Path.GetDirectoryName(Info.Location), "data");
        if (AssetStore.Mount(data) == 0)
        {
            Logger.LogWarning("There are no map files in " + Path.GetFileName(Path.GetDirectoryName(data)) + "/data, so no maps are added.");
            return;
        }
        MapCatalog.Log = Logger;
        MapScenery.Configure(Logger);

        // One patch that no longer fits the game must not take the others with it.
        var harmony = new Harmony(Guid);
        foreach (Type type in AccessTools.GetTypesFromAssembly(Assembly.GetExecutingAssembly()))
            try { harmony.CreateClassProcessor(type).Patch(); }
            catch (Exception error) { Logger.LogError(type.Name + " does not fit this game version: " + error.Message); }

        SceneManager.sceneLoaded += (scene, mode) =>
        {
            if (mode != LoadSceneMode.Additive) MapCatalog.CloseUnusedIfNotPlaying();
        };
    }
}
