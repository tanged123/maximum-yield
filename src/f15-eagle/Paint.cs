using System;
using System.IO;
using System.Text;
using UnityEngine;

namespace F15Eagle
{
    /// <summary>The materials of the model, made once and shared by all F-15s of this plugin.</summary>
    internal sealed class Paint
    {
        /// <summary>The paints that the player can pick, by file and by name. Each aircraft lists its own first.</summary>
        internal static readonly (string File, string Name)[] Schemes = { ("F15.strike.gz", "Strike grey"), ("F15.light.gz", "Air superiority grey") };

        internal static Paint Current { get; private set; }

        internal Material[] Skins { get; }
        internal Material Cockpit { get; }

        /// <param name="like">The F-15EX's skin, for the game's aircraft shader with its bullet holes and scorch marks.</param>
        internal Paint(string folder, Material like)
        {
            // Red says how metallic the skin is, alpha how smooth. Without an alpha channel it would be a mirror.
            Texture2D shine = ReadPicture(Path.Combine(folder, "F15.shine.gz"), true);
            var flat = new Texture2D(2, 2, TextureFormat.RGBA32, false, true) { name = "F-15 flat normal" };
            flat.SetPixels32(new[] { Flat, Flat, Flat, Flat });
            flat.Apply(false, true);
            Skins = Array.ConvertAll(Schemes, scheme => Skin(like, scheme.Name, ReadPicture(Path.Combine(folder, scheme.File), false), shine, flat));

            Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? throw new InvalidOperationException("the game has no Lit shader");
            Cockpit = new Material(lit) { name = "F-15 cockpit" };
            Cockpit.SetTexture("_BaseMap", ReadPicture(Path.Combine(folder, "F15.cockpit.gz"), false));
            Cockpit.SetFloat("_Metallic", 0.05f);
            Cockpit.SetFloat("_Smoothness", 0.3f);
            Current = this;
        }

        private static Color32 Flat => new Color32(128, 128, 255, 255);

        private static Material Skin(Material like, string name, Texture2D colour, Texture2D shine, Texture2D flat)
        {
            var material = new Material(like) { name = "F-15 " + name };
            if (material.HasProperty("_Basecolor"))
            {
                material.SetTexture("_Basecolor", colour);
                material.SetTexture("_Livery", colour);
                material.SetTexture("_Normal", flat);
                material.SetTexture("_Metallic", shine);
                material.SetFloat("_HitPoints", 100f);
            }
            else
            {
                // The F-15EX falls back to a plain material when it can't find the game's own.
                material.SetTexture("_BaseMap", colour);
                material.SetTexture("_BumpMap", flat);
                material.SetTexture("_MetallicGlossMap", shine);
            }
            return material;
        }

        /// <summary>Reads what write_picture in model/convert.py wrote: DXT1, or DXT5 with alpha, and all smaller versions, ready for the graphics card.</summary>
        private static Texture2D ReadPicture(string path, bool linear)
        {
            using MemoryStream unpacked = PackedFile.Open(path);
            var head = new byte[8];
            PackedFile.Fill(unpacked, head);
            int size = BitConverter.ToInt32(head, 4);
            string kind = Encoding.ASCII.GetString(head, 0, 4);
            if (kind != "F15T" && kind != "F15A" || size < 4 || size > 8192) throw new InvalidDataException($"{Path.GetFileName(path)} is not a picture of this version");
            var picture = new Texture2D(size, size, kind == "F15A" ? TextureFormat.DXT5 : TextureFormat.DXT1, true, linear) { name = Path.GetFileNameWithoutExtension(path), anisoLevel = 8, wrapMode = TextureWrapMode.Clamp };
            var pixels = new byte[picture.GetRawTextureData<byte>().Length];
            PackedFile.Fill(unpacked, pixels);
            picture.LoadRawTextureData(pixels);
            picture.Apply(false, true);
            return picture;
        }
    }
}
