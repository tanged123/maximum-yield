using System;
using System.IO;
using System.Reflection;
using BepInEx;
using TMPro;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;
using UnityEngine.UI;

namespace AceTiers
{
    /// <summary>
    /// The card of a squadron's own intro: the emblem at the lower left, beside it a big name with two small lines, and
    /// what is said on the radio at the bottom. All sizes are parts of the screen's height, so it looks the same everywhere.
    /// It has a canvas of its own with TextMeshPro letters: Unity's older text can't use the font in this plugin (it draws
    /// Arial instead), and its large letters have rough edges. Whatever isn't asked for again in a frame goes away.
    /// </summary>
    internal sealed class IntroCard : MonoBehaviour
    {
        private const float EmblemSize = 0.24f, EmblemX = 0.175f, EmblemY = 0.70f;
        private const float TextX = 0.32f, NameSize = 0.14f, NameY = 0.665f, LineSize = 0.034f, FirstY = 0.753f, SecondY = 0.799f;
        private const float RadioSize = 0.034f, RadioY = 0.905f, Margin = 0.06f;
        /// <summary>A block in the squadron's colour sweeps over each part and uncovers it, one part after the other.</summary>
        private const float Sweep = 0.3f, Stagger = 0.04f, FadeOut = 0.25f;
        /// <summary>Over the HUD and the menus, under what covers the whole screen.</summary>
        private const int Order = 30000;

        private static IntroCard card;
        private RawImage vignette;
        private int vignetteShown;
        private Part emblem, title, first, second, radio;

        /// <summary>How visible something is that goes away after this many seconds.</summary>
        internal static float Fade(float remaining) => Mathf.Clamp01(remaining / FadeOut);

        /// <summary>Call it once a frame before an intro: it gets the card ready bit by bit, so that the first one doesn't stop the picture.</summary>
        internal static void Warm()
        {
            if (card == null) card = Make();
            else CardFont.Warm();
        }

        internal static void Name(Texture2D picture, Color colour, string words, string line, string last, float age, float fade)
        {
            Warm();
            float height = Screen.height, room = Screen.width / height - TextX - Margin;
            if (picture != null)
            {
                float size = EmblemSize * height;
                card.emblem.Picture(picture, size);
                card.emblem.Uncover(new Vector2(EmblemX * height - size / 2f, EmblemY * height), colour, age, fade);
            }
            card.title.Line(words.ToUpperInvariant(), NameSize, NameY, room, colour, age - Stagger, fade);
            if (string.IsNullOrEmpty(line)) (line, last) = (last, null); // a squadron without a tagline
            card.first.Line(line, LineSize, FirstY, room, colour, age - 2f * Stagger, fade);
            card.second.Line(last, LineSize, SecondY, room, colour, age - 3f * Stagger, fade);
        }

        internal static void Radio(string text, float fade)
        {
            Warm();
            float height = Screen.height;
            card.radio.Write(text, RadioSize, Screen.width / height - 2f * Margin);
            card.radio.Show(new Vector2((Screen.width - card.radio.Size.x) / 2f, RadioY * height), fade);
        }

        /// <summary>Darker corners, which also keep white letters readable over clouds.</summary>
        internal static void Vignette(float fade)
        {
            Warm();
            card.vignette.color = new Color(1f, 1f, 1f, fade);
            card.vignette.enabled = true;
            card.vignetteShown = Time.frameCount;
        }

        private static IntroCard Make()
        {
            var root = new GameObject("Ace Tiers intro card", typeof(Canvas));
            DontDestroyOnLoad(root);
            var canvas = root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay; // without a scaler, one unit is one pixel
            canvas.sortingOrder = Order;
            canvas.additionalShaderChannels |= AdditionalCanvasShaderChannels.TexCoord1; // where TextMeshPro keeps the letters' scale
            IntroCard made = root.AddComponent<IntroCard>();
            made.vignette = Child(root.transform, "Vignette").gameObject.AddComponent<RawImage>();
            made.vignette.texture = MakeVignette();
            made.vignette.raycastTarget = false;
            made.vignette.enabled = false;
            RectTransform whole = made.vignette.rectTransform;
            whole.anchorMin = Vector2.zero;
            whole.anchorMax = Vector2.one;
            whole.sizeDelta = Vector2.zero;
            made.emblem = new Part(root.transform, "Emblem", false);
            made.title = new Part(root.transform, "Name", true);
            made.first = new Part(root.transform, "First line", true);
            made.second = new Part(root.transform, "Second line", true);
            made.radio = new Part(root.transform, "Radio", true);
            return made;
        }

        /// <summary>The intro asks for the card after this in a frame, so what it last asked for is one frame old here.</summary>
        private void LateUpdate()
        {
            if (Time.frameCount - vignetteShown > 1) vignette.enabled = false;
            emblem.HideIfOld();
            title.HideIfOld();
            first.HideIfOld();
            second.HideIfOld();
            radio.HideIfOld();
        }

        /// <summary>An empty rectangle that hangs from its parent's upper left corner.</summary>
        private static RectTransform Child(Transform parent, string called)
        {
            var place = (RectTransform)new GameObject(called, typeof(RectTransform)).transform;
            place.SetParent(parent, false);
            place.anchorMin = place.anchorMax = place.pivot = new Vector2(0f, 1f);
            return place;
        }

        /// <summary>The emblem or one line of text, with the block that uncovers it.</summary>
        private sealed class Part
        {
            private readonly RectTransform whole, window;
            private readonly CanvasGroup group;
            private readonly RectMask2D mask;
            private readonly Image block;
            private readonly RawImage picture;
            private readonly TextMeshProUGUI letters, edge;
            private string text;
            private Vector2 measuredFor;
            private int shown;

            internal Vector2 Size { get; private set; }

            internal Part(Transform parent, string called, bool written)
            {
                whole = Child(parent, called);
                group = whole.gameObject.AddComponent<CanvasGroup>();
                group.blocksRaycasts = group.interactable = false;
                window = Child(whole, "Window");
                mask = window.gameObject.AddComponent<RectMask2D>();
                if (written)
                {
                    edge = Label("Edge", CardFont.Edge, new Color(0f, 0f, 0f, CardFont.EdgeStrength));
                    letters = Label("Letters", null, Color.white);
                }
                else
                {
                    picture = Child(window, "Picture").gameObject.AddComponent<RawImage>();
                    picture.raycastTarget = false;
                }
                block = Child(whole, "Block").gameObject.AddComponent<Image>();
                block.raycastTarget = false;
                whole.gameObject.SetActive(false);
            }

            private TextMeshProUGUI Label(string called, Material material, Color colour)
            {
                var label = Child(window, called).gameObject.AddComponent<TextMeshProUGUI>();
                label.font = CardFont.Letters;
                if (material != null) label.fontSharedMaterial = material;
                label.color = colour;
                label.richText = label.parseCtrlCharacters = false;
                label.textWrappingMode = TextWrappingModes.NoWrap;
                label.overflowMode = TextOverflowModes.Overflow;
                label.alignment = TextAlignmentOptions.MidlineLeft;
                label.raycastTarget = false;
                return label;
            }

            internal void Picture(Texture2D shownNow, float size)
            {
                float larger = Mathf.Max(shownNow.width, shownNow.height);
                var fits = new Vector2(size * shownNow.width / larger, size * shownNow.height / larger);
                picture.texture = shownNow;
                picture.rectTransform.sizeDelta = fits;
                picture.rectTransform.anchoredPosition = new Vector2((size - fits.x) / 2f, (fits.y - size) / 2f);
                Size = new Vector2(size, size);
            }

            /// <summary>Sets the text at this size, or smaller if it wouldn't fit.</summary>
            internal void Write(string words, float size, float room)
            {
                float height = Screen.height;
                var now = new Vector2(size * height, room * height);
                if (words == text && now == measuredFor) return;
                text = words;
                measuredFor = now;
                letters.fontSize = now.x;
                Vector2 takes = letters.GetPreferredValues(words, Mathf.Infinity, Mathf.Infinity);
                if (takes.x > now.y)
                {
                    letters.fontSize = Mathf.Max(8f, Mathf.Floor(now.x * now.y / takes.x));
                    takes = letters.GetPreferredValues(words, Mathf.Infinity, Mathf.Infinity);
                }
                edge.fontSize = letters.fontSize;
                letters.text = edge.text = words;
                Size = letters.rectTransform.sizeDelta = edge.rectTransform.sizeDelta = new Vector2(Mathf.Ceil(takes.x), Mathf.Ceil(takes.y));
            }

            internal void Line(string words, float size, float y, float room, Color colour, float age, float fade)
            {
                if (string.IsNullOrEmpty(words)) return;
                Write(words, size, room);
                float height = Screen.height;
                Uncover(new Vector2(TextX * height, y * height), colour, age, fade);
            }

            /// <summary>Shows all of it. The place is the middle of its left side, in pixels from the screen's upper left corner.</summary>
            internal void Show(Vector2 place, float fade)
            {
                Put(place, fade);
                Open(Size.x, true);
                block.enabled = false;
            }

            internal void Uncover(Vector2 place, Color colour, float age, float fade)
            {
                float half = age / (Sweep / 2f);
                if (half <= 0f) return;
                if (half >= 2f)
                {
                    Show(place, fade);
                    return;
                }
                Put(place, fade);
                float reached = Mathf.SmoothStep(0f, 1f, half < 1f ? half : half - 1f) * Size.x;
                Open(half < 1f ? 0f : reached, false);
                // Letters don't fill their line, so neither does the block.
                float slack = Size.y * 0.12f;
                block.enabled = true;
                block.color = new Color(colour.r, colour.g, colour.b, 1f);
                block.rectTransform.anchoredPosition = new Vector2(half < 1f ? 0f : reached, -slack);
                block.rectTransform.sizeDelta = new Vector2(half < 1f ? reached : Size.x - reached, Size.y - 2f * slack);
            }

            private void Put(Vector2 place, float fade)
            {
                if (!whole.gameObject.activeSelf) whole.gameObject.SetActive(true);
                shown = Time.frameCount;
                group.alpha = fade;
                whole.sizeDelta = Size;
                // Whole pixels, so that straight strokes stay sharp.
                whole.anchoredPosition = new Vector2(Mathf.Round(place.x), -Mathf.Round(place.y - Size.y / 2f));
            }

            /// <summary>Shows this much from the left. The soft edge reaches past the letters, so the window does too.</summary>
            private void Open(float width, bool all)
            {
                window.gameObject.SetActive(all || width > 0f);
                window.sizeDelta = new Vector2(width, Size.y);
                float past = -Size.y / 4f;
                mask.padding = new Vector4(past, past, 0f, past);
                mask.enabled = !all;
            }

            internal void HideIfOld()
            {
                if (Time.frameCount - shown > 1 && whole.gameObject.activeSelf) whole.gameObject.SetActive(false);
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

    /// <summary>Archivo Black for the card, sharp at any size, and the soft dark edge that keeps it readable over clouds.</summary>
    internal static class CardFont
    {
        internal const float EdgeStrength = 0.45f;
        private const float EdgeReach = 0.1f, EdgeSoftness = 0.7f;
        private const string FontFile = "ArchivoBlack-Regular.ttf";
        /// <summary>Drawn this large in the atlas, because a name is about 200 pixels high on a 1440 pixel screen.</summary>
        private const int Points = 160, Around = 12, Atlas = 2048;
        private const string Usual = "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789 /-.,'?!&";

        private static Font source; // the atlas reads from it for as long as the game runs
        private static TMP_FontAsset letters;
        private static Material edge;
        private static int warmed;

        internal static TMP_FontAsset Letters => letters != null ? letters : letters = Load();

        /// <summary>The same letters, spread and blurred, to lie in black under the white ones.</summary>
        internal static Material Edge
        {
            get
            {
                if (edge != null) return edge;
                edge = new Material(Letters.material) { name = "Ace Tiers card edge", hideFlags = HideFlags.HideAndDontSave };
                edge.SetFloat(ShaderUtilities.ID_FaceDilate, EdgeReach);
                edge.SetFloat(ShaderUtilities.ID_OutlineSoftness, EdgeSoftness);
                return edge;
            }
        }

        /// <summary>Draws the next usual character into the atlas.</summary>
        internal static void Warm()
        {
            if (warmed < Usual.Length) Letters.HasCharacter(Usual[warmed++], false, true);
        }

        /// <summary>The font in this plugin, or the game's own when that can't be used.</summary>
        private static TMP_FontAsset Load()
        {
            try
            {
                source = new Font(Unpack());
                TMP_FontAsset made = TMP_FontAsset.CreateFontAsset(source, Points, Around, GlyphRenderMode.SDFAA, Atlas, Atlas, AtlasPopulationMode.Dynamic, true);
                if (made != null && made.HasCharacter('A', false, true))
                {
                    made.name = "Archivo Black (Ace Tiers)";
                    made.hideFlags |= HideFlags.DontUnloadUnusedAsset;
                    source.hideFlags |= HideFlags.DontUnloadUnusedAsset;
                    if (made.fallbackFontAssetTable == null) made.fallbackFontAssetTable = new System.Collections.Generic.List<TMP_FontAsset>();
                    if (TMP_Settings.defaultFontAsset != null) made.fallbackFontAssetTable.Add(TMP_Settings.defaultFontAsset); // for letters it lacks
                    Intros.Log.LogInfo("The intro card's font is ready: Archivo Black.");
                    return made;
                }
                Intros.Log.LogWarning("The intro card's font has no letters, the card uses the game's own.");
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                Intros.Log.LogWarning($"The intro card's font can't be unpacked, the card uses the game's own: {ex.Message}");
            }
            return TMP_Settings.defaultFontAsset ?? throw new InvalidOperationException("There is no font for the intro card.");
        }

        /// <summary>Unity reads a font only from a file, so the one in this plugin goes to BepInEx's cache first.</summary>
        private static string Unpack()
        {
            string folder = Path.Combine(Paths.CachePath, "AceTiers"), path = Path.Combine(folder, FontFile);
            using (Stream packed = Assembly.GetExecutingAssembly().GetManifestResourceStream(FontFile))
            {
                if (File.Exists(path) && new FileInfo(path).Length == packed.Length) return path;
                Directory.CreateDirectory(folder);
                using (FileStream file = File.Create(path)) packed.CopyTo(file);
            }
            return path;
        }
    }
}
