using System;
using System.Collections.Generic;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine;

namespace NewMaps;

/// <summary>Anisotropic filtering keeps a texture sharp at a flat angle by reading it up to 16 times for one pixel. The ground reads about 20
/// textures for each pixel, so there it is dear, while the 5th to 16th look hardly show on rock and grass. This lowers it for the ground alone.
/// Unity only knows a least and a highest level for all textures: the game's graphics setting makes both the same. So while one of our maps
/// is open the least is the ground's level, and every other texture asks for the player's level itself.</summary>
internal static class GroundFilter
{
    internal static ConfigEntry<int> Most;

    private static readonly List<(Texture Texture, int Level)> changed = new List<(Texture, int)>();
    private static Texture[] ground;

    /// <summary>The level the game's graphics setting stands for, from its place in the menu: Off, 2x, 4x, 8x, 16x.</summary>
    internal static int Player(int choice) => choice <= 0 ? 0 : 1 << Math.Min(choice, 4);

    /// <summary>What a texture must ask for so that it is drawn at the right level. A texture that asks for 0 never gets the filter, and stays so.</summary>
    internal static int Level(int own, bool isGround, int player, int most) => own <= 0 ? own : isGround ? Math.Min(player, most) : player;

    internal static void On(params Texture[] textures)
    {
        Off();
        ground = textures;
        Apply();
    }

    internal static void Off()
    {
        ground = null;
        if (changed.Count == 0) return;
        PutBack();
        GraphicsHelper.SetAnisotropic(PlayerSettings.graphics.AnisotropicFiltering);
    }

    private static void PutBack()
    {
        foreach ((Texture texture, int level) in changed)
            if (texture != null) texture.anisoLevel = level;
        changed.Clear();
    }

    /// <summary>Called when a map opens, and again when the player changes the graphics setting on it.</summary>
    private static void Apply()
    {
        PutBack();
        int player = Player(PlayerSettings.graphics.AnisotropicFiltering), most = Most.Value;
        if (player <= most) return;   // nothing to lower
        foreach (Texture texture in Resources.FindObjectsOfTypeAll<Texture>())
        {
            if (texture is RenderTexture) continue;   // Unity refuses a change to one in use
            int own = texture.anisoLevel, level = Level(own, Array.IndexOf(ground, texture) >= 0, player, most);
            if (level == own) continue;
            texture.anisoLevel = level;
            changed.Add((texture, own));
        }
        Texture.SetGlobalAnisotropicFilteringLimits(most, player);
        Plugin.Logger.LogInfo($"The ground's textures are sharpened up to {most}x at flat angles, all others up to {player}x as set in the game.");
    }

    [HarmonyPatch(typeof(GraphicsHelper), nameof(GraphicsHelper.SetAnisotropic))]
    private static class SettingChanged
    {
        // The menu stores the new choice before it calls this, and so does the game's start.
        private static void Postfix()
        {
            if (ground != null) Apply();
        }
    }
}
