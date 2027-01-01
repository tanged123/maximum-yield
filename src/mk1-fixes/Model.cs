using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using HarmonyLib;
using MaximumYield.Shared;
using UnityEngine;

namespace Mk1Fixes;

/// <summary>
/// Our own model and paint for the aircraft: a new hull, wings, nozzles, wheels and doors, and five liveries. The parts, their
/// places and what they do stay the mod's, so flight, damage, weapons and the way the legs fold don't change. The files come from
/// <c>model/export.py</c>. They are read in the background from the start of the game on. If one is missing or doesn't fit, the
/// aircraft keeps the author's look with what <see cref="Looks"/> and <see cref="Skids"/> make of it.
/// </summary>
internal static class Model
{
    /// <summary>What a piece of a mesh is made of. The numbers are those in export.py.</summary>
    internal enum Stuff { Skin, Metal, Glass, Cockpit, Torn }

    internal sealed class Part
    {
        /// <summary>The object of the mod that gets the mesh. With a <see cref="Parent"/>, the name of a new object below that one.</summary>
        internal string Name, Parent;

        /// <summary>How many corners the author's mesh has, to notice another version of the mod. 0 where it doesn't matter.</summary>
        internal int Before;

        internal Vector3 Place;
        internal Quaternion Turn;
        internal Vector3[] Points, Normals;
        internal Vector2[] Spots;
        internal (Stuff Stuff, ushort[] Corners)[] Pieces;
    }

    /// <summary>The author's liveries by the name of their picture, and our files for them.</summary>
    internal static readonly Dictionary<string, string> Liveries = new()
    {
        ["PWMk1_01"] = "monarch", ["PWMk1_02"] = "variation", ["PWMk1_03"] = "green", ["PWMk1_04"] = "navy", ["PWMk1_05"] = "crimson"
    };

    internal const string Ours = "Mk1 ";
    private const string Skin = "Aircraft_PwMk1", Hull = "PWMk1_fuselage_center", Front = "PWMk1_fuselage_forward", Canopy = "PWMk1_canopyGlass", Covers = "VTOL_Skin";
    private static readonly string[] Plain = { "relief", "gloss", "shade", "finish_colour", "finish_gloss", "rail_colour", "rail_gloss", "rail_shade", "rail_relief", "flame" };
    private static readonly string[] Coloured = { "finish_colour", "rail_colour", "flame" };
    private const string RailMesh = "Gunpod_RAIL";

    private static Dictionary<string, PackedPicture> pictures;
    private static Task<List<Part>> parts;
    private static GameObject wanted, wantedRailgun;

    /// <summary>Whether aircraft wear the new model. Until then they keep the author's liveries too, which fit only his.</summary>
    internal static bool Worn { get; private set; }

    /// <summary>Starts reading the files.</summary>
    internal static void Prepare(string folder)
    {
        if (!File.Exists(Path.Combine(folder, "shapes.bin")))
        {
            Plugin.Log?.LogWarning("The files of the Mk.1's new model are missing, so it keeps the author's");
            return;
        }
        parts = Task.Run(() =>
        {
            using var file = new GZipStream(File.OpenRead(Path.Combine(folder, "shapes.bin")), CompressionMode.Decompress);
            using var unpacked = new MemoryStream();
            file.CopyTo(unpacked);
            List<Part> read = Read(unpacked.ToArray());
            Flame.Data = Flame.Read(PackedFile.Take(Path.Combine(folder, "flame-sheets.bin")));
            return read;
        });
        pictures = Plain.Concat(Liveries.Values).ToDictionary(name => name, name =>
            new PackedPicture(Path.Combine(folder, name + ".bin"), Ours + name, linear: Plain.Contains(name) && !Coloured.Contains(name)));
        var carrier = new GameObject("Mk.1 model") { hideFlags = HideFlags.HideAndDontSave };
        UnityEngine.Object.DontDestroyOnLoad(carrier);
        carrier.AddComponent<Loader>();
    }

    internal static List<Part> Read(byte[] data)
    {
        using var reader = new BinaryReader(new MemoryStream(data, false), Encoding.UTF8);
        if (reader.ReadUInt32() != 0x53314B4D) throw new InvalidDataException("shapes.bin is not ours");
        var read = new List<Part>();
        for (int left = reader.ReadUInt16(); left > 0; left--)
        {
            var part = new Part { Name = reader.ReadString(), Parent = reader.ReadString(), Before = reader.ReadInt32() };
            float[] pose = Numbers(reader, 7);
            part.Place = new Vector3(pose[0], pose[1], pose[2]);
            part.Turn = new Quaternion(pose[3], pose[4], pose[5], pose[6]);
            int corners = reader.ReadUInt16();
            part.Pieces = new (Stuff, ushort[])[reader.ReadByte()];
            float[] numbers = Numbers(reader, corners * 8);
            (part.Points, part.Normals, part.Spots) = (new Vector3[corners], new Vector3[corners], new Vector2[corners]);
            for (int i = 0, n = 0; i < corners; i++, n += 8)
            {
                part.Points[i] = new Vector3(numbers[n], numbers[n + 1], numbers[n + 2]);
                part.Normals[i] = new Vector3(numbers[n + 3], numbers[n + 4], numbers[n + 5]);
                part.Spots[i] = new Vector2(numbers[n + 6], numbers[n + 7]);
            }
            for (int i = 0; i < part.Pieces.Length; i++)
            {
                var stuff = (Stuff)reader.ReadByte();
                var list = new ushort[reader.ReadInt32()];
                Buffer.BlockCopy(reader.ReadBytes(list.Length * 2), 0, list, 0, list.Length * 2);
                part.Pieces[i] = (stuff, list);
            }
            read.Add(part);
        }
        return read;
    }

    private static float[] Numbers(BinaryReader reader, int count)
    {
        var numbers = new float[count];
        Buffer.BlockCopy(reader.ReadBytes(count * 4), 0, numbers, 0, count * 4);
        return numbers;
    }

    /// <summary>Changes the aircraft's prefab as soon as everything has been read. Safe to do again.</summary>
    internal static void Change(GameObject aircraft, GameObject railgun)
    {
        if (!Worn && parts != null) (wanted, wantedRailgun) = (aircraft, railgun);
    }

    private static void TryChange()
    {
        if (wanted == null || !parts.IsCompleted || pictures.Values.Any(picture => picture.Texture == null)) return;
        GameObject aircraft = wanted;
        wanted = null;
        Dress(aircraft, wantedRailgun, parts.GetAwaiter().GetResult());
        Worn = true;
        parts = null;
        Plugin.Log?.LogInfo("The Mk.1 wears its new model and paint");
    }

    /// <summary>All parts or none: new and old ones next to each other would leave holes.</summary>
    private static void Dress(GameObject aircraft, GameObject railgun, List<Part> all)
    {
        Dictionary<string, MeshFilter> found = Find(aircraft, all);
        Material[] hull = found[Hull].GetComponent<MeshRenderer>().sharedMaterials;
        Material author = hull.FirstOrDefault(material => material != null && material.name == Skin) ?? throw new InvalidDataException("no material " + Skin);
        var stuff = new Dictionary<Stuff, Material>
        {
            [Stuff.Skin] = Painted(author, "skin", Liveries["PWMk1_01"], "gloss", pictures["relief"].Texture, pictures["shade"].Texture),
            [Stuff.Metal] = Painted(author, "metal", "finish_colour", "finish_gloss", Single("flat", new Color32(255, 128, 255, 128)), Single("white", new Color32(255, 255, 255, 255))),
            [Stuff.Glass] = found[Canopy].GetComponent<MeshRenderer>().sharedMaterial,
            [Stuff.Cockpit] = found[Front].GetComponent<MeshRenderer>().sharedMaterials.FirstOrDefault(material => material != null && material.name == "Cockpit"),
            [Stuff.Torn] = hull[^1],
        };
        Component legs = aircraft.GetComponentInChildren(Looks.LegsType, true);
        var moving = legs.gameObject.AddComponent<Undercarriage>();
        moving.Legs = legs;
        legs.gameObject.AddComponent<Jets>();
        Flame.Light = Flame.Lit(pictures["flame"].Texture);
        var parents = new List<Transform>();
        Undercarriage.Pieces.Clear();
        foreach (Part part in all)
        {
            Mesh mesh = Build(part, out Material[] materials, stuff);
            if (part.Parent.Length == 0)
            {
                MeshFilter filter = found[part.Name];
                filter.sharedMesh = mesh;
                filter.GetComponent<MeshRenderer>().sharedMaterials = materials;
                continue;
            }
            // Doors and wheels.
            MeshFilter parent = found[part.Parent];
            var piece = new Undercarriage.Piece { Mesh = mesh, Materials = materials, Place = part.Place, Turn = part.Turn };
            Undercarriage.Pieces.Add(piece);
            parents.Add(parent.transform);
            if (piece.Kind == Undercarriage.Kind.Wheel) parent.GetComponent<MeshRenderer>().enabled = false; // the author's foot
        }
        moving.Parents = parents.ToArray();
        // The covers that closed over the author's skids.
        foreach (MeshRenderer renderer in legs.GetComponentsInChildren<MeshRenderer>(true))
            if (renderer.name.StartsWith(Covers)) renderer.enabled = false;
        Looks.NoGlow(aircraft); // the new flame glows in the nozzles by itself
        MovePylons(aircraft);
        PaintRailgun(railgun, author);
    }

    /// <summary>
    /// The outer stores hung in the air beside the engines, 70 cm below the wing. Now they hang from the wing itself, clear of the doors
    /// of the wheels. The place was measured on the new shape.
    /// </summary>
    internal static readonly Vector3 Pylon = new(3f, 0.02f, -2.3f);

    private static void MovePylons(GameObject aircraft)
    {
        int moved = 0;
        foreach (Transform place in aircraft.GetComponentsInChildren<Transform>(true))
        {
            if (place.name != "STDM_Mount_L" && place.name != "STDM_Mount_R") continue;
            place.localPosition = new Vector3(place.name.EndsWith("L") ? -Pylon.x : Pylon.x, Pylon.y, Pylon.z);
            moved++;
        }
        if (moved != 2) Plugin.Log?.LogWarning($"{moved} of the Mk.1's 2 outer pylons found");
    }

    /// <summary>The author's railgun is almost black and as smooth as a mirror. It gets the grey of the hull, bare metal and a thin line of colour.</summary>
    private static void PaintRailgun(GameObject railgun, Material author)
    {
        MeshFilter gun = railgun == null ? null : railgun.GetComponentsInChildren<MeshFilter>(true).FirstOrDefault(filter => filter.sharedMesh != null && filter.sharedMesh.name == RailMesh);
        if (gun == null) Plugin.Log?.LogWarning("The Mk.1's railgun is not the author's, so it keeps its look");
        else gun.GetComponent<MeshRenderer>().sharedMaterial = Painted(author, "railgun", "rail_colour", "rail_gloss", pictures["rail_relief"].Texture, pictures["rail_shade"].Texture);
    }

    /// <summary>The mod's object for each part. Throws when it isn't the mod that the model was made for.</summary>
    private static Dictionary<string, MeshFilter> Find(GameObject aircraft, List<Part> all)
    {
        ILookup<string, MeshFilter> objects = aircraft.GetComponentsInChildren<MeshFilter>(true).ToLookup(filter => filter.name);
        var found = new Dictionary<string, MeshFilter>();
        foreach (Part part in all)
        {
            string name = part.Parent.Length == 0 ? part.Name : part.Parent;
            MeshFilter filter = objects[name].Count() == 1 ? objects[name].Single() : null;
            if (filter == null || filter.sharedMesh == null || !filter.TryGetComponent(out MeshRenderer _) || (part.Parent.Length == 0 && part.Before != 0 && filter.sharedMesh.vertexCount != part.Before))
                throw new InvalidDataException(name + " is not the shape that the new model was made for");
            found[name] = filter;
        }
        return found;
    }

    private static Material Painted(Material author, string name, string colour, string gloss, Texture relief, Texture shade)
    {
        var made = new Material(author) { name = Ours + name };
        made.SetTexture("_Basecolor", pictures[colour].Texture);
        made.SetTexture("_Livery", pictures[colour].Texture);
        made.SetTexture("_Metallic", pictures[gloss].Texture);
        made.SetTexture("_Normal", relief);
        made.SetTexture("_AO", shade);
        return made;
    }

    private static Texture2D Single(string name, Color32 colour)
    {
        var made = new Texture2D(4, 4, TextureFormat.RGBA32, false, true) { name = Ours + name, hideFlags = HideFlags.HideAndDontSave };
        made.SetPixels32(Enumerable.Repeat(colour, 16).ToArray());
        made.Apply(false, true);
        return made;
    }

    /// <summary>
    /// The game puts a livery on the first material of a part. A part of the hull that is all metal gets an empty first piece for it.
    /// </summary>
    internal static List<(Stuff Stuff, ushort[] Corners)> Pieces(Part part)
    {
        var pieces = part.Pieces.ToList();
        if (pieces[0].Stuff == Stuff.Metal && !part.Name.StartsWith("VTOL_")) pieces.Insert(0, (Stuff.Skin, Array.Empty<ushort>()));
        return pieces;
    }

    private static Mesh Build(Part part, out Material[] materials, Dictionary<Stuff, Material> stuff)
    {
        List<(Stuff Stuff, ushort[] Corners)> pieces = Pieces(part);
        materials = pieces.Select(piece => stuff[piece.Stuff]).ToArray();
        var mesh = new Mesh { name = part.Parent.Length == 0 ? Ours + part.Name : part.Name, subMeshCount = pieces.Count };
        mesh.SetVertices(part.Points);
        mesh.SetNormals(part.Normals);
        mesh.SetUVs(0, part.Spots);
        for (int i = 0; i < pieces.Count; i++) mesh.SetTriangles(pieces[i].Corners, i, false);
        mesh.RecalculateBounds();
        mesh.RecalculateTangents();
        mesh.UploadMeshData(true);
        return mesh;
    }

    /// <summary>Our picture in place of the author's, whose colours lie elsewhere on the sheet. It stays in the livery from then on.</summary>
    internal static void BeforeLivery(LiveryData livery)
    {
        if (Worn && livery != null && livery.Texture != null && Liveries.TryGetValue(livery.Texture.name, out string ours)) livery.Texture = pictures[ours].Texture;
    }

    internal static void Install(Harmony harmony) =>
        harmony.Patch(AccessTools.DeclaredMethod(typeof(LiveryBehaviour), "SetLivery"), prefix: new HarmonyMethod(typeof(Model), nameof(BeforeLivery)));

    /// <summary>One piece of work in each frame until all pictures are on the graphics card.</summary>
    private sealed class Loader : MonoBehaviour
    {
        private void Update()
        {
            try
            {
                PackedPicture next = pictures.Values.FirstOrDefault(picture => picture.Waiting);
                if (next != null) next.Step();
                else if (parts != null) TryChange();
                if (parts != null) return;
            }
            catch (Exception problem)
            {
                Plugin.Log?.LogError($"The Mk.1 keeps the author's look: {problem}");
                parts = null;
            }
            Destroy(gameObject);
        }
    }
}
