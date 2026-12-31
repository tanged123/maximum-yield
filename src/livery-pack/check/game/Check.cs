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
            for (int i = 0; i < worn.Count; i++) worn[i] = Activator.CreateInstance(worn[i].GetType(), null, null, null);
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

        Console.WriteLine(failed == 0 ? "Livery Pack with the KR-44: all checks passed." : failed + " checks failed.");
        return failed == 0 ? 0 : 1;
    }

    private static ManualLogSource Source(string name)
    {
        var source = new ManualLogSource(name);
        source.LogEvent += (_, line) => log.Add("" + line.Data);
        return source;
    }
}
