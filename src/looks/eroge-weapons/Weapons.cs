using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;

namespace Looks.ErogeWeapons;

/// <summary>
/// Puts new points and pictures into the pack's own meshes and materials. Every rack, missile in flight and hangar picture
/// shares those, so nothing else has to know, and pivots, names, weight and flight stay as they are. Some meshes can't be
/// written to, because the pack keeps them on the graphics card only: those are exchanged for a new one wherever they are used.
/// </summary>
internal sealed class Weapons
{
    private readonly Dictionary<string, Task<WeaponFile>> files;

    private Weapons(Dictionary<string, Task<WeaponFile>> files) => this.files = files;

    internal int Count => files.Count;

    internal bool Has(string weapon) => files.ContainsKey(weapon);

    /// <summary>Starts reading every file in the background. A file's name is the name of the weapon's prefab in the pack.</summary>
    internal static Weapons Open(string folder)
    {
        string[] paths = Directory.GetFiles(folder, "*.bin");
        if (paths.Length == 0) throw new FileNotFoundException("no files in " + folder);
        return new Weapons(paths.ToDictionary(Path.GetFileNameWithoutExtension, path => Task.Run(() => WeaponFile.Read(Reader.Open(path)))));
    }

    /// <summary>Returns how many weapons changed. One that doesn't fit is left as it was.</summary>
    internal int Dress(AssetBundle bundle, Look look)
    {
        int changed = 0;
        string[] addresses = bundle.GetAllAssetNames();
        GameObject[] everything = bundle.LoadAllAssets<GameObject>();   // the pack's repair has just loaded these too
        foreach (KeyValuePair<string, Task<WeaponFile>> entry in files)
        {
            try
            {
                string address = addresses.SingleOrDefault(a => a.EndsWith("/" + entry.Key + ".prefab", StringComparison.Ordinal)) ?? throw new InvalidDataException("it is not in the pack");
                Dress(bundle.LoadAsset<GameObject>(address).transform, entry.Value.GetAwaiter().GetResult(), everything);
                changed++;
            }
            catch (Exception e)
            {
                look.Warn($"{entry.Key} keeps its old look: {e.Message}");
            }
        }
        return changed;
    }

    private static void Dress(Transform weapon, WeaponFile file, GameObject[] everything)
    {
        // Look at everything first, so that a weapon is never half changed.
        var meshes = new List<(Mesh old, WeaponFile.NewPart shape)>();
        Material material = null;
        foreach (WeaponFile.NewPart shape in file.Shapes)
        {
            Transform part = weapon.Find(shape.Path);
            MeshFilter filter = part != null ? part.GetComponent<MeshFilter>() : null;
            MeshRenderer renderer = part != null ? part.GetComponent<MeshRenderer>() : null;
            if (filter == null || renderer == null || filter.sharedMesh == null) throw new InvalidDataException("it has no part " + shape.Path);
            if (material != null && renderer.sharedMaterial != material) throw new InvalidDataException("its parts wear different paint");
            material = renderer.sharedMaterial;
            meshes.Add((filter.sharedMesh, shape));
        }
        if (material == null || !material.HasProperty("_BaseMap") || !material.HasProperty("_MetallicGlossMap") || !material.HasProperty("_OcclusionMap")) throw new InvalidDataException("its material is of another kind");

        Texture2D Upload(Sheet sheet, string kind) => sheet.Upload($"{weapon.name} {kind}", TextureWrapMode.Clamp, sharpness: 4, HideFlags.DontUnloadUnusedAsset);
        Texture2D colour = Upload(file.Colour, "colour"), mask = Upload(file.Mask, "mask"), relief = Upload(file.Relief, "relief");
        foreach ((Mesh old, WeaponFile.NewPart shape) in meshes)
        {
            if (old.isReadable && old.subMeshCount == 1)
            {
                old.Clear();
                shape.Shape.Fill(old);
            }
            else Exchange(old, shape, material, everything);
        }
        material.SetTexture("_BaseMap", colour);
        material.SetTexture("_MainTex", colour);
        material.SetColor("_BaseColor", Color.white);
        material.SetTexture("_MetallicGlossMap", mask);
        material.SetFloat("_Smoothness", 1f);
        material.EnableKeyword("_METALLICSPECGLOSSMAP");
        material.SetTexture("_OcclusionMap", mask);                     // the shader reads metal from red, shade from green, gloss from alpha
        material.SetFloat("_OcclusionStrength", 1f);
        material.EnableKeyword("_OCCLUSIONMAP");
        material.SetTexture("_BumpMap", relief);
        material.SetFloat("_BumpScale", 1f);
        material.EnableKeyword("_NORMALMAP");
    }

    /// <summary>Gives every object that wears this material a new mesh in place of the old one.</summary>
    private static void Exchange(Mesh old, WeaponFile.NewPart shape, Material material, GameObject[] everything)
    {
        var mesh = new Mesh { name = old.name, hideFlags = HideFlags.DontUnloadUnusedAsset };
        shape.Shape.Fill(mesh);
        mesh.UploadMeshData(true);                                      // on the graphics card only, like the old one
        foreach (GameObject thing in everything)
        {
            foreach (MeshFilter filter in thing.GetComponentsInChildren<MeshFilter>(true))
            {
                if (filter.sharedMesh != old || !filter.TryGetComponent(out MeshRenderer renderer) || renderer.sharedMaterial != material) continue;
                filter.sharedMesh = mesh;
                if (renderer.sharedMaterials.Length > 1) renderer.sharedMaterials = new[] { material };     // the new mesh is all one piece
            }
        }
    }
}
