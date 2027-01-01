using System;
using HarmonyLib;
using UnityEngine;

namespace FarHorizon;

/// <summary>
/// Lets the camera see the sea as far as it reaches. The game's sea is a sheet that moves with the camera and reaches 181 km to each side,
/// but the camera stops at 80 km. Everything else still ends there, so nothing more is drawn than the rest of the sheet.
/// </summary>
internal static class Sea
{
    /// <summary>How far (m) the game's camera sees.</summary>
    internal const float GameSees = 80000f;

    /// <summary>How far (m) it sees the sea with this plugin, just inside the sheet's edge.</summary>
    internal const float SeaSeen = 180000f;

    private const int Layers = 32;

    private static Func<bool> on;
    private static int seaLayer;

    internal static void Install(Harmony harmony, Func<bool> setting)
    {
        on = setting;
        seaLayer = LayerMask.NameToLayer("PreCloud"); // the sea is on this layer
        if (seaLayer < 0) throw new MissingMemberException("Not found: the sea's layer");
        harmony.Patch(AccessTools.DeclaredMethod(typeof(CameraStateManager), "OnEnable"), postfix: new HarmonyMethod(typeof(Sea), nameof(AfterEnable)));
    }

    /// <summary>Applies a changed setting in the middle of a mission.</summary>
    internal static void Refresh()
    {
        CameraStateManager cameras = SceneSingleton<CameraStateManager>.i;
        if (cameras != null) AfterEnable(cameras);
    }

    private static void AfterEnable(CameraStateManager __instance)
    {
        Camera camera = __instance.mainCamera;
        // Another distance means that the game or another mod has its own idea, which stays.
        if (camera == null || camera.farClipPlane != (on() ? GameSees : SeaSeen)) return;
        camera.farClipPlane = on() ? SeaSeen : GameSees;
        camera.layerCullDistances = on() ? Distances(seaLayer) : new float[Layers];
    }

    /// <summary>How far each layer is drawn. 0 means as far as the camera sees.</summary>
    internal static float[] Distances(int sea)
    {
        var distances = new float[Layers];
        for (int layer = 0; layer < Layers; layer++) distances[layer] = layer == sea ? 0f : GameSees;
        return distances;
    }
}
