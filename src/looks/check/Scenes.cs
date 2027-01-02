// Runs looks plugins outside the game and writes down everything they leave behind: check.exe <plugins folder> <mods folder> <Looks.dll> <scene>
// The same scene with our earlier plugins and with this one must give the same text. Only the stage is ours: the plugins, Harmony,
// Blueprinter's stages and the mods' code are the real ones. Unity is Engine.cs. Looks.dll is always loaded, to read what the data
// files expect of the mods; it only starts if it is in the plugins folder.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using BepInEx;
using BepInEx.Bootstrap;
using BepInEx.Logging;
using HarmonyLib;
using NuclearOption.SavedMission;
using UnityEngine;

internal static class Scenes
{
    private const BindingFlags Any = BindingFlags.Static | BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
    private static readonly string[] Mods = { "B52Systems", "Eroge.J36.Runtime", "ErogeWeaponPack0.3.14", "Phantasm.KR44", "PoeingPack", "Undertow.Core", "B1B.Lancer", "ADA01B.Adler", "XFA27.Scarface", "VortexConventional", "F4PhantomMod", "Su57.Felon", "Su34Fullback_V2.0.0", "F35A.Vector", "Eroge_J20A_Weilong_0.1.3" };
    private static string looks;
    private static readonly Dictionary<string, Assembly> mods = new Dictionary<string, Assembly>();

    private static int Main(string[] args)
    {
        looks = Path.GetFullPath(args[2]);
        AppDomain.CurrentDomain.AssemblyResolve += (_, e) =>
        {
            string name = new AssemblyName(e.Name).Name;
            Assembly there = AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(a => a.GetName().Name == name);
            if (there != null) return there;
            string file = name == "Looks" ? looks : new[] { "lib", ".", args[1] }.Select(f => Path.GetFullPath(Path.Combine(f, name + ".dll"))).FirstOrDefault(File.Exists);
            return file == null ? null : Assembly.LoadFrom(file);
        };
        Play(args);
        Environment.Exit(0);
        return 0;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void Play(string[] args)
    {
        MethodInfo paths = AccessTools.Method(typeof(Paths), "SetExecutablePath");
        paths.Invoke(null, paths.GetParameters().Select((p, i) => i == 0 ? (object)Path.Combine(Path.GetTempPath(), "looks-" + Guid.NewGuid(), "NuclearOption.exe") : null).ToArray());
        BepInEx.Logging.Logger.Listeners.Add(new Listener());
        string scene = args[3];
        Stage.Damaged = args[0] == "damaged";
        foreach (string mod in Mods)
        {
            string file = Path.GetFullPath(Path.Combine(args[1], mod + ".dll"));
            if (File.Exists(file)) mods[mod] = Assembly.LoadFrom(file);
        }
        Stage.Set(mods);
        foreach (Assembly mod in mods.Values.Append(typeof(Blueprinter.Api).Assembly))
            foreach (Type type in AccessTools.GetTypesFromAssembly(mod))
                if (type.GetCustomAttribute<BepInPlugin>() != null) Know(type, mod.Location, System.Runtime.Serialization.FormatterServices.GetUninitializedObject(type));
        var plugins = new List<KeyValuePair<Type, string>>();
        foreach (string file in Directory.GetFiles(args[0], "*.dll", SearchOption.AllDirectories).OrderBy(f => f, StringComparer.Ordinal))
        {
            Assembly plugin = Assembly.LoadFrom(file);
            Stage.FakePictures(plugin);
            plugins.Add(new KeyValuePair<Type, string>(AccessTools.GetTypesFromAssembly(plugin).Single(t => t.GetCustomAttribute<BepInPlugin>() != null), Path.GetFullPath(file)));
        }
        foreach (KeyValuePair<Type, string> plugin in plugins)
        {
            Type type = plugin.Key;
            // Not the assembly's own place: Looks.dll may have been loaded from another folder before.
            Know(type, plugin.Value, null);
            var node = Stage.Node("plugin");
            Component instance = Engine.Add(node, type);
            AccessTools.Property(typeof(PluginInfo), "Instance").SetValue(Chainloader.PluginInfos[type.GetCustomAttribute<BepInPlugin>().GUID], instance);
            AccessTools.Method(type, "Awake").Invoke(instance, null);
            Engine.Object_Destroy(node.Object);
        }
        MethodInfo play = typeof(Acts).GetMethod(scene, Any) ?? typeof(Core).GetMethod(scene, Any) ?? throw new ArgumentException("no scene " + scene);
        try { play.Invoke(null, null); }
        catch (TargetInvocationException e) { Console.WriteLine("THROWN " + e.InnerException); }
    }

    private static void Know(Type type, string file, object instance)
    {
        var about = type.GetCustomAttribute<BepInPlugin>();
        var info = (PluginInfo)Activator.CreateInstance(typeof(PluginInfo), true);
        AccessTools.Property(typeof(PluginInfo), "Metadata").SetValue(info, about);
        AccessTools.Property(typeof(PluginInfo), "Location").SetValue(info, file);
        if (instance != null) AccessTools.Property(typeof(PluginInfo), "Instance").SetValue(info, instance);
        Chainloader.PluginInfos[about.GUID] = info;
    }

    /// <summary>What goes wrong is part of the result.</summary>
    private sealed class Listener : ILogListener
    {
        public void LogEvent(object sender, LogEventArgs e)
        {
            string line = "" + e.Data;
            if ((e.Level & (LogLevel.Error | LogLevel.Warning | LogLevel.Fatal)) != 0) Console.WriteLine("LOG " + e.Level + " " + line);
            else Console.Error.WriteLine("log " + line);
        }
        public void Dispose() { }
    }
}

/// <summary>Makes props, moves time on, and writes down what is there.</summary>
internal static class Stage
{
    private const BindingFlags Any = BindingFlags.Static | BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
    private static readonly Harmony harmony = new Harmony("stage");
    private static Dictionary<string, Assembly> mods;

    /// <summary>Some of our files are cut off on purpose, so what they hold can't show. Errors still count.</summary>
    internal static bool Damaged;


    internal static void Set(Dictionary<string, Assembly> all)
    {
        mods = all;
        // These need a whole game around them. A look comes before or after them, never inside.
        Skip(AccessTools.Method(typeof(LiveryBehaviour), "SetLivery"));
        Skip(AccessTools.Method(typeof(Aircraft), "Awake"));
        Skip(AccessTools.Method(typeof(Aircraft), "SetCockpitRenderers"));
        Skip(AccessTools.Method(typeof(WeaponMount), "Initialize"));
        Skip(AccessTools.Method(typeof(WeaponManager), "UpdateColorables"));
        Skip(AccessTools.Method(typeof(Hardpoint), "SpawnMount"));
        Skip(AccessTools.Method(typeof(GameManager), "SetGameState"));
        Book = Engine.New<Encyclopedia>();
        Book.aircraft = new List<AircraftDefinition>();
        Skip(AccessTools.PropertyGetter(typeof(Encyclopedia), "i"), "Opened");
    }

    internal static Type Mod(string assembly, string type) { return mods[assembly].GetType(type, true); }

    /// <summary>Leaves the original out. Everybody's patches still run.</summary>
    internal static void Skip(MethodBase original, string with = "No")
    {
        harmony.Patch(original, new HarmonyMethod(AccessTools.Method(typeof(Stage), with)) { priority = Priority.Last });
    }
    private static bool No() { return false; }
    private static bool NoPlaces(ref Vector2[] __result) { __result = new Vector2[0]; return false; }
    private static bool NoCorners(ref ushort[] __result) { __result = new ushort[0]; return false; }

    internal static Encyclopedia Book;
    private static bool Opened(ref Encyclopedia __result) { __result = Book; return false; }

    /// <summary>What a method that is left out gives back.</summary>
    internal static object Answer;
    internal static void Give<T>(MethodBase original) { harmony.Patch(original, new HarmonyMethod(typeof(Stage).GetMethod("GivenAs", Any).MakeGenericMethod(typeof(T))) { priority = Priority.Last }); }
    private static bool GivenAs<T>(ref T __result) { __result = (T)Answer; return false; }
    internal static void Watch(MethodBase original, Type owner, string with) { harmony.Patch(original, new HarmonyMethod(AccessTools.Method(owner, with)) { priority = Priority.Last }); }

    internal static object Call(object on, Type type, string name, params object[] with) { return AccessTools.DeclaredMethod(type, name).Invoke(on, with); }

    // The big pictures go into memory that belongs to Unity.
    private static readonly Dictionary<object, MD5> filling = new Dictionary<object, MD5>();
    internal static void FakePictures(Assembly plugin)
    {
        Type type = plugin.GetType("MaximumYield.Shared.PackedPicture");
        if (type == null) return;
        foreach (string step in new[] { "Create", "Write", "HandOver" })
            harmony.Patch(AccessTools.DeclaredMethod(type, step), new HarmonyMethod(AccessTools.Method(typeof(Stage), step)));
    }
    private static bool Create(object __instance, ref Texture2D ___texture, string ___name, int ___size, TextureFormat ___format, bool ___linear)
    {
        ___texture = new Texture2D(___size, ___size, ___format, true, ___linear) { name = ___name, anisoLevel = 8, filterMode = FilterMode.Trilinear };
        lock (filling) filling[__instance] = MD5.Create();
        return false;
    }
    private static bool Write(object __instance, byte[] block, int count, int at)
    {
        MD5 sum;
        lock (filling) sum = filling[__instance];
        sum.TransformBlock(block, 0, count, null, 0);
        return false;
    }
    private static bool HandOver(object __instance, Texture2D ___texture)
    {
        MD5 sum = filling[__instance];
        sum.TransformFinalBlock(new byte[0], 0, 0);
        Engine.Set(___texture, "bytes", BitConverter.ToString(sum.Hash).Replace("-", "").Substring(0, 16));
        Engine.Set(___texture, "apply", "False True");
        return false;
    }

    // Time
    internal static void Blueprinter(Blueprinter.Api.State state)
    {
        try { AccessTools.Method(typeof(Blueprinter.Api), "SetState").Invoke(null, new object[] { state }); }
        catch (TargetInvocationException e) { Console.WriteLine("BLUEPRINTER STOPPED " + e.InnerException); }
    }
    internal static void ModsAreIn()
    {
        Blueprinter(global::Blueprinter.Api.State.LoadingBundles);
        Blueprinter(global::Blueprinter.Api.State.ApplyingPatches);
        Blueprinter(global::Blueprinter.Api.State.ApplyingOps);
        Blueprinter(global::Blueprinter.Api.State.Ready);
    }
    internal static void Mission()
    {
        AccessTools.Method(typeof(GameManager), "SetGameState").Invoke(null, new object[] { GameState.SinglePlayer });
        Wait();
    }
    internal static void Wait()
    {
        for (int i = 0; i < 40000; i++, Thread.Sleep(1))
        {
            Engine.Frame();
            if (!Engine.Busy) return;
        }
        Console.WriteLine("STILL BUSY");
    }

    // Props
    internal static Node Node(string name, Node parent = null, Vector3 at = new Vector3())
    {
        Node node = Engine.Of(new GameObject(name));
        node.Position = at;
        node.Parent = parent;
        if (parent != null) parent.Children.Add(node);
        return node;
    }
    internal static Node Path(Node root, string path)
    {
        foreach (string name in path.Split('/').Where(p => p.Length > 0)) root = root.Children.FirstOrDefault(c => c.Name == name) ?? Node(name, root, new Vector3(name.Length * .1f, .2f, -.3f));
        return root;
    }
    internal static Texture2D Picture(string name) { var t = Engine.New<Texture2D>(); t.name = name; return t; }
    internal static Material Paint(string name, string shader, params string[] slots)
    {
        var m = new Material(Shader.Find(shader)) { name = name };
        foreach (string slot in slots) m.SetTexture(slot, Picture("theirs " + name + slot));
        return m;
    }
    internal static Mesh Shape(string name, int points, int parts = 1, Bounds? box = null)
    {
        var mesh = new Mesh { name = name };
        MeshData data = Engine.Data(mesh);
        data.Vertices = Enumerable.Range(0, points).Select(i => new Vector3(i * .01f, (i % 7) * .1f, (i % 5) * .1f)).ToArray();
        data.Normals = data.Vertices.Select(_ => Vector3.up).ToArray();
        data.Uv = data.Vertices.Select(v => new Vector2(v.x, v.y)).ToArray();
        data.Tangents = data.Vertices.Select(_ => new Vector4(1f, 0f, 0f, 1f)).ToArray();
        data.Triangles = Enumerable.Range(0, parts).Select(p => Enumerable.Range(0, points - points % 3).ToArray()).ToList();
        data.Box = box;
        return mesh;
    }
    internal static Node Show(Node node, Mesh mesh, params Material[] paint)
    {
        Engine.Add<MeshFilter>(node).sharedMesh = mesh;
        Engine.Add<MeshRenderer>(node).sharedMaterials = paint;
        return node;
    }
    /// <summary>One of the game's parts of an aircraft, with what it paints and scorches.</summary>
    internal static AeroPart Part(Node node, params Renderer[] painted)
    {
        var part = Engine.Add<AeroPart>(node);
        AccessTools.Field(typeof(UnitPart), "damageMaterial").SetValue(part, new DamageMaterial { renderers = painted.ToList() });
        return part;
    }
    internal static LiveryData Livery(string name, string picture = null)
    {
        var livery = Engine.New<LiveryData>();
        livery.name = name;
        livery.Texture = Picture(picture ?? "theirs " + name);
        return livery;
    }
    internal static LiveryBehaviour Wearer(Aircraft aircraft)
    {
        var wearer = Engine.Add<LiveryBehaviour>(Engine.Of(aircraft));
        AccessTools.Field(typeof(LiveryBehaviour), "aircraft").SetValue(wearer, aircraft);
        return wearer;
    }
    internal static void Put(LiveryBehaviour on, LiveryData livery) { AccessTools.Method(typeof(LiveryBehaviour), "SetLivery").Invoke(on, new object[] { livery }); }
    internal static Aircraft Plane(Node node, string key)
    {
        var aircraft = Engine.Add<Aircraft>(node);
        var definition = Engine.New<AircraftDefinition>();
        definition.jsonKey = key;
        ((Unit)aircraft).definition = definition;
        return aircraft;
    }
    internal static void Wake(Aircraft aircraft) { AccessTools.DeclaredMethod(typeof(Aircraft), "Awake").Invoke(aircraft, null); }

    // What is there
    internal static void Say(string what) { Console.WriteLine(what); }
    internal static void Tree(string title, Node root)
    {
        Say("== " + title);
        Tree(root, "");
    }
    private static void Tree(Node node, string above)
    {
        string path = above + "/" + node.Name;
        Vector3 p = node.Position, s = node.Scale;
        Quaternion q = node.Turn;
        Say($"{path} at {p.x:R} {p.y:R} {p.z:R} turn {q.x:R} {q.y:R} {q.z:R} {q.w:R} size {s.x:R} {s.y:R} {s.z:R} layer {node.Layer}{(node.Active ? "" : " hidden")}");
        foreach (Component c in node.Components)
        {
            string line = "    " + c.GetType().Name;
            foreach (var kv in Engine.All(c))
                line += " " + kv.Key + "=" + (kv.Value is Mesh ? Of((Mesh)kv.Value) : kv.Value is Material[] ? "[" + string.Join(" | ", ((Material[])kv.Value).Select(Of)) + "]" : "" + kv.Value);
            Say(line);
        }
        foreach (Node child in node.Children) Tree(child, path);
    }
    internal static string Of(Texture t)
    {
        if (ReferenceEquals(t, null)) return "nothing";
        string gone = Engine.Destroyed.Contains(t) ? "DESTROYED " : "";
        if (Engine.Get<string>(t, "bytes") == null) return gone + t.name;
        return gone + "(" + string.Join(" ", Engine.All(t).Where(kv => kv.Key != "name").Select(kv => kv.Key + ":" + kv.Value)) + ")";
    }
    internal static string Of(Material m)
    {
        if (ReferenceEquals(m, null)) return "nothing";
        var line = new StringBuilder(Engine.Destroyed.Contains(m) ? "DESTROYED " : "").Append("{").Append(m.name);
        foreach (var kv in Engine.All(m).Where(kv => kv.Key != "name"))
            line.Append(" ").Append(kv.Key).Append("=").Append(kv.Value is Texture ? Of((Texture)kv.Value) : kv.Value is Shader ? ((Shader)kv.Value).name : kv.Value ?? "nothing");
        return line.Append("}").ToString();
    }
    internal static string Of(Mesh m)
    {
        if (ReferenceEquals(m, null)) return "nothing";
        MeshData d = Engine.Data(m);
        return (Engine.Destroyed.Contains(m) ? "DESTROYED " : "") + $"<{m.name} {d.Vertices.Length}p {Sum(d.Vertices)} n{Sum(d.Normals)} uv{Sum(d.Uv)} t{Sum(d.Tangents)} f{string.Join(",", d.Triangles.Select(t => t.Length + ":" + Sum(t)))}"
            + $" bends{d.Bends.Count}:{string.Join(",", d.Bends.Select(b => b.Key + ":" + Sum(b.Value)))} bones{d.Bones} {(d.Readable ? "readable" : "card")} {(d.Wide ? "wide" : "")} {(d.Bounded ? "bounded" : "UNBOUNDED")} {Engine.Get<HideFlags>(m, "hideFlags")} {(Engine.Get<bool>(m, "metrics") ? "metrics" : "")}>";
    }
    internal static string Sum(Array of)
    {
        using (var bytes = new MemoryStream())
        using (var w = new BinaryWriter(bytes))
        {
            foreach (object one in of)
                if (one is Vector3) { var v = (Vector3)one; w.Write(v.x); w.Write(v.y); w.Write(v.z); }
                else if (one is Vector2) { var v = (Vector2)one; w.Write(v.x); w.Write(v.y); }
                else if (one is Vector4) { var v = (Vector4)one; w.Write(v.x); w.Write(v.y); w.Write(v.z); w.Write(v.w); }
                else w.Write((int)one);
            return Engine.Hash(bytes.ToArray()).Substring(0, 10);
        }
    }
}
