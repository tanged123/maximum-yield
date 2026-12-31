using System.Collections.Generic;
using System.Linq;
using BepInEx.Logging;
using UnityEngine;

namespace AceTiers
{
    /// <summary>
    /// Some mods lay their livery over each surface in a property block, which hides the paint that NO Aces High puts in the material.
    /// This puts the squadron's paint in the block as well, and again whenever the mod lays its own there, as the Su-34 does with
    /// every hit it takes.
    /// </summary>
    internal sealed class LiveryOverlay : MonoBehaviour
    {
        internal const string Livery = "_Livery";
        private const string Colour = "_Basecolor";
        /// <summary>Seconds. A part that was just hit shows its mod's paint for at most this long.</summary>
        private const float Interval = 0.1f;

        private static readonly MaterialPropertyBlock block = new MaterialPropertyBlock();
        private (Renderer Surface, Texture2D Picture)[] worn;
        private bool onlyOver;
        private float next;

        /// <param name="pictures">What each surface has to show.</param>
        /// <param name="onlyOver">Leave surfaces alone that nothing lies over: their materials show the paint already.</param>
        internal static void Wear(Aircraft aircraft, Dictionary<Renderer, Texture2D> pictures, bool onlyOver, ManualLogSource log)
        {
            LiveryOverlay overlay = aircraft.GetComponent<LiveryOverlay>();
            int over = pictures.Keys.Count(surface => Enumerable.Range(0, surface.sharedMaterials.Length).Any(slot => SkinCopy.Laid(surface, slot) != null));
            if (onlyOver && over == 0)
            {
                if (overlay != null) Destroy(overlay);
                return;
            }
            if (overlay == null) overlay = aircraft.gameObject.AddComponent<LiveryOverlay>();
            overlay.worn = pictures.Select(surface => (surface.Key, surface.Value)).ToArray();
            overlay.onlyOver = onlyOver;
            overlay.Lay();
            log.LogInfo($"{aircraft.definition.unitName}: the squadron's paint lies on {(onlyOver ? over : pictures.Count)} surfaces, {over} of them over the mod's own.");
        }

        private void LateUpdate()
        {
            if (Time.unscaledTime < next) return;
            next = Time.unscaledTime + Interval;
            Lay();
        }

        private void Lay()
        {
            foreach ((Renderer surface, Texture2D picture) in worn)
            {
                // NO Aces High throws a livery's picture away when nobody wears it any more.
                if (surface == null || picture == null || (onlyOver && !surface.HasPropertyBlock())) continue;
                Material[] materials = surface.sharedMaterials;
                bool whole = false;
                // The picture was made for the sheet of the first material, and others can have another.
                for (int slot = 0; slot < (onlyOver ? materials.Length : 1); slot++)
                {
                    if (materials[slot] == null || !materials[slot].HasProperty(Livery)) continue;
                    // A block for one material replaces the one for the whole surface.
                    surface.GetPropertyBlock(block, slot);
                    if (block.isEmpty && (onlyOver || materials.Length == 1)) whole = true;
                    else if (Put(picture)) surface.SetPropertyBlock(block, slot);
                }
                if (!whole) continue;
                surface.GetPropertyBlock(block);
                if (Put(picture)) surface.SetPropertyBlock(block);
            }
        }

        /// <returns>False if nothing has to change.</returns>
        private bool Put(Texture2D picture)
        {
            Texture before = block.GetTexture(Livery);
            if (before == picture || (before == null && onlyOver)) return false;
            // The Su-34 has its paint in the skin's base colour too.
            if (before != null && block.GetTexture(Colour) == before) block.SetTexture(Colour, picture);
            block.SetTexture(Livery, picture);
            return true;
        }
    }
}
