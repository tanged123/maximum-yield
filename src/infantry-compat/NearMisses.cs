using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine;

namespace InfantryCompat;

/// <summary>
/// Soldiers go down when bullets land beside them. For that NO Infantry replaces the two line casts in the game's bullet code.
/// The Aigaion and the Little Owl's flight deck replace the same two, count them first, and don't start if any is missing.
/// So the mod's change comes out again before those two start, and once every mod has started, one that leaves the
/// line casts as they are goes in.
/// </summary>
internal static class NearMisses
{
    // Where TrajectoryTrace has these arguments. Harmony counts the bullet itself as 0.
    private const int Owner = 3, VisualOnly = 6;

    private static readonly MethodInfo Trace = AccessTools.Method(AccessTools.Inner(typeof(BulletSim), "Bullet"), "TrajectoryTrace");

    private static readonly MethodInfo LineCast = AccessTools.Method(typeof(Physics), nameof(Physics.Linecast),
        new[] { typeof(Vector3), typeof(Vector3), typeof(RaycastHit).MakeByRefType(), typeof(int) });

    // What NO Infantry's own version of this works with.
    private static Action<RaycastHit, FactionHQ> observe;
    private static Func<UnitDefinition, bool> isSquad;
    private static Type fieldWeapon;
    private static Func<int> squads, solidLayers;
    private static ConfigEntry<bool> reactions;

    internal static void TakeOut(Harmony harmony, Assembly infantry) =>
        Patching.Remove(harmony, Patching.Type(infantry, "InfantryNearImpacts"));

    internal static void PutBack(Harmony harmony, Assembly infantry)
    {
        observe = Delegate<Action<RaycastHit, FactionHQ>>(Patching.Method(Patching.Type(infantry, "InfantryNearImpacts"), "Observe"));
        isSquad = Delegate<Func<UnitDefinition, bool>>(Patching.Method(Patching.Type(infantry, "Catalog"), "Is"));
        solidLayers = Delegate<Func<int>>(Patching.Method(Patching.Type(infantry, "ShotPath"), "get_PhysicalMask"));
        fieldWeapon = Patching.Type(infantry, "FieldWeapon");
        reactions = (ConfigEntry<bool>)Field(Patching.Type(infantry, "Plugin"), "CombatReactions");
        object live = Field(Patching.Type(infantry, "Squad"), "Live");
        squads = (Func<int>)System.Delegate.CreateDelegate(typeof(Func<int>), live, live.GetType().GetProperty("Count")!.GetGetMethod());

        harmony.Patch(Trace, transpiler: new HarmonyMethod(Patching.Method(typeof(NearMisses), nameof(Watch)), Priority.Last));
    }

    private static T Delegate<T>(MethodInfo method) where T : Delegate => (T)method.CreateDelegate(typeof(T));

    private static object Field(Type type, string name) =>
        AccessTools.Field(type, name)?.GetValue(null) ?? throw new MissingFieldException(type.FullName, name);

    /// <summary>
    /// Each line cast in the bullet code is "point, point, out hit, all layers but one", then a call that other mods may have
    /// replaced by their own, with more arguments. The layers are narrowed before it and the hit is looked at after it.
    /// </summary>
    private static IEnumerable<CodeInstruction> Watch(IEnumerable<CodeInstruction> instructions)
    {
        CodeInstruction hit = null;
        bool layersKnown = false;
        int found = 0;
        foreach (CodeInstruction instruction in instructions)
        {
            yield return instruction;
            if (LoadsHit(instruction))
            {
                hit = instruction;
                layersKnown = false;
            }
            else if (hit != null && !layersKnown && instruction.opcode == OpCodes.Not)
            {
                layersKnown = true;
                yield return new CodeInstruction(OpCodes.Ldarg_S, (byte)Owner);
                yield return CodeInstruction.Call(typeof(NearMisses), nameof(Layers));
            }
            else if (layersKnown && CastsLine(instruction))
            {
                yield return new CodeInstruction(OpCodes.Dup);
                yield return new CodeInstruction(OpCodes.Ldloc_S, hit.operand);
                yield return new CodeInstruction(OpCodes.Ldarg_S, (byte)Owner);
                yield return new CodeInstruction(OpCodes.Ldarg_S, (byte)VisualOnly);
                yield return CodeInstruction.Call(typeof(NearMisses), nameof(After));
                hit = null;
                layersKnown = false;
                found++;
            }
        }
        if (found != 2) throw new InvalidOperationException($"the bullet code has {found} line casts instead of 2");
    }

    private static bool LoadsHit(CodeInstruction instruction) =>
        (instruction.opcode == OpCodes.Ldloca_S || instruction.opcode == OpCodes.Ldloca)
        && instruction.operand is LocalVariableInfo local && local.LocalType == typeof(RaycastHit);

    /// <summary>The game's line cast, or another mod's in its place: the same first four arguments and a yes or no.</summary>
    private static bool CastsLine(CodeInstruction instruction)
    {
        if (instruction.opcode != OpCodes.Call || instruction.operand is not MethodInfo { IsStatic: true } method
            || method.ReturnType != typeof(bool)) return false;
        Type[] arguments = method.GetParameters().Select(parameter => parameter.ParameterType).ToArray();
        return arguments.Take(4).SequenceEqual(LineCast.GetParameters().Select(parameter => parameter.ParameterType));
    }

    /// <summary>Soldiers' bullets pass through what only marks a place, such as the space a building keeps clear.</summary>
    private static int Layers(int layers, Unit owner) => FiredByInfantry(owner) ? layers & solidLayers() : layers;

    private static bool FiredByInfantry(Unit owner) =>
        squads() > 0 && owner != null && (isSquad(owner.definition) || owner.GetComponent(fieldWeapon) != null);

    private static void After(bool struck, RaycastHit hit, Unit owner, bool visualOnly)
    {
        if (struck && !visualOnly && squads() > 0 && reactions.Value && hit.collider != null
            && owner != null && owner.IsServer && owner.HQ.Value is FactionHQ side)
            observe(hit, side);
    }
}
