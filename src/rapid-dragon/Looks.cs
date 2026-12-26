using System.Linq;
using UnityEngine;

namespace RapidDragon
{
    /// <summary>Meshes and the one material that every box shares.</summary>
    internal static class Looks
    {
        private static Material painted;

        internal static Mesh MeshOf(Shape shape)
        {
            var mesh = new Mesh { name = "Rapid Dragon" };
            mesh.SetVertices(shape.Points);
            mesh.SetNormals(shape.Normals);
            mesh.SetUVs(0, shape.Places);
            mesh.SetTriangles(shape.Faces, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>The metal of the game's airdrop frame, which the pattern wears, with our colours in place of its picture.</summary>
        internal static Material Painted(MountedMissile like)
        {
            if (painted != null) return painted;
            MeshRenderer frame = like.transform.Find("Cassette/Cradle")?.GetComponent<MeshRenderer>() ?? like.GetComponentsInChildren<MeshRenderer>(true).First();
            painted = new Material(frame.sharedMaterial) { name = "Rapid Dragon", enableInstancing = true };
            var colours = new Texture2D(Shape.Colours.Length, 1, TextureFormat.RGBA32, false) { name = "Rapid Dragon", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            colours.SetPixels32(Shape.Colours);
            colours.Apply(false, true);
            if (painted.HasProperty("_BaseMap"))
            {
                painted.SetTexture("_BaseMap", colours);
                painted.SetTextureScale("_BaseMap", Vector2.one);
                painted.SetTextureOffset("_BaseMap", Vector2.zero);
            }
            if (painted.HasProperty("_BaseColor")) painted.SetColor("_BaseColor", Color.white);
            foreach (string picture in new[] { "_BumpMap", "_MetallicGlossMap", "_OcclusionMap" })
                if (painted.HasProperty(picture)) painted.SetTexture(picture, null);
            painted.DisableKeyword("_NORMALMAP");
            painted.DisableKeyword("_METALLICSPECGLOSSMAP");
            painted.DisableKeyword("_OCCLUSIONMAP");
            if (painted.HasProperty("_Metallic")) painted.SetFloat("_Metallic", .1f);
            if (painted.HasProperty("_Smoothness")) painted.SetFloat("_Smoothness", .3f);
            return painted;
        }
    }
}
