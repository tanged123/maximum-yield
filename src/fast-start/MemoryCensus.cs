using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using BepInEx;
using UnityEngine;
using UnityEngine.Profiling;
using UnityEngine.SceneManagement;

namespace FastStart
{
    /// <summary>
    /// Writes BepInEx/memory-census.log when a map has loaded: which textures, meshes and sounds are in
    /// memory, how large they are, and which are held twice because scripts may read them. Once for the
    /// menu's map and once for the first mission after it. Only used once Unity has loaded.
    /// </summary>
    internal static class MemoryCensus
    {
        private const int Listed = 250;
        private static int left = 2;

        public static void Install() => SceneManager.sceneLoaded += Loaded;

        private static void Loaded(Scene scene, LoadSceneMode mode)
        {
            if (mode != LoadSceneMode.Additive || left == 0) return; // maps are loaded into the game world
            left--;
            try { Write(scene.name); }
            catch (Exception e) { Patcher.Log.LogWarning($"memory census: {e.GetType().Name}: {e.Message}"); }
        }

        private sealed class Row { public string Kind, Name; public long Bytes; public bool Twice; }

        private static void Write(string scene)
        {
            var rows = new List<Row>();
            foreach (Texture texture in Resources.FindObjectsOfTypeAll<Texture>())
                rows.Add(new Row
                {
                    Kind = texture.GetType().Name,
                    Name = $"{texture.name} {texture.width}x{texture.height} {texture.graphicsFormat} mips {texture.mipmapCount}{(texture is Texture2D picture && picture.streamingMipmaps ? $" streamed, from level {picture.loadedMipmapLevel}" : "")}",
                    Bytes = Size(texture), Twice = texture.isReadable && !(texture is RenderTexture),
                });
            foreach (Mesh mesh in Resources.FindObjectsOfTypeAll<Mesh>())
                rows.Add(new Row { Kind = "Mesh", Name = $"{mesh.name} {mesh.vertexCount} vertices", Bytes = MeshSize(mesh), Twice = mesh.isReadable });
            foreach (AudioClip clip in Resources.FindObjectsOfTypeAll<AudioClip>())
                rows.Add(new Row
                {
                    Kind = "AudioClip",
                    // Sounds that a mod loads from a file say DecompressOnLoad even when it asked for them to stay
                    // compressed, so this is the most a sound can take, not what it does take.
                    Name = $"{clip.name} {clip.length:F0} s {clip.loadType} {clip.loadState} (at most)",
                    Bytes = clip.loadState == AudioDataLoadState.Loaded && clip.loadType == AudioClipLoadType.DecompressOnLoad ? (long)clip.samples * clip.channels * 2 : Profiler.GetRuntimeMemorySizeLong(clip),
                });

            const double MB = 1 << 20;
            var text = new StringBuilder();
            text.AppendLine($"# {DateTime.Now:yyyy-MM-dd HH:mm:ss}, map {scene}. {Memory.Summary()}");
            text.AppendLine($"# Unity: allocated {Profiler.GetTotalAllocatedMemoryLong() / MB:F0} MB, reserved {Profiler.GetTotalReservedMemoryLong() / MB:F0} MB, "
                + $"C# heap {Profiler.GetMonoHeapSizeLong() / MB:F0} MB of which used {Profiler.GetMonoUsedSizeLong() / MB:F0} MB, graphics driver {Profiler.GetAllocatedMemoryForGraphicsDriver() / MB:F0} MB");
            foreach (var kind in rows.GroupBy(r => r.Kind).OrderByDescending(g => g.Sum(r => r.Bytes)))
                text.AppendLine($"{kind.Key}\t{kind.Count()}\t{kind.Sum(r => r.Bytes) / MB:F0} MB\treadable {kind.Count(r => r.Twice)}\t{kind.Where(r => r.Twice).Sum(r => r.Bytes) / MB:F0} MB");
            text.AppendLine($"# The {Listed} largest. A second copy for scripts is marked x2.");
            foreach (Row row in rows.OrderByDescending(r => r.Bytes).Take(Listed))
                text.AppendLine($"{row.Bytes / MB:F1}\t{(row.Twice ? "x2" : "")}\t{row.Kind}\t{row.Name}");
            text.AppendLine($"# The {Listed} largest models that scripts may read.");
            foreach (Row row in rows.Where(r => r.Twice && r.Kind == "Mesh").OrderByDescending(r => r.Bytes).Take(Listed))
                text.AppendLine($"{row.Bytes / MB:F1}\t{row.Name}");
            text.AppendLine();
            File.AppendAllText(Path.Combine(Paths.BepInExRootPath, "memory-census.log"), text.ToString());
        }

        private static long Size(Texture texture)
        {
            long layers = texture is Texture2DArray array ? array.depth : texture is Texture3D volume ? volume.depth : texture is Cubemap ? 6 : 1;
            uint block = UnityEngine.Experimental.Rendering.GraphicsFormatUtility.GetBlockSize(texture.graphicsFormat);
            uint across = Math.Max(1, UnityEngine.Experimental.Rendering.GraphicsFormatUtility.GetBlockWidth(texture.graphicsFormat));
            uint down = Math.Max(1, UnityEngine.Experimental.Rendering.GraphicsFormatUtility.GetBlockHeight(texture.graphicsFormat));
            long bytes = 0;
            // A streamed texture may hold only its smaller levels.
            int first = texture is Texture2D streamed && streamed.streamingMipmaps ? streamed.loadedMipmapLevel : 0;
            for (int mip = first; mip < Math.Max(1, texture.mipmapCount); mip++)
                bytes += (Math.Max(1, texture.width >> mip) + across - 1) / across * ((Math.Max(1, texture.height >> mip) + down - 1) / down) * block;
            return bytes * layers;
        }

        private static long MeshSize(Mesh mesh)
        {
            long bytes = 0;
            for (int i = 0; i < mesh.vertexBufferCount; i++) bytes += (long)mesh.vertexCount * mesh.GetVertexBufferStride(i);
            for (int i = 0; i < mesh.subMeshCount; i++) bytes += mesh.GetIndexCount(i) * (mesh.indexFormat == UnityEngine.Rendering.IndexFormat.UInt16 ? 2 : 4);
            return bytes;
        }
    }
}
