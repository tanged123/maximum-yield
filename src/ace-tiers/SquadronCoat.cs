using System;
using System.Collections.Generic;
using System.Linq;
using BepInEx.Logging;
using UnityEngine;

namespace AceTiers
{
    /// <summary>A squadron's paint on a jet whose surfaces have materials of its mod's own. Works on copies of those.</summary>
    internal sealed class SquadronCoat : MonoBehaviour
    {
        private const string Mark = "Ace Tiers ";
        /// <summary>The jet's mod, or a livery that loads late, can still paint over ours at first.</summary>
        private const float Watch = 10f, Interval = 0.25f;
        /// <summary>The KR-44's small parts have one plain colour each. These are its hull's grey and its belly's blue.</summary>
        private static readonly string[] Upper = { "144 Fillet enamel", "144 Breakwater", "144 Pearl grey" }, Lower = { "144 Duct", "144 Ice blue" };

        /// <summary>The materials for one squadron's paint, shared by its jets.</summary>
        private sealed class Paint
        {
            internal Texture2D Skin;
            internal readonly Dictionary<int, Texture2D> Cut = new Dictionary<int, Texture2D>();
            internal readonly Dictionary<Material, Material> Ours = new Dictionary<Material, Material>();

            /// <summary>The part of the squadron's paint for one of the jet's sheets.</summary>
            internal Texture2D Sheet(SkinSheets layout, int sheet)
            {
                if (!Cut.TryGetValue(sheet, out Texture2D picture)) Cut.Add(sheet, picture = layout.Across == 1 ? Skin : Piece(Skin, layout, sheet));
                picture.wrapMode = TextureWrapMode.Repeat;      // the JF-17's skin lies one picture lower
                return picture;
            }
        }

        private static readonly List<Paint> paints = new List<Paint>();

        private readonly List<(Renderer Surface, Material Ours)> worn = new List<(Renderer, Material)>();
        private float next, until;

        /// <param name="liveries">For a jet with the game's livery shader: which part's sheet each surface had before it was painted.</param>
        internal static void Wear(Aircraft aircraft, SkinCopy copy, Dictionary<Renderer, string> liveries, Texture2D skin, Color upper, Color lower, ManualLogSource log)
        {
            Clear();
            Paint paint = paints.Find(p => p.Skin == skin);
            if (paint == null) paints.Add(paint = new Paint { Skin = skin });
            if (copy.Liveries)
            {
                var pictures = new Dictionary<Renderer, Texture2D>();
                foreach (KeyValuePair<Renderer, string> surface in liveries)
                    if (copy.Layout.SheetOf(surface.Value) is int sheet && sheet >= 0) pictures[surface.Key] = paint.Sheet(copy.Layout, sheet);
                LiveryOverlay.Wear(aircraft, pictures, false, log);
                return;
            }
            SquadronCoat coat = aircraft.GetComponent<SquadronCoat>();
            if (coat == null) coat = aircraft.gameObject.AddComponent<SquadronCoat>();
            coat.worn.Clear();
            Dictionary<Texture, int> sheets = copy.On(aircraft);
            foreach (Renderer surface in SkinCopy.All<Renderer>(aircraft))
            {
                Material before = surface.sharedMaterial;
                if (before == null || before.name.StartsWith(Mark, StringComparison.Ordinal)) continue;
                if (!paint.Ours.TryGetValue(before, out Material ours)) paint.Ours.Add(before, ours = Painted(before, copy.Layout, sheets, paint, upper, lower));
                if (ours == null) continue;
                surface.sharedMaterial = ours;
                coat.worn.Add((surface, ours));
            }
            coat.until = Time.unscaledTime + Watch;
            coat.enabled = true;
            log.LogInfo($"{skin.name} on {coat.worn.Count} surfaces of the {aircraft.definition.unitName}.");
        }

        /// <returns>A painted copy, or null for a material that isn't the hull's.</returns>
        private static Material Painted(Material before, SkinSheets layout, Dictionary<Texture, int> sheets, Paint paint, Color upper, Color lower)
        {
            Texture old = SkinCopy.Sheet(before);
            int sheet = old != null && sheets.TryGetValue(old, out int known) ? known : -1;
            bool above = Upper.Any(before.name.Contains), below = Lower.Any(before.name.Contains);
            if (sheet < 0 && !above && !below) return null;
            var ours = new Material(before) { name = Mark + before.name };
            ours.SetColor("_BaseColor", sheet >= 0 ? Color.white : above ? upper : lower);
            if (sheet < 0) return ours;
            ours.SetTexture("_BaseMap", paint.Sheet(layout, sheet));
            return ours;
        }

        private static Texture2D Piece(Texture2D skin, SkinSheets layout, int sheet)
        {
            // The smallest pictures would be less than a compressed block of 4 by 4 pixels.
            int levels = Math.Min(skin.mipmapCount, (int)Math.Log(layout.Tile, 2) - 1);
            var picture = new Texture2D(layout.Tile, layout.Tile, skin.format, levels, false) { name = $"{skin.name} {sheet + 1}", filterMode = FilterMode.Trilinear, anisoLevel = 8 };
            picture.Apply(false, true);
            Vector2Int corner = layout.Corner(sheet);
            for (int level = 0; level < levels; level++)
                Graphics.CopyTexture(skin, 0, level, corner.x >> level, corner.y >> level, layout.Tile >> level, layout.Tile >> level, picture, 0, level, 0, 0);
            return picture;
        }

        /// <summary>NO Aces High throws a livery's picture away when nobody wears it any more. Then its materials go too.</summary>
        private static void Clear()
        {
            foreach (Paint old in paints.Where(p => p.Skin == null))
            {
                foreach (Material material in old.Ours.Values) if (material != null) Destroy(material);
                foreach (Texture2D picture in old.Cut.Values) if (picture != null) Destroy(picture);
            }
            paints.RemoveAll(p => p.Skin == null);
        }

        private void LateUpdate()
        {
            if (Time.unscaledTime < next) return;
            next = Time.unscaledTime + Interval;
            foreach ((Renderer surface, Material ours) in worn)
                if (surface != null && ours != null && (surface.sharedMaterial == null || !surface.sharedMaterial.name.StartsWith(Mark, StringComparison.Ordinal))) surface.sharedMaterial = ours;
            if (Time.unscaledTime > until) enabled = false;
        }
    }
}
