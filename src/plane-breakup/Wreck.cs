using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace PlaneBreakup;

/// <summary>One aircraft's pieces. They replace the mod's shapes when the first part comes off.</summary>
internal sealed class Wreck
{
    private static Material torn;
    private static Texture2D metal, gloss, flat;

    private readonly (Pieces.Piece piece, Mesh mesh)[] cut;
    private readonly Dictionary<string, UnitPart> parts;
    private readonly Dictionary<string, MeshRenderer> shapes;
    private GameObject[] made;

    internal Wreck((Pieces.Piece, Mesh)[] cut, Dictionary<string, UnitPart> parts, Dictionary<string, MeshRenderer> shapes)
    {
        this.cut = cut;
        this.parts = parts;
        this.shapes = shapes;
    }

    /// <summary>A part of the game has come off. The game says so for every part that hangs on it as well.</summary>
    internal string Lose(string part)
    {
        made ??= Make();
        for (int i = 0; i < cut.Length; i++)
        {
            if (made[i] == null) continue;
            Pieces.Piece piece = cut[i].piece;
            if (piece.Part == part && part != "" && parts[part] != null) made[i].transform.SetParent(parts[part].transform, true);
            if (Opens(piece, part)) made[i].SetActive(true);
        }
        return null;
    }

    /// <summary>Whether one can see this inside once the part is gone.</summary>
    internal static bool Opens(Pieces.Piece piece, string part) => !piece.Skin && (piece.Part == part || Array.IndexOf(piece.HiddenBy, part) >= 0);

    private GameObject[] Make()
    {
        GameObject[] pieces = cut.Select(entry => Make(entry.piece, entry.mesh)).ToArray();
        foreach (string source in cut.Select(entry => entry.piece.Source).Distinct())
            if (shapes[source] != null) shapes[source].enabled = false;
        return pieces;
    }

    /// <summary>Hangs a piece on the shape it was cut from, so it keeps its place and moves with slats and flaps until its part comes off.</summary>
    private GameObject Make(Pieces.Piece piece, Mesh mesh)
    {
        MeshRenderer like = shapes[piece.Source];
        if (like == null) return null;
        var made = new GameObject(mesh.name) { layer = like.gameObject.layer };
        made.transform.SetParent(like.transform, false);
        made.AddComponent<MeshFilter>().sharedMesh = mesh;
        MeshRenderer renderer = made.AddComponent<MeshRenderer>();
        Material[] materials = like.sharedMaterials;
        renderer.sharedMaterials = piece.Skin ? materials : new[] { Torn(materials[0]) };
        renderer.enabled = like.enabled;
        renderer.shadowCastingMode = like.shadowCastingMode;
        renderer.receiveShadows = like.receiveShadows;
        made.SetActive(piece.Skin);
        return made;
    }

    /// <summary>The mod's own kind of material, which the game is sure to have, with all of its pictures replaced.</summary>
    private static Material Torn(Material like)
    {
        if (torn != null) return torn;
        torn = new Material(like) { name = "Plane Breakup torn metal" };
        foreach (string picture in torn.GetTexturePropertyNames()) torn.SetTexture(picture, null);
        LoadPictures();
        torn.SetTexture("_BaseMap", metal);
        torn.SetTexture("_MainTex", metal);
        torn.SetTexture("_MetallicGlossMap", gloss);
        torn.SetTexture("_BumpMap", flat);
        torn.SetColor("_BaseColor", Color.white);
        return torn;
    }

    /// <summary>The torn metal's pictures. Loaded while the mission loads, or when the first part comes off.</summary>
    internal static void LoadPictures()
    {
        if (metal != null) return;
        metal = Pieces.Picture(Pieces.Unpack("torn.bin"), "Plane Breakup torn metal");
        gloss = Single(new Color32(40, 0, 0, 60));
        flat = Single(new Color32(128, 128, 255, 255));
    }

    private static Texture2D Single(Color32 colour)
    {
        var picture = new Texture2D(1, 1, TextureFormat.RGBA32, false, true) { name = "Plane Breakup" };
        picture.SetPixels32(new[] { colour });
        picture.Apply(false, true);
        return picture;
    }
}
