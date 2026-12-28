using System;
using System.IO;
using System.Linq;
using MaximumYield.Shared;
using UnityEngine;

namespace Bustard;

/// <summary>The Bustard's one paint, its bare metal and its cabin. All are made once and shared by all of them.</summary>
internal static class Paint
{
    internal const string Name = "Columbia";

    /// <param name="kind">What the files' names start with: nothing for the paint, "metal-" for the metal, "cabin-" for the cabin.</param>
    /// <param name="like">The CI-22's skin, for the game's aircraft shader with its bullet holes and scorch marks.</param>
    internal static Material Make(string folder, string kind, Material like)
    {
        Texture2D Read(string file, bool linear) => Picture(PackedFile.Take(Path.Combine(folder, kind + file + ".bin")), "UC-48 " + kind + file, linear);
        Texture2D colour = Read("colour", false), relief = Read("relief", true), gloss = Read("gloss", true);
        // The game's baked shading is drawn for the CI-22's picture. Its shadows would lie anywhere on this one.
        var plain = new Texture2D(1, 1, TextureFormat.RGBA32, false, true) { name = "UC-48 no shading" };
        plain.SetPixels32(new[] { new Color32(255, 255, 255, 255) });
        plain.Apply(false, true);

        if (!like.HasProperty("_Livery")) throw new InvalidOperationException("the game's aircraft skin has no liveries any more");
        var skin = new Material(like) { name = $"UC-48 {kind}skin" };
        foreach (string slot in like.GetTexturePropertyNames().Where(slot => like.GetTexture(slot) != null || slot == "_Livery"))
            switch (slot)
            {
                // A damaged part shows the same picture, with the shader's own holes and soot over it.
                case "_Basecolor": case "_BasecolorDmg": case "_Livery": skin.SetTexture(slot, colour); break;
                case "_Normal": case "_NormalDmg": skin.SetTexture(slot, relief); break;
                case "_Metallic": skin.SetTexture(slot, gloss); break;
                case "_AO": skin.SetTexture(slot, plain); break;
                default: Plugin.Log.LogWarning($"The game's aircraft skin has a picture this version doesn't know: {slot}."); break;
            }
        skin.SetFloat("_Glossiness", 0f);       // ours is in the gloss picture
        skin.SetFloat("_HitPoints", 100f);
        return skin;
    }

    /// <summary>One block-compressed square picture with all its smaller sizes, ready for the graphics card.</summary>
    private static Texture2D Picture(byte[] data, string name, bool linear)
    {
        using var reader = new BinaryReader(new MemoryStream(data, false));
        TextureFormat format = reader.ReadByte() == 7 ? TextureFormat.BC7 : TextureFormat.DXT5;
        int size = reader.ReadUInt16();
        var picture = new Texture2D(size, size, format, true, linear) { name = name, anisoLevel = 8, filterMode = FilterMode.Trilinear };
        picture.LoadRawTextureData(reader.ReadBytes(reader.ReadInt32()));
        picture.Apply(false, true);
        return picture;
    }

    /// <summary>There is one paint, and it is on already. The game would look for it in its own files, where it isn't.</summary>
    internal static bool BeforeSetLivery(Aircraft __instance, LiveryKey liveryKey)
    {
        if (liveryKey.Type != LiveryKey.KeyType.Builtin || ((Unit)__instance).definition?.jsonKey != Transport.Key) return true;
        __instance.NetworkLiveryKey = liveryKey;
        return false;
    }
}
