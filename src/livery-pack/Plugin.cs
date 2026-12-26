using System;
using System.Collections;
using System.IO;
using System.Threading.Tasks;
using BepInEx;
using BepInEx.Logging;
using HarmonyLib;
using NuclearOption;
using NuclearOption.AddressableScripts;
using UnityEngine;

namespace LiveryPack;

/// <summary>Puts this modpack's own liveries where the game looks for them, and can subscribe to a list of Workshop liveries.</summary>
[BepInPlugin(Guid, "Livery Pack", "1.1.0")]
public sealed class Plugin : BaseUnityPlugin
{
    public const string Guid = "tanged123.liverypack";

    internal static ManualLogSource Log;

    private void Awake()
    {
        Log = Logger;
        bool copy = Config.Bind("Liveries", "Install own liveries", true, "Copies the liveries that come with this plugin into the game's Skins folder at each start, if they are missing or changed.").Value;
        bool subscribe = Config.Bind("Steam Workshop", "Subscribe to the picked liveries", false,
            "Subscribes your Steam account to the liveries listed in workshop.txt, about 480 MB. Each one only once: unsubscribe from any and it stays away. Steam's own page lists them under Subscribed Items.").Value;
        if (copy) StartCoroutine(Install());
        try { new Harmony(Guid).PatchAll(typeof(Plugin).Assembly); }
        catch (Exception problem) { Log.LogWarning("The F-35A, F-15, KR-44 and VL-85 keep their mods' paint: " + problem); }
        if (subscribe) gameObject.AddComponent<Workshop>();
    }

    private IEnumerator Install()
    {
        string from = Path.Combine(Path.GetDirectoryName(Info.Location), "skins"), to = AddressablePaths.AppDataSkinPath, spare = Path.Combine(Application.persistentDataPath, "LiveryPack.tmp");
        Task<int> work = Task.Run(() => SkinFolders.Install(from, to, spare));
        while (!work.IsCompleted) yield return null;
        if (work.IsFaulted) Log.LogWarning("The own liveries could not be installed: " + work.Exception.GetBaseException());
        else if (work.Result == 0) Log.LogInfo("The own liveries are in place.");
        else
        {
            Log.LogInfo($"{work.Result} own liveries installed.");
            ReadListAgain();
        }
    }

    /// <summary>The game reads the names of all liveries once. This makes it do so again the next time a list is shown.</summary>
    internal static void ReadListAgain() => ModLoadCache.HasSkinMetaData = false;
}
