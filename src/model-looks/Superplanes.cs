using System;
using System.Collections;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace ModelLooks;

/// <summary>
/// The Macmillan superplanes don't come through Blueprinter. Each plugin builds its weapons in code, right after the game has filled its
/// lists of units, so their new models go in after the last of them.
/// </summary>
internal static class Superplanes
{
    internal const string WyvernId = "local.x02s.strikewyvern", NosferatuId = "local.cfa44.nosferatu", AdlerId = "local.ada01b.adler", MorganId = "local.adfx02.morgan";

    /// <summary>Calls back each time the game has filled its lists and the superplanes have added their weapons.</summary>
    internal static void Follow(Harmony harmony, Action armed)
    {
        MethodInfo filled = AccessTools.Method(AccessTools.TypeByName("Encyclopedia"), "AfterLoad", Type.EmptyTypes) ?? throw new MissingMethodException("Encyclopedia.AfterLoad");
        Superplanes.armed = armed;
        harmony.Patch(filled, postfix: new HarmonyMethod(typeof(Superplanes), nameof(ListsFilled)) { priority = Priority.Last, after = new[] { WyvernId, NosferatuId, AdlerId, MorganId } });
    }

    private static Action armed;

    private static void ListsFilled() => armed();

    /// <summary>
    /// The Adler's MPBM is a coarse copy of the Morgan's, by the same author, in the same place and size. This hands the Adler the good one
    /// before it builds its missile, folded and unfolded, so it is in memory only once.
    /// </summary>
    internal static void ShareMissile(Harmony harmony, Assembly adler, Assembly morgan, Action<string> say, Action<Exception> warn)
    {
        Type own = Need(adler, "ADA01B.ADA01BWeaponAssets"), pack = Need(adler, "ADA01B.ADA01BWeaponAssets+WeaponPack");
        Type other = Need(morgan, "ADFX02.ADFX02Mpbm"), good = Need(morgan, "ADFX02.ADFX02Mpbm+AssetBundleData");
        FieldInfo meshes = Need(pack, "Meshes"), paint = Need(pack, "MpbmMaterial");
        FieldInfo folded = Need(good, "StowedMesh"), open = Need(good, "DeployedMesh"), goodPaint = Need(good, "Material");
        MethodInfo load = AccessTools.DeclaredMethod(other, "LoadAssets", new[] { typeof(string) }) ?? throw new MissingMethodException(other.FullName, "LoadAssets");
        MethodInfo place = AccessTools.PropertyGetter(Need(morgan, "ADFX02.ADFX02Plugin"), "AssetDirectory") ?? throw new MissingMemberException("ADFX02Plugin", "AssetDirectory");
        MethodInfo loaded = AccessTools.DeclaredMethod(own, "Load") ?? throw new MissingMethodException(own.FullName, "Load");
        object done = null;
        share = adlers =>
        {
            if (adlers == null || adlers == done) return;
            done = adlers;                  // once, also if it fails
            try
            {
                var list = (IDictionary)meshes.GetValue(adlers);
                object morgans = load.Invoke(null, new[] { place.Invoke(null, null) });
                var (from, to, coat) = ((Mesh)folded.GetValue(morgans), (Mesh)open.GetValue(morgans), (Material)goodPaint.GetValue(morgans));
                // The Adler takes the missile's hit area from the folded shape.
                if (!Same(((Mesh)list["MPBM_Stowed"]).bounds, from.bounds)) throw new InvalidOperationException("the two missiles differ in size");
                list["MPBM_Stowed"] = from;
                list["MPBM_Deployed"] = to;
                paint.SetValue(adlers, coat);
                say("The Adler carries the Morgan's MPBM");
            }
            catch (Exception e)
            {
                warn(e);
            }
        };
        harmony.Patch(loaded, postfix: new HarmonyMethod(typeof(Superplanes), nameof(AdlerLoaded)));
    }

    private static Action<object> share;

    private static void AdlerLoaded(object __result) => share(__result);

    private static bool Same(Bounds a, Bounds b) => (a.center - b.center).magnitude < .01f && (a.size - b.size).magnitude < .01f;

    private static Type Need(Assembly mod, string name) => mod.GetType(name) ?? throw new TypeLoadException("no " + name);

    private static FieldInfo Need(Type type, string name) => AccessTools.DeclaredField(type, name) ?? throw new MissingFieldException(type.FullName, name);
}
