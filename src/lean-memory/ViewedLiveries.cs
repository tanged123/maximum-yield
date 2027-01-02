using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using BepInEx;
using BepInEx.Bootstrap;
using HarmonyLib;
using MaximumYield.Shared;
using UnityEngine;

namespace LeanMemory
{
    /// <summary>
    /// The Macmillan jets keep the material and the pictures of every paint scheme they have ever shown. Missions show a few, the
    /// encyclopedia all of them. When the player leaves it, this takes the schemes that came in there out of the mods' lists, and the
    /// game then frees whatever nothing else refers to. The mods load a scheme that is missing from their lists, as on its first view.
    /// What was there before stays, so that missions don't load their schemes again and again.
    /// </summary>
    internal static class ViewedLiveries
    {
        // Left out: the MiG-31B, the Su-33 and the Adler, which shrink unused schemes themselves, and the Nosferatu and the
        // Strike Wyvern, which keep further copies by material.
        private static readonly string[] Jets =
        {
            "F15exMtd.F15Liveries", "F16XL.F16XLLiveries", "JAS39E.JAS39ELiveries", "F35C.F35CLiveries", "Mirage4000.Mirage4000Liveries", "RafaleM.RafaleMLiveries",
            "Su47.Su47Liveries", "Su57.Su57Liveries", "B1B.B1BLiveries", "XFA27.XFA27Liveries", "ADFX02.ADFX02Liveries",
        };

        private static List<Shelf> shelves;
        private static ulong before;
        private static bool measuring;

        public static void Install(Harmony harmony)
        {
            EncyclopediaVisit.Install(harmony, Remember, LetGo, problem => Plugin.Log.LogWarning("The liveries seen in the encyclopedia stay in memory: " + problem));
            harmony.Patch(AccessTools.DeclaredMethod(typeof(NuclearOption.Networking.NetworkManagerNuclearOption), "LogMonoHeap"), postfix: new HarmonyMethod(typeof(ViewedLiveries), nameof(Freed)));
        }

        private static void Remember()
        {
            shelves ??= Find().ToList();
            foreach (Shelf shelf in shelves) shelf.Remember();
            VortexPaint.Remember();
        }

        private static void LetGo()
        {
            before = Texture.nonStreamingTextureMemory;
            measuring = true;
            int liveries = 0, pictures = 0;
            foreach (Shelf shelf in shelves)
            {
                (int materials, int textures) = shelf.LetGo();
                liveries += materials;
                pictures += textures;
            }
            Plugin.Log.LogInfo("Left the encyclopedia: let go of " + liveries + " paint materials and " + pictures + " pictures of the Macmillan jets, and " + VortexPaint.LetGo() + " of the FS-20's.");
        }

        /// <summary>The game calls this first when it has just freed what is unused.</summary>
        private static void Freed()
        {
            if (!measuring) return;
            measuring = false;
            Plugin.Log.LogInfo("Textures in memory: " + (before >> 20) + " -> " + (Texture.nonStreamingTextureMemory >> 20) + " MB, without the streamed ones.");
        }

        private static IEnumerable<Shelf> Find()
        {
            foreach (PluginInfo plugin in Chainloader.PluginInfos.Values)
            {
                if (!plugin.Instance) continue;
                Assembly mod = plugin.Instance.GetType().Assembly;
                Type liveries = Jets.Select(name => mod.GetType(name)).FirstOrDefault(type => type != null);
                if (liveries != null) yield return new Shelf(liveries);
            }
        }

        /// <summary>Where one jet's mod keeps its paint.</summary>
        internal sealed class Shelf
        {
            private const BindingFlags Static = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;

            private readonly FieldInfo[] palettes, bases;

            /// <summary>Pictures by name.</summary>
            private readonly FieldInfo[] pictures;

            /// <summary>The mod's list of damage pictures and their repaired versions. It would keep a picture that is taken from the others, and then a second one.</summary>
            private readonly FieldInfo repaired;

            private readonly HashSet<object> known = new HashSet<object>();

            public Shelf(Type liveries)
            {
                FieldInfo[] fields = liveries.GetFields(Static);
                palettes = fields.Where(field => (field.FieldType == typeof(Material[]) || field.FieldType == typeof(Material[,])) && field.Name.EndsWith("palettes", StringComparison.OrdinalIgnoreCase)).ToArray();
                bases = fields.Where(field => field.Name == "baseAirframe" || field.Name == "BaseAirframeTiles").ToArray();
                Type[] all = AccessTools.GetTypesFromAssembly(liveries.Assembly);
                pictures = new[] { liveries.GetField("Textures", Static), all.FirstOrDefault(type => type.Name == "EmbeddedTextures")?.GetField("Cache", Static) }
                    .Where(field => field != null && field.FieldType == typeof(Dictionary<string, Texture2D>)).ToArray();
                repaired = all.Where(type => type.Name == "Paint" && type.Namespace?.StartsWith("MaeBaked", StringComparison.Ordinal) == true)
                    .Select(type => type.GetField("Maps", Static)).FirstOrDefault(field => field != null);
                if (palettes.Length == 0) Plugin.Log.LogWarning(liveries.FullName + " keeps its paint in another way than expected, so it stays in memory.");
            }

            public void Remember()
            {
                known.Clear();
                known.UnionWith(Entries().Select(entry => (object)entry.material));
                known.UnionWith(Shelved().SelectMany(list => list.Values));
            }

            public (int materials, int textures) LetGo()
            {
                (Array list, int[] at, Material material)[] entries = Entries().ToArray();
                Material[] always = bases.SelectMany(field => field.GetValue(null) is Material[] tiles ? tiles : new[] { field.GetValue(null) as Material }).ToArray();
                // The first scheme is the one the aircraft is built with.
                var leaving = entries.Where(entry => entry.at[0] > 0 && !known.Contains(entry.material) && !always.Contains(entry.material)).ToArray();
                var worn = new HashSet<Texture>(entries.Except(leaving).Select(entry => entry.material).Concat(always).SelectMany(Worn));
                if (repaired?.GetValue(null) is IDictionary maps)
                    worn.UnionWith(maps.Keys.Cast<Texture>().Concat(maps.Values.Cast<Texture>()));

                var gone = new HashSet<Texture2D>();
                foreach (Dictionary<string, Texture2D> list in Shelved())
                    foreach (KeyValuePair<string, Texture2D> picture in list.ToArray())
                    {
                        if (known.Contains(picture.Value) || worn.Contains(picture.Value)) continue;
                        list.Remove(picture.Key);
                        gone.Add(picture.Value);
                        Release(picture.Value);
                    }
                foreach ((Array list, int[] at, Material material) in leaving)
                {
                    list.SetValue(null, at);
                    Release(material);
                }
                known.Clear();
                return (leaving.Length, gone.Count);
            }

            private IEnumerable<Dictionary<string, Texture2D>> Shelved() => pictures.Select(field => (Dictionary<string, Texture2D>)field.GetValue(null)).Where(list => list != null);

            private IEnumerable<(Array list, int[] at, Material material)> Entries()
            {
                foreach (FieldInfo field in palettes)
                {
                    if (!(field.GetValue(null) is Array list)) continue;
                    int columns = list.Rank == 2 ? list.GetLength(1) : 1;
                    for (int livery = 0; livery < list.GetLength(0); livery++)
                        for (int column = 0; column < columns; column++)
                        {
                            int[] at = list.Rank == 2 ? new[] { livery, column } : new[] { livery };
                            if (list.GetValue(at) is Material material && material) yield return (list, at, material);
                        }
                }
            }

            private static IEnumerable<Texture> Worn(Material material) =>
                material ? material.GetTexturePropertyNames().Select(name => material.GetTexture(name)).Where(texture => texture) : Enumerable.Empty<Texture>();

            /// <summary>The mods mark their paint as never to be freed.</summary>
            private static void Release(UnityEngine.Object paint)
            {
                if (paint) paint.hideFlags &= ~HideFlags.DontUnloadUnusedAsset;
            }
        }
    }
}
