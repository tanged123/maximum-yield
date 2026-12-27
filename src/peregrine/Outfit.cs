using System;
using UnityEngine;

namespace Peregrine;

/// <summary>Puts one of our paints on one FR-88, as soon as its pictures are there.</summary>
public sealed class Outfit : MonoBehaviour
{
    private int wanted;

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
        foreach (Renderer renderer in GetComponentsInChildren<Renderer>(true))
        {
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
