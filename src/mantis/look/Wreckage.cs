using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;

namespace Mantis.Look;

/// <summary>
/// Lets what one sees come off with the game's parts. The author hung the whole skin on the hull, so a wing that the game broke off stayed
/// in place. <see cref="Breakup"/> cuts the skin and writes down here which piece belongs to which part; the game still decides what
/// breaks, and how the aircraft flies, stays as it was.
/// </summary>
internal sealed class Wreckage : MonoBehaviour
{
    /// <summary>The Mantis's tail has no part of its own. Once the hull is this far gone, it breaks off with the tail's control surfaces.</summary>
    internal const float TailHolds = -50f;

    /// <summary>A change that is too small to see isn't drawn: fire takes a little many times a second.</summary>
    private const float Step = 3f;

    // Unity copies these to every new aircraft, so they are plain lists.
    [SerializeField] private Aircraft aircraft;
    /// <summary>Shapes that were cut, and what is left of each without its pieces. Nothing if all of it is pieces.</summary>
    [SerializeField] private MeshFilter[] whole = Array.Empty<MeshFilter>();
    [SerializeField] private Mesh[] rest = Array.Empty<Mesh>();
    [SerializeField] private Mesh[] piece = Array.Empty<Mesh>();
    [SerializeField] private int[] pieceOf = Array.Empty<int>(), pieceGroup = Array.Empty<int>();
    [SerializeField] private Material torn;
    /// <summary>Small things that go along with a group.</summary>
    [SerializeField] private Transform[] loose = Array.Empty<Transform>();
    [SerializeField] private int[] looseGroup = Array.Empty<int>();
    /// <summary>The game's parts, and the group that each takes along, or -1.</summary>
    [SerializeField] private UnitPart[] parts = Array.Empty<UnitPart>();
    [SerializeField] private int[] partGroup = Array.Empty<int>();
    /// <summary>Where it burns once a group is gone, seen from the aircraft, and with what.</summary>
    [SerializeField] private Vector3[] stump = Array.Empty<Vector3>();
    [SerializeField] private GameObject[] fire = Array.Empty<GameObject>();
    /// <summary>The tail's group, and the parts that carry it if it has none of its own.</summary>
    [SerializeField] private int tail = -1;
    [SerializeField] private AeroPart[] carriers = Array.Empty<AeroPart>();
    [SerializeField] private GameObject hotAir;

    private static readonly AccessTools.FieldRef<Aircraft, Renderer[]> outsides = AccessTools.FieldRefAccess<Aircraft, Renderer[]>("exteriorRenderers");
    private static readonly int hitPoints = Shader.PropertyToID("_HitPoints");

    private List<Transform>[] groups;
    private bool[] gone;
    private UnitPart hull;
    /// <summary>What shows the damage of each part, and how much it shows.</summary>
    private Renderer[][] skins;
    private float[] shown;

    internal void Set(Breakup.Plan plan)
    {
        aircraft = plan.Aircraft;
        whole = plan.Cuts.Select(cut => cut.Whole).ToArray();
        rest = plan.Cuts.Select(cut => cut.Rest).ToArray();
        piece = plan.Cuts.SelectMany(cut => cut.Pieces).Select(one => one.Mesh).ToArray();
        pieceGroup = plan.Cuts.SelectMany(cut => cut.Pieces).Select(one => one.Group).ToArray();
        pieceOf = plan.Cuts.SelectMany((cut, i) => cut.Pieces.Select(_ => i)).ToArray();
        loose = plan.Loose.Select(one => one.Thing).ToArray();
        looseGroup = plan.Loose.Select(one => one.Group).ToArray();
        parts = plan.Parts.Select(one => one.Part).ToArray();
        partGroup = plan.Parts.Select(one => one.Group).ToArray();
        stump = plan.Stumps.Select(one => one.At).ToArray();
        fire = plan.Stumps.Select(one => one.Fire).ToArray();
        torn = plan.Torn;
        tail = plan.Tail;
        carriers = plan.Carriers;
        hotAir = plan.HotAir;
    }

    private void Awake()
    {
        try
        {
            Build();
        }
        catch (Exception problem)
        {
            Plugin.Log.LogError($"An aircraft of the Mantis family stays in one piece: {problem}");
        }
    }

    private void Build()
    {
        groups = stump.Select(_ => new List<Transform>()).ToArray();
        gone = new bool[groups.Length];
        hull = aircraft.GetComponent<UnitPart>();
        for (int i = 0; i < loose.Length; i++) groups[looseGroup[i]].Add(loose[i]);
        for (int i = 0; i < whole.Length; i++) Split(i);

        skins = parts.Select((part, i) => part == null ? Array.Empty<Renderer>() : Skin(part, partGroup[i])).ToArray();
        shown = parts.Select(_ => 100f).ToArray();
        for (int i = 0; i < parts.Length; i++)
        {
            if (parts[i] == null) continue;
            int index = i;
            parts[i].onApplyDamage += hit => Hurt(index, hit.hitPoints);
            if (partGroup[i] >= 0 || carriers.Contains(parts[i])) parts[i].OnDetach += _ => Lose(index);
        }
    }

    /// <summary>Draws one shape as its pieces from now on.</summary>
    private void Split(int index)
    {
        MeshFilter shape = whole[index];
        MeshRenderer like = shape.GetComponent<MeshRenderer>();
        Material[] paint = like.sharedMaterials;
        var made = new List<Renderer>();
        for (int i = 0; i < piece.Length; i++)
        {
            if (pieceOf[i] != index) continue;
            var its = new GameObject(shape.name + " piece") { layer = shape.gameObject.layer };
            its.transform.SetParent(shape.transform.parent, false);
            its.transform.localPosition = shape.transform.localPosition;
            its.transform.localRotation = shape.transform.localRotation;
            its.transform.localScale = shape.transform.localScale;
            its.AddComponent<MeshFilter>().sharedMesh = piece[i];
            MeshRenderer renderer = its.AddComponent<MeshRenderer>();
            renderer.sharedMaterials = With(paint, piece[i]);
            renderer.shadowCastingMode = like.shadowCastingMode;
            renderer.receiveShadows = like.receiveShadows;
            made.Add(renderer);
            groups[pieceGroup[i]].Add(its.transform);
        }
        if (rest[index] == null) like.enabled = false;
        else
        {
            shape.sharedMesh = rest[index];
            like.sharedMaterials = With(paint, rest[index]);
        }

        // The game stops drawing these while one looks out of the aircraft, and ones far away are drawn in a simpler shape.
        if (outsides(aircraft) is Renderer[] all && all.Contains(like)) outsides(aircraft) = all.Concat(made).ToArray();
        LODGroup distances = shape.GetComponentInParent<LODGroup>(true);
        if (distances == null) return;
        LOD[] levels = distances.GetLODs();
        for (int i = 0; i < levels.Length; i++)
            if (levels[i].renderers.Contains(like)) levels[i].renderers = levels[i].renderers.Concat(made).ToArray();
        distances.SetLODs(levels);
    }

    private Material[] With(Material[] paint, Mesh mesh) => mesh.subMeshCount > paint.Length ? paint.Append(torn).ToArray() : paint;

    /// <summary>What belongs to a part: the group that it takes along, or what hangs on it in the game. The rest is the hull's.</summary>
    private Renderer[] Skin(UnitPart part, int group)
    {
        IEnumerable<Renderer> its = part.GetComponentsInChildren<MeshRenderer>(true).Where(one => one.GetComponentInParent<UnitPart>(true) == part && !groups.Any(other => Holds(other, one.transform)));
        if (group >= 0) its = its.Concat(groups[group].SelectMany(thing => thing.GetComponentsInChildren<MeshRenderer>(true)));
        return its.Where(one => one.sharedMaterials.Any(paint => paint != null && paint.HasProperty(hitPoints))).Distinct().ToArray();
    }

    private static bool Holds(List<Transform> group, Transform thing) => group.Any(one => one != null && thing.IsChildOf(one));

    private void Hurt(int index, float health)
    {
        if (Mathf.Abs(health - shown[index]) >= Step)
        {
            shown[index] = health;
            foreach (Renderer skin in skins[index])
            {
                if (skin == null) continue;
                var block = new MaterialPropertyBlock();
                skin.GetPropertyBlock(block);
                block.SetFloat(hitPoints, health);
                skin.SetPropertyBlock(block);
            }
        }
        if (parts[index] == hull && health < TailHolds && carriers.Length > 0 && !gone[tail])
            foreach (AeroPart part in carriers)
                if (part != null && !part.IsDetached()) Snap(part);
    }

    /// <summary>Has the game break a part off, which tells everyone in the match.</summary>
    private void Snap(AeroPart part)
    {
        if (!aircraft.LocalSim) return;
        Transform at = part.transform;
        if (!part.HasSimplePhysics()) part.BreakAllJoints();
        aircraft.BreakPart(part.id, part.rb.GetPointVelocity(at.position), at.position - aircraft.transform.position);
    }

    /// <summary>A part has come off, or the one that it hangs on.</summary>
    private void Lose(int index)
    {
        UnitPart part = parts[index];
        if (partGroup[index] >= 0) Take(partGroup[index], part);
        if (carriers.Contains(part) && hull.hitPoints < TailHolds) Take(tail, part);
    }

    private void Take(int group, UnitPart part)
    {
        if (gone[group]) return;
        gone[group] = true;
        foreach (Transform thing in groups[group])
            if (thing != null) thing.SetParent(part.transform, true);
        if (group == tail && hotAir != null) hotAir.SetActive(false);
        if (fire[group] == null || GameManager.IsHeadless || hull == null || hull == part) return;
        GameObject burns = Instantiate(fire[group], hull.transform);
        burns.transform.localPosition = stump[group];
        if (burns.TryGetComponent(out DamageParticles flames)) aircraft.spawnedEffects.Add(flames);
    }
}
