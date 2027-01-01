using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;

namespace VanillaMarkers;

/// <summary>
/// Draws a unit's own model from above, nose up, as one solid shape. For the units in
/// <see cref="UnitTables.MapFromModel"/>, whose mod left them the map picture of the unit they were copied from.
/// The graphics card does the drawing, since most mods keep their models only there.
/// </summary>
internal static class ModelShape
{
    /// <summary>Twice the finished picture, with smoothed edges on top.</summary>
    private const int Size = 256, Smoothing = 8;

    /// <summary>Materials beyond this are see-through: glass, flames, the blur of a rotor.</summary>
    private const int LastSolidQueue = 2500;

    /// <summary>Some models carry a helper far larger than the unit. A real part is never longer than this many units.</summary>
    private const float Oversized = 2f;

    /// <summary>RGBA, bottom row first, solid where the unit is. Null if its model has nothing to draw.</summary>
    internal static byte[] Draw(UnitDefinition unit, out int size)
    {
        size = Size;
        if (unit.unitPrefab == null) return null;
        Transform root = unit.unitPrefab.transform;
        Matrix4x4 toUnit = root.worldToLocalMatrix;
        float longest = Mathf.Max(unit.length, unit.width);
        var pieces = new List<(Mesh Mesh, Matrix4x4 Place, Material[] Materials)>();
        Vector3 low = Vector3.positiveInfinity, high = Vector3.negativeInfinity;
        foreach (Renderer renderer in Near(root))
        {
            Mesh mesh = MeshOf(renderer);
            if (mesh == null) continue;
            Matrix4x4 place = toUnit * renderer.transform.localToWorldMatrix;
            Around(mesh.bounds, place, out Vector3 least, out Vector3 most);
            if (longest > 1f && Mathf.Max(most.x - least.x, most.z - least.z) > Oversized * longest) continue;
            pieces.Add((mesh, place, renderer.sharedMaterials));
            low = Vector3.Min(low, least);
            high = Vector3.Max(high, most);
        }
        return pieces.Count == 0 ? null : Picture(pieces, low, high);
    }

    /// <summary>What a player sees of the model from close by.</summary>
    private static IEnumerable<Renderer> Near(Transform root)
    {
        var far = new HashSet<Renderer>();
        foreach (LODGroup group in root.GetComponentsInChildren<LODGroup>(true))
        {
            LOD[] steps = group.GetLODs();
            foreach (LOD step in steps.Skip(1)) far.UnionWith(step.renderers.Where(r => r != null));
            if (steps.Length > 0) far.ExceptWith(steps[0].renderers.Where(r => r != null));
        }
        return root.GetComponentsInChildren<Renderer>(true)
            .Where(r => r.enabled && !r.forceRenderingOff && !far.Contains(r) && IsOn(r.transform, root));
    }

    private static bool IsOn(Transform part, Transform root)
    {
        for (; part != null && part != root; part = part.parent)
            if (!part.gameObject.activeSelf) return false;
        return true;
    }

    /// <summary>A skinned mesh without bones only bends in place, so it can be drawn as it is. With bones it is a pilot or a hose.</summary>
    private static Mesh MeshOf(Renderer renderer) => renderer switch
    {
        MeshRenderer _ => renderer.TryGetComponent(out MeshFilter filter) ? filter.sharedMesh : null,
        SkinnedMeshRenderer skinned when skinned.bones.Length == 0 => skinned.sharedMesh,
        _ => null,
    };

    private static void Around(Bounds bounds, Matrix4x4 place, out Vector3 least, out Vector3 most)
    {
        least = Vector3.positiveInfinity;
        most = Vector3.negativeInfinity;
        for (int corner = 0; corner < 8; corner++)
        {
            var side = new Vector3((corner & 1) * 2 - 1, (corner & 2) - 1, (corner >> 2) * 2 - 1);
            Vector3 at = place.MultiplyPoint3x4(bounds.center + Vector3.Scale(bounds.extents, side));
            least = Vector3.Min(least, at);
            most = Vector3.Max(most, at);
        }
    }

    private static byte[] Picture(List<(Mesh Mesh, Matrix4x4 Place, Material[] Materials)> pieces, Vector3 low, Vector3 high)
    {
        Vector3 middle = (low + high) / 2f;
        float reach = Mathf.Max(high.x - low.x, high.z - low.z) / 2f * 1.02f;
        // Right stays right, forward goes up, and height becomes the distance.
        var view = new Matrix4x4(new Vector4(1f, 0f, 0f, 0f), new Vector4(0f, 0f, -1f, 0f), new Vector4(0f, 1f, 0f, 0f), new Vector4(-middle.x, -middle.z, low.y - 1f, 1f));
        Matrix4x4 projection = Matrix4x4.Ortho(-reach, reach, -reach, reach, 0f, high.y - low.y + 2f);

        // Black on white: some meshes have colours of their own, and black times anything stays black.
        var black = new Material(Shader.Find("Hidden/Internal-Colored") ?? throw new InvalidOperationException("the game has no plain shader"));
        black.SetColor("_Color", Color.clear);
        black.SetInt("_SrcBlend", (int)BlendMode.One);
        black.SetInt("_DstBlend", (int)BlendMode.Zero);
        black.SetInt("_Cull", (int)CullMode.Off);
        black.SetInt("_ZWrite", 0);
        black.SetInt("_ZTest", (int)CompareFunction.Always);

        RenderTexture before = RenderTexture.active;
        RenderTexture target = RenderTexture.GetTemporary(Size, Size, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear, Smoothing);
        var commands = new CommandBuffer { name = "Map picture from a model" };
        Texture2D copy = null;
        try
        {
            commands.SetViewProjectionMatrices(view, projection);
            commands.SetRenderTarget(target);
            commands.ClearRenderTarget(false, true, Color.white);
            foreach (var piece in pieces)
                for (int part = 0; part < piece.Mesh.subMeshCount; part++)
                    if (IsSolid(piece.Materials, part)) commands.DrawMesh(piece.Mesh, piece.Place, black, part, 0);
            Graphics.ExecuteCommandBuffer(commands);

            RenderTexture.active = target;
            copy = new Texture2D(Size, Size, TextureFormat.RGBA32, false, true);
            copy.ReadPixels(new Rect(0, 0, Size, Size), 0, 0, false);
            byte[] rgba = copy.GetRawTextureData();
            return Invert(rgba) ? rgba : null;
        }
        finally
        {
            RenderTexture.active = before;
            RenderTexture.ReleaseTemporary(target);
            commands.Release();
            UnityEngine.Object.Destroy(black);
            if (copy != null) UnityEngine.Object.Destroy(copy);
        }
    }

    private static bool IsSolid(Material[] materials, int part)
    {
        if (materials.Length == 0) return false;
        Material material = materials[Math.Min(part, materials.Length - 1)];
        return material != null && material.renderQueue <= LastSolidQueue;
    }

    /// <summary>Makes the black drawing white on clear. Returns whether anything was drawn at all.</summary>
    private static bool Invert(byte[] rgba)
    {
        bool drawn = false;
        for (int i = 0; i < rgba.Length; i += 4)
        {
            byte solid = (byte)(255 - rgba[i]);
            drawn |= solid > 128;
            rgba[i] = rgba[i + 1] = rgba[i + 2] = 255;
            rgba[i + 3] = solid;
        }
        return drawn;
    }
}
