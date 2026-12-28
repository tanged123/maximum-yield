using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using BepInEx;
using BepInEx.Bootstrap;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine;
using UnityEngine.Rendering;

namespace LeanMemory
{
    /// <summary>
    /// The F-4E Phantom II (1.4.8) carries its models as text, its paint as pictures and its back-seater's voice inside its
    /// DLL and unpacks all of it on every start: 12 seconds and 2.2 GB. Its pictures are kept compressed and only once, its
    /// models are read from a file made on the first start, and the voice is only loaded when it is switched on.
    /// </summary>
    internal static class Phantom
    {
        private const string PluginId = "com.user.f4phantom";

        /// <summary>Cut into sprites or read by scripts: these stay as they are.</summary>
        private static readonly HashSet<string> Untouched = new HashSet<string> { "f4e_icon.png", "f4e_status.png", "f4e_status_parts.png", "f4e_frontProfile.png" };

        /// <summary>The cockpit's builder reads these once, to find what glows. Afterwards nothing does.</summary>
        private static readonly HashSet<string> ReadByCockpit = new HashSet<string> { "f4e_cockpit_panel.png", "f4e_cockpit_side.png", "f4e_cockpit_gauges.png" };

        private static readonly List<Texture2D> cockpitPictures = new List<Texture2D>();
        private static bool paintingBulkhead;
        private static string modFolder, meshFolder;
        private static ConfigEntry<bool> voice;

        /// <summary>True while the mod loads a picture whose pixels no script looks at, although it doesn't say so.</summary>
        public static bool LoadsUnread { get; private set; }

        public static void Install(Harmony harmony, string cache, bool compress)
        {
            if (!Chainloader.PluginInfos.TryGetValue(PluginId, out PluginInfo info) || !info.Instance) return;
            Assembly assembly = info.Instance.GetType().Assembly;
            Type loader = assembly.GetType("F4PhantomMod.F4Loader", true);
            if (compress)
            {
                harmony.Patch(Need(loader, "LoadTexture"), Own(nameof(BeforeTexture)), Own(nameof(AfterTexture)), Own(nameof(SayUnread)), Own(nameof(EndTexture)), null);
                harmony.Patch(Need(loader, "GetOrCreateBulkheadMaterial"), Own(nameof(BeforeBulkhead)), finalizer: Own(nameof(EndBulkhead)));
                harmony.Patch(Need(loader, "PaintAesaRadarPatch"), postfix: Own(nameof(AfterPaint)));
                harmony.Patch(Need(loader, "BuildF4PanelCockpit"), postfix: Own(nameof(AfterCockpit)));
            }

            string version = assembly.ManifestModule.ModuleVersionId.ToString("N");
            if (compress) DrawnOnce.Install(harmony, loader, cache, version);

            modFolder = Path.GetDirectoryName(info.Location);
            meshFolder = Path.Combine(cache, "f4e-" + version);
            harmony.Patch(Need(loader, "LoadObjMesh"), Own(nameof(BeforeMesh)), Own(nameof(AfterMesh)));

            Type library = assembly.GetType("F4PhantomMod.WsoVoiceLibrary", true);
            voice = AccessTools.Field(info.Instance.GetType(), "EnableWsoVoice")?.GetValue(null) as ConfigEntry<bool>;
            if (voice != null) harmony.Patch(Need(library, "EnsureLoaded"), Own(nameof(BeforeVoice)));
            Plugin.Log.LogInfo("F-4E: loads its models and pictures from the cache" + (voice != null && !voice.Value ? ", and no voice clips, as its own voice is off." : "."));
        }

        private static MethodInfo Need(Type type, string name) => AccessTools.Method(type, name) ?? throw new MissingMethodException(type.Name, name);

        private static HarmonyMethod Own(string name) => new HarmonyMethod(typeof(Phantom), name);

        // The mod calls the short form of LoadImage, which goes straight to Unity and never passes ImageLoads.
        private static IEnumerable<CodeInstruction> SayUnread(IEnumerable<CodeInstruction> code)
        {
            MethodInfo shortForm = AccessTools.Method(typeof(ImageConversion), nameof(ImageConversion.LoadImage), new[] { typeof(Texture2D), typeof(byte[]) });
            int found = 0;
            foreach (CodeInstruction step in code)
            {
                if (step.Calls(shortForm))
                {
                    step.operand = AccessTools.Method(typeof(Phantom), nameof(LoadPicture));
                    found++;
                }
                yield return step;
            }
            if (found == 0) Plugin.Log.LogWarning("F-4E: its pictures load uncompressed, as the mod loads them in another way now.");
        }

        private static bool LoadPicture(Texture2D texture, byte[] data) => texture.LoadImage(data, LoadsUnread);

        private static void BeforeTexture(string filename)
        {
            LoadsUnread = !paintingBulkhead && !Untouched.Contains(filename) && !ReadByCockpit.Contains(filename);
        }

        private static void AfterTexture(string filename, Texture2D __result)
        {
            if (__result && ReadByCockpit.Contains(filename)) cockpitPictures.Add(__result);
        }

        private static void EndTexture() => LoadsUnread = false;

        // This material's pictures get a radar antenna painted in.
        private static void BeforeBulkhead() => paintingBulkhead = true;

        private static void EndBulkhead() => paintingBulkhead = false;

        private static void AfterPaint(Texture2D tex, Texture2D norm)
        {
            Release(tex);
            Release(norm);
        }

        private static void AfterCockpit()
        {
            foreach (Texture2D picture in cockpitPictures) Release(picture);
            cockpitPictures.Clear();
        }

        /// <summary>Handing over a readable texture passes ImageLoads, which compresses it.</summary>
        private static void Release(Texture2D texture)
        {
            if (texture && texture.isReadable) texture.Apply(false, true);
        }

        private static bool BeforeVoice() => voice.Value;

        private static bool BeforeMesh(string filename, string meshName, ref Mesh __result, out string __state)
        {
            __state = null;
            try
            {
                if (File.Exists(Path.Combine(modFolder, filename))) return true; // the mod prefers a file beside its DLL
                string path = Path.Combine(meshFolder, filename + "-" + meshName + ".mesh");
                if (File.Exists(path) && MeshFile.TryRead(File.ReadAllBytes(path), out MeshFile mesh))
                {
                    __result = mesh.Build(meshName);
                    return false;
                }
                __state = path;
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning($"F-4E: {filename} is read from the mod itself: {e.Message}");
            }
            return true;
        }

        private static void AfterMesh(Mesh __result, string __state)
        {
            if (__state == null || !__result) return;
            try
            {
                Directory.CreateDirectory(meshFolder);
                string unfinished = __state + ".tmp";
                File.WriteAllBytes(unfinished, MeshFile.Of(__result).Write());
                if (File.Exists(__state)) File.Delete(__state);
                File.Move(unfinished, __state);
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning("F-4E: a model is not kept, so it will be read as text again next time: " + e.Message);
            }
        }
    }

    /// <summary>A model with one texture layer and one material, as plain numbers.</summary>
    internal sealed class MeshFile
    {
        private const int Magic = 0x314D4D4C; // "LMM1"
        private const int HeaderSize = 12;

        public Vector3[] Vertices, Normals;
        public Vector4[] Tangents;
        public Vector2[] Uv;
        public int[] Triangles;

        public static MeshFile Of(Mesh mesh)
        {
            var file = new MeshFile { Vertices = mesh.vertices, Normals = mesh.normals, Tangents = mesh.tangents, Uv = mesh.uv, Triangles = mesh.triangles };
            int count = file.Vertices.Length;
            if (mesh.subMeshCount != 1 || file.Normals.Length != count || file.Tangents.Length != count || file.Uv.Length != count)
                throw new InvalidDataException(mesh.name + " has parts that the file has no place for");
            return file;
        }

        public Mesh Build(string name)
        {
            var mesh = new Mesh { name = name };
            if (Vertices.Length > 65000) mesh.indexFormat = IndexFormat.UInt32; // as the mod does
            mesh.SetVertices(Vertices);
            mesh.SetUVs(0, Uv);
            mesh.SetTriangles(Triangles, 0);
            mesh.SetNormals(Normals);
            mesh.SetTangents(Tangents);
            mesh.RecalculateBounds();
            return mesh;
        }

        public byte[] Write()
        {
            var data = new byte[SizeOf(Vertices.Length, Triangles.Length)];
            BitConverter.GetBytes(Magic).CopyTo(data, 0);
            BitConverter.GetBytes(Vertices.Length).CopyTo(data, 4);
            BitConverter.GetBytes(Triangles.Length).CopyTo(data, 8);
            int at = HeaderSize;
            Put(Vertices, data, ref at);
            Put(Normals, data, ref at);
            Put(Tangents, data, ref at);
            Put(Uv, data, ref at);
            Put(Triangles, data, ref at);
            return data;
        }

        public static bool TryRead(byte[] data, out MeshFile file)
        {
            file = null;
            if (data.Length < HeaderSize || BitConverter.ToInt32(data, 0) != Magic) return false;
            int vertices = BitConverter.ToInt32(data, 4), indices = BitConverter.ToInt32(data, 8);
            if (vertices < 0 || indices < 0 || data.Length != SizeOf(vertices, indices)) return false;
            int at = HeaderSize;
            file = new MeshFile
            {
                Vertices = Take<Vector3>(data, vertices, ref at),
                Normals = Take<Vector3>(data, vertices, ref at),
                Tangents = Take<Vector4>(data, vertices, ref at),
                Uv = Take<Vector2>(data, vertices, ref at),
                Triangles = Take<int>(data, indices, ref at),
            };
            return true;
        }

        private static long SizeOf(int vertices, int indices) => HeaderSize + vertices * 48L + indices * 4L;

        private static void Put<T>(T[] values, byte[] data, ref int at) where T : struct
        {
            Span<byte> bytes = MemoryMarshal.AsBytes(values.AsSpan());
            bytes.CopyTo(data.AsSpan(at));
            at += bytes.Length;
        }

        private static T[] Take<T>(byte[] data, int count, ref int at) where T : struct
        {
            var values = new T[count];
            Span<byte> bytes = MemoryMarshal.AsBytes(values.AsSpan());
            data.AsSpan(at, bytes.Length).CopyTo(bytes);
            at += bytes.Length;
            return values;
        }
    }
}
