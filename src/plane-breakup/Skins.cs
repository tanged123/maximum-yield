using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using BepInEx;
using BepInEx.Bootstrap;
using HarmonyLib;
using UnityEngine;

namespace PlaneBreakup;

/// <summary>
/// The MiG-29s paint bullet holes on the part that was hit. The mod looks for a part's skin right below the part, but tailplanes, ailerons
/// and flaps have theirs below the hinge that turns them. So those never showed a hole, and the log said "no readable skin mesh". This
/// tells the mod where they are, before it paints its first hole on an aircraft.
/// </summary>
internal static class Skins
{
    internal const string Mig29 = "iornman.mig29.instruments", Mig29Smt = "iornman.mig29smt.instruments", Canvas = "HoleCanvas", Start = "Init";
    private const string Skin = "MiG29_skin_", Hinge = "MiG29_", HingeEnd = "_pivot";

    private static readonly int Damage = Shader.PropertyToID("_BasecolorDmg");

    internal static string Patch(Harmony harmony)
    {
        PluginInfo[] mods = new[] { Mig29, Mig29Smt }.Where(Chainloader.PluginInfos.ContainsKey).Select(guid => Chainloader.PluginInfos[guid]).ToArray();
        if (mods.Length == 0) return null;
        foreach (PluginInfo mod in mods) Patch(harmony, mod.Instance.GetType());
        return "bullet holes show on tailplanes, ailerons and flaps too";
    }

    /// <summary>Both mods have the same code, each in a namespace of its own.</summary>
    internal static void Patch(Harmony harmony, Type plugin)
    {
        Type canvas = plugin.Assembly.GetType(plugin.Namespace + "." + Canvas) ?? throw new TypeLoadException(Canvas);
        MethodInfo start = AccessTools.DeclaredMethod(canvas, Start, new[] { typeof(Unit) }) ?? throw new MissingMethodException(Canvas, Start);
        harmony.Patch(start, prefix: new HarmonyMethod(typeof(Skins), nameof(BeforeStart)));
    }

    /// <summary>The mod adds the skins it finds itself to these two lists afterwards.</summary>
    private static void BeforeStart(Unit __0, List<Renderer> ___skins, Dictionary<UnitPart, (MeshFilter mf, Vector3[] v, Vector2[] uv, int[] t)> ___meshes)
    {
        if (__0.partLookup == null) return;
        foreach (UnitPart part in __0.partLookup)
        {
            if (part == null || !TryFind(part.transform, out MeshFilter skin) || !skin.TryGetComponent(out MeshRenderer renderer)) continue;
            Mesh mesh = skin.sharedMesh;
            if (mesh == null || !mesh.isReadable || renderer.sharedMaterial == null || !renderer.sharedMaterial.HasProperty(Damage)) continue;
            ___skins.Add(renderer);
            ___meshes[part] = (skin, mesh.vertices, mesh.uv, mesh.triangles);
        }
    }

    /// <summary>The skin below a part's hinge, for a part without one of its own.</summary>
    private static bool TryFind(Transform part, out MeshFilter skin)
    {
        skin = null;
        Transform[] below = part.Cast<Transform>().ToArray();
        if (below.Any(t => t.name.StartsWith(Skin))) return false;
        Transform hinge = below.FirstOrDefault(t => IsHinge(t.name));
        if (hinge != null) skin = hinge.Cast<Transform>().Select(t => t.GetComponent<MeshFilter>()).FirstOrDefault(m => m != null && m.name.StartsWith(Hinge));
        return skin != null;
    }

    internal static bool IsHinge(string name) => name.StartsWith(Hinge) && name.EndsWith(HingeEnd);
}
