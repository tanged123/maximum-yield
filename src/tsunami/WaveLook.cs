using System;
using UnityEngine;

namespace Tsunami;

/// <summary>The wave's mesh and material. One drawn object with about 2,500 points; the picture on it is made here, once.</summary>
internal static class WaveLook
{
    private const int Wide = 256, High = 128;
    private const int Tiles = 24;

    private static Material material;

    internal static int PointCount => (Swell.Directions + 1) * Swell.Points;

    internal static Material Material
    {
        get
        {
            if (material != null) return material;
            Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? throw new InvalidOperationException("The game's standard shader wasn't found.");
            var picture = new Texture2D(Wide, High, TextureFormat.RGBA32, true) { name = "Tsunami", wrapModeU = TextureWrapMode.Repeat, wrapModeV = TextureWrapMode.Clamp, anisoLevel = 8 };
            picture.SetPixels32(Picture());
            picture.Apply(true, true);
            material = new Material(shader) { name = "Tsunami", hideFlags = HideFlags.HideAndDontSave };
            material.SetTexture("_BaseMap", picture);
            material.SetColor("_BaseColor", Color.white);
            material.SetFloat("_Smoothness", 0.35f);
            material.SetFloat("_Metallic", 0f);
            return material;
        }
    }

    internal static Mesh NewMesh()
    {
        var uv = new Vector2[PointCount];
        var triangles = new int[Swell.Directions * (Swell.Points - 1) * 6];
        for (int i = 0, n = 0; i <= Swell.Directions; i++)
            for (int p = 0; p < Swell.Points; p++, n++)
                uv[n] = new Vector2((float)i * Tiles / Swell.Directions, Swell.Behind[p]);
        for (int i = 0, t = 0; i < Swell.Directions; i++)
            for (int p = 0; p < Swell.Points - 1; p++)
            {
                int a = i * Swell.Points + p, b = a + Swell.Points;
                triangles[t++] = a; triangles[t++] = a + 1; triangles[t++] = b;
                triangles[t++] = b; triangles[t++] = a + 1; triangles[t++] = b + 1;
            }
        var mesh = new Mesh { name = "Tsunami" };
        mesh.MarkDynamic();
        mesh.vertices = new Vector3[PointCount];
        mesh.uv = uv;
        mesh.triangles = triangles;
        return mesh;
    }

    /// <summary>Deep water with foam on the crest and streaks down the back. Left to right it repeats; bottom to top runs from the front to the back.</summary>
    internal static Color32[] Picture()
    {
        var pixels = new Color32[Wide * High];
        for (int y = 0; y < High; y++)
        {
            float v = (y + 0.5f) / High;
            for (int x = 0; x < Wide; x++)
            {
                float broad = Noise(x, y, 16, 8), fine = 0.6f * Noise(x, y, 64, 32) + 0.4f * Noise(x, y, 128, 64), streaks = Noise(x, y, 64, 4);
                float crest = Mathf.Exp(-Mathf.Pow((v - 0.19f - 0.05f * (broad - 0.5f)) / 0.055f, 2f));
                float back = Mathf.Clamp01((v - 0.15f) * 6f) * Mathf.Clamp01(1f - v);
                float foam = Mathf.Clamp01(crest * (0.55f + 0.9f * fine) + back * Mathf.Clamp01((0.6f * streaks + 0.4f * fine - 0.5f) * 3f) * 0.75f
                    + Mathf.Exp(-v / 0.03f) * fine);
                Color water = Color.Lerp(new Color(0.025f, 0.14f, 0.27f), new Color(0.05f, 0.30f, 0.40f), Mathf.Exp(-Mathf.Pow((v - 0.13f) / 0.08f, 2f)));
                pixels[y * Wide + x] = Color.Lerp(water, new Color(0.86f, 0.91f, 0.93f), foam);
            }
        }
        return pixels;
    }

    /// <summary>Smooth noise from 0 to 1 with that many cells across and up, without a seam from right to left.</summary>
    private static float Noise(int x, int y, int across, int up)
    {
        float fx = (float)x * across / Wide, fy = (float)y * up / High;
        int ix = (int)fx, iy = (int)fy;
        float tx = fx - ix, ty = fy - iy;
        tx = tx * tx * (3f - 2f * tx);
        ty = ty * ty * (3f - 2f * ty);
        float low = Mathf.Lerp(Hash(ix % across, iy, across), Hash((ix + 1) % across, iy, across), tx);
        float high = Mathf.Lerp(Hash(ix % across, iy + 1, across), Hash((ix + 1) % across, iy + 1, across), tx);
        return Mathf.Lerp(low, high, ty);
    }

    private static float Hash(int x, int y, int seed)
    {
        unchecked
        {
            uint h = (uint)(x * 374761393 + y * 668265263 + seed * 2147483629);
            h = (h ^ (h >> 13)) * 1274126177u;
            return ((h ^ (h >> 16)) & 0xffff) / 65535f;
        }
    }
}
