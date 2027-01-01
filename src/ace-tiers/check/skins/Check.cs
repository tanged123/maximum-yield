// Which kinds of jets need help with a squadron's paint, and that the paint stays over what their mods lay there. See run.sh.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

internal static class Check
{
    private const string Livery = "_Livery", Colour = "_Basecolor", Picture = "_BaseMap";
    private const BindingFlags Any = BindingFlags.Static | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    private static readonly Assembly ours = typeof(AceTiers.Plugin).Assembly;
    private static readonly Type Copy = ours.GetType("AceTiers.SkinCopy", true), Overlay = ours.GetType("AceTiers.LiveryOverlay", true), Coat = ours.GetType("AceTiers.SquadronCoat", true);
    private static readonly ManualLogSource log = new ManualLogSource("check");
    private static readonly List<string> lines = new List<string>();
    private static int failed;

    private static void Expect(string what, bool good)
    {
        Console.WriteLine((good ? "ok      " : "FAILED  ") + what);
        if (!good) failed++;
    }

    private static object Call(Type type, string name, object on, params object[] with)
    {
        MethodInfo method = type.GetMethods(Any | BindingFlags.DeclaredOnly).First(m => m.Name == name && m.GetParameters().Length == with.Length && !m.IsGenericMethod);
        return method.Invoke(on, with);
    }

    private static Texture2D Paint(string name) { return new Texture2D(4096, 4096) { name = name }; }

    private sealed class Jet
    {
        internal readonly Aircraft Aircraft;
        private readonly Node node;

        internal Jet(string name)
        {
            node = Engine.Of(new GameObject(name));
            Aircraft = Engine.Add<Aircraft>(node);
            var definition = Engine.New<AircraftDefinition>();
            definition.unitName = definition.jsonKey = name;
            ((Unit)Aircraft).definition = definition;
            ((Unit)Aircraft).partLookup = new List<UnitPart>();
        }

        internal MeshRenderer Part(string name, float size, params Material[] materials)
        {
            var thing = new GameObject(name);
            thing.transform.SetParent(node.Transform, false);
            var mesh = Engine.New<Mesh>();
            mesh.name = name + " mesh";
            Engine.Data(mesh).Box = new Bounds(Vector3.zero, Vector3.one * size);
            Engine.Add<MeshFilter>(Engine.Of(thing)).sharedMesh = mesh;
            var surface = Engine.Add<MeshRenderer>(Engine.Of(thing));
            surface.sharedMaterials = materials;
            return surface;
        }

        internal string Trouble { get { return Call(Copy, "TroubleWith", null, Aircraft).ToString(); } }

        /// <summary>What the plugin does every tenth of a second.</summary>
        internal void Later()
        {
            Engine.Now += 1f;
            foreach (Component one in node.Components.Where(c => c.GetType() == Overlay && !Engine.Destroyed.Contains(c)).ToArray()) Call(Overlay, "LateUpdate", one);
        }
    }

    private static Material Game(string name, Texture livery)
    {
        var material = new Material(Shader.Find("Aircraft")) { name = name };
        material.SetTexture(Livery, livery);
        material.SetTexture(Colour, null);
        return material;
    }

    private static Material Own(string name, Texture picture)
    {
        var material = new Material(Shader.Find("Lit")) { name = name };
        material.SetTexture(Picture, picture);
        return material;
    }

    private static void Lay(Renderer surface, int slot, Texture livery, Texture colour)
    {
        var block = new MaterialPropertyBlock();
        block.SetTexture(Livery, livery);
        if (colour != null) block.SetTexture(Colour, colour);
        block.SetFloat("_HitPoints", 40f);
        if (slot < 0) surface.SetPropertyBlock(block); else surface.SetPropertyBlock(block, slot);
    }

    /// <summary>What the graphics card would draw: a material's own block, else the surface's, else the material.</summary>
    private static Texture Shown(Renderer surface, int slot, string name)
    {
        var block = new MaterialPropertyBlock();
        surface.GetPropertyBlock(block, slot);
        if (block.isEmpty) surface.GetPropertyBlock(block);
        return block.GetTexture(name) ?? surface.sharedMaterials[slot].GetTexture(name);
    }

    /// <summary>Stands in for the part of NO_Optimisation that switches far units off.</summary>
    private static class Sleeper
    {
        internal static Renderer[] Off = new Renderer[0];
        internal static void Wake(Unit unit) { foreach (Renderer surface in Off) surface.forceRenderingOff = false; Off = new Renderer[0]; }
    }

    /// <summary>Aces arrive so far away that NO_Optimisation has switched them off.</summary>
    private static void FarAway()
    {
        Texture2D theirs = Paint("theirs"), body = Paint("body");
        var jet = new Jet("far JF-17");
        Sleeper.Off = new Renderer[] { jet.Part("hull", 10f, Own("Mat_JF17_Exterior", theirs)) };
        var hidden = new Jet("far KR-44");
        MeshRenderer shown = hidden.Part("skin", 10f, Own("skin", theirs));
        hidden.Part("donor", 10f, Game("skin", body)).forceRenderingOff = true;
        foreach (Renderer surface in Sleeper.Off) surface.forceRenderingOff = true;
        Expect("without the wake a far jet looks bare", jet.Trouble == "None");
        AccessTools.Field(Copy, "Wake").SetValue(null, Call(ours.GetType("AceTiers.VisibleSkin", true), "FarJets", null, typeof(Sleeper)));
        Expect("a far jet with its own materials is found", jet.Trouble == "NoLiveries");
        Sleeper.Off = new Renderer[] { shown };
        shown.forceRenderingOff = true;
        Expect("a far jet's hidden donor is found", hidden.Trouble == "HidesItsOwn");
        AccessTools.Field(Copy, "Wake").SetValue(null, Call(ours.GetType("AceTiers.VisibleSkin", true), "FarJets", null, new object[] { null }));
    }

    /// <summary>A far jet shows a simpler shape with another name, and the emblems must still find their part.</summary>
    private static void FarShapes()
    {
        var jet = new Jet("far XF-72");
        MeshRenderer fin = jet.Part("fin", 10f, Game("skin", Paint("body")));
        fin.GetComponent<MeshFilter>().sharedMesh.name = "fin 2";
        Func<string, MeshRenderer[], object> now = (wanted, surfaces) => Call(ours.GetType("AceTiers.VisibleSkin", true), "ShapeNow", null, surfaces, "", wanted, Matrix4x4.identity);
        Expect("an emblem finds its part on a far jet", (string)now("fin 0", new[] { fin }) == "fin 2");
        Expect("a shape that is there keeps its name", (string)now("fin 2", new[] { fin }) == "fin 2");
        Expect("a copy of a shape counts as the shape", (string)now("fin 2 Instance", new[] { fin }) == "fin 2 Instance");
        Expect("a part that is gone changes nothing", (string)now("fin 0", new MeshRenderer[0]) == "fin 0");

        // Two F-15Es of one flight: the list was made from the near shapes, and the second jet still shows the far ones.
        var known = new List<(string, string, string, Matrix4x4)> { ("fin", "", "fin 0", Matrix4x4.identity), ("wing", "", "wing 0", Matrix4x4.identity) };
        Func<Renderer[], HashSet<string>> names = surfaces => (HashSet<string>)Call(ours.GetType("AceTiers.VisibleSkin", true), "NamesOn", null, surfaces, known);
        Expect("a far jet of the flight gets its paint", names(new Renderer[] { fin }).Contains("fin/fin 2"));
        Expect("the shapes that were read stay known", names(new Renderer[] { fin }).IsSupersetOf(new[] { "fin/fin 0", "wing/wing 0" }));
        Expect("nothing else counts as skin", names(new Renderer[] { fin }).Count == 3);
        fin.GetComponent<MeshFilter>().sharedMesh.name = "fin 0 Instance";
        Expect("a near jet's list is the mod's own", names(new Renderer[] { fin }).SetEquals(new[] { "fin/fin 0", "wing/wing 0" }));
    }

    private static int Main()
    {
        log.LogEvent += (_, line) => lines.Add(line.Data.ToString());
        try
        {
            AccessTools.Field(Copy, "GameSkin").SetValue(null, (Func<Material>)(() => Game("any", Paint("any"))));
            Kinds();
            FarAway();
            FarShapes();
            OverTheMods();
            TwoSheets();
            OwnMaterials();
            Files();
        }
        catch (Exception ex) { Expect("no error: " + ex, false); }
        Console.WriteLine(failed == 0 ? "All passed." : failed + " failed.");
        return failed;
    }

    private static void Kinds()
    {
        Texture2D body = Paint("body"), wing = Paint("wing"), cockpit = Paint("su_35s_cockpit_albedo");
        var plain = new Jet("KR-67");
        plain.Part("fuselage", 10f, Game("skin", body));
        plain.Part("nozzle_L", 8f, Game("nozzle", wing));
        plain.Part("lamp", 1f, Game("lamp", wing));
        plain.Part("bay", 8f, Game("aircraft_structure", wing));
        Expect("a jet with one livery sheet needs no help, whatever its nozzles, bays and lamps have", plain.Trouble == "None");

        var two = new Jet("KR-67-X2");
        two.Part("fuselage", 10f, Game("skin", body));
        two.Part("wing", 8f, Game("skin", body));
        Expect("two parts of one sheet are one sheet", two.Trouble == "None");
        Lay(two.Part("canard", 8f, Game("skin", body)), 0, wing, null);
        Expect("a sheet that lies over the material counts", two.Trouble == "SeveralSheets");

        var own = new Jet("Su-35S");
        own.Part("fuse", 10f, Own("M_Su35S_Body", body));
        own.Part("panel", 6f, Own("M_Su35S_CP_Body", cockpit));
        Expect("a jet with its mod's materials has no liveries", own.Trouble == "NoLiveries");
        object copy = Made(own);
        Expect("the whole skin is shown to NO Aces High with a livery, and nothing else", ((GameObject)AccessTools.Field(Copy, "Root").GetValue(copy)).GetComponentsInChildren<MeshRenderer>(true)
            .Count(part => part.sharedMaterial.HasProperty(Livery) && part.sharedMaterial.GetTexture(Livery) == body) == 1);
        Expect("its cockpit isn't skin", ((IList)AccessTools.Field(Copy, "Sheets").GetValue(copy)).Cast<Texture>().SequenceEqual(new Texture[] { body }));

        var hidden = new Jet("KR-44");
        hidden.Part("donor", 10f, Game("skin", body)).forceRenderingOff = true;
        hidden.Part("hull", 10f, Own("hull", wing));
        Expect("a hidden donor is found", hidden.Trouble == "HidesItsOwn");
    }

    private static object Made(Jet jet)
    {
        object trouble = Call(Copy, "TroubleWith", null, jet.Aircraft);
        return Activator.CreateInstance(Copy, Any, null, new[] { jet.Aircraft, trouble }, null);
    }

    // The Su-34: NO Aces High painted the material, and the mod's own paint lies over it, in the base colour too.
    private static void OverTheMods()
    {
        Texture2D theirs = Paint("su34"), squadron = Paint("Voron livery"), relief = Paint("relief");
        var jet = new Jet("Su-34");
        MeshRenderer hull = jet.Part("hull", 10f, Game("skin", squadron)), fin = jet.Part("fin", 3f, Game("skin", squadron)), two = jet.Part("two", 3f, Game("a", squadron), Game("b", squadron));
        Lay(hull, -1, theirs, theirs);
        Lay(two, 1, theirs, relief);
        Expect("the mod's paint hides the squadron's at first", Shown(hull, 0, Livery) == theirs);
        Wear(jet, new[] { hull, fin, two }, squadron, true);
        Expect("then the squadron's lies over it", Shown(hull, 0, Livery) == squadron && Shown(hull, 0, Colour) == squadron);
        Expect("damage stays", Engine.Get<KeyValuePair<string, object>[]>(hull, "block").Any(kv => kv.Key == "_HitPoints" && (float)kv.Value == 40f));
        Expect("a surface without the mod's paint is left alone", !fin.HasPropertyBlock());
        Expect("a block for one material is found, and its other pictures stay", Shown(two, 1, Livery) == squadron && Shown(two, 1, Colour) == relief);
        Lay(hull, -1, theirs, theirs);
        jet.Later();
        Expect("a hit brings the mod's paint back for a moment only", Shown(hull, 0, Livery) == squadron);
        Expect("the log says so", lines.Last() == "Su-34: the squadron's paint lies on 2 surfaces, 2 of them over the mod's own.");

        var usual = new Jet("KR-67");
        Wear(usual, new[] { usual.Part("hull", 10f, Game("skin", squadron)) }, squadron, true);
        Expect("other jets get nothing of this", usual.Aircraft.GetComponentsInChildren<MonoBehaviour>(true).All(c => c.GetType() != Overlay) && lines.Count == 1);
    }

    private static void Wear(Jet jet, Renderer[] surfaces, Texture2D paint, bool onlyOver)
    {
        Call(Overlay, "Wear", null, jet.Aircraft, surfaces.ToDictionary(surface => surface, _ => paint), onlyOver, log);
    }

    // The KR-67-X2: the body has the game's livery, the wings another sheet that the mod lays over them.
    private static void TwoSheets()
    {
        Texture2D body = Paint("body"), wings = Paint("wings"), standard = Paint("wing standard"), squadron = Paint("Royal Guard livery");
        var jet = new Jet("KR-67-X2");
        MeshRenderer hull = jet.Part("fuselage", 10f, Game("skin", body)), wing = jet.Part("wing", 9f, Game("X2 skin", standard)), glass = jet.Part("lamp", 1f, Game("lamp", Paint("lamp")));
        Lay(wing, 0, wings, null);
        object copy = Made(jet);
        var root = (GameObject)AccessTools.Field(Copy, "Root").GetValue(copy);
        MeshRenderer[] shown = root.GetComponentsInChildren<MeshRenderer>(true);
        Expect("the copy shows body and wings as one skin", shown.Count(part => part.sharedMaterial.GetTexture(Livery) == body) == 2 && shown.Length == 3);
        object before = Call(Copy, "LiveriesOn", copy, jet.Aircraft);
        Expect("both sheets are known on the jet", ((IDictionary)before).Count == 2);
        // NO Aces High can put the whole picture on both.
        foreach (MeshRenderer surface in new[] { hull, wing }) surface.sharedMaterial.SetTexture(Livery, squadron);
        var sheetOf = (Dictionary<string, int>)AccessTools.Field(Copy, "SheetOf").GetValue(copy);
        object layout = Activator.CreateInstance(ours.GetType("AceTiers.SkinSheets"), Any, null, new object[] { 2, sheetOf }, null);
        AccessTools.Field(Copy, "Layout").SetValue(copy, layout);
        Call(Coat, "Wear", null, jet.Aircraft, copy, before, squadron, Color.white, Color.white, log);
        Texture onHull = Shown(hull, 0, Livery), onWing = Shown(wing, 0, Livery);
        Expect("each shows its own part of the squadron's picture", onHull != onWing && onHull.name.StartsWith(squadron.name + " ") && onWing.name.StartsWith(squadron.name + " "));
        Expect("a lamp keeps its paint", !glass.HasPropertyBlock());
        Lay(wing, 0, wings, null);
        jet.Later();
        Expect("the mod's wing paint doesn't come back", Shown(wing, 0, Livery) == onWing);
    }

    // The JF-17: its mod's own material, and a skin that lies one picture lower.
    private static void OwnMaterials()
    {
        Texture2D theirs = Paint("jf_17_c"), squadron = Paint("Sablya livery");
        var jet = new Jet("JF-17");
        MeshRenderer hull = jet.Part("fuse", 10f, Own("Mat_JF17_Exterior", theirs));
        object copy = Made(jet);
        var sheetOf = (Dictionary<string, int>)AccessTools.Field(Copy, "SheetOf").GetValue(copy);
        Type sheets = ours.GetType("AceTiers.SkinSheets");
        AccessTools.Field(Copy, "Layout").SetValue(copy, Activator.CreateInstance(sheets, Any, null, new object[] { 1, sheetOf }, null));
        Call(Coat, "Wear", null, jet.Aircraft, copy, null, squadron, Color.white, Color.white, log);
        Expect("its hull shows the squadron's picture, repeated", hull.sharedMaterial.GetTexture(Picture) == squadron && Engine.Get<TextureWrapMode>(squadron, "wrap") == TextureWrapMode.Repeat);
        Func<float, Vector2> away = v => (Vector2)Call(sheets, "Away", null, new Vector2(0.2f, v), new Vector2(0.4f, v), new Vector2(0.3f, v + 0.1f));
        Expect("a skin below the first picture is lifted onto it", away(-0.7f) == new Vector2(0f, -1f) && away(0.7f) == Vector2.zero && away(1.2f) == new Vector2(0f, 1f));
    }

    private static void Files()
    {
        var files = new[] { "JP_KR67_X2-0123456789abcdef.bin", "Su35S-0123456789abcdef.bin" };
        Func<string, bool> saved = jet => (bool)Call(ours.GetType("AceTiers.ShapesAhead"), "Saved", null, files, jet);
        Expect("a measured jet is known by its file, and only by its whole name", saved("Su35S") && saved("JP_KR67_X2") && !saved("JP_KR67_B") && !saved("Su3"));
    }
}
