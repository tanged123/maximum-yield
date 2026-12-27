// Runs the plugin on the game's real livery code outside the game, with stand-ins for Unity's objects.
// run.sh stubs Unity's native calls first.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.Serialization;
using System.Threading;
using BepInEx.Logging;
using HarmonyLib;
using MaximumYield.Shared;
using Mono.Cecil;
using B52Looks;
using UnityEngine;
using Plugin = B52Looks.Plugin;

internal static class Check
{
    private static int failures;

    private static int Main()
    {
        AppDomain.CurrentDomain.AssemblyResolve += (_, e) =>
        {
            string file = Path.GetFullPath(Path.Combine("lib", new AssemblyName(e.Name).Name + ".dll"));
            return File.Exists(file) ? Assembly.LoadFrom(file) : null;
        };
        Files();
        Liveries();
        Swaps();
        Measuring();
        Turned();
        Console.WriteLine(failures == 0 ? "All checks passed" : failures + " checks FAILED");
        return failures == 0 ? 0 : 1;
    }

    private static void That(bool ok, string what)
    {
        Console.WriteLine((ok ? "ok    " : "FAIL  ") + what);
        if (!ok) failures++;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void Files()
    {
        foreach (string file in Paint.Files.Values.Concat(new[] { "relief.bin", "gloss.bin" }))
        {
            byte[] all = Data.Unpack(file);
            int size = BitConverter.ToUInt16(all, 1), expected = 0;
            for (int s = size; s >= 1; s /= 2) expected += ((s + 3) / 4) * ((s + 3) / 4) * 16;
            That(size == (file == "relief.bin" ? 3072 : file == "gloss.bin" ? 2048 : 6144) && BitConverter.ToInt32(all, 3) == expected && all.Length == 7 + expected, $"{file}: {(all[0] == 7 ? "BC7" : "DXT5")}, {size} pixels, every smaller size is there");
        }
        Data.Model[] shapes = Data.ReadModels(Data.Unpack("shapes.bin"));
        That(shapes.Length == 48 && shapes.Select(s => s.Name).Distinct().Count() == 48, "48 shapes");
        // The number of materials on parts of the mod, which the plugin compares before it swaps a shape.
        var two = new[] { "wing1_", "wing2_", "cockpit", "nozzle_", "gearDoorPanel_" };
        foreach (Data.Model model in shapes)
        {
            bool whole = model.Parts.All(p => p.Length % 3 == 0 && p.All(i => i < model.Points.Length));
            int wrong = 0, total = 0;
            foreach (ushort[] part in model.Parts)
                for (int i = 0; i < part.Length; i += 3, total++)
                {
                    Vector3 a = model.Points[part[i]], face = Vector3.Cross(model.Points[part[i + 1]] - a, model.Points[part[i + 2]] - a);
                    if (Vector3.Dot(face, model.Normals[part[i]] + model.Normals[part[i + 1]] + model.Normals[part[i + 2]]) < 0f) wrong++;
                }
            bool numbers = model.Points.Concat(model.Normals).All(v => !float.IsNaN(v.x + v.y + v.z) && v.magnitude < 30f);
            bool materials = model.Parts.Length == (two.Any(n => model.Name.StartsWith(n)) ? 2 : 1);
            That(whole && numbers && materials && wrong * 50 <= total, $"{model.Name}: {total} whole faces, {wrong} against their lit side, {model.Parts.Length} materials");
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void Liveries()
    {
        Fakes.Install();
        AccessTools.Field(typeof(Plugin), "Log").SetValue(null, new ManualLogSource("check"));
        new Harmony("check").PatchAll(typeof(Paint));

        foreach (bool flying in new[] { false, true })
        {
            string where = flying ? "in flight: " : "in the hangar: ";
            Material hull = Fakes.Paint("B52_B52_Skin (Instance)"), bay = Fakes.Paint("B52_BayInterior (Instance)"), wing = Fakes.Paint("B52_B52_Skin (Instance)");
            // In flight the wing no longer hangs under the aircraft; only the game's own list of parts leads to it.
            LiveryBehaviour wearer = Fakes.Aircraft(flying, new[] { hull, bay }, new[] { wing });
            LiveryData livery = Fakes.Livery("B52_SEA_livery");
            Texture2D old = livery.Texture;
            Wear(wearer, livery);
            if (!flying) That(Fakes.Of(hull)["_Livery"] == old, where + "the mod's livery shows until ours is unpacked");
            Finish();
            That(livery.Texture != old && Fakes.Of(hull)["_Livery"] == livery.Texture && Fakes.Of(wing)["_Livery"] == livery.Texture, where + "then every part wears ours");
            long whole = new[] { Paint.Files["B52_SEA_livery"], "relief.bin", "gloss.bin" }.Sum(file => Data.Unpack(file).LongLength - 7);
            That(Fakes.Written == whole, where + "every byte of its three pictures was unpacked, once");
            That(Fakes.Of(hull)["_Normal"] != null && Fakes.Of(wing)["_Normal"] == Fakes.Of(hull)["_Normal"] && Fakes.Of(wing)["_Metallic"] != null, where + "with our relief and gloss");
            That(!Fakes.Of(bay).ContainsKey("_Normal"), where + "the bays keep their own");
        }

        Material other = Fakes.Paint("B52_B52_Skin (Instance)");
        LiveryData theirs = Fakes.Livery("SomeWorkshopLivery");
        Texture2D picture = theirs.Texture;
        Wear(Fakes.Aircraft(false, new[] { other }, new Material[0]), theirs);
        Finish();
        That(theirs.Texture == picture && !Fakes.Of(other).ContainsKey("_Normal"), "a livery we don't know is left alone");

        Material again = Fakes.Paint("B52_B52_Skin (Instance)");
        LiveryData reloaded = Fakes.Livery("B52_SEA_livery");
        Texture2D before = reloaded.Texture;
        Wear(Fakes.Aircraft(false, new[] { again }, new Material[0]), reloaded);
        That(reloaded.Texture != before && Fakes.Of(again)["_Livery"] == reloaded.Texture, "a livery the game loads again gets ours at once");
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void Swaps()
    {
        Mesh ours = Fakes.Mesh("B52 Looks pod1_L", 1);
        var made = (Dictionary<string, Mesh>)AccessTools.Field(typeof(Shapes), "meshes").GetValue(null);
        made.Add("pod1_L", ours);
        Mesh old = Fakes.Mesh("pod1_L", 1), strange = Fakes.Mesh("pod1_L", 2), far = Fakes.Mesh("pod1_L_LoD", 1);
        MeshFilter pod = Fakes.Filter(old), changed = Fakes.Filter(strange), other = Fakes.Filter(far), empty = Fakes.Filter(null);
        That(Shapes.Change(new[] { pod, changed, other, empty }) == 1 && Fakes.On(pod) == ours, "an engine gets our shape");
        That(Fakes.On(changed) == strange && Fakes.On(other) == far && Fakes.On(empty) == null, "a mesh with other materials or another name, or none, is left alone");
        That(Shapes.Change(new[] { pod }) == 0, "a part is changed once");
        Mesh turned = Fakes.Mesh("pod1_L", 1, new Vector3(1f, 9f, 2f));
        MeshFilter drawn = Fakes.Filter(turned);
        That(Shapes.Change(new[] { drawn }) == 0 && Fakes.On(drawn) == turned, "a mesh with other axes is left alone");

        AeroPart part = Fakes.Part(pod, other, empty);
        List<(MeshFilter, Mesh)> swapped;
        Shapes.Measured.Before(part, out swapped);
        That(Fakes.On(pod) == old && Fakes.On(other) == far, "while the mod measures a part, it has its old mesh");
        Shapes.Measured.After(swapped);
        That(Fakes.On(pod) == ours && Fakes.On(other) == far && Fakes.On(empty) == null, "and ours again afterwards");
    }

    /// <summary>The mod must read points of meshes only where the plugin gives it the old ones, or the aircraft would fly differently.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void Measuring()
    {
        ModuleDefinition mod = ModuleDefinition.ReadModule("lib/B52Systems.dll");
        var readers = new HashSet<string>();
        foreach (TypeDefinition type in mod.GetTypes())
            foreach (MethodDefinition method in type.Methods.Where(m => m.HasBody))
                foreach (var step in method.Body.Instructions)
                    if (step.Operand is MethodReference call && call.DeclaringType.FullName == "UnityEngine.Mesh" && (call.Name == "get_vertices" || call.Name == "GetVertices" || call.Name == "get_bounds" || call.Name == "get_triangles"))
                        readers.Add(type.FullName + "." + method.Name);
        That(readers.SetEquals(Shapes.Measuring.Select(m => m.Item1 + "." + m.Item2)), "the mod measures meshes only in " + string.Join(" and ", readers.OrderBy(r => r)));
        Assembly.LoadFrom(Path.GetFullPath("lib/B52Systems.dll"));
        var harmony = new Harmony("check shapes");
        Shapes.Start(harmony);
        Dictionary<string, Mesh> made = (Dictionary<string, Mesh>)AccessTools.Field(typeof(Shapes), "meshes").GetValue(null);
        int steps = 0;
        foreach (bool worked in Shapes.Steps())
            if (worked) steps++;
            else Thread.Sleep(5);
        That(steps == 48 && made.Count == 48 && !Shapes.Steps().Any(), "all 48 shapes are made ahead, one a step, and only once");
        That(MissionLoading.Compile(typeof(Plugin).Assembly).Count() > 20, "every method of the plugin can be compiled ahead");
        foreach (var place in Shapes.Measuring)
        {
            string type = place.Item1, method = place.Item2;
            Patches patches = Harmony.GetPatchInfo(AccessTools.Method(AccessTools.TypeByName(type), method));
            That(patches != null && patches.Prefixes.Count == 1 && patches.Finalizers.Count == 1, $"{type}.{method} gets the old meshes");
        }
        That(Harmony.GetPatchInfo(AccessTools.Method(typeof(Aircraft), "Awake"))?.Postfixes.Count == 1, "and the shapes are changed when an aircraft appears");
    }

    /// <summary>Turning searches below Unity's objects, which only the game has. Here: which racks, how far, and that the hooks exist.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void Turned()
    {
        That(Weapons.Ours("B52_AGM86B_bayx8") && Weapons.Ours("B52_MK82") && !Weapons.Ours("B52_AGM154_hsabx6") && !Weapons.Ours("AGM86B") && !Weapons.Ours(null), "the mod's weapons are turned, but not the AGM-154");
        var half = new Quaternion(0f, 1f, 0f, 0f);
        That(Weapons.Backwards(half) && !Weapons.Backwards(new Quaternion(0f, 0f, 0f, 1f)), "a weapon is turned once");
        Vector3 place = new Vector3(0f, .1f, .44f), middle = new Vector3(.02f, .3f, .45f), scale = new Vector3(1f, 1f, 2f);
        Vector3 before = place + half * Vector3.Scale(scale, middle), after = Weapons.Place(place, scale, middle) + Vector3.Scale(scale, middle);
        That((before - after).magnitude < 1e-4f, "about its own middle");
        var mod = ModuleDefinition.ReadModule("lib/B52Systems.dll").GetType("B52Systems.Plugin");
        That(mod.CustomAttributes.Any(a => a.ConstructorArguments.Count == 3 && Version.Parse((string)a.ConstructorArguments[2].Value) == Weapons.Checked), "this is the version of the mod whose weapons were looked at");
        new Harmony("check weapons").PatchAll(typeof(Weapons));
        That(Harmony.GetPatchInfo(AccessTools.Method(typeof(WeaponMount), "Initialize"))?.Postfixes.Count == 1
            && Harmony.GetPatchInfo(AccessTools.Method(typeof(Hardpoint), "SpawnMount"))?.Prefixes.Count == 1, "the racks are turned when the game has loaded them");
    }

    private static void Wear(LiveryBehaviour wearer, LiveryData livery) => AccessTools.Method(typeof(LiveryBehaviour), "SetLivery").Invoke(wearer, new object[] { livery });

    private static void Finish()
    {
        for (int i = 0; i < 2000 && Paint.Continue(); i++) Thread.Sleep(5);
    }

    private static T New<T>() => (T)FormatterServices.GetUninitializedObject(typeof(T));

    /// <summary>Keeps what Unity would hold natively.</summary>
    private static class Fakes
    {
        private static readonly Dictionary<object, Dictionary<string, Texture>> materials = new Dictionary<object, Dictionary<string, Texture>>(new ByReference());
        private static readonly Dictionary<object, string> names = new Dictionary<object, string>(new ByReference());
        private static readonly Dictionary<object, Renderer[]> below = new Dictionary<object, Renderer[]>(new ByReference());
        private static readonly Dictionary<object, Material[]> worn = new Dictionary<object, Material[]>(new ByReference());

        /// <summary>How many bytes of pictures were unpacked.</summary>
        internal static long Written;

        internal static Dictionary<string, Texture> Of(Material material) => materials[material];

        internal static Material Paint(string name)
        {
            Material material = New<Material>();
            names[material] = name;
            materials[material] = new Dictionary<string, Texture>();
            return material;
        }

        internal static LiveryData Livery(string name)
        {
            LiveryData livery = New<LiveryData>();
            names[livery] = name;
            livery.Texture = New<Texture2D>();
            return livery;
        }

        internal static LiveryBehaviour Aircraft(bool flying, Material[] hull, Material[] wing)
        {
            Aircraft aircraft = New<Aircraft>();
            var parts = new List<UnitPart>();
            var renderers = new List<Renderer>();
            foreach (Material[] set in new[] { hull, wing })
            {
                if (set.Length == 0) continue;
                UnitPart part = New<AeroPart>();
                Renderer renderer = New<MeshRenderer>();
                worn[renderer] = set;
                below[part] = new[] { renderer };
                object damage = FormatterServices.GetUninitializedObject(AccessTools.Field(typeof(UnitPart), "damageMaterial").FieldType);
                AccessTools.Field(damage.GetType(), "renderers").SetValue(damage, new List<Renderer> { renderer });
                AccessTools.Field(typeof(UnitPart), "damageMaterial").SetValue(part, damage);
                parts.Add(part);
                if (!flying || set == hull) renderers.Add(renderer);
            }
            AccessTools.Field(typeof(Unit), "partLookup").SetValue(aircraft, parts);
            below[aircraft] = renderers.ToArray();
            LiveryBehaviour wearer = New<LiveryBehaviour>();
            wearer.Setup(aircraft);
            return wearer;
        }

        private static readonly Dictionary<object, Mesh> shapes = new Dictionary<object, Mesh>(new ByReference());
        private static readonly Dictionary<object, int> parts = new Dictionary<object, int>(new ByReference());
        private static readonly Dictionary<object, Bounds> boxes = new Dictionary<object, Bounds>(new ByReference());
        private static readonly Dictionary<object, MeshFilter[]> under = new Dictionary<object, MeshFilter[]>(new ByReference());

        internal static Mesh On(MeshFilter filter) => shapes[filter];

        internal static Mesh Mesh(string name, int materials, Vector3? size = null)
        {
            Mesh mesh = New<Mesh>();
            boxes[mesh] = new Bounds(Vector3.zero, size ?? new Vector3(1f, 2f, 9f));
            names[mesh] = name;
            parts[mesh] = materials;
            return mesh;
        }

        internal static MeshFilter Filter(Mesh mesh)
        {
            MeshFilter filter = New<MeshFilter>();
            shapes[filter] = mesh;
            return filter;
        }

        internal static AeroPart Part(params MeshFilter[] filters)
        {
            AeroPart part = New<AeroPart>();
            under[part] = filters;
            return part;
        }

        internal static void Install()
        {
            var harmony = new Harmony("fakes");
            Action<MethodBase, string> fake = (method, with) => harmony.Patch(method, new HarmonyMethod(typeof(Fakes), with));
            Type m = typeof(Material);
            fake(AccessTools.PropertyGetter(typeof(Renderer), "sharedMaterials"), nameof(Worn));
            fake(AccessTools.PropertyGetter(typeof(Renderer), "material"), nameof(First));
            fake(AccessTools.PropertyGetter(typeof(UnityEngine.Object), "name"), nameof(Name));
            fake(AccessTools.PropertySetter(typeof(UnityEngine.Object), "name"), nameof(Skip));
            fake(AccessTools.Method(m, "SetTexture", new[] { typeof(string), typeof(Texture) }), nameof(SetTexture));
            fake(AccessTools.Method(m, "SetFloat", new[] { typeof(string), typeof(float) }), nameof(Skip));
            fake(AccessTools.Method(typeof(PackedPicture), "Create"), nameof(Create));
            fake(AccessTools.Method(typeof(PackedPicture), "Write"), nameof(Write));
            fake(AccessTools.Method(typeof(PackedPicture), "HandOver"), nameof(Skip));
            fake(AccessTools.Method(AccessTools.Inner(typeof(B52Looks.Paint), "Loader"), "Create"), nameof(Skip));
            fake(AccessTools.Method(typeof(B52Looks.Paint), "Renderers"), nameof(Below));
            fake(AccessTools.PropertyGetter(typeof(MeshFilter), "sharedMesh"), nameof(Shape));
            fake(AccessTools.PropertySetter(typeof(MeshFilter), "sharedMesh"), nameof(Reshape));
            fake(AccessTools.PropertyGetter(typeof(Mesh), "bounds"), nameof(Box));
            fake(AccessTools.PropertyGetter(typeof(Mesh), "subMeshCount"), nameof(Parts));
            fake(AccessTools.Method(typeof(Shapes.Measured), "Below"), nameof(Under));
        }

        private static bool Worn(Renderer __instance, ref Material[] __result) { __result = worn[__instance]; return false; }
        private static bool First(Renderer __instance, ref Material __result) { __result = worn[__instance][0]; return false; }
        private static bool Name(object __instance, ref string __result) { names.TryGetValue(__instance, out __result); return false; }
        private static bool SetTexture(Material __instance, string name, Texture value) { materials[__instance][name] = value; return false; }
        private static bool Create(ref Texture2D ___texture) { ___texture = New<Texture2D>(); return false; }
        private static bool Write(byte[] block, int count, int at) { Interlocked.Add(ref Written, count); return false; }
        private static bool Shape(MeshFilter __instance, ref Mesh __result) { __result = shapes[__instance]; return false; }
        private static bool Reshape(MeshFilter __instance, Mesh value) { shapes[__instance] = value; return false; }
        private static bool Parts(Mesh __instance, ref int __result) { __result = parts[__instance]; return false; }
        private static bool Box(Mesh __instance, ref Bounds __result) { __result = boxes[__instance]; return false; }
        private static bool Under(AeroPart part, ref MeshFilter[] __result) { __result = under[part]; return false; }
        private static bool Skip() => false;

        // Searching below an object is Unity's own; which objects are searched is what the plugin decides.
        private static bool Below(Aircraft aircraft, ref IEnumerable<Renderer> __result)
        {
            __result = below[aircraft].Concat(aircraft.partLookup.SelectMany(p => below[p])).Distinct().ToArray();
            return false;
        }

        private sealed class ByReference : IEqualityComparer<object>
        {
            bool IEqualityComparer<object>.Equals(object a, object b) => ReferenceEquals(a, b);
            int IEqualityComparer<object>.GetHashCode(object o) => RuntimeHelpers.GetHashCode(o);
        }
    }
}
