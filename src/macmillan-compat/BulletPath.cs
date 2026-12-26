using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using UnityEngine;

namespace MacmillanCompat;

/// <summary>
/// Gunmageddon and the Macmillan aircraft both rewrite the ray casts in a bullet's flight and in the damage it does,
/// and the Aerial Fleet refuses to load when it finds Gunmageddon's. Gunmageddon's rewrites only matter to the round of
/// its largest railgun, so that round gets its own copies of the game's two methods, with Gunmageddon's rewrites. All
/// other bullets use the methods the Macmillan aircraft rewrote.
/// </summary>
internal static class BulletPath
{
    private const string Gunmageddon = "gunmageddon.r230n.x5.compat";
    private const string RailgunRound = "R1200K_Railgun";

    // Everything else that rewrites these methods has to come after Restore, or its changes are lost.
    private static readonly string[] Others =
        { "local.cfa44.nosferatu", "local.x02s.strikewyvern", "local.p1112.aigaion", "local.aerialfleet.escorts" };

    private static readonly MethodInfo Trace = AccessTools.DeclaredMethod(typeof(BulletSim.Bullet), "TrajectoryTrace");
    private static readonly MethodInfo Damage = AccessTools.DeclaredMethod(typeof(DamageEffects), "ArmorPenetrate");

    private static readonly Dictionary<MethodBase, List<CodeInstruction>> Before = new();

    // Gunmageddon sets this while a hit by its railgun round is being worked out.
    private static FieldInfo? railgunImpact;

    /// <summary>Has to run before Gunmageddon and the Macmillan aircraft load.</summary>
    internal static void Install(Harmony harmony)
    {
        foreach (var method in new[] { Trace, Damage })
        {
            harmony.Patch(method, transpiler: new HarmonyMethod(typeof(BulletPath), nameof(Remember))
            {
                before = new[] { Gunmageddon },
            });
            harmony.Patch(method, transpiler: new HarmonyMethod(typeof(BulletPath), nameof(Restore))
            {
                after = new[] { Gunmageddon },
                before = Others,
            });
        }
    }

    /// <summary>Has to run once every plugin has loaded.</summary>
    internal static void AddRailgun(Harmony harmony)
    {
        var path = Rewrites(Trace);
        var damage = Rewrites(Damage);
        if (path.Length == 0 && damage.Length == 0) return;

        if (path.Length > 0) Split(harmony, Trace, nameof(RailgunTrace), nameof(SendRailgunRound));
        if (damage.Length > 0)
        {
            railgunImpact = AccessTools.Field(damage[0].DeclaringType, "current")
                ?? throw new MissingFieldException(damage[0].DeclaringType!.FullName, "current");
            Split(harmony, Damage, nameof(RailgunDamage), nameof(SendRailgunDamage));
        }
        Plugin.Log.LogInfo("Gunmageddon's largest railgun has its own bullet path and damage, "
            + $"with {path.Length} and {damage.Length} changes.");
    }

    private static void Split(Harmony harmony, MethodInfo method, string copy, string send)
    {
        harmony.CreateReversePatcher(method, new HarmonyMethod(typeof(BulletPath), copy)).Patch();
        // Last, because Gunmageddon's own prefix decides whether this is its round.
        harmony.Patch(method, prefix: new HarmonyMethod(typeof(BulletPath), send) { priority = Priority.Last });
    }

    private static MethodInfo[] Rewrites(MethodBase method) =>
        Harmony.GetPatchInfo(method).Transpilers.Where(p => p.owner == Gunmageddon)
            .OrderBy(p => p.index).Select(p => p.PatchMethod).ToArray();

    private static IEnumerable<CodeInstruction> Remember(IEnumerable<CodeInstruction> instructions, MethodBase original)
    {
        var code = instructions.ToList();
        // Copies, because Gunmageddon changes the instructions it is given.
        Before[original] = code.Select(c => new CodeInstruction(c)).ToList();
        return code;
    }

    private static IEnumerable<CodeInstruction> Restore(IEnumerable<CodeInstruction> _, MethodBase original) => Before[original];

    private static IEnumerable<CodeInstruction> ApplyRewrites(MethodBase method,
        IEnumerable<CodeInstruction> instructions, ILGenerator generator)
    {
        foreach (var rewrite in Rewrites(method))
        {
            var arguments = rewrite.GetParameters().Select(p =>
                p.ParameterType == typeof(ILGenerator) ? generator
                : p.ParameterType == typeof(MethodBase) ? method
                : (object)instructions).ToArray();
            instructions = ((IEnumerable<CodeInstruction>)rewrite.Invoke(null, arguments)).ToList();
        }
        return instructions;
    }

    private static bool SendRailgunRound(BulletSim.Bullet __instance, Transform muzzle, WeaponInfo info, Unit owner,
        ParticleEffectManager.PrefabEffect[] impactEffects, float tracerSize, bool visualOnly, float deltaTime,
        bool hasCamera, GlobalPosition cameraPos, Vector3 cameraVelocity, float cameraFov, bool hasTargetPos,
        GlobalPosition targetPos)
    {
        if (!info || info.name != RailgunRound) return true;
        RailgunTrace(__instance, muzzle, info, owner, impactEffects, tracerSize, visualOnly, deltaTime, hasCamera,
            cameraPos, cameraVelocity, cameraFov, hasTargetPos, targetPos);
        return false;
    }

    /// <summary>Harmony fills this in with the game's method and Gunmageddon's rewrites.</summary>
    private static void RailgunTrace(BulletSim.Bullet bullet, Transform muzzle, WeaponInfo info, Unit owner,
        ParticleEffectManager.PrefabEffect[] impactEffects, float tracerSize, bool visualOnly, float deltaTime,
        bool hasCamera, GlobalPosition cameraPos, Vector3 cameraVelocity, float cameraFov, bool hasTargetPos,
        GlobalPosition targetPos)
    {
        // Harmony runs a local function with this name over the copy.
        IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions, ILGenerator generator) =>
            ApplyRewrites(Trace, instructions, generator);

        _ = Transpiler(null!, null!);
        throw new NotImplementedException("Filled in by AddRailgun");
    }

    private static bool SendRailgunDamage(Vector3 position, Vector3 velocity, float muzzleVelocity, float pierceDamage,
        float blastDamage, PersistentID dealerID)
    {
        if (railgunImpact!.GetValue(null) == null) return true;
        RailgunDamage(position, velocity, muzzleVelocity, pierceDamage, blastDamage, dealerID);
        return false;
    }

    /// <summary>Harmony fills this in with the game's method and Gunmageddon's rewrites.</summary>
    private static void RailgunDamage(Vector3 position, Vector3 velocity, float muzzleVelocity, float pierceDamage,
        float blastDamage, PersistentID dealerID)
    {
        IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions, ILGenerator generator) =>
            ApplyRewrites(Damage, instructions, generator);

        _ = Transpiler(null!, null!);
        throw new NotImplementedException("Filled in by AddRailgun");
    }
}
