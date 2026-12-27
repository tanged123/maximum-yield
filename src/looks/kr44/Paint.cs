using System;
using System.Collections.Generic;
using System.IO;
using HarmonyLib;
using UnityEngine;

namespace Looks.Kr44;

/// <summary>
/// Gives the five paint sheets of the hull, the wings, the intake and the control surfaces new colours, relief and gloss.
/// The mod makes its other liveries from the same materials. Their colours come from <see cref="Liveries"/>.
/// Liveries from elsewhere only bring colours, so they get our relief and gloss too.
/// </summary>
internal static class Paint
{
    internal const string Colour = "original", Relief = "relief", Gloss = "gloss";

    /// <summary>The mod's numbers for its sheets.</summary>
    internal static readonly int[] Sheets = { 1001, 1002, 1003, 1004, 1005 };

    internal static string File(string kind, int sheet) => $"{kind}_{sheet}.bin";

    /// <summary>The materials of the mod's own livery, which all others are copied from.</summary>
    internal static string Change(object model, Look look)
    {
        var materials = Traverse.Create(model).Field<Dictionary<string, Material>>("materials").Value;
        var old = new HashSet<Texture>();
        var colours = new Dictionary<int, Texture2D>();
        int changed = 0;
        foreach (int sheet in Sheets)
        {
            var wearing = new List<Material>();
            foreach (Material material in materials.Values)
                if (material != null && material.name.StartsWith("144 " + sheet, StringComparison.Ordinal)) wearing.Add(material);
            if (wearing.Count == 0) throw new InvalidDataException("no material for sheet " + sheet);
            Texture2D colour = Load(look, Colour, sheet), relief = Load(look, Relief, sheet), gloss = Load(look, Gloss, sheet);
            colours[sheet] = colour;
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
        Liveries.Begin(colours);
        return $"{changed} materials changed";
    }

    private static void Put(Material material, string slot, Texture2D picture, HashSet<Texture> old)
    {
        Texture before = material.GetTexture(slot);
        if (before != null) old.Add(before);
        material.SetTexture(slot, picture);
    }

    /// <summary>A file holds the number of its format, its width, the length of the rest, and a square picture with all its smaller sizes.</summary>
    private static Texture2D Load(Look look, string kind, int sheet)
    {
        Reader file = Reader.Open(look.At(File(kind, sheet)));
        TextureFormat format = Sheet.Format(file.Byte());
        int size = file.Short();
        var picture = new Sheet(format, linear: kind != Colour, size, size, file.Many<byte>(file.Int()));
        file.End();
        return picture.Upload($"KR-44 {kind}_{sheet}", TextureWrapMode.Clamp, sharpness: 8);
    }
}
