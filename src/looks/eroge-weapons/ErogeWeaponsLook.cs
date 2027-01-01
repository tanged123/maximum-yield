using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace Looks.ErogeWeapons;

/// <summary>New models and paint for fifteen weapons of Eroge Weapon Pack (checked with 0.3.14).</summary>
internal sealed class ErogeWeaponsLook : Look
{
    internal const string ModId = "com.erogeweaponpack.additional", Before = "tanged123.erogeweaponlooks";
    private const string Bundle = "eroge_weapon_pack";

    private static ErogeWeaponsLook look;

    private readonly Part models;
    private Weapons weapons;

    internal ErogeWeaponsLook() => models = new Part(this, "models");

    internal override string Name => "Eroge Weapon Pack";
    internal override string Folder => "eroge-weapons";
    internal override string Mod => ModId;

    internal override IReadOnlyList<Switch> Switches { get; } = new[]
    {
        new Switch(Switch.Weapons, "Eroge Weapon Pack", "New models and paint for the AGM-158, RBS-15, Stratus, ASN4G, P-500, P-270, YJ-15, BrahMos, CM-102, CM-401, YJ-17, YJ-19, YJ-20, YJ-20A and PL-16.",
            new Earlier(Before, "Looks", "New models")),
    };

    /// <summary>The pack repairs the materials of its asset bundle once, before anything uses a weapon. That is when ours go in.</summary>
    internal override void Start(Harmony harmony, Assembly mod)
    {
        look = this;
        weapons = Weapons.Open(Data);
        harmony.Patch(Find.Method(mod, "ErogeWeaponPack.PackShaderFix", "FixBundleMaterials", new[] { typeof(AssetBundle) }), postfix: Find.Own(typeof(ErogeWeaponsLook), nameof(BundleReady)));
        // From 0.3.14 on, the pack puts a plain CM-401 of its own over the one in its bundle, and so over ours.
        MethodInfo replace = mod.GetType("ErogeWeaponPack.Wt42.WtCatalog")?.GetMethod("ReplaceCm401", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
        if (replace != null && weapons.Has("cm401_missile")) harmony.Patch(replace, prefix: Find.Own(typeof(ErogeWeaponsLook), nameof(KeepOurs)));
    }

    private static bool KeepOurs() => false;

    private static void BundleReady(AssetBundle __0) => look.models.Do(() => look.Dress(__0));

    private void Dress(AssetBundle bundle)
    {
        if (weapons == null || bundle.name != Bundle) return;
        Weapons ready = weapons;
        weapons = null;
        Say($"has new looks for {ready.Dress(bundle, this)} of {ready.Count} weapons");
    }
}
