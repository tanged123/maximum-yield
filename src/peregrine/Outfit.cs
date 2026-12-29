using System;
using System.Linq;
using UnityEngine;

namespace Peregrine;

/// <summary>
/// Puts one of our paints on one FR-88, as soon as its pictures are there.
///
/// The surfaces are listed while the aircraft is built, because they can't be looked up later: the game takes an aircraft that is near
/// the camera apart, and its wings, tail and nose are then no longer below it. That goes for the hangar and the encyclopedia too.
/// </summary>
public sealed class Outfit : MonoBehaviour
{
    [SerializeField] private Renderer[] painted = Array.Empty<Renderer>();

    private int wanted;

    /// <summary>Lists every surface that wears our paint. Call this once all of them are there.</summary>
    internal void Set(Paint.Coat paint) =>
        painted = GetComponentsInChildren<Renderer>(true).Where(renderer => renderer.sharedMaterials.Any(material => material != null && paint.InsteadOf(material) != null)).ToArray();

    internal void Wear(int livery)
    {
        wanted = livery;
        enabled = !PutOn();
    }

    private void Update()
    {
        if (PutOn()) enabled = false;
    }

    private bool PutOn()
    {
        Paint.Coat paint = Liveries.Get(wanted);
        if (paint == null) return false;
        foreach (Renderer renderer in painted)
        {
            // A part that was shot off may be gone.
            if (renderer == null) continue;
            Material[] materials = renderer.sharedMaterials;
            bool changed = false;
            for (int i = 0; i < materials.Length; i++)
            {
                Material ours = materials[i] == null ? null : paint.InsteadOf(materials[i]);
                if (ours == null || ours == materials[i]) continue;
                materials[i] = ours;
                changed = true;
            }
            if (changed) renderer.sharedMaterials = materials;
        }
        return true;
    }
}
