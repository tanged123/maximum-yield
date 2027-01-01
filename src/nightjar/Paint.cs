using System;
using System.IO;
using System.Linq;
using MaximumYield.Shared;
using UnityEngine;
using UnityEngine.Rendering;

namespace Nightjar;

/// <summary>The Nightjar's one skin: the hexagon camouflage and heat tiles, made once and shared by all of them.</summary>
internal static class Paint
{
    internal const string Name = "Hexagon Camouflage";

    /// <param name="like">The KR-67's skin, for the game's aircraft shader with its bullet holes and scorch marks.</param>
    internal static Material Make(string folder, Material like)
    {
        Texture2D Read(string file, bool linear) => WholePicture.Read(Path.Combine(folder, file + ".bin"), "XF-72 " + file, linear);
        Texture2D colour = Read("colour", false), relief = Read("relief", true), gloss = Read("gloss", true);
        // The game's baked shading is drawn for the KR-67's picture. Its shadows would lie anywhere on this one.
        var plain = new Texture2D(1, 1, TextureFormat.RGBA32, false, true) { name = "XF-72 no shading" };
        plain.SetPixels32(new[] { new Color32(255, 255, 255, 255) });
        plain.Apply(false, true);

        if (!like.HasProperty("_Livery")) throw new InvalidOperationException("the game's aircraft skin has no liveries any more");
        var skin = new Material(like) { name = "XF-72 skin" };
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

    /// <summary>Light that is only added to what is behind it.</summary>
    internal static Material MakeFlame(string folder)
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? throw new InvalidOperationException("the game has no shader for the flame");
        var flame = new Material(shader) { name = "XF-72 scramjet flame" };
        flame.SetTexture("_BaseMap", WholePicture.Read(Path.Combine(folder, "flame.bin"), "XF-72 flame", false));
        // The transparent version that ships with the game.
        flame.SetFloat("_Surface", 1f);
        flame.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        flame.SetFloat("_DstBlend", (float)BlendMode.One);
        flame.SetFloat("_ZWrite", 0f);
        flame.SetFloat("_Cull", (float)CullMode.Off);
        flame.SetOverrideTag("RenderType", "Transparent");
        flame.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        foreach (string pass in new[] { "DepthOnly", "DepthNormals", "ShadowCaster" }) flame.SetShaderPassEnabled(pass, false);
        flame.renderQueue = (int)RenderQueue.Transparent;
        return flame;
    }

    /// <summary>There is one paint, and it is on already. The game would look for it in its own files, where it isn't.</summary>
    internal static bool BeforeSetLivery(Aircraft __instance, LiveryKey liveryKey)
    {
        if (liveryKey.Type != LiveryKey.KeyType.Builtin || ((Unit)__instance).definition?.jsonKey != Superplane.Key) return true;
        __instance.NetworkLiveryKey = liveryKey;
        return false;
    }
}
