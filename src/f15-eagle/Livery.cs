using System;
using System.Linq;
using HarmonyLib;
using UnityEngine;

namespace F15Eagle
{
    /// <summary>Paints one aircraft. The game loads its own liveries from its asset files, and these two aren't there.</summary>
    public sealed class Livery : MonoBehaviour
    {
        [SerializeField] private Renderer[] painted = Array.Empty<Renderer>();

        /// <summary>The scheme of the first livery in this aircraft's list.</summary>
        [SerializeField] private int own;

        internal static void List(AircraftParameters parameters, int own) => parameters.liveries = Paint.Schemes
            .Select((_, i) => new AircraftParameters.Livery { name = Paint.Schemes[Scheme(own, i)].Name }).ToList();

        internal void Set(Renderer[] surfaces, int scheme)
        {
            painted = surfaces;
            own = scheme;
        }

        /// <summary>Handles the built-in liveries of these aircraft. Everything else is the game's business.</summary>
        internal static bool BeforeSetLivery(Aircraft __instance, LiveryKey liveryKey, bool loadIfUnspawned)
        {
            if (liveryKey.Type != LiveryKey.KeyType.Builtin || Variant.Of(((Unit)__instance).definition?.jsonKey) == null) return true;
            __instance.NetworkLiveryKey = liveryKey;
            if (!GameManager.IsHeadless && (loadIfUnspawned || __instance.IsClient) && __instance.TryGetComponent(out Livery livery)) livery.Apply(liveryKey.Index);
            return false;
        }

        private void Apply(int index)
        {
            Material paint = Paint.Current.Skins[Scheme(own, index >= 0 && index < Paint.Schemes.Length ? index : 0)];
            foreach (Renderer surface in painted)
            {
                if (surface == null) continue;
                // A damaged part has its own copy of the material, which knows how badly it is hit.
                Material before = surface.sharedMaterial;
                float health = before != null && before.HasProperty("_HitPoints") ? before.GetFloat("_HitPoints") : 100f;
                surface.sharedMaterial = paint;
                if (health < 99.9f && paint.HasProperty("_HitPoints")) surface.material.SetFloat("_HitPoints", health);
            }
        }

        /// <summary>The list starts with the aircraft's own scheme and goes on from there.</summary>
        private static int Scheme(int own, int index) => (own + index) % Paint.Schemes.Length;
    }
}
