using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using BepInEx.Bootstrap;
using HarmonyLib;
using UnityEngine;

namespace MacmillanCompat;

/// <summary>
/// The Poeing Pack's YAL-1 laser rules. The pack puts them into <c>Laser.FixedUpdate</c> itself, but
/// skips that when another mod has already replaced the damage call. Then they are applied from here.
/// </summary>
internal static class YalRules
{
    private const string PoeingGuid = "nuclearoption.poeingpack";

    private static readonly FieldInfo FireCommanded = AccessTools.Field(typeof(Laser), "fireCommanded");

    private static Type? balance;
    private static PraetorRules.Damage? applyHit;
    private static MethodInfo? canShowBeam;

    /// <summary>
    /// Holds the beam back until the nose turret points at the target. The pack loads after us, and
    /// Harmony runs our rewrite again when the pack patches the laser, so it is looked up each time.
    /// </summary>
    internal static void Rewrite(List<CodeInstruction> code)
    {
        if (!TryBind() || code.Exists(c => c.Calls(canShowBeam))) return;

        var reads = code.FindAll(c => c.LoadsField(FireCommanded));
        if (reads.Count != 1)
        {
            Plugin.Log.LogError($"YAL-1 beam: expected 1 fire command read, found {reads.Count}. Its turret check is off.");
            return;
        }
        code.InsertRange(code.IndexOf(reads[0]) + 1, new[]
        {
            new CodeInstruction(OpCodes.Ldarg_0),
            new CodeInstruction(OpCodes.Call, canShowBeam)
        });
        Plugin.Log.LogInfo("YAL-1 laser rules applied here, after the other laser mods.");
    }

    /// <summary>Deals the damage by the YAL-1's rules. False when the laser isn't a YAL-1's.</summary>
    internal static bool TryDamage(IDamageable target, float pierce, float blast, float amount, float fire,
        float impact, PersistentID dealer, Laser laser)
    {
        if (applyHit == null || !laser.TryGetComponent(balance, out _)) return false;
        applyHit(target, pierce, blast, amount, fire, impact, dealer, laser);
        return true;
    }

    private static bool TryBind()
    {
        if (applyHit != null) return true;
        if (!Chainloader.PluginInfos.ContainsKey(PoeingGuid)) return false;

        balance = AccessTools.TypeByName("PoeingPack.BeamBalance");
        var gimbal = AccessTools.TypeByName("PoeingPack.NoseGimbal");
        var hit = balance == null ? null : AccessTools.DeclaredMethod(balance, "ApplyHit");
        canShowBeam = gimbal == null ? null : AccessTools.DeclaredMethod(gimbal, "CanShowBeam", new[] { typeof(bool), typeof(Laser) });
        if (hit != null && canShowBeam != null)
            applyHit = (PraetorRules.Damage?)Delegate.CreateDelegate(typeof(PraetorRules.Damage), hit, throwOnBindFailure: false);
        if (applyHit == null)
            Plugin.Log.LogError("This Poeing Pack version has different laser code. The YAL-1's laser rules may be off.");
        return applyHit != null;
    }
}
