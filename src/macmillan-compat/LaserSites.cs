using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using UnityEngine;

namespace MacmillanCompat;

/// <summary>
/// The call sites both mods want. Macmillan's transpilers run first and see the game's own code,
/// as they expect. Ours run last and wrap whatever call is there by then: a Praetor pod follows
/// Praetor's rules, and every other weapon goes on to the call that was there before.
/// </summary>
internal static class LaserSites
{
    // Macmillan's lowest is -100.
    private const int RunLast = -200;

    private delegate bool LaserCast(Vector3 start, Vector3 end, out RaycastHit hit, int mask, Laser laser);

    private delegate bool TurretCast(Vector3 start, Vector3 end, out RaycastHit hit, int mask, Turret turret);

    private static readonly MethodInfo NativeCast = AccessTools.Method(typeof(Physics), nameof(Physics.Linecast),
        new[] { typeof(Vector3), typeof(Vector3), typeof(RaycastHit).MakeByRefType(), typeof(int) });

    private static readonly MethodInfo NativeDamage =
        AccessTools.Method(typeof(IDamageable), nameof(IDamageable.TakeDamage));

    /// <summary>The Aerial Fleet, which loads after the ground pack and throws when the game's own call is gone.</summary>
    private const string AerialFleet = "local.p1112.aigaion";

    /// <summary>
    /// The Jp.T Ground Units Pack's plugins that replace the turrets' line-of-fire check. Version 0.1.8 renamed them all,
    /// so both names are here.
    /// </summary>
    private static readonly string[] GroundPack =
    {
        "br.jpt.mods.nuclearoption.afv8spg127", "br.jpt.mods.nuclearoption.afv8gmc",
        "br.jpt.mods.nuclearoption.afv8dual30", "br.jpt.mods.nuclearoption.strategiclaser300m",
        "br.japensou.nuclearoption.afv8spg127", "br.japensou.nuclearoption.afv8gmc",
        "br.japensou.nuclearoption.afv8dual30", "br.japensou.nuclearoption.strategiclaser300m",
    };

    /// <summary>What the names of the ground pack's types start with, from 0.1.8 on and before.</summary>
    private static readonly string[] GroundPackTypes = { "JpT.Mods.", "Japensou." };

    /// <summary>Gunmageddon, which loads after the ground pack and also needs the game's own call.</summary>
    private const string Gunmageddon = "gunmageddon.203mm.audio";

    /// <summary>Undertow, whose boss submarine asks a check of its own whether its guns are in each other's way.</summary>
    private const string Undertow = "com.undertow.core";

    // The call found at each site, or null for the game's own.
    private static LaserCast? nextLaserCast;
    private static TurretCast? nextTurretCast;
    private static PraetorRules.Damage? nextDamage;

    /// <summary>The ground pack's own check, set aside for its vehicles. Null without the pack.</summary>
    private static TurretCast? groundPackCast;

    /// <summary>Gunmageddon's own check, set aside for its 203 mm coastal guns. Null without the mod.</summary>
    private static TurretCast? gunmageddonCast;

    /// <summary>Undertow's own check, set aside for its boss submarine. Null without the mod.</summary>
    private static TurretCast? undertowCast;

    internal static void TakeOver(Harmony harmony)
    {
        var laser = AccessTools.DeclaredMethod(typeof(Laser), "FixedUpdate");
        var turret = AccessTools.DeclaredMethod(typeof(Turret), "FixedUpdate");

        harmony.Unpatch(laser, PraetorRules.CastTranspiler);
        harmony.Unpatch(laser, PraetorRules.DamageTranspiler);
        harmony.Unpatch(turret, PraetorRules.CastTranspiler);

        harmony.Patch(laser, transpiler: Last(nameof(RewriteLaser)));
        harmony.Patch(turret, transpiler: new HarmonyMethod(typeof(LaserSites), nameof(SetGroundPackAside))
        {
            after = GroundPack, before = new[] { Undertow, Gunmageddon, AerialFleet },
        });
        harmony.Patch(turret, transpiler: new HarmonyMethod(typeof(LaserSites), nameof(SetUndertowAside))
        {
            after = new[] { Undertow }, before = new[] { Gunmageddon, AerialFleet },
        });
        harmony.Patch(turret, transpiler: new HarmonyMethod(typeof(LaserSites), nameof(SetGunmageddonAside))
        {
            after = new[] { Gunmageddon }, before = new[] { AerialFleet },
        });
        harmony.Patch(turret, transpiler: Last(nameof(RewriteTurret)));
        Plugin.Log.LogInfo("Praetor's laser rules now run after the Macmillan aircraft's.");
    }

    private static HarmonyMethod Last(string name) => new(typeof(LaserSites), name) { priority = RunLast };

    private static IEnumerable<CodeInstruction> RewriteLaser(IEnumerable<CodeInstruction> instructions)
    {
        var code = instructions.ToList();
        Wrap(code, "Laser line of fire", NativeCast, nameof(CastLaser), out nextLaserCast);
        Wrap(code, "Laser damage", NativeDamage, nameof(DamageTarget), out nextDamage);
        YalRules.Rewrite(code);
        return code;
    }

    private static IEnumerable<CodeInstruction> RewriteTurret(IEnumerable<CodeInstruction> instructions)
    {
        var code = instructions.ToList();
        Wrap(code, "Turret line of fire", NativeCast, nameof(CastTurret), out nextTurretCast);
        return code;
    }

    private static IEnumerable<CodeInstruction> SetGroundPackAside(IEnumerable<CodeInstruction> instructions) =>
        SetAside(instructions, GroundPackTypes, out groundPackCast);

    private static IEnumerable<CodeInstruction> SetUndertowAside(IEnumerable<CodeInstruction> instructions) =>
        SetAside(instructions, new[] { "Undertow." }, out undertowCast);

    private static IEnumerable<CodeInstruction> SetGunmageddonAside(IEnumerable<CodeInstruction> instructions) =>
        SetAside(instructions, new[] { "GunmageddonAudio." }, out gunmageddonCast);

    /// <summary>
    /// Puts the game's own call back where a mod whose types start with one of <paramref name="types"/> replaced it, so
    /// the next mod finds what it looks for. <see cref="CastTurret"/> still uses <paramref name="cast"/>, the
    /// mod's check, for that mod's own guns.
    /// </summary>
    private static List<CodeInstruction> SetAside(IEnumerable<CodeInstruction> instructions, string[] types,
        out TurretCast? cast)
    {
        var code = instructions.ToList();
        cast = null;
        var shape = typeof(TurretCast).GetMethod("Invoke")!;
        int at = code.FindIndex(c => HasShape(c, shape)
            && types.Any(t => ((MethodInfo)c.operand).DeclaringType!.FullName!.StartsWith(t, StringComparison.Ordinal)));
        if (at < 1 || code[at - 1].opcode != OpCodes.Ldarg_0) return code;

        cast = AccessTools.MethodDelegate<TurretCast>((MethodInfo)code[at].operand);
        code[at].operand = NativeCast;
        // The turret was the extra last argument.
        code[at].MoveLabelsFrom(code[at - 1]).MoveBlocksFrom(code[at - 1]);
        code.RemoveAt(at - 1);
        return code;
    }

    /// <summary>
    /// Points the one call to <paramref name="native"/>, or to a static method that already took
    /// its place and has the shape of <typeparamref name="T"/>, at our method.
    /// </summary>
    private static void Wrap<T>(List<CodeInstruction> code, string site, MethodInfo native, string ours, out T? next)
        where T : Delegate
    {
        next = null;
        var shape = typeof(T).GetMethod("Invoke")!;
        var calls = code.Where(c => c.Calls(native) || HasShape(c, shape)).ToList();
        if (calls.Count != 1)
        {
            // Leave the code alone: throwing here would stop whichever plugin is loading.
            Plugin.Log.LogError($"{site}: expected 1 call, found {calls.Count}. Praetor's laser rules are off.");
            return;
        }

        var call = calls[0];
        if (call.Calls(native))
        {
            // The weapon itself is the extra last argument.
            var self = new CodeInstruction(OpCodes.Ldarg_0).MoveLabelsFrom(call).MoveBlocksFrom(call);
            code.Insert(code.IndexOf(call), self);
        }
        else
        {
            next = AccessTools.MethodDelegate<T>((MethodInfo)call.operand);
        }
        call.opcode = OpCodes.Call;
        call.operand = AccessTools.DeclaredMethod(typeof(LaserSites), ours);
    }

    private static bool HasShape(CodeInstruction instruction, MethodInfo shape) =>
        instruction.opcode == OpCodes.Call
        && instruction.operand is MethodInfo { IsStatic: true } method
        && method.ReturnType == shape.ReturnType
        && method.GetParameters().Select(p => p.ParameterType)
            .SequenceEqual(shape.GetParameters().Select(p => p.ParameterType));

    private static bool CastLaser(Vector3 start, Vector3 end, out RaycastHit hit, int mask, Laser laser)
    {
        if (PraetorRules.Owns(laser))
            return PraetorRules.BeamCast(start, end, out hit, mask, laser);
        return nextLaserCast?.Invoke(start, end, out hit, mask, laser)
            ?? Physics.Linecast(start, end, out hit, mask);
    }

    private static bool CastTurret(Vector3 start, Vector3 end, out RaycastHit hit, int mask, Turret turret)
    {
        if (PraetorRules.Owns(turret))
            return PraetorRules.BeamCast(start, end, out hit, mask, turret);
        if (groundPackCast != null && HasKey(turret, "jp_"))
            return groundPackCast(start, end, out hit, mask, turret);
        if (gunmageddonCast != null && HasKey(turret, "Emplacement_203mm"))
            return gunmageddonCast(start, end, out hit, mask, turret);
        if (undertowCast != null && HasKey(turret, "UT_K99B"))
            return undertowCast(start, end, out hit, mask, turret);
        return nextTurretCast?.Invoke(start, end, out hit, mask, turret)
            ?? Physics.Linecast(start, end, out hit, mask);
    }

    /// <summary>Whether the turret stands on a unit whose key starts like this, in either case.</summary>
    private static bool HasKey(Turret turret, string start)
    {
        var unit = turret.GetAttachedUnit();
        return unit && unit.definition && unit.definition.jsonKey.StartsWith(start, StringComparison.OrdinalIgnoreCase);
    }

    private static void DamageTarget(IDamageable target, float pierce, float blast, float amount, float fire,
        float impact, PersistentID dealer, Laser laser)
    {
        if (PraetorRules.Owns(laser))
            PraetorRules.ApplyDamage(target, pierce, blast, amount, fire, impact, dealer, laser);
        else if (YalRules.TryDamage(target, pierce, blast, amount, fire, impact, dealer, laser))
            return;
        else if (nextDamage != null)
            nextDamage(target, pierce, blast, amount, fire, impact, dealer, laser);
        else
            target.TakeDamage(pierce, blast, amount, fire, impact, dealer);
    }
}
