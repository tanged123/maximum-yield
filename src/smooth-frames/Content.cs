using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using BepInEx;
using UnityEngine;
using UnityEngine.Experimental.Rendering;

namespace SmoothFrames
{
    /// <summary>Which units and models are drawn, and which aircraft, unit or weapon the textures belong to.</summary>
    internal static class Content
    {
        private const int UnitsShown = 20, ModelsShown = 30;
        private const double MB = 1 << 20;

        private sealed class Drawn { public long Triangles; public int Pieces; public readonly HashSet<int> Units = new HashSet<int>(); }

        /// <summary>
        /// Adds what some camera draws at this moment. Shadows and extra views draw a model again, so the graphics
        /// card's own count is higher. Trees and other things drawn without an object are not in it.
        /// </summary>
        public static void WriteDrawn(StringBuilder text)
        {
            var units = new Dictionary<string, Drawn>();
            var models = new Dictionary<string, Drawn>();
            long all = 0;
            int pieces = 0;
            foreach (Renderer renderer in UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
            {
                if (!renderer.isVisible) continue;
                Mesh mesh = renderer is SkinnedMeshRenderer skinned ? skinned.sharedMesh : renderer.TryGetComponent(out MeshFilter filter) ? filter.sharedMesh : null;
                if (!mesh) continue;
                long triangles = Triangles(mesh);
                Unit unit = renderer.GetComponentInParent<Unit>();
                string owner = unit && unit.definition ? unit.definition.unitName : "(no unit) " + renderer.transform.root.name;
                int id = unit ? unit.GetInstanceID() : renderer.transform.root.GetInstanceID();
                Add(units, owner, triangles, id);
                Add(models, $"{mesh.name} of {owner}", triangles, id);
                all += triangles;
                pieces++;
            }
            text.Append($"-- drawn at this moment: {pieces} pieces, {all / 1e6:F2} million triangles; triangles, pieces, units\n");
            Write(text, units, UnitsShown);
            text.Append("-- the models with the most triangles drawn; triangles, pieces, units\n");
            Write(text, models, ModelsShown);
        }

        private static void Add(Dictionary<string, Drawn> table, string key, long triangles, int unit)
        {
            if (!table.TryGetValue(key, out Drawn row)) table[key] = row = new Drawn();
            row.Triangles += triangles;
            row.Pieces++;
            row.Units.Add(unit);
        }

        private static void Write(StringBuilder text, Dictionary<string, Drawn> table, int shown)
        {
            foreach (KeyValuePair<string, Drawn> row in table.OrderByDescending(r => r.Value.Triangles).Take(shown))
                text.Append($"{row.Value.Triangles}\t{row.Value.Pieces}\t{row.Value.Units.Count}\t{row.Key}\n");
        }

        private static long Triangles(Mesh mesh)
        {
            long triangles = 0;
            for (int part = 0; part < mesh.subMeshCount; part++)
                if (mesh.GetTopology(part) == MeshTopology.Triangles) triangles += mesh.GetIndexCount(part) / 3;
            return triangles;
        }

        /// <summary>Writes BepInEx/content-sizes.log: every texture and model above half a megabyte, with the first object that wears it.</summary>
        public static void WriteSizes()
        {
            var owners = new Dictionary<UnityEngine.Object, string>();
            var seen = new HashSet<Material>();
            var materials = new List<Material>();
            foreach (Renderer renderer in Resources.FindObjectsOfTypeAll<Renderer>())
            {
                Mesh mesh = renderer is SkinnedMeshRenderer skinned ? skinned.sharedMesh : renderer.TryGetComponent(out MeshFilter filter) ? filter.sharedMesh : null;
                if (mesh && !owners.ContainsKey(mesh)) owners[mesh] = renderer.transform.root.name;
                renderer.GetSharedMaterials(materials);
                foreach (Material material in materials)
                {
                    if (!material || !seen.Add(material)) continue;
                    foreach (int name in material.GetTexturePropertyNameIDs())
                    {
                        Texture texture = material.GetTexture(name);
                        if (texture && !owners.ContainsKey(texture)) owners[texture] = $"{renderer.transform.root.name} ({material.name})";
                    }
                }
            }

            var rows = new List<(double Size, string Text)>();
            foreach (Texture2D texture in Resources.FindObjectsOfTypeAll<Texture2D>())
                rows.Add((Size(texture) / MB, $"texture\t{texture.name}\t{texture.width}x{texture.height} {texture.graphicsFormat}{(texture.isReadable ? " x2" : "")}{(texture.streamingMipmaps ? " streamed" : "")}\t{Owner(owners, texture)}"));
            foreach (Mesh mesh in Resources.FindObjectsOfTypeAll<Mesh>())
            {
                long bytes = 0;
                for (int i = 0; i < mesh.vertexBufferCount; i++) bytes += (long)mesh.vertexCount * mesh.GetVertexBufferStride(i);
                bytes += Triangles(mesh) * 3 * (mesh.indexFormat == UnityEngine.Rendering.IndexFormat.UInt16 ? 2 : 4);
                rows.Add((bytes / MB, $"model\t{mesh.name}\t{mesh.vertexCount} points{(mesh.isReadable ? " x2" : "")}\t{Owner(owners, mesh)}"));
            }
            var text = new StringBuilder($"# {DateTime.Now:yyyy-MM-dd HH:mm:ss}. MB, kind, name, form (x2: a second copy for scripts), first object that wears it\n");
            foreach ((double size, string line) in rows.Where(r => r.Size >= 0.5).OrderByDescending(r => r.Size)) text.Append($"{size:F1}\t{line}\n");
            File.WriteAllText(Path.Combine(Paths.BepInExRootPath, "content-sizes.log"), text.ToString());
        }

        private static string Owner(Dictionary<UnityEngine.Object, string> owners, UnityEngine.Object thing) => owners.TryGetValue(thing, out string owner) ? owner : "?";

        private static long Size(Texture2D texture)
        {
            GraphicsFormat format = texture.graphicsFormat;
            uint block = GraphicsFormatUtility.GetBlockSize(format), across = Math.Max(1, GraphicsFormatUtility.GetBlockWidth(format)), down = Math.Max(1, GraphicsFormatUtility.GetBlockHeight(format));
            long bytes = 0;
            for (int mip = texture.streamingMipmaps ? texture.loadedMipmapLevel : 0; mip < texture.mipmapCount; mip++)
                bytes += (Math.Max(1, texture.width >> mip) + across - 1) / across * ((Math.Max(1, texture.height >> mip) + down - 1) / down) * block;
            return bytes;
        }
    }
}
