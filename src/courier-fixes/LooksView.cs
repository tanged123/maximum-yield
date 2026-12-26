using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

namespace CourierFixes;

/// <summary>Our own parts on one Courier or Bastion. If they can't be attached, the aircraft stays as the mod made it.</summary>
internal abstract class LooksView : MonoBehaviour
{
    private static readonly HashSet<string> reported = new HashSet<string>();

    protected readonly List<GameObject> Made = new List<GameObject>();
    protected readonly List<MeshRenderer> Hidden = new List<MeshRenderer>();
    protected Aircraft Owner;

    /// <summary>Attaches the parts and says what it did, for the log. Throws if the mod's aircraft lacks something.</summary>
    protected abstract string Bind();

    /// <summary>
    /// Has the parts attached to an aircraft that flies, right after the mod attached its own moving parts, and to one that
    /// is only shown. The mod gives that one no moving parts, but the game still sets up its physics, so that is the moment.
    /// </summary>
    internal static void Hook(Harmony harmony, MethodInfo attach, Type looks, string afterAttach, string afterPhysics)
    {
        harmony.Patch(attach, postfix: new HarmonyMethod(looks, afterAttach));
        foreach (string physics in new[] { nameof(Aircraft.SetComplexPhysics), nameof(Aircraft.SetSimplePhysics) })
            harmony.Patch(AccessTools.DeclaredMethod(typeof(Aircraft), physics), postfix: new HarmonyMethod(looks, afterPhysics));
    }

    /// <summary>True in the hangar and the encyclopedia, where an aircraft never flies.</summary>
    internal static bool OnlyShown(Aircraft aircraft) => !aircraft.networked || GameManager.gameState == GameState.Encyclopedia;

    /// <summary>Gives the aircraft these parts, once, and logs each outcome once, apart for aircraft that fly and that are only shown.</summary>
    internal static void Attach<T>(Aircraft aircraft, string what, ManualLogSource log) where T : LooksView
    {
        string key = aircraft != null && aircraft.definition != null ? aircraft.definition.jsonKey : null;
        if (key != Plugin.CourierKey && key != Plugin.BastionKey || aircraft.GetComponent<T>() != null) return;
        T view = null;
        string result;
        try
        {
            view = aircraft.gameObject.AddComponent<T>();
            view.Owner = aircraft;
            result = view.Bind();
        }
        catch (Exception problem)
        {
            result = "kept the mod's own: " + problem;
            if (view != null)
            {
                view.Undo();
                Destroy(view);
            }
        }
        string line = $"{(key == Plugin.CourierKey ? "Courier" : "Bastion")} {what} ({(OnlyShown(aircraft) ? "shown" : "flying")}): {result}";
        if (reported.Add(line)) log?.LogInfo(line);
    }

    /// <summary>Everything on the aircraft, with the sections that the mod keeps outside its hierarchy.</summary>
    protected Transform[] AllParts() => Owner.GetComponentsInChildren<Transform>(true)
        .Concat(Owner.partLookup.Where(part => part != null).SelectMany(part => part.GetComponentsInChildren<Transform>(true))).Distinct().ToArray();

    protected void Hide(IEnumerable<MeshRenderer> old)
    {
        foreach (MeshRenderer renderer in old)
        {
            if (renderer.forceRenderingOff) continue;
            renderer.forceRenderingOff = true;
            Hidden.Add(renderer);
        }
    }

    /// <summary>A holder at a place in the world with the aircraft's own axes, whatever the axes and size of what carries it.</summary>
    protected Transform Holder(string name, Vector3 at, Transform carrier, bool mirrored = false)
    {
        Transform holder = new GameObject("Courier Fixes " + name).transform;
        Made.Add(holder.gameObject);
        holder.SetPositionAndRotation(at, Owner.transform.rotation);
        holder.localScale = new Vector3(mirrored ? -1f : 1f, 1f, 1f);
        holder.SetParent(carrier, true);
        return holder;
    }

    /// <summary>One mesh of a model. A second material in it is always the painted skin.</summary>
    protected MeshRenderer Shape(Transform holder, PartModel model, string name, Material skin = null)
    {
        var shape = new GameObject("Courier Fixes " + name) { layer = Owner.gameObject.layer };
        shape.transform.SetParent(holder, false);
        Mesh mesh = model.Meshes[name];
        shape.AddComponent<MeshFilter>().sharedMesh = mesh;
        var renderer = shape.AddComponent<MeshRenderer>();
        renderer.sharedMaterials = mesh.subMeshCount == 2 ? new[] { model.Metal, skin } : new[] { model.Metal };
        return renderer;
    }

    /// <summary>Shows each set of renderers down to its share of the screen's height, nearest first.</summary>
    protected static void SetVersions(GameObject holder, IReadOnlyList<Renderer[]> versions, IReadOnlyList<float> shown)
    {
        LODGroup group = holder.AddComponent<LODGroup>();
        group.SetLODs(versions.Select((shapes, i) => new LOD(shown[i], shapes)).ToArray());
        group.RecalculateBounds();
    }

    /// <summary>Takes our parts off again and shows the mod's.</summary>
    protected virtual void Undo()
    {
        foreach (MeshRenderer renderer in Hidden)
            if (renderer != null) renderer.forceRenderingOff = false;
        foreach (GameObject holder in Made)
            if (holder != null) Destroy(holder);
    }
}
