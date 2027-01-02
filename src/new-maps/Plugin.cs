using System;
using System.IO;
using System.Reflection;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Bootstrap;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine.SceneManagement;

namespace NewMaps;

/// <summary>Adds maps to the game's own list. They appear wherever the game lists its maps, and ordinary missions can use them.</summary>
[BepInPlugin(Guid, "New Maps", Version)]
[BepInDependency(BurntForests.Guid, BepInDependency.DependencyFlags.SoftDependency)]
public sealed class Plugin : BaseUnityPlugin
{
    public const string Guid = "tanged123.newmaps";
    public const string Version = "1.0.10";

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
        GroundFilter.Most = Config.Bind("Ground", "Sharpness At Flat Angles", 4, new ConfigDescription(
            "How far the graphics card sharpens the ground of these maps where you look along it. 16 is as sharp as the game's own setting allows, less is faster.",
            new AcceptableValueList<int>(2, 4, 8, 16)));
        MapScenery.Configure(Logger);

        // One patch that no longer fits the game must not take the others with it.
        var harmony = new Harmony(Guid);
        foreach (Type type in AccessTools.GetTypesFromAssembly(Assembly.GetExecutingAssembly()))
            try { harmony.CreateClassProcessor(type).Patch(); }
            catch (Exception error) { Logger.LogError(type.Name + " does not fit this game version: " + error.Message); }

        try { BurntForests.Connect(harmony, Chainloader.PluginInfos.TryGetValue(BurntForests.Guid, out PluginInfo nuke) ? nuke.Instance?.GetType() : null); }
        catch (Exception error) { Logger.LogWarning("Nuke Aftermath may leave no fires on the new maps: " + error.Message); }

        SceneManager.sceneLoaded += (scene, mode) =>
        {
            if (mode != LoadSceneMode.Additive) MapCatalog.CloseUnusedIfNotPlaying();
        };
    }
}
