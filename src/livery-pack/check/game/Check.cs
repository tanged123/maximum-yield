// A KR-44 gets its livery from the game first and its visible model from its mod later. See run.sh.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.Serialization;
using BepInEx.Logging;
using HarmonyLib;
using LiveryPack;
using UnityEngine;

internal static class Check
{
    private const string Hull = "144 1001 hull", Wing = "144 1002 wing", Trim = "144 Pearl grey", Glass = "144 Canopy glass";
    private const int Original = 0, Breakwater = 1;
    private static readonly Type Coat = typeof(Plugin).Assembly.GetType("LiveryPack.Coat", true);
    private static readonly Type Mod = Type.GetType("Pala144.Paint, Phantasm.KR44", true);
    private static readonly List<string> log = new List<string>();
    private static readonly Dictionary<string, Material> materials = new Dictionary<string, Material>();
    private static object model;
    private static int failed;

    private static void Expect(string what, bool good)
    {
        Console.WriteLine((good ? "ok      " : "FAILED  ") + what);
        if (!good) failed++;
    }

    /// <summary>One KR-44, with the game's side of it and the mod's.</summary>
    private sealed class Jet
    {
        private readonly Aircraft aircraft;
        private readonly Node node = Engine.Of(new GameObject("KR-44"));
        private Node visible;
        private object paint;

        internal Jet()
        {
            aircraft = Engine.Add<Aircraft>(node);
            var definition = Engine.New<AircraftDefinition>();
            definition.jsonKey = "PALA_KR44_Revenant";
            definition.unitName = "KR-44 Revenant";
            ((Unit)aircraft).definition = definition;
            ((Unit)aircraft).partLookup = new List<UnitPart>();
        }

        /// <summary>What the mod does in the first frame in which the jet is there.</summary>
        internal void Build()
        {
            visible = Child(node, "model");
            foreach (string name in new[] { Hull, Wing, Trim, Glass }) Engine.Add<MeshRenderer>(Child(visible, name)).sharedMaterial = materials[name];
            paint = Activator.CreateInstance(Mod, BindingFlags.Instance | BindingFlags.NonPublic, null, new[] { visible.Object, model }, null);
        }

        internal void Lose()
        {
            node.Children.Remove(visible);
            IList worn = (IList)AccessTools.Field(Coat, "worn").GetValue(Ours);
            for (int i = 0; i < worn.Count; i++) worn[i] = ValueTuple.Create<Renderer, int, Material, Material>(null, 0, null, null);
        }

        private Component Ours => node.Components.FirstOrDefault(Coat.IsInstanceOfType);

        internal void Pick(int livery) => Choose(new LiveryKey(livery));

        internal void Pick(string livery)
        {
            var data = Engine.New<LiveryData>();
            data.Texture = Engine.New<Texture2D>();
            Engine.Set(data.Texture, "name", livery);
            FieldInfo colours = AccessTools.Field(typeof(LiveryData), "Colors");
            colours.SetValue(data, Array.CreateInstance(colours.FieldType.GetElementType(), 2));
            for (int i = 0; i < 2; i++) ((Array)colours.GetValue(data)).SetValue(FormatterServices.GetUninitializedObject(colours.FieldType.GetElementType()), i);
            object key = new LiveryKey();
            AccessTools.Field(typeof(LiveryKey), "Type").SetValue(key, LiveryKey.KeyType.AppData);
            AccessTools.Field(typeof(LiveryKey), "AppDataName").SetValue(key, livery);
            Choose((LiveryKey)key);
            AccessTools.Method(Coat, "Wear").Invoke(null, new object[] { aircraft, data });
        }

        private void Choose(LiveryKey key)
        {
            AccessTools.Field(typeof(Aircraft), "LiveryKey").SetValue(aircraft, key);
            AccessTools.Method(Coat, "Chosen").Invoke(null, new object[] { aircraft });
        }

        /// <summary>The mod looks at the choice in every frame, before we do.</summary>
        internal void Frame(float seconds = 0.1f)
        {
            Engine.Now += seconds + 0.001f;
            if (paint != null) AccessTools.Method(Mod, "Apply").Invoke(paint, new object[] { AccessTools.Field(typeof(Aircraft), "LiveryKey").GetValue(aircraft) });
            Look();
        }

        internal void Look()
        {
            if (Ours != null) AccessTools.Method(Coat, "LateUpdate").Invoke(Ours, null);
        }

        internal string Wears(string part) => visible.Children.First(child => child.Name == part).Components.OfType<MeshRenderer>().First().sharedMaterial.name;

        internal bool AllOurs => new[] { Hull, Wing, Trim }.All(part => Wears(part).StartsWith("Livery Pack ")) && Wears(Glass) == Glass;
        /// <summary>Whether a part wears a picture that is already thrown away.</summary>
        internal bool WearsLeftovers => new[] { Hull, Wing }.Any(part =>
        {
            Material material = visible.Children.First(child => child.Name == part).Components.OfType<MeshRenderer>().First().sharedMaterial;
            return new[] { "_BaseMap", "_MainTex" }.Any(place => material.GetTexture(place) is Texture picture && Engine.Destroyed.Contains(picture));
        });
        internal bool AllTheirs(string prefix) => new[] { Hull, Wing, Trim }.All(part => Wears(part) == prefix + part);
    }

    private static Node Child(Node parent, string name)
    {
        Node node = Engine.Of(new GameObject(name));
        node.Parent = parent;
        parent.Children.Add(node);
        return node;
    }

    private static int Main()
    {
        AccessTools.Field(typeof(Plugin), "Log").SetValue(null, Source("Livery Pack"));
        AccessTools.Field(Mod.Assembly.GetType("Pala144.Revenant", true), "Log").SetValue(null, Source("KR-44"));
        foreach (string name in new[] { Hull, Wing, Trim, Glass }) materials[name] = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = name };
        model = FormatterServices.GetUninitializedObject(Mod.Assembly.GetType("Pala144.Model", true));
        AccessTools.Field(model.GetType(), "paintCache").SetValue(model, new[] { new Dictionary<Material, Material>(), new Dictionary<Material, Material>() });

        var jet = new Jet();
        jet.Pick("MY_KR44_Steppe");
        jet.Frame();
        jet.Build();
        for (int i = 0; i < 3; i++) jet.Frame();
        Expect("a jet that is built after its livery came still wears it", jet.AllOurs);
        for (int i = 0; i < 40; i++) jet.Frame();
        Expect("and keeps it", jet.AllOurs);
        Expect("it is reported once, with all its surfaces", log.Count(line => line.Contains("MY_KR44_Steppe on 3 surfaces")) == 1 && !log.Any(line => line.Contains("on 0 surfaces")));

        jet.Lose();
        jet.Build();
        for (int i = 0; i < 4; i++) jet.Frame();
        Expect("a jet that is built anew gets it again", jet.AllOurs);

        jet = new Jet();
        jet.Pick("MY_KR44_Steppe");
        jet.Build();
        // Ours is on. Then the game stands still, and only then does the mod paint.
        jet.Look();
        jet.Frame(5f);
        jet.Frame();
        Expect("a long wait while loading doesn't matter", jet.AllOurs);

        jet = new Jet();
        jet.Build();
        jet.Pick(Breakwater);
        jet.Frame();
        Expect("the mod's own livery is the mod's", jet.AllTheirs("BDF Breakwater / "));
        jet.Pick("MY_KR44_Arrow");
        for (int i = 0; i < 3; i++) jet.Frame();
        Expect("ours goes over it", jet.AllOurs);
        jet.Pick("MY_KR44_Steppe");
        for (int i = 0; i < 3; i++) jet.Frame();
        Expect("one of ours right after another gets pictures of its own", jet.AllOurs && !jet.WearsLeftovers);
        jet.Pick(Original);
        for (int i = 0; i < 3; i++) jet.Frame();
        Expect("the first of the mod's comes back as it was", jet.AllTheirs(""));
        jet.Pick(Breakwater);
        for (int i = 0; i < 3; i++) jet.Frame();
        Expect("and so does the second", jet.AllTheirs("BDF Breakwater / "));

        jet = new Jet();
        jet.Pick("MY_KR44_Steppe");
        for (int i = 0; i < 700; i++) jet.Frame();
        Expect("a jet that never shows anything is reported once", log.Count(line => line.Contains("found nothing to paint")) == 1);

        CheckWholeSkin();
        CheckLists();
        CheckFlanker();
        CheckUndertow();

        Console.WriteLine(failed == 0 ? "Livery Pack with the KR-44: all checks passed." : failed + " checks failed.");
        return failed == 0 ? 0 : 1;
    }

    /// <summary>An aircraft whose mod forgot the middle of the hull and lists a nozzle that has its own picture.</summary>
    private static void CheckWholeSkin()
    {
        Texture2D standard = Picture("standard"), metal = Picture("metal"), bomb = Picture("bomb");
        foreach (string key in new[] { "J20_NativeMinimum", "Modded", "Fighter1" })
        {
            Node plane = Engine.Of(new GameObject(key)), wing = Child(plane, "wing");
            var aircraft = Engine.Add<Aircraft>(plane);
            var kind = Engine.New<AircraftDefinition>();
            kind.jsonKey = kind.unitName = key;
            ((Unit)aircraft).definition = kind;
            MeshRenderer left = Surface(wing, "left", standard, standard), right = Surface(wing, "right", standard, standard), nozzle = Surface(wing, "nozzle", metal, metal);
            MeshRenderer hull = Surface(plane, "hull", standard, standard), door = Surface(wing, "door", standard, standard), load = Surface(plane, "bomb", bomb, bomb);
            var part = Engine.Add<AeroPart>(wing);
            var listed = new List<Renderer> { left, right, nozzle };
            AccessTools.Field(typeof(UnitPart), "damageMaterial").SetValue(part, new DamageMaterial { renderers = listed });
            // The game takes parts out of the aircraft near the camera.
            plane.Children.Remove(wing);
            wing.Parent = null;
            ((Unit)aircraft).partLookup = new List<UnitPart> { null, part };

            Type whole = typeof(Plugin).Assembly.GetType("LiveryPack.WholeSkin", true);
            foreach (string name in new[] { "first", "second" })
            {
                var livery = Engine.New<LiveryData>();
                livery.Texture = Picture(name);
                AccessTools.Method(whole, "Before").Invoke(null, new object[] { aircraft });
                foreach (Renderer surface in listed) surface.sharedMaterial.SetTexture("_Livery", livery.Texture);
                AccessTools.Method(whole, "After").Invoke(null, new object[] { aircraft, livery });
                bool modded = key != "Fighter1", ownNozzle = key == "J20_NativeMinimum";
                Expect(key + ", " + name + " livery: the surfaces that the mod forgot " + (modded ? "wear it" : "stay as the game has them"), Shows(hull, modded ? livery.Texture : standard) && Shows(door, modded ? livery.Texture : standard));
                Expect(key + ", " + name + " livery: the nozzle " + (ownNozzle ? "keeps its own picture" : "is left to the game"), Shows(nozzle, ownNozzle ? metal : livery.Texture));
                Expect(key + ", " + name + " livery: the listed surfaces wear it and the bomb doesn't", Shows(left, livery.Texture) && Shows(right, livery.Texture) && Shows(load, bomb));
            }

            // NO Aces High paints every surface over whatever the game puts on.
            var plain = Engine.New<LiveryData>();
            plain.Texture = Picture("plain");
            Texture2D ace = Picture("ace");
            AccessTools.Method(whole, "Before").Invoke(null, new object[] { aircraft });
            foreach (Renderer surface in listed.Concat(new[] { hull, door })) surface.sharedMaterial.SetTexture("_Livery", ace);
            AccessTools.Method(whole, "After").Invoke(null, new object[] { aircraft, plain });
            Expect(key + ": an ace's own paint stays", Shows(left, ace) && Shows(hull, ace) && Shows(door, ace));
        }
        Expect("each kind of aircraft is reported once", log.Count(line => line.Contains("J20_NativeMinimum: liveries now cover 2 surfaces that its mod left out, and spare 1 that")) == 1
            && log.Count(line => line.Contains("Modded: liveries now cover 2 surfaces that its mod left out, and spare 0 that")) == 1 && !log.Any(line => line.Contains("Fighter1: liveries")));
    }

    /// <summary>What the hangar and the encyclopedia list.</summary>
    private static void CheckLists()
    {
        var twice = new[] { "Ghost/1", "Ghost/1", "Black/2", "Black/2", "Black/3" };
        Expect("a livery that is entered for each side is listed once, and two pictures with one name both stay", Listed("HeavyAttacker1", twice, "Steam") == "Ghost, Black, Black, Steam");
        var donor = new[] { "Grey/1", "Desert/2", "Navy/3" };
        Expect("the VL-85 lists what it can show", Listed("HeavyLiftTandem1", donor, "MY_VL85_Woodland") == "Grey, MY_VL85_Woodland");
        Expect("and its own colours if there is nothing else", Listed("HeavyLiftTandem1", donor) == "Grey, Desert, Navy");
        Expect("the SH-52 lists its own liveries and calls its standard paint what it is", Listed("UT_Angler", donor, "MY_SH52_Navy") == "BDF Sea Gray, MY_SH52_Navy");
        Expect("a KR-67 with wings of its own lists no liveries for the plain one", Listed("JP_KR67_X2", donor, "Steam") == "Grey, Desert, Navy" && Listed("JP_KR67_B", donor, "Steam") == "Grey, Desert, Navy, Steam");
        var loud = new[] { "Grey/1", "Test Aggressor/2", "Sea Blue/3", "Tropical Ace/4" };
        Expect("the Rafale loses its garish liveries only", Listed("RafaleM_AC8", loud, "Tropical Ace") == "Grey, Sea Blue, Tropical Ace");
        Expect("and another aircraft keeps liveries of the same name", Listed("Fighter1", loud) == "Grey, Test Aggressor, Sea Blue, Tropical Ace");
        Expect("the FS-42 loses its brush strokes only", Listed("JP_FS42", new[] { "BDF | Low-Vis Gray/1", "PALA | Night Black/2", "BDF | Black Opal/3", "BDF | Opal Digital/4" }, "MY_FS42_PALA") == "BDF | Low-Vis Gray, PALA | Night Black, BDF | Opal Digital, MY_FS42_PALA");
        Expect("so does each of the CI-39 family", new[] { "CI-39", "CI-41", "CI-42", "CI-43" }.All(key => Listed(key, new[] { "Olive Bands/1", "Olive Bands/1", "Red Net/2", "Red Net/2", "Fox/3" }) == "Olive Bands"));
        Expect("the FS-12 loses the tiger from the Skins folder only", Listed("Fighter1", new[] { "Grey/1" }, "TAL_Revoker_TigerMeet", "TAL_Other") == "Grey, TAL_Other");
    }

    private static string Listed(string key, string[] own, params string[] files)
    {
        var aircraft = Engine.New<AircraftDefinition>();
        aircraft.jsonKey = key;
        aircraft.aircraftParameters = Engine.New<AircraftParameters>();
        aircraft.aircraftParameters.liveries = own.Select(name => new AircraftParameters.Livery { name = name.Split('/')[0], assetReference = new AssetReferenceLiveryData(name.Split('/')[1]) }).ToList();
        var list = own.Select((name, i) => ValueTuple.Create(new LiveryKey(i), name.Split('/')[0])).ToList();
        foreach (string file in files) list.Add(ValueTuple.Create(File(file), file));
        AccessTools.Method(typeof(Plugin).Assembly.GetType("LiveryPack.LiveryList", true), "Tidy").Invoke(null, new object[] { list, aircraft });
        return string.Join(", ", list.Select(option => option.Item2));
    }

    /// <summary>The Su-35S has no place for liveries in its skin.</summary>
    private static void CheckFlanker()
    {
        Node plane = Engine.Of(new GameObject("Su-35S"));
        var aircraft = Engine.Add<Aircraft>(plane);
        var kind = Engine.New<AircraftDefinition>();
        kind.jsonKey = kind.unitName = "Su35S";
        ((Unit)aircraft).definition = kind;
        ((Unit)aircraft).partLookup = new List<UnitPart>();
        Texture2D standard = Picture("su_35s_albedo"), seat = Picture("cockpit");
        MeshRenderer hull = Lit(plane, "M_Su35S_Body", standard), cockpit = Lit(plane, "M_Su35S_CP_Body", seat);
        var livery = Engine.New<LiveryData>();
        livery.Texture = Picture("desert");
        AccessTools.Field(typeof(Aircraft), "LiveryKey").SetValue(aircraft, File("MY_Su35_Desert"));
        AccessTools.Method(Coat, "Wear").Invoke(null, new object[] { aircraft, livery });
        Expect("the Su-35S's hull wears a livery and its cockpit doesn't", hull.sharedMaterial.GetTexture("_BaseMap") == livery.Texture && cockpit.sharedMaterial.GetTexture("_BaseMap") == seat);
        AccessTools.Field(typeof(Aircraft), "LiveryKey").SetValue(aircraft, new LiveryKey(0));
        AccessTools.Method(Coat, "Chosen").Invoke(null, new object[] { aircraft });
        Expect("and gets its own paint back", hull.sharedMaterial.GetTexture("_BaseMap") == standard);
    }

    /// <summary>Undertow gives a surface several materials, and the skin isn't always the first.</summary>
    private static void CheckUndertow()
    {
        foreach (string key in new[] { "UT_Angler", "UT_Skua" })
        {
            Node plane = Engine.Of(new GameObject(key));
            var aircraft = Engine.Add<Aircraft>(plane);
            var kind = Engine.New<AircraftDefinition>();
            kind.jsonKey = kind.unitName = key;
            ((Unit)aircraft).definition = kind;
            ((Unit)aircraft).partLookup = new List<UnitPart>();
            Texture2D standard = Picture(key + "_albedo"), rubber = Picture("rubber");
            MeshRenderer hull = Lit(plane, "UT_LiveryAtlas_" + key, standard), tyre = Lit(plane, "Rubber", rubber);
            Material skin = hull.sharedMaterial, black = tyre.sharedMaterial;
            hull.sharedMaterials = new[] { black, skin, black, skin };
            var livery = Engine.New<LiveryData>();
            livery.Texture = Picture("camouflage");
            AccessTools.Field(typeof(Aircraft), "LiveryKey").SetValue(aircraft, File("MY_Test"));
            AccessTools.Method(Coat, "Wear").Invoke(null, new object[] { aircraft, livery });
            Expect(key + ": every slot with the skin wears the livery, and the others keep their material", hull.sharedMaterials.Select(m => m.GetTexture("_BaseMap")).SequenceEqual(new Texture[] { rubber, livery.Texture, rubber, livery.Texture }) && hull.sharedMaterials[0] == black && tyre.sharedMaterial == black);
            AccessTools.Field(typeof(Aircraft), "LiveryKey").SetValue(aircraft, new LiveryKey(0));
            AccessTools.Method(Coat, "Chosen").Invoke(null, new object[] { aircraft });
            Expect(key + ": and gets its own paint back", hull.sharedMaterials.SequenceEqual(new[] { black, skin, black, skin }));
        }
    }

    private static MeshRenderer Lit(Node parent, string name, Texture picture)
    {
        var surface = Engine.Add<MeshRenderer>(Child(parent, name));
        var material = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = name };
        material.SetTexture("_BaseMap", picture);
        surface.sharedMaterial = material;
        return surface;
    }

    private static LiveryKey File(string name)
    {
        object key = new LiveryKey();
        AccessTools.Field(typeof(LiveryKey), "Type").SetValue(key, LiveryKey.KeyType.AppData);
        AccessTools.Field(typeof(LiveryKey), "AppDataName").SetValue(key, name);
        return (LiveryKey)key;
    }

    private static Texture2D Picture(string name)
    {
        var picture = Engine.New<Texture2D>();
        Engine.Set(picture, "name", name);
        return picture;
    }

    private static MeshRenderer Surface(Node parent, string name, Texture livery, Texture colour)
    {
        var surface = Engine.Add<MeshRenderer>(Child(parent, name));
        var material = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = name };
        material.SetTexture("_Livery", livery);
        material.SetTexture("_Basecolor", colour);
        surface.sharedMaterial = material;
        return surface;
    }

    private static bool Shows(Renderer surface, Texture picture) { return surface.sharedMaterial.GetTexture("_Livery") == picture; }

    private static ManualLogSource Source(string name)
    {
        var source = new ManualLogSource(name);
        source.LogEvent += (_, line) => log.Add("" + line.Data);
        return source;
    }
}
