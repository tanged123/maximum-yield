using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace Looks.Jets;

/// <summary>
/// The Macmillan mods build their aircraft in code, all in the same way: they read a model with meshes of its own, and mix one material
/// for each livery. The meshes are exchanged right after the mod has read them, and the pictures when it first mixes a livery.
/// Every mod carries its own copy of that code, so the patches find their aircraft by the assembly they are called from.
/// </summary>
internal sealed class JetLook : Look
{
    internal const string LancerId = "local.b1b.lancer", AdlerId = "local.ada01b.adler", ScarfaceId = "local.xfa27.scarface";
    internal const string Before = "tanged123.macmillanlooks";

    private static readonly Dictionary<Assembly, JetLook> jets = new Dictionary<Assembly, JetLook>();

    /// <summary>The mod's class that reads the model. Null: the aircraft keeps the mod's shapes.</summary>
    private string model;

    /// <summary>The mod's class that mixes the liveries.</summary>
    private string paintShop;

    /// <summary>The mod's liveries in its own order: how the name of each one's material begins, and our picture.</summary>
    private (string material, string picture)[] liveries;

    /// <summary>Whether the file with the shapes also says how parts bend.</summary>
    private bool bends;

    /// <summary>What is added to the cockpit, or null.</summary>
    private FlightDeck deck;

    private readonly Part paint, shapes, breaks;

    private JetLook(string name, string folder, string mod, Switch wanted)
    {
        Name = name;
        Folder = folder;
        Mod = mod;
        Switches = new[] { wanted };
        paint = new Part(this, "paint");
        shapes = new Part(this, "shapes");
        breaks = new Part(this, "faces that close a break");
    }

    internal static JetLook Lancer()
    {
        var lancer = new JetLook("B-1B", "b1b", LancerId,
            new Switch(Switch.Aircraft, "B-1B Lancer", "Rounder shapes, four sharper liveries and a cockpit without blank panels.", Bombers.BomberLook.AllPaint, Bombers.BomberLook.AllShapes))
        {
            model = "B1B.B1BModel", paintShop = "B1B.B1BLiveries", bends = true,
            liveries = new[] { ("B1B Airframe 00", "b1b_dyess.bin"), ("B1B Airframe 01", "b1b_dark.bin"), ("B1B Airframe 02", "b1b_euro.bin"), ("B1B Airframe 03", "b1b_white.bin") },
        };
        lancer.deck = new FlightDeck(lancer);
        return lancer;
    }

    internal static JetLook Adler() => new JetLook("ADA-01B Adler", "adler", AdlerId,
        new Switch(Switch.Aircraft, "ADA-01B Adler", "Rounder shapes and sharper paint.", new Earlier(Before, "Looks", "ADA-01B Adler")))
    {
        model = "ADA01B.ADA01BModel", paintShop = "ADA01B.ADA01BLiveries",
        liveries = new[]
        {
            ("ADA01B Airframe", "adler_gunmetal.bin"), ("ADA01B ACI Livery Arctic_Splinter ", "adler_arctic.bin"),
            ("ADA01B ACI Livery Woodland_Desert ", "adler_woodland.bin"), ("ADA01B ACI Livery Vanquish_ZOE ", "adler_vanquish.bin"),
        },
    };

    internal static JetLook Scarface() => new JetLook("XFA-27 Scarface", "scarface", ScarfaceId,
        new Switch(Switch.Aircraft, "XFA-27 Scarface", "Sharper paint.", new Earlier(Before, "Looks", "XFA-27 Scarface")))
    {
        paintShop = "XFA27.XFA27Liveries",
        liveries = new[]
        {
            ("XFA27 Airframe", "scarface_osea.bin"), ("XFA27 Livery 01 ", "scarface_erusea.bin"), ("XFA27 Livery 02 ", "scarface_prototype.bin"),
            ("XFA27 Livery 03 ", "scarface_mage.bin"), ("XFA27 Livery 04 ", "scarface_spare.bin"), ("XFA27 Livery 05 ", "scarface_strider.bin"),
            ("XFA27 Livery 06 ", "scarface_scarface.bin"),
            ("XFA27 Livery 07 ", "scarface_osea.bin"),          // the first one, which the mod makes glow green
            ("XFA27 Livery 08 ", "scarface_wardog.bin"), ("XFA27 Livery 09 ", "scarface_razgriz.bin"),
        },
    };

    internal override string Name { get; }
    internal override string Folder { get; }
    internal override string Mod { get; }
    internal override IReadOnlyList<Switch> Switches { get; }

    private string Relief => Folder + "_relief.bin";
    private string Gloss => Folder + "_gloss.bin";
    private string Shapes => Folder + "_shapes.bin";

    internal override IEnumerable<string> Files =>
        liveries.Select(livery => livery.picture).Append(Relief).Append(Gloss).Concat(model == null ? new string[0] : new[] { Shapes }).Concat(deck == null ? new string[0] : FlightDeck.Files).Distinct();

    internal override void Start(Harmony harmony, Assembly mod)
    {
        jets[mod] = this;
        deck?.Install(harmony, mod);
        if (model != null)
        {
            // If one of these is missing, Starter takes the other back: with new shapes, but without the last step, a broken aircraft would show faces at random.
            harmony.Patch(Find.Method(mod, "FleetBalance.FleetSeams+Builder", "Skin"), prefix: Find.Own(typeof(JetLook), nameof(BeforeSkin)));
            harmony.Patch(Find.Method(mod, model, "Load"), postfix: Find.Own(typeof(JetLook), nameof(AfterLoad)));
        }
        harmony.Patch(Find.Method(mod, paintShop, "CreatePalette"), postfix: Find.Own(typeof(JetLook), nameof(AfterPalette)));
    }

    private static JetLook Of(MethodBase patched) => jets[patched.DeclaringType.Assembly];

    /// <summary>The mod has made the material that every aircraft in this livery shares.</summary>
    private static void AfterPalette(int index, Material __result, MethodBase __originalMethod)
    {
        JetLook jet = Of(__originalMethod);
        jet.paint.Do(() => jet.Paint(__result, index));
    }

    private void Paint(Material skin, int index)
    {
        // Without its own pictures the mod falls back to the first livery's material, which must keep the first livery.
        if (skin == null || index < 0 || index >= liveries.Length || !skin.name.StartsWith(liveries[index].material, StringComparison.Ordinal)) return;
        string colour = At(liveries[index].picture), relief = At(Relief), gloss = At(Gloss);
        // The first livery stays with the mod for good. The others are mixed again when they are missing.
        if (index > 0 && liveries[index].picture != liveries[0].picture) Pictures.AreLiveries(new[] { colour });
        Pictures.Want(skin, new[] { new Pictures.Source(colour, linear: false), new Pictures.Source(relief, linear: true), new Pictures.Source(gloss, linear: true) }, () =>
        {
            if (skin == null) return;
            // The game's aircraft shader, and the names of the plain one that the mod falls back to.
            Set(skin, Pictures.Get(colour), "_Basecolor", "_Livery", "_BaseMap");
            Set(skin, Pictures.Get(relief), "_Normal", "_BumpMap");
            Set(skin, Pictures.Get(gloss), "_Metallic", "_MetallicGlossMap");
            Say($"paint: livery {index + 1} of {liveries.Length}");
        }, paint.Stop);
    }

    private static void Set(Material skin, Texture2D picture, params string[] names)
    {
        foreach (string name in names)
            if (skin.HasTexture(name)) skin.SetTexture(name, picture);
    }

    /// <summary>The mod has read its model, and no aircraft has been built from it yet.</summary>
    private static void AfterLoad(object __result, MethodBase __originalMethod)
    {
        JetLook jet = Of(__originalMethod);
        jet.shapes.Do(() => jet.Reshape(__result));
    }

    private void Reshape(object read)
    {
        NewPart[] all = NewPart.Read(Reader.Open(At(Shapes)), bends);
        Dictionary<(string, string), Mesh> meshes = Meshes(read);
        // Neighbouring parts meet in curved edges, so new and old ones don't go together: another version of the mod keeps all of its own.
        NewPart other = all.FirstOrDefault(one => !meshes.TryGetValue((one.Group, one.Name), out Mesh mesh) || !one.Fits(mesh));
        if (other != null)
        {
            Warn($"shapes: {other.Name} is not the one these were made for, so the mod's own shapes stay");
            return;
        }
        foreach (NewPart one in all)
        {
            Mesh mesh = meshes[(one.Group, one.Name)];
            originals[mesh] = mesh.vertices;
            one.Replace(mesh);
        }
        Say($"shapes: {all.Length} parts changed");
    }

    /// <summary>The mod's meshes, by the group they belong to and their name. Its colliders use the same names in a group of their own.</summary>
    private static Dictionary<(string, string), Mesh> Meshes(object model)
    {
        var found = new Dictionary<(string, string), Mesh>();
        foreach (DictionaryEntry group in (IDictionary)AccessTools.Field(model.GetType(), "Actors").GetValue(model))
            foreach (KeyValuePair<string, Mesh> part in (Dictionary<string, Mesh>)AccessTools.Method(group.Value.GetType(), "MeshesByName").Invoke(group.Value, null))
                found[((string)group.Key, part.Key)] = part.Value;
        return found;
    }

    /// <summary>The points that the mods' own meshes had, by mesh, for the faces they close a break with.</summary>
    private static readonly Dictionary<Mesh, Vector3[]> originals = new Dictionary<Mesh, Vector3[]>();

    /// <summary>
    /// The mod closes the gap where a part breaks off with a flat face, whose corners it picks from the part by their number.
    /// Our parts number their points differently, but the original corners are all still there, so the mod gets its own list.
    /// After a problem the mod finds that the part isn't its own, and leaves the closing faces out.
    /// </summary>
    private static bool BeforeSkin(int id, string key, string name, int expected, Renderer[] ___meshes, Dictionary<string, AeroPart> ___parts, Dictionary<int, Vector3[]> ___positions, MethodBase __originalMethod)
    {
        bool found = false;
        Of(__originalMethod).breaks.Do(() =>
        {
            if (!___parts.TryGetValue(key, out AeroPart owner)) return;
            foreach (Renderer renderer in ___meshes)
            {
                if (renderer.name != name || renderer.GetComponentInParent<AeroPart>(true) != owner) continue;
                Mesh mesh = renderer is SkinnedMeshRenderer skinned ? skinned.sharedMesh : renderer.TryGetComponent(out MeshFilter filter) ? filter.sharedMesh : null;
                if (mesh == null || !originals.TryGetValue(mesh, out Vector3[] points) || points.Length != expected) continue;
                Matrix4x4 place = owner.transform.worldToLocalMatrix * renderer.transform.localToWorldMatrix;
                ___positions[id] = Array.ConvertAll(points, point => place.MultiplyPoint3x4(point));
                found = true;
                return;
            }
        });
        return !found;
    }
}
