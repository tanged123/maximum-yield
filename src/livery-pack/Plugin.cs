using System;
using System.Collections;
using System.IO;
using System.Threading.Tasks;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using NuclearOption;
using NuclearOption.AddressableScripts;
using UnityEngine;

namespace LiveryPack;

/// <summary>Puts this modpack's own liveries where the game looks for them, and can subscribe to a list of Workshop liveries.</summary>
[BepInPlugin(Guid, "Livery Pack", "1.4.16")]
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
        AiLiveries.On = Config.Bind("AI aircraft", "Military liveries that suit the map", true, "The computer's aircraft wear camouflage or grey that fits the land around their base, and no show paints. Off: any of the aircraft's own liveries, as in the game.").Value;
        ConfigEntry<bool> check = Config.Bind("Test", "Check every livery", false,
            "For working on this pack. The next time the encyclopedia opens, it goes through every aircraft in every livery by itself, which takes about ten minutes, and saves pictures to BepInEx/LiveryCheck. Leaving the encyclopedia stops it. Switches itself off when it begins.");
        if (check.Value) LiveryCheck.Watch(gameObject, () => check.Value = false);
        if (copy) StartCoroutine(Install());
        try { new Harmony(Guid).PatchAll(typeof(Plugin).Assembly); }
        catch (Exception problem) { Log.LogWarning("The F-35A, F-15, KR-44, Su-35S, VL-85, E-9, P-5 and YAL-1 keep their mods' paint, and the computer's aircraft the game's choice: " + problem); }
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

    internal static string Resource(string name)
    {
        using var reader = new StreamReader(typeof(Plugin).Assembly.GetManifestResourceStream(name));
        return reader.ReadToEnd();
    }

    /// <summary>The game reads the names of all liveries once. This makes it do so again the next time a list is shown.</summary>
    internal static void ReadListAgain() => ModLoadCache.HasSkinMetaData = false;
}
