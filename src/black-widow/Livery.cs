using System;
using System.Linq;
using UnityEngine;

namespace BlackWidow;

/// <summary>Paints one YF-23. The game loads its own liveries from its asset files, and these aren't there.</summary>
public sealed class Livery : MonoBehaviour
{
    [SerializeField] private Renderer[] painted = Array.Empty<Renderer>();

    internal static void List(AircraftParameters parameters) =>
        parameters.liveries = Paint.Schemes.Select(scheme => new AircraftParameters.Livery { name = scheme.Name }).ToList();

    internal void Set(Renderer[] surfaces) => painted = surfaces;

    /// <summary>Handles the YF-23's built-in liveries. Everything else is the game's business.</summary>
    internal static bool BeforeSetLivery(Aircraft __instance, LiveryKey liveryKey, bool loadIfUnspawned)
    {
        if (liveryKey.Type != LiveryKey.KeyType.Builtin || ((Unit)__instance).definition?.jsonKey != Widow.Key) return true;
        __instance.NetworkLiveryKey = liveryKey;
        if (!GameManager.IsHeadless && (loadIfUnspawned || __instance.IsClient) && __instance.TryGetComponent(out Livery livery)) livery.Apply(liveryKey.Index);
        return false;
    }

    private void Apply(int index)
    {
        Material paint = Paint.Current.Skins[index >= 0 && index < Paint.Schemes.Length ? index : 0];
        foreach (Renderer surface in painted)
        {
            if (surface == null) continue;
            // A damaged part has its own copy of the material, which knows how badly it is hit.
            Material before = surface.sharedMaterial;
            float health = before != null && before.HasProperty("_HitPoints") ? before.GetFloat("_HitPoints") : 100f;
            surface.sharedMaterial = paint;
            if (health < 99.9f) surface.material.SetFloat("_HitPoints", health);
        }
    }
}
