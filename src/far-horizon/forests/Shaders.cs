using System.IO;
using System.Reflection;
using UnityEngine;

namespace FarHorizon.Forests;

/// <summary>The three shaders of the far forests, built into the plugin as Boscali Summer's own bundle.</summary>
internal static class Shaders
{
    private const string Folder = "Assets/Map/TreeLod/";

    private static bool tried;
    private static ComputeShader bands;
    private static Shader card, bake;

    /// <summary>False when this graphics card can't run them.</summary>
    internal static bool Load(out ComputeShader split, out Shader cards, out Shader baker)
    {
        if (!tried)
        {
            tried = true;
            Open();
            if (!Ready) Plugin.Log.LogWarning("Far forests: this graphics card can't draw them, so the game's own trees stay as they are.");
        }
        (split, cards, baker) = (bands, card, bake);
        return Ready;
    }

    private static bool Ready => bands != null && card != null && bake != null;

    private static void Open()
    {
        using Stream file = Assembly.GetExecutingAssembly().GetManifestResourceStream("trees.bundle");
        using var bytes = new MemoryStream();
        file.CopyTo(bytes);
        AssetBundle bundle = AssetBundle.LoadFromMemory(bytes.ToArray());
        if (bundle == null) return;
        var compute = bundle.LoadAsset<ComputeShader>(Folder + "TreeBands.compute");
        if (compute != null && SystemInfo.supportsComputeShaders && compute.HasKernel("Split")) bands = compute;
        card = Supported(bundle.LoadAsset<Shader>(Folder + "TreeImpostor.shader"));
        bake = Supported(bundle.LoadAsset<Shader>(Folder + "TreeImpostorBake.shader"));
        bundle.Unload(false);
    }

    private static Shader Supported(Shader shader) => shader != null && shader.isSupported ? shader : null;
}
