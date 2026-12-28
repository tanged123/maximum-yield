using System;
using System.IO;
using System.Reflection;
using System.Threading;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

namespace AceTiers
{
    /// <summary>
    /// Squadrons without a picture of their own get an emblem that NO Aces High draws from the squadron's name. This sews that
    /// emblem's figure, in the same colours, into a patch like those of the named squadrons. The mod's own Emblem holds the
    /// result, so its cards, the paint of the jets and other mods show it without knowing.
    /// </summary>
    internal static class Patches
    {
        private const string Letters = "patch-letters.bin.gz";
        /// <summary>The mod asks for a small picture first. That one is sewn at this size and then halved.</summary>
        private const int Smallest = 512;

        private static ManualLogSource log;
        private static Settings settings;
        private static PatchSewer sewer;
        private static MethodInfo paint, crestOf, schemeOf, seedOf;
        private static FieldInfo figure, field, frame, device;
        private static Type crest;
        private static int failed;

        /// <summary>
        /// The squadron whose emblem is being made. The mod paints in a background task that doesn't know the name; an
        /// AsyncLocal goes along with every task that is started while it is set.
        /// </summary>
        private static readonly AsyncLocal<string> squadron = new AsyncLocal<string>();

        internal static void Apply(Harmony harmony, Assembly mod, Settings chosen, ManualLogSource logger)
        {
            settings = chosen;
            log = logger;
            Type emblem = Bind(mod);
            MethodInfo older = AccessTools.DeclaredMethod(emblem, "Paint") ?? throw new MissingMethodException("Emblem", "Paint");
            MethodInfo generate = AccessTools.DeclaredMethod(emblem, "Generate") ?? throw new MissingMethodException("Emblem", "Generate");
            using (Stream letters = typeof(Patches).Assembly.GetManifestResourceStream(Letters)) sewer = new PatchSewer(PatchLetters.Read(letters));

            HarmonyMethod Own(string name) => new HarmonyMethod(typeof(Patches), name);
            harmony.Patch(generate, prefix: Own(nameof(Begin)), finalizer: Own(nameof(End)));
            harmony.Patch(paint, prefix: Own(nameof(SewCrest)));
            harmony.Patch(older, prefix: Own(nameof(SewOlder)));
        }

        internal static Type Bind(Assembly mod)
        {
            Type emblem = mod.GetType("NOAcesHigh.Emblem", true);
            crest = mod.GetType("NOAcesHigh.CrestDesign", true);
            figure = Field("Figure"); field = Field("Field"); frame = Field("Frame"); device = Field("Device");
            crestOf = Method(crest, "Of", typeof(int));
            schemeOf = Method(crest, "SchemeOf", typeof(int));
            paint = Method(crest, "Paint", typeof(Color), typeof(string), typeof(int));
            seedOf = Method(emblem, "Seed", typeof(string));
            return emblem;
        }

        private static void Begin(string squadronName) => squadron.Value = settings.SewnEmblems ? squadronName : null;

        private static void End() => squadron.Value = null;

        /// <summary>One of the mod's 56 figures.</summary>
        /// <returns>False when the patch is ready, which skips the mod's own drawing.</returns>
        private static bool SewCrest(object __instance, Color main, string scheme, int size, ref Color32[] __result) =>
            !Sewn(__instance, main, scheme, size, ref __result);

        /// <summary>One of the mod's older badges, such as a roundel. They have no figure, so the name picks one, as it does for the others.</summary>
        private static bool SewOlder(int seed, Color colour, int size, ref Color32[] __result) =>
            squadron.Value == null || !Sewn(crestOf.Invoke(null, new object[] { seed }), colour, (string)schemeOf.Invoke(null, new object[] { seed }), size, ref __result);

        private static bool Sewn(object design, Color colour, string scheme, int size, ref Color32[] result)
        {
            string name = squadron.Value;
            if (name == null) return false;
            squadron.Value = null; // The figure itself comes from the mod's own drawing.
            try
            {
                int large = Math.Max(size, Smallest);
                FigureOf(design, large, out float[] body, out float[] second);
                byte[] patch = sewer.Sew(body, second, large, PatchThreads.For(new Thread(colour.r, colour.g, colour.b), scheme),
                    ShapeOf((string)field.GetValue(design), (string)frame.GetValue(design)), DeviceOf((string)device.GetValue(design)), name);
                result = Turned(patch, large, size);
                JetPaint.Know(name, colour);
                return true;
            }
            catch (Exception ex)
            {
                if (Interlocked.Exchange(ref failed, 1) == 0) log.LogError($"The emblem of {name} can't be sewn, so it stays as NO Aces High draws it: {ex}");
                return false;
            }
            finally { squadron.Value = name; }
        }

        /// <summary>The figure alone, as the mod draws it.</summary>
        private static void FigureOf(object design, int size, out float[] body, out float[] second)
        {
            object plain = Activator.CreateInstance(crest, true);
            figure.SetValue(plain, figure.GetValue(design));
            field.SetValue(plain, "disc");
            frame.SetValue(plain, "plain");
            device.SetValue(plain, "bare");
            Separate((Color32[])paint.Invoke(plain, new object[] { Color.red, "colourOnDark", size }), size, out body, out second);
        }

        /// <summary>The figure and the colouring of a squadron's emblem, for its jets.</summary>
        /// <param name="design">The mod's design, or null for its older badges, whose figure the name picks.</param>
        internal static void Read(string name, object design, string scheme, int size, out float[] body, out float[] second, out string colouring)
        {
            var seed = new object[] { seedOf.Invoke(null, new object[] { name }) };
            colouring = scheme ?? (string)schemeOf.Invoke(null, seed);
            FigureOf(design ?? crestOf.Invoke(null, seed), size, out body, out second);
        }

        /// <summary>
        /// In this scheme with pure red, the ground is almost black, the figure red and its second colour almost white. So the
        /// parts can be told apart even where they mix at an edge. The mod's rows start at the bottom, ours at the top.
        /// </summary>
        private static void Separate(Color32[] drawn, int size, out float[] body, out float[] second)
        {
            body = new float[drawn.Length];
            second = new float[drawn.Length];
            for (int i = 0; i < drawn.Length; i++)
            {
                Color32 pixel = drawn[(size - 1 - i / size) * size + i % size];
                if (pixel.a < 255) continue;
                second[i] = Mathf.Clamp01((pixel.g / 255f - 0.08f) / 0.87f);
                body[i] = Mathf.Clamp01((pixel.r / 255f - 0.07f - 0.88f * second[i]) / 0.93f);
            }
        }

        private static Color32[] Turned(byte[] patch, int large, int size)
        {
            int step = large / size, count = step * step;
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    int red = 0, green = 0, blue = 0, alpha = 0;
                    for (int k = 0; k < count; k++)
                    {
                        int at = (((size - 1 - y) * step + k / step) * large + x * step + k % step) * 4, cover = patch[at + 3];
                        red += patch[at] * cover; green += patch[at + 1] * cover; blue += patch[at + 2] * cover; alpha += cover;
                    }
                    if (alpha > 0) pixels[y * size + x] = new Color32((byte)(red / alpha), (byte)(green / alpha), (byte)(blue / alpha), (byte)(alpha / count));
                }
            return pixels;
        }

        /// <summary>The patch's shape follows the ground that the mod would have drawn.</summary>
        private static PatchShape ShapeOf(string ground, string frame)
        {
            switch (ground)
            {
                case "disc": return PatchShape.Circle;
                case "shield": return PatchShape.Shield;
                case "triangle": return PatchShape.Arch;
                case "slab": return frame == "border" ? PatchShape.Square : PatchShape.Octagon;
                default: return PatchShape.Sun;
            }
        }

        private static PatchDevice DeviceOf(string name) => Enum.TryParse(name, true, out PatchDevice known) ? known : PatchDevice.Diamond;

        private static FieldInfo Field(string name) => AccessTools.DeclaredField(crest, name) ?? throw new MissingFieldException(crest.Name, name);

        private static MethodInfo Method(Type type, string name, params Type[] parameters) =>
            AccessTools.DeclaredMethod(type, name, parameters) ?? throw new MissingMethodException(type.Name, name);
    }
}
