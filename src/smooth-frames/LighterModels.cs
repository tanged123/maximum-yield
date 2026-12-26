using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using BepInEx;
using BepInEx.Bootstrap;
using HarmonyLib;
using UnityEngine;
using UnityEngine.Rendering;

namespace SmoothFrames
{
    /// <summary>
    /// Replaces models that have far more triangles than can be seen with lighter versions of themselves. Each
    /// lighter version is a file in the plugin's "models" folder, made by models/simplify.py, and names the model
    /// it stands for by its name and size. A changed model in a mod's next version is therefore left alone.
    /// </summary>
    internal static class LighterModels
    {
        private static string folder;

        /// <summary>Waits for Blueprinter to load the packs, if there is any lighter model to use.</summary>
        public static void Install(Harmony harmony, string pluginFolder)
        {
            folder = Path.Combine(pluginFolder, "models");
            if (!Directory.Exists(folder) || Directory.GetFiles(folder, "*.model").Length == 0) return;
            if (!Chainloader.PluginInfos.TryGetValue("com.nikkorap.blueprinter", out PluginInfo blueprinter) || !blueprinter.Instance) return;
            Type loader = blueprinter.Instance.GetType().Assembly.GetType("Blueprinter.PrefabHashAssigner", true);
            harmony.Patch(AccessTools.Method(loader, "AssignFromBundles"), postfix: new HarmonyMethod(typeof(LighterModels), nameof(AfterPacksLoaded)));
        }

        private static void AfterPacksLoaded()
        {
            try { Replace(); }
            catch (Exception e) { Plugin.Log.LogWarning("Lighter models: not used. " + e); }
        }

        private static void Replace()
        {
            var lighter = new Dictionary<(string, int), string>();
            foreach (string file in Directory.GetFiles(folder, "*.model"))
                using (BinaryReader reader = Open(file)) lighter[ReadKey(reader)] = file;

            var made = new Dictionary<(string, int), Mesh>();
            int places = 0;
            foreach (MeshFilter filter in Resources.FindObjectsOfTypeAll<MeshFilter>())
            {
                Mesh old = filter.sharedMesh;
                if (!old || !lighter.TryGetValue((old.name, old.vertexCount), out string file)) continue;
                var key = (old.name, old.vertexCount);
                if (!made.TryGetValue(key, out Mesh mesh)) made[key] = mesh = Load(file);
                filter.sharedMesh = mesh;
                places++;
            }
            foreach (var pair in made)
                Plugin.Log.LogInfo($"Lighter model for {pair.Key.Item1}: {pair.Value.vertexCount} points instead of {pair.Key.Item2}.");
            if (places > 0) Plugin.Log.LogInfo($"Lighter models put in {places} places.");
        }

        private static BinaryReader Open(string file) => new BinaryReader(new GZipStream(File.OpenRead(file), CompressionMode.Decompress));

        private static (string, int) ReadKey(BinaryReader reader)
        {
            if (reader.ReadInt32() != 1) throw new InvalidDataException("unknown kind of model file");
            return (reader.ReadString(), reader.ReadInt32());
        }

        private static Mesh Load(string file)
        {
            using (BinaryReader reader = Open(file))
            {
                string name = ReadKey(reader).Item1;
                int count = reader.ReadInt32();
                var points = new Vector3[count];
                var normals = new Vector3[count];
                var tangents = new Vector4[count];
                var places = new Vector2[count];
                for (int i = 0; i < count; i++) points[i] = new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
                for (int i = 0; i < count; i++) normals[i] = new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
                for (int i = 0; i < count; i++) tangents[i] = new Vector4(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
                for (int i = 0; i < count; i++) places[i] = new Vector2(reader.ReadSingle(), reader.ReadSingle());
                var corners = new int[reader.ReadInt32()];
                for (int i = 0; i < corners.Length; i++) corners[i] = reader.ReadInt32();
                var mesh = new Mesh
                {
                    name = name, indexFormat = count > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16,
                    vertices = points, normals = normals, tangents = tangents, uv = places, triangles = corners,
                };
                // Lets texture streaming judge how sharp the picture on this model has to be.
                mesh.RecalculateUVDistributionMetrics();
                mesh.UploadMeshData(true);
                UnityEngine.Object.DontDestroyOnLoad(mesh);
                return mesh;
            }
        }
    }
}
