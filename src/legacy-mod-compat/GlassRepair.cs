using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace LegacyModCompat
{
    /// <summary>
    /// Game version 0.35 changed what the shader for the inside of a canopy does with its colour. The colour's alpha is now how
    /// opaque clear glass is, and the colour itself how much it mirrors. Mods made before that have it at plain white, so
    /// their canopies are a bright, foggy mirror. The game's own canopies use a dark colour with an alpha of 0.35 or less.
    ///
    /// Such glass gets the colour and haze of the game's SAH-46 Chicane. The mod's own picture stays, with its tint, frame
    /// edges and markings.
    /// </summary>
    internal static class GlassRepair
    {
        private const string InsideGlassShader = "Shader Graphs/canopy_int";

        /// <summary>Unity prefab name of the SAH-46 Chicane.</summary>
        private const string DonorPrefab = "AttackHelo1";

        /// <summary>A little above the game's own highest value and the shader's default, both 0.35.</summary>
        private const float HighestClearAlpha = 0.4f;

        /// <summary>The colour has no readable name in the game's shader.</summary>
        internal const string Colour = "Color_ebc4234c048d46f093d81898c9ff2cd0";

        /// <summary>How smooth the glass is, and how it lights up when looking towards the sun.</summary>
        internal static readonly string[] Numbers =
        {
            "_Smoothness", "_Strength_Mult", "_PowerMin", "_PowerMax", "_Ambient_Contribution", "_Grime_Tiling", "_Flecks_Tiling",
        };

        /// <summary>Dirt and crack pictures that all of the game's canopies share. The unnamed one holds the cracks.</summary>
        internal static readonly string[] SharedPictures =
        {
            "_Transmission_Strength", "_Transmission_Roughness",
            "_SampleTexture2D_51ab9e981153496b807052eb4be84d33_Texture_1_Texture2D",
        };

        /// <summary>The game's layer "Cockpit": only the cockpit camera draws it. All glass of the game's own cockpits is on it.</summary>
        internal const int CockpitOnly = 3;

        /// <summary>The game's layer "CockpitAndExternal": the cockpit camera draws it, and the main camera too.</summary>
        internal const int CockpitAndOutside = 14;

        internal static bool IsFoggy(float alpha) => alpha > HighestClearAlpha;

        /// <summary>The glass cleared so far, so that it can still be told apart from glass that was fine.</summary>
        private static readonly HashSet<Material> Cleared = new HashSet<Material>();

        /// <summary>Aircraft that already have their line in the log.</summary>
        private static readonly HashSet<string> Logged = new HashSet<string>();

        internal static void Run(string aircraft, Renderer[] cockpit, bool hide)
        {
            Renderer[] panes = cockpit.Where(r => r && InsideGlass(r).Any()).ToArray();
            Material[] foggy = panes.SelectMany(InsideGlass).Distinct().Where(m => IsFoggy(m.GetColor(Colour).a)).ToArray();
            if (foggy.Length > 0)
            {
                Material donor = FindDonor() ?? throw new InvalidOperationException($"the game's {DonorPrefab} has no clear canopy to copy from");
                foreach (Material glass in foggy)
                {
                    Plugin.Log.LogInfo($"Cleared the canopy of {aircraft}: {glass.name}, alpha {glass.GetColor(Colour).a:0.00}");
                    Copy(donor, glass);
                    Cleared.Add(glass);
                }
            }
            else if (Logged.Add(aircraft))
            {
                Plugin.Log.LogInfo($"Nothing to clear in {aircraft}: {panes.Length} panes of canopy glass");
            }
            // The game switches the renderers on again at the next visit, so showing the glass needs no code.
            if (hide)
                foreach (Renderer pane in panes.Where(p => InsideGlass(p).Any(Cleared.Contains)))
                    pane.enabled = false;
        }

        /// <summary>
        /// Takes the inside of a canopy away from the main camera. That camera draws nothing nearer than 0.2 m, so in a narrow
        /// cockpit it cuts the glass off in a straight-edged outline. Together with the cockpit camera's whole pane, the part
        /// beyond 0.2 m was tinted twice: a large dark disc in the middle of the view. Nothing is lost outside, because the
        /// game switches these renderers off in every other view.
        /// </summary>
        internal static void DrawOnce(string aircraft, Renderer[] cockpit)
        {
            int moved = 0;
            foreach (Renderer pane in cockpit)
            {
                if (!pane || pane.gameObject.layer != CockpitAndOutside || !InsideGlass(pane).Any()) continue;
                pane.gameObject.layer = CockpitOnly;
                moved++;
            }
            if (moved > 0) Plugin.Log.LogInfo($"The canopy of {aircraft} was drawn twice, now once: {moved} panes");
        }

        private static void Copy(Material donor, Material glass)
        {
            glass.SetColor(Colour, donor.GetColor(Colour));
            foreach (string number in Numbers) glass.SetFloat(number, donor.GetFloat(number));
            foreach (string picture in SharedPictures)
                if (!glass.GetTexture(picture)) glass.SetTexture(picture, donor.GetTexture(picture));
        }

        private static Material FindDonor()
        {
            AircraftDefinition definition = Encyclopedia.i.aircraft.FirstOrDefault(a => a && a.unitPrefab && a.unitPrefab.name == DonorPrefab);
            return definition
                ? definition.unitPrefab.GetComponentsInChildren<Renderer>(true).SelectMany(InsideGlass)
                    .FirstOrDefault(m => !IsFoggy(m.GetColor(Colour).a))
                : null;
        }

        private static IEnumerable<Material> InsideGlass(Renderer renderer) =>
            renderer.sharedMaterials.Where(m => m && m.shader && m.shader.name == InsideGlassShader);
    }
}
