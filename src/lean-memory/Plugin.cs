using System;
using System.IO;
using System.Reflection;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;
using UnityEngine.Rendering;

namespace LeanMemory
{
    /// <summary>Makes a large mod list take less memory without removing anything from it.</summary>
    [BepInPlugin("tanged123.leanmemory", "Lean Memory", "1.14.2")]
    [BepInDependency("ddsd.leviathan", BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency("com.nikkorap.blueprinter", BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency("com.user.f4phantom", BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency("local.f16xl.strikeviper", BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency("su34.fullback", BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency("local.nuclearoption.vortexhd", BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency("local.nuclearoption.chicanehd", BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency("local.nuclearoption.brawlerhd", BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency("local.nuclearoption.vagranthd", BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency("fs20vortexfamily", BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency("dev.baanish.industries", BepInDependency.DependencyFlags.SoftDependency)]
    public sealed partial class Plugin : BaseUnityPlugin
    {
        internal static ManualLogSource Log;

        private static bool shrinkJ20, releaseCopies;

        private void Awake()
        {
            Log = Logger;
            bool compress = Setting("Compress Large Pictures", "Keep mods' large pictures compressed instead of unpacked. The first start after installing takes longer.");
            shrinkJ20 = Setting("Shrink J-20 Textures", "Compress the J-20's damage textures and drop their unused second copies.");
            bool phantom = Setting("Lighter F-4E", "Load the F-4E's models from a cache, keep its pictures only once and skip its voice clips while its own voice is off.");
            bool finished = Setting("Keep Su-34 Pictures", "Keep the Su-34's pictures as the mod finishes them, instead of making them anew on every start and whenever one flies in a new paint scheme.");
            bool relief = Setting("Smaller HD Relief Maps", "Load the relief maps of the four HD aircraft at 4096 x 4096 instead of 8192 x 8192. Their paint keeps its size.");
            bool ships = Setting("Smaller Ship Relief", "Load the relief and gloss of Baanish Industries' two ships at half their size. Their paint keeps its size.");
            bool stream = Setting("Stream Pack Textures", "Load the textures of Blueprinter packs only as sharp as the cameras can show them. New packs are included by themselves. Their songs stay compressed in memory.");
            bool viewed = Setting("Free Viewed Liveries", "When you leave the encyclopedia, free the paint schemes that were only loaded there.");
            int room = Config.Bind("Lean Memory", "Streaming Room MB", 2048, "The most memory that streamed textures may fill. Less is used when what is in view needs less.").Value;
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) return; // a server has no pictures

            string cache = Path.Combine(Paths.BepInExRootPath, "cache", "LeanMemory");
            TextureCache.Start(cache);
            Try("the files that version 1.3.0 left behind", () => { if (Directory.Exists(cache)) foreach (string file in Directory.GetFiles(cache, "*.shape")) File.Delete(file); });
            bool canCompress = SystemInfo.SupportsTextureFormat(TextureFormat.BC7);
            shrinkJ20 &= canCompress;
            var harmony = new Harmony("tanged123.leanmemory");
            if (compress && canCompress)
            {
                Try("large pictures", () => ImageLoads.Install(harmony));
                StartCoroutine(InFlight.Run());
            }
            Try("the F-16XL", () => SharedPaint.Install(harmony));

            if (phantom) Try("the F-4E", () => Phantom.Install(harmony, cache, compress && canCompress));
            if (finished) Try("the Su-34", () => FinishedPictures.Install(harmony, cache));
            if (relief) Try("the HD relief maps", () => ReliefMaps.Install(harmony));
            if (ships) Try("the Baanish ships", () => ShipPaint.Install(harmony));

            Try("the FS-20's paint", () => VortexPaint.Install(harmony));
            if (viewed) Try("liveries seen in the encyclopedia", () => ViewedLiveries.Install(harmony));

            releaseCopies = compress && canCompress;
            InstallMore(harmony);
            if (!BepInEx.Bootstrap.Chainloader.PluginInfos.TryGetValue("com.nikkorap.blueprinter", out PluginInfo blueprinter) || !blueprinter.Instance) return;
            Assembly assembly = blueprinter.Instance.GetType().Assembly;
            Try("the J-20", () => harmony.Patch(
                AccessTools.Method(assembly.GetType("Blueprinter.PrefabHashAssigner", true), "AssignFromBundles"),
                postfix: new HarmonyMethod(typeof(Plugin), nameof(AfterPacksLoaded))));
            if (stream) Try("pack textures", () =>
            {
                Streaming.Install(harmony, assembly, cache, room);
                StartCoroutine(Streaming.Run());
                StartCoroutine(Streaming.Report());
            });
        }

        /// <summary>Installs the parts in DataDir. Without any, the compiler leaves the call out.</summary>
        partial void InstallMore(Harmony harmony);

        private bool Setting(string name, string description) => Config.Bind("Lean Memory", name, true, description).Value;

        private static void Try(string what, Action install)
        {
            try { install(); }
            catch (Exception e) { Log.LogWarning("Skipped: " + what + ". " + e); }
        }

        // Blueprinter has just loaded every pack.
        private static void AfterPacksLoaded()
        {
            if (releaseCopies) Try("second copies", SecondCopies.Release);
            Log.LogInfo(ImageLoads.Summary + ".");
            if (shrinkJ20) Try("the J-20", J20Textures.Shrink);
        }
    }
}
