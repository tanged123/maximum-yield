using System;
using System.Collections.Generic;
using System.IO;
using HarmonyLib;
using UnityEngine;

namespace Kr44Looks;

/// <summary>
/// Gives the five paint sheets of the hull, the wings, the intake and the control surfaces new colours, relief and gloss.
/// The mod makes its other liveries from the same materials and asks for one colour sheet each, which come from here as well.
/// Liveries from elsewhere only bring colours, so they get our relief and gloss too.
/// </summary>
internal static class Paint
{
    internal const int First = 1001, Last = 1005;

    /// <summary>In the mod's order.</summary>
    internal static readonly string[] Liveries = { "original", "breakwater", "nocturne" };

    private static string folder;

    internal static void Install(Harmony harmony, string from)
    {
        folder = from;
        harmony.Patch(AccessTools.Method("Pala144.Paint:Load"), prefix: new HarmonyMethod(typeof(Paint), nameof(BeforeLoad)));
    }

    /// <summary>The materials of the mod's own livery, which all others are copied from.</summary>
    internal static string Change(object model)
    {
        var materials = Traverse.Create(model).Field<Dictionary<string, Material>>("materials").Value;
        var old = new HashSet<Texture>();
        int changed = 0;
        for (int sheet = First; sheet <= Last; sheet++)
        {
            var wearing = new List<Material>();
            foreach (Material material in materials.Values)
                if (material != null && material.name.StartsWith("144 " + sheet, StringComparison.Ordinal)) wearing.Add(material);
            if (wearing.Count == 0) throw new InvalidDataException("no material for sheet " + sheet);
            Texture2D colour = Load(Liveries[0], sheet), relief = Load("relief", sheet), gloss = Load("gloss", sheet);
            foreach (Material material in wearing)
            {
                Put(material, "_BaseMap", colour, old);
                Put(material, "_BumpMap", relief, old);
                Put(material, "_MetallicGlossMap", gloss, old);
                // The mod softens its own relief to less than half.
                material.SetFloat("_BumpScale", 1f);
                changed++;
            }
        }
        // Nothing else shows these, and they are large.
        foreach (Texture texture in old) UnityEngine.Object.Destroy(texture);
        return $"{changed} materials changed";
    }

    private static void Put(Material material, string slot, Texture2D picture, HashSet<Texture> old)
    {
        Texture before = material.GetTexture(slot);
        if (before != null) old.Add(before);
        material.SetTexture(slot, picture);
    }

    /// <summary>Hands the mod our colours for one of its other liveries. After a problem it loads its own.</summary>
    private static bool BeforeLoad(int index, int tile, ref Texture2D __result)
    {
        if (index < 1 || index >= Liveries.Length || tile < First || tile > Last) return true;
        try
        {
            __result = Load(Liveries[index], tile);
            return false;
        }
        catch (Exception problem)
        {
            Plugin.Report("livery", problem);
            return true;
        }
    }

    private static Texture2D Load(string kind, int sheet)
    {
        string name = kind + "_" + sheet;
        (TextureFormat format, int size, byte[] pixels) = Read(PackedFile.Take(Path.Combine(folder, name + ".bin")));
        bool colours = Array.IndexOf(Liveries, kind) >= 0;
        var texture = new Texture2D(size, size, format, true, !colours)
        {
            name = "KR-44 Looks " + name, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, anisoLevel = 8,
        };
        texture.LoadRawTextureData(pixels);
        texture.Apply(false, true);
        return texture;
    }

    /// <summary>One block-compressed square picture with all its smaller sizes, as model/export.py writes it.</summary>
    internal static (TextureFormat format, int size, byte[] pixels) Read(byte[] data)
    {
        using var reader = new BinaryReader(new MemoryStream(data, false));
        TextureFormat format = reader.ReadByte() == 5 ? TextureFormat.BC5 : TextureFormat.BC7;
        int size = reader.ReadUInt16();
        return (format, size, reader.ReadBytes(reader.ReadInt32()));
    }
}
