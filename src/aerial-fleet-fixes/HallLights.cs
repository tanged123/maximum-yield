using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using UnityEngine;
using UnityEngine.Rendering;

namespace AerialFleetFixes;

/// <summary>
/// The lamps in the Aigaion's launch hall glowed but lit nothing. The game draws at most four lights on one object, and the whole 432 m hull is
/// one, so other lights took the places. The eight lamps that do shine also had the strength of a low hangar's, 18 m above the floor.
/// </summary>
internal static class HallLights
{
    /// <summary>As bright on the floor as the game's own carrier hangars, whose lamps have 40 and hang much lower.</summary>
    internal const float Strength = 130f;

    /// <summary>The colour that the lamps themselves show. The mod's lights were much more orange.</summary>
    private static readonly Color Warm = new Color(1f, 0.92f, 0.81f);

    /// <summary>The light that walls and floor throw back. The game doesn't work it out, so without it every corner would be black.</summary>
    private static readonly Color Bounce = new Color(0.1f, 0.085f, 0.065f);

    private static readonly int BaseMap = Shader.PropertyToID("_BaseMap"), EmissionMap = Shader.PropertyToID("_EmissionMap"), EmissionColor = Shader.PropertyToID("_EmissionColor");

    internal static void Install(Harmony harmony, Assembly mod) => harmony.Patch(Target(mod), postfix: new HarmonyMethod(typeof(HallLights), nameof(Bound)));

    internal static MethodInfo Target(Assembly mod) =>
        AccessTools.DeclaredMethod(mod.GetType("P1112.CarrierCorridorLighting", true), "Bind", new[] { typeof(Ship), typeof(GameObject) })
        ?? throw new MissingMethodException("P1112.CarrierCorridorLighting.Bind");

    private static void Bound(Ship __0)
    {
        if (GameManager.IsHeadless) return;
        try
        {
            Transform root = __0.transform.Find("P1112_CorridorLighting");
            Light[] lamps = root == null ? new Light[0] : root.GetComponentsInChildren<Light>(true);
            if (lamps.Length != Hall.Rows.Length * 2) throw new InvalidOperationException($"{lamps.Length} lamps instead of {Hall.Rows.Length * 2}");
            int surfaces = 0;
            foreach (MeshFilter filter in __0.GetComponentsInChildren<MeshFilter>(true).Where(OfTheHull).ToArray()) surfaces += Split(filter);
            if (surfaces == 0) throw new InvalidOperationException("no walls or floor found");
            for (int i = 0; i < lamps.Length; i++) Place(lamps[i], i);
            Plugin.Log?.LogInfo($"The Aigaion's launch hall is lit: {lamps.Length} lamps, {surfaces} surfaces.");
        }
        catch (Exception e)
        {
            Plugin.Log?.LogError($"The Aigaion's launch hall stays dark: {e}");
        }
    }

    /// <summary>Intact and damaged shapes of the three sections that the hall is made of.</summary>
    private static bool OfTheHull(MeshFilter filter)
    {
        Transform state = filter.transform.parent;
        return state != null && state.name is "Intact" or "Damaged" && state.parent != null && IsSection(state.parent.name) && filter.sharedMesh != null && filter.sharedMesh.isReadable;
    }

    internal static bool IsSection(string name) => name is "P1112_Part_Hull" or "P1112_Part_FlightDeck" or "P1112_Part_Bow";

    private static void Place(Light lamp, int number)
    {
        lamp.transform.localPosition = new Vector3(number % 2 == 0 ? -Hall.LampX : Hall.LampX, Hall.LampY, Hall.Rows[number / 2]);
        lamp.color = Warm;
        lamp.intensity = Strength;
        lamp.range = Hall.Range;
        lamp.spotAngle = 150f;
        lamp.innerSpotAngle = 100f;
    }

    /// <summary>Gives each bay its own object, which gets its own four lights. They hang below the old one, so they vanish and break with it.</summary>
    private static int Split(MeshFilter filter)
    {
        Mesh mesh = filter.sharedMesh;
        if (mesh.subMeshCount != 1 || !filter.TryGetComponent(out MeshRenderer renderer) || renderer.sharedMaterial == null) return 0;
        int[] triangles = mesh.triangles;
        Hall.Parts parts = Hall.Cut(mesh.vertices, mesh.normals, mesh.uv, triangles);
        if (!parts.Any) return 0;

        var material = new Material(renderer.sharedMaterial) { name = renderer.sharedMaterial.name + " (launch hall)" };
        material.EnableKeyword("_EMISSION");
        material.SetTexture(EmissionMap, material.GetTexture(BaseMap));
        material.SetColor(EmissionColor, Bounce);
        int made = 0;
        for (int bay = 0; bay < Hall.Bays; bay++)
        {
            if (parts.Bay[bay].Count == 0) continue;
            var piece = new GameObject($"{mesh.name} hall {bay + 1}") { layer = filter.gameObject.layer };
            piece.transform.SetParent(filter.transform, false);
            piece.AddComponent<MeshFilter>().sharedMesh = Build(parts.Bay[bay], piece.name);
            MeshRenderer shown = piece.AddComponent<MeshRenderer>();
            shown.sharedMaterial = material;
            shown.shadowCastingMode = renderer.shadowCastingMode;
            shown.receiveShadows = renderer.receiveShadows;
            made++;
        }
        Keep(mesh, triangles, parts);
        return made;
    }

    private static Mesh Build(List<Hall.Corner> corners, string name)
    {
        var mesh = new Mesh { name = name, indexFormat = corners.Count > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
        mesh.SetVertices(corners.Select(corner => corner.Position).ToList());
        mesh.SetNormals(corners.Select(corner => corner.Normal).ToList());
        mesh.SetUVs(0, corners.Select(corner => corner.Uv).ToList());
        mesh.SetTriangles(Enumerable.Range(0, corners.Count).ToList(), 0);
        mesh.RecalculateBounds();
        return mesh;
    }

    /// <summary>Takes the hall out of the hull's own mesh.</summary>
    private static void Keep(Mesh mesh, int[] triangles, Hall.Parts parts)
    {
        int first = mesh.vertexCount;
        if (first + parts.Rest.Count > 65535) mesh.indexFormat = IndexFormat.UInt32;
        var positions = mesh.vertices.Concat(parts.Rest.Select(corner => corner.Position)).ToArray();
        var normals = mesh.normals.Concat(parts.Rest.Select(corner => corner.Normal)).ToArray();
        var uvs = mesh.uv.Concat(parts.Rest.Select(corner => corner.Uv)).ToArray();
        mesh.vertices = positions;
        mesh.normals = normals;
        mesh.uv = uvs;
        mesh.triangles = parts.Untouched.SelectMany(i => new[] { triangles[i], triangles[i + 1], triangles[i + 2] })
            .Concat(Enumerable.Range(first, parts.Rest.Count)).ToArray();
        mesh.RecalculateBounds();
    }
}
