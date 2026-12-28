using System;
using System.Collections.Concurrent;
using System.Linq;
using System.Reflection;
using System.Threading;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

namespace AceTiers
{
    /// <summary>
    /// Makes the paint and the emblem of made-up squadrons belong together. NO Aces High designs a livery in one call. Before it,
    /// the livery's colours are matched to the squadron's patch and the patch is exchanged for its figure alone; after it, when
    /// the paint under the emblem is known, the figure gets colours that stand out from it. The patterns, the trims and the
    /// places stay the mod's own.
    /// </summary>
    internal static class JetPaint
    {
        private const int Size = 512;
        /// <summary>Without the patch's border and name, the figure itself can be larger.</summary>
        private const float Larger = 1.15f;

        private static ManualLogSource log;
        private static Type image;
        private static FieldInfo squadron, picture, crest, scheme, scale, treatment, places, style;
        private static FieldInfo ground, camouflage, belly, accent, accent2, tonal, chance, drawn, under;
        private static FieldInfo finColour, finBands, rudder;
        private static Thread[][] camouflages;
        private static int failed;

        /// <summary>The colours of the squadrons whose emblem was sewn. The mod's livery doesn't say them.</summary>
        private static readonly ConcurrentDictionary<string, Color> colours = new ConcurrentDictionary<string, Color>();

        internal static void Know(string name, Color colour) => colours[name] = colour;

        internal static void Apply(Harmony harmony, Assembly mod, ManualLogSource logger)
        {
            log = logger;
            Bind(mod);
            MethodInfo build = AccessTools.DeclaredMethod(mod.GetType("NOAcesHigh.LiveryDesign", true), "Build") ?? throw new MissingMethodException("LiveryDesign", "Build");
            harmony.Patch(build, prefix: new HarmonyMethod(typeof(JetPaint), nameof(Before)), postfix: new HarmonyMethod(typeof(JetPaint), nameof(After)));
        }

        internal static void Bind(Assembly mod)
        {
            Type recipe = mod.GetType("NOAcesHigh.LiveryRecipe", true), look = mod.GetType("NOAcesHigh.LiveryStyle", true), design = mod.GetType("NOAcesHigh.LiveryDesign", true);
            image = mod.GetType("NOAcesHigh.LiveryImage", true);
            squadron = Field(recipe, "Squadron"); picture = Field(recipe, "Picture"); crest = Field(recipe, "Crest"); scheme = Field(recipe, "CrestColours");
            scale = Field(recipe, "Scale"); treatment = Field(recipe, "Treatment"); places = Field(recipe, "EmblemPlacement"); style = Field(recipe, "Style");
            ground = Field(look, "Base"); camouflage = Field(look, "CamoColours"); belly = Field(look, "Belly");
            accent = Field(look, "Accent"); accent2 = Field(look, "Accent2"); tonal = Field(look, "Tonal");
            drawn = Field(design, "_crest"); under = Field(design, "_underCrest");
            chance = Field(look, "Seed"); finColour = Field(look, "FinColour"); finBands = Field(look, "FinBands"); rudder = Field(look, "Rudder");
            camouflages = new[] { "RealCamos", "Families" }.SelectMany(name => (Color[][])Field(look, name).GetValue(null)).Select(tones => tones.Select(ToThread).ToArray()).ToArray();
        }

        /// <summary>What the second half has to know: the figure's parts and the patch's threads.</summary>
        internal sealed class Work
        {
            internal float[] Figure, Second;
            internal PatchThreads Threads;
        }

        internal static void Before(object recipe, [HarmonyArgument("crest")] ref object emblem, out Work __state)
        {
            __state = null;
            string name = (string)squadron.GetValue(recipe);
            if (emblem == null || picture.GetValue(recipe) != null || !colours.TryGetValue(name, out Color colour)) return;
            try
            {
                var work = new Work();
                Patches.Read(name, crest.GetValue(recipe), (string)scheme.GetValue(recipe), Size, out work.Figure, out work.Second, out string colouring);
                work.Threads = PatchThreads.For(ToThread(colour), colouring);
                Match(style.GetValue(recipe), work.Threads);
                emblem = Painted(work, work.Threads.Cloth);
                scale.SetValue(recipe, (float)scale.GetValue(recipe) * Larger);
                // The mod adds a second emblem on the wings when the tail's is smaller than asked for. One is enough.
                if (((string[])places.GetValue(recipe)).Contains("auto")) places.SetValue(recipe, new[] { "stabilizers", "fuselage", "wings" });
                if (!(bool)tonal.GetValue(style.GetValue(recipe))) treatment.SetValue(recipe, "fullColor");
                __state = work;
            }
            catch (Exception ex) { Fail(name, ex); }
        }

        internal static void After(object __result, Work __state)
        {
            if (__state == null) return;
            // If this fails, the figure stays in the colours for the patch's own cloth.
            try { drawn.SetValue(__result, Painted(__state, ToThread((Color)under.GetValue(__result)))); }
            catch (Exception ex) { Fail("a squadron", ex); }
        }

        private static void Match(object look, PatchThreads threads)
        {
            var paint = new JetColours
            {
                Base = ToThread((Color)ground.GetValue(look)), Belly = ToThread((Color)belly.GetValue(look)),
                Camouflage = ((Color[])camouflage.GetValue(look)).Select(ToThread).ToArray()
            };
            paint.Match(threads, (bool)tonal.GetValue(look), camouflages, (int)chance.GetValue(look));
            ground.SetValue(look, ToColor(paint.Base));
            belly.SetValue(look, ToColor(paint.Belly));
            accent.SetValue(look, ToColor(paint.Accent));
            accent2.SetValue(look, ToColor(paint.Accent2));
            camouflage.SetValue(look, paint.Camouflage.Select(ToColor).ToArray());
            // Some camouflaged jets have none of the squadron's colour on them, and the emblem then looks lost.
            if (paint.Camouflage.Length > 0 && !new[] { finColour, finBands, rudder }.Any(trim => (bool)trim.GetValue(look))) finBands.SetValue(look, true);
        }

        private static object Painted(Work work, Thread on)
        {
            byte[] paint = Marking.Paint(work.Figure, work.Second, Size, on, work.Threads);
            var turned = new Color32[Size * Size];
            for (int i = 0; i < turned.Length; i++)
            {
                int from = ((Size - 1 - i / Size) * Size + i % Size) * 4;
                turned[i] = new Color32(paint[from], paint[from + 1], paint[from + 2], paint[from + 3]);
            }
            return Activator.CreateInstance(image, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, null, new object[] { Size, Size, turned }, null);
        }

        private static void Fail(string name, Exception ex)
        {
            if (Interlocked.Exchange(ref failed, 1) == 0) log?.LogError($"The paint of {name} can't be matched to its emblem, so it stays as NO Aces High makes it: {ex}");
        }

        private static Thread ToThread(Color colour) => new Thread(colour.r, colour.g, colour.b);

        private static Color ToColor(Thread thread) => new Color(thread.R, thread.G, thread.B, 1f);

        private static FieldInfo Field(Type type, string name) => AccessTools.DeclaredField(type, name) ?? throw new MissingFieldException(type.Name, name);
    }
}
