using System;
using System.IO;
using System.Reflection;
using BepInEx;
using UnityEngine;

namespace AceTiers
{
    /// <summary>
    /// The card of a squadron's own intro: the emblem at the lower left, beside it a big name with two small lines, and
    /// what is said on the radio at the bottom. All sizes are parts of the screen's height, so it looks the same everywhere.
    /// </summary>
    internal static class IntroCard
    {
        private const float EmblemSize = 0.24f, EmblemX = 0.175f, EmblemY = 0.70f;
        private const float TextX = 0.32f, NameSize = 0.14f, NameY = 0.665f, LineSize = 0.034f, FirstY = 0.753f, SecondY = 0.799f;
        private const float RadioSize = 0.034f, RadioY = 0.905f, Margin = 0.06f;
        /// <summary>A block in the squadron's colour sweeps over each part and uncovers it, one part after the other.</summary>
        private const float Sweep = 0.3f, Stagger = 0.04f, FadeOut = 0.25f;

        private const string FontFile = "ArchivoBlack-Regular.ttf";
        private static Font font;
        private static GUIStyle style;
        private static Texture2D vignette;

        /// <summary>How visible something is that goes away after this many seconds.</summary>
        internal static float Fade(float remaining) => Mathf.Clamp01(remaining / FadeOut);

        internal static void Name(Texture2D emblem, Color colour, string name, string first, string second, float age, float fade)
        {
            float height = Screen.height, room = Screen.width / height - TextX - Margin;
            if (emblem != null)
            {
                float size = EmblemSize * height;
                Uncover(new Rect(EmblemX * height - size / 2f, EmblemY * height - size / 2f, size, size), colour, age, fade,
                    at => GUI.DrawTexture(at, emblem, ScaleMode.ScaleToFit, true));
            }
            Line(name.ToUpperInvariant(), NameSize, NameY, room, colour, age - Stagger, fade);
            if (string.IsNullOrEmpty(first)) (first, second) = (second, null); // a squadron without a tagline
            Line(first, LineSize, FirstY, room, colour, age - 2f * Stagger, fade);
            Line(second, LineSize, SecondY, room, colour, age - 3f * Stagger, fade);
        }

        internal static void Radio(string text, float fade)
        {
            float height = Screen.height;
            Vector2 size = Measure(text, RadioSize, Screen.width / height - 2f * Margin);
            Write(text, new Rect((Screen.width - size.x) / 2f, RadioY * height - size.y / 2f, size.x, size.y), fade);
        }

        /// <summary>Darker corners, which also keep white letters readable over clouds.</summary>
        internal static void Vignette(float fade)
        {
            if (vignette == null) vignette = MakeVignette();
            GUI.color = new Color(1f, 1f, 1f, fade);
            GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), vignette);
        }

        private static void Line(string text, float size, float y, float room, Color colour, float age, float fade)
        {
            if (string.IsNullOrEmpty(text)) return;
            float height = Screen.height;
            Vector2 measured = Measure(text, size, room);
            Uncover(new Rect(TextX * height, y * height - measured.y / 2f, measured.x, measured.y), colour, age, fade, at => Write(text, at, fade));
        }

        private static void Uncover(Rect place, Color colour, float age, float fade, Action<Rect> draw)
        {
            float half = age / (Sweep / 2f);
            if (half <= 0f) return;
            float shadow = Screen.height * 0.004f;
            if (half >= 2f)
            {
                GUI.color = new Color(1f, 1f, 1f, fade);
                draw(place);
                return;
            }
            float edge = Mathf.SmoothStep(0f, 1f, half < 1f ? half : half - 1f) * place.width;
            if (half >= 1f)
            {
                GUI.BeginGroup(new Rect(place.x, place.y, edge, place.height + shadow));
                GUI.color = new Color(1f, 1f, 1f, fade);
                draw(new Rect(0f, 0f, place.width, place.height));
                GUI.EndGroup();
            }
            GUI.color = new Color(colour.r, colour.g, colour.b, fade);
            // Letters don't fill their line, so neither does the block.
            float slack = place.height * 0.12f;
            Rect block = half < 1f ? new Rect(place.x, place.y + slack, edge, place.height - 2f * slack)
                : new Rect(place.x + edge, place.y + slack, place.width - edge, place.height - 2f * slack);
            GUI.DrawTexture(block, Texture2D.whiteTexture);
        }

        private static void Write(string text, Rect place, float fade)
        {
            float shadow = Mathf.Max(1f, style.fontSize * 0.03f + 0.4f);
            GUI.color = new Color(0f, 0f, 0f, 0.5f * fade);
            foreach (Vector2 to in new[] { new Vector2(-1f, 1f), new Vector2(1f, -0.5f), new Vector2(1f, 1f), new Vector2(0f, 2f) })
                GUI.Label(new Rect(place.x + to.x * shadow, place.y + to.y * shadow, place.width, place.height), text, style);
            GUI.color = new Color(1f, 1f, 1f, fade);
            GUI.Label(place, text, style);
        }

        /// <summary>Sets the style to this size, or smaller if the text wouldn't fit, and says how much room it takes.</summary>
        private static Vector2 Measure(string text, float size, float room)
        {
            if (style == null) style = MakeStyle();
            float height = Screen.height;
            style.fontSize = Mathf.RoundToInt(size * height);
            Vector2 measured = style.CalcSize(new GUIContent(text));
            if (measured.x <= room * height) return measured;
            style.fontSize = Mathf.Max(8, Mathf.FloorToInt(style.fontSize * room * height / measured.x));
            return style.CalcSize(new GUIContent(text));
        }

        private static GUIStyle MakeStyle()
        {
            if (font == null) font = LoadFont();
            var made = new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleLeft, wordWrap = false, richText = false, clipping = TextClipping.Overflow,
                padding = new RectOffset(0, 0, 0, 0), margin = new RectOffset(0, 0, 0, 0), fontStyle = font != null ? FontStyle.Normal : FontStyle.Bold
            };
            if (font != null) made.font = font;
            made.normal.textColor = Color.white;
            return made;
        }

        /// <summary>Unity reads a font only from a file, so the one in this plugin goes to BepInEx's cache first. Null if it can't be used.</summary>
        private static Font LoadFont()
        {
            try
            {
                string folder = Path.Combine(Paths.CachePath, "AceTiers"), path = Path.Combine(folder, FontFile);
                using (Stream packed = Assembly.GetExecutingAssembly().GetManifestResourceStream(FontFile))
                {
                    if (!File.Exists(path) || new FileInfo(path).Length != packed.Length)
                    {
                        Directory.CreateDirectory(folder);
                        using (FileStream file = File.Create(path)) packed.CopyTo(file);
                    }
                }
                var loaded = new Font(path) { hideFlags = HideFlags.HideAndDontSave };
                return loaded.HasCharacter('A') ? loaded : null;
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                return null; // the game's own font does it too
            }
        }

        private static Texture2D MakeVignette()
        {
            const int size = 64;
            var made = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    var from = new Vector2((x + 0.5f) / size * 2f - 1f, (y + 0.5f) / size * 2f - 1f);
                    made.SetPixel(x, y, new Color(0f, 0f, 0f, 0.5f * Mathf.SmoothStep(0f, 1f, (from.magnitude - 0.55f) / 0.85f)));
                }
            made.Apply(false, true);
            return made;
        }
    }
}
