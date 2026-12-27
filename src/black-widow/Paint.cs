using System;
using System.IO;
using System.Linq;
using MaximumYield.Shared;
using UnityEngine;

namespace BlackWidow;

/// <summary>The YF-23's materials, made once and shared by all of them.</summary>
internal sealed class Paint
{
    /// <summary>The paints that the player can pick. The first is the standard one.</summary>
    internal static readonly (string File, string Name)[] Schemes =
    {
        ("widow", "Black Widow II"), ("ghost", "Gray Ghost"), ("raptor", "Service Grey"), ("heritage", "P-61 Heritage")
    };

    /// <summary>The black one shines more than the others.</summary>
    private const string Glossy = "heritage";

    internal static Paint Current { get; private set; }

    internal Material[] Skins { get; }

    /// <param name="like">The KR-67's skin, for the game's aircraft shader with its bullet holes and scorch marks.</param>
    internal Paint(string folder, Material like)
    {
        Texture2D Read(string file, bool linear) => Picture(PackedFile.Take(Path.Combine(folder, file + ".bin")), "YF-23 " + file, linear);
        Texture2D relief = Read("relief", true), gloss = Read("gloss", true), shine = Read("gloss_heritage", true);
        // The game's baked shading is drawn for the KR-67's picture. Its shadows would lie anywhere on this one.
        var plain = new Texture2D(1, 1, TextureFormat.RGBA32, false, true) { name = "YF-23 no shading" };
        plain.SetPixels32(new[] { new Color32(255, 255, 255, 255) });
        plain.Apply(false, true);

        Skins = Schemes.Select(scheme =>
        {
            Texture2D colour = Read(scheme.File, false);
            var skin = new Material(like) { name = "YF-23 " + scheme.Name };
            foreach (string slot in like.GetTexturePropertyNames().Where(slot => like.GetTexture(slot) != null || slot == "_Livery"))
                switch (slot)
                {
                    // A damaged part shows the same picture, with the shader's own holes and soot over it.
                    case "_Basecolor": case "_BasecolorDmg": case "_Livery": skin.SetTexture(slot, colour); break;
                    case "_Normal": case "_NormalDmg": skin.SetTexture(slot, relief); break;
                    case "_Metallic": skin.SetTexture(slot, scheme.File == Glossy ? shine : gloss); break;
                    case "_AO": skin.SetTexture(slot, plain); break;
                    default: Plugin.Log.LogWarning($"The game's aircraft skin has a picture this version doesn't know: {slot}."); break;
                }
            if (!like.HasProperty("_Livery")) throw new InvalidOperationException("the game's aircraft skin has no liveries any more");
            skin.SetFloat("_Glossiness", 0f);       // ours is in the gloss picture
            skin.SetFloat("_HitPoints", 100f);
            return skin;
        }).ToArray();
        Current = this;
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
}
