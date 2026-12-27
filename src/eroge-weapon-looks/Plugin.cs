using System;
using System.IO;
using System.Reflection;
using BepInEx;
using BepInEx.Bootstrap;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

namespace ErogeWeaponLooks;

/// <summary>New models and paint for fifteen weapons of Eroge Weapon Pack (checked with 0.3.6.1). The pack's own file isn't touched.</summary>
[BepInPlugin(Guid, "Eroge Weapon Looks", "1.2.0")]
[BepInDependency(PackGuid)]
public sealed class Plugin : BaseUnityPlugin
{
    internal const string Guid = "tanged123.erogeweaponlooks", PackGuid = "com.erogeweaponpack.additional";

    /// <summary>The pack repairs the materials of its asset bundle once, before anything uses a weapon. That is when ours go in.</summary>
    internal const string Repairs = "ErogeWeaponPack.PackShaderFix", Repair = "FixBundleMaterials", Bundle = "eroge_weapon_pack";

    private static ManualLogSource log;
    private static Weapons weapons;

    private void Awake()
    {
        log = Logger;
        if (!Config.Bind("Looks", "New models", true, "New models and paint for the AGM-158, RBS-15, Stratus, ASN4G, P-500, P-270, YJ-15, BrahMos, CM-102, CM-401, YJ-17, YJ-19, YJ-20, YJ-20A and PL-16. Off: the pack's own. Takes effect at the next start.").Value) return;
        try
        {
            Hook(new Harmony(Guid), Chainloader.PluginInfos[PackGuid].Instance.GetType().Assembly);
            weapons = Weapons.Open(Path.Combine(Path.GetDirectoryName(Info.Location), "weapons"));
        }
        catch (Exception e)
        {
            log.LogWarning("The weapons keep their old look: " + e.Message);
        }
    }

    internal static void Hook(Harmony harmony, Assembly pack)
    {
        MethodInfo repair = pack.GetType(Repairs)?.GetMethod(Repair, BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public, null, new[] { typeof(AssetBundle) }, null)
            ?? throw new MissingMethodException(Repairs, Repair);
        harmony.Patch(repair, postfix: new HarmonyMethod(typeof(Plugin), nameof(BundleReady)));
    }

    private static void BundleReady(AssetBundle __0)
    {
        if (weapons == null || __0.name != Bundle) return;
        Weapons ready = weapons;
        weapons = null;
        try
        {
            log.LogInfo($"New looks for {ready.Dress(__0, log)} of {ready.Count} weapons");
        }
        catch (Exception e)
        {
            log.LogWarning("Not every weapon got its new look: " + e);
        }
    }
}
