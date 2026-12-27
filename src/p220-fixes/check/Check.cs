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
using P220Fixes;
using UnityEngine;
using Plugin = P220Fixes.Plugin;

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
            (TextureFormat format, int size, byte[] pixels) = Data.ReadPicture(Data.Unpack(file));
            int expected = 0;
            for (int s = size; s >= 1; s /= 2) expected += Math.Max(1, s / 4) * Math.Max(1, s / 4) * 16;
            That(size == 4096 && pixels.Length == expected, $"{file}: {format}, {size} pixels, every smaller size is there");
        }
        Data.Model[] wheels = Data.ReadModels(Data.Unpack("wheels.bin")), shapes = Data.ReadModels(Data.Unpack("shapes.bin"));
        That(wheels.Select(w => w.Name).OrderBy(n => n).SequenceEqual(new[] { "wheel_F", "wheel_L", "wheel_R" }), "a model for each of the three axles");
        // The number of materials on each part of the mod, which the plugin compares before it swaps a shape.
        var materials = new Dictionary<string, int>
        {
            ["P220_fan_mesh"] = 2, ["P220_spinner_mesh"] = 2, ["gear_F_sprung"] = 2, ["gear_F_unsprung"] = 1, ["Radome"] = 1,
        };
        foreach (string side in new[] { "L", "R" })
        {
            materials["gear_" + side] = 3;
            materials[$"gear_{side}_unsprung"] = 2;
            materials[$"gearSideStayUpper_{side}_mesh"] = 1;
            materials["belly_A" + side] = 1;
            materials["wheel_seal_" + side] = 1;                // ours: hung under the belly, not swapped
            materials["hstabtip_" + side] = 2;
            materials[$"elevtip_{side}_visible"] = 1;
        }
        foreach (int engine in new[] { 1, 2 })
        {
            materials["engine_" + engine] = 5;
            materials["nozzle_" + engine] = 1;
            for (int door = 1; door <= 4; door++) materials[$"reverserDoor_{engine}_{door}"] = 2;
        }
        That(shapes.Length == materials.Count && shapes.All(s => materials.TryGetValue(s.Name, out int n) && n == s.Parts.Length), "a shape for each part, with as many materials as the mod's");
        foreach (Data.Model model in wheels.Concat(shapes))
        {
            bool whole = model.Parts.All(p => p.Length > 0 && p.Length % 3 == 0 && p.All(i => i < model.Points.Length));
            int wrong = 0, total = 0;
            foreach (ushort[] part in model.Parts)
                for (int i = 0; i < part.Length; i += 3, total++)
                {
                    Vector3 a = model.Points[part[i]], face = Vector3.Cross(model.Points[part[i + 1]] - a, model.Points[part[i + 2]] - a);
                    if (Vector3.Dot(face, model.Normals[part[i]] + model.Normals[part[i + 1]] + model.Normals[part[i + 2]]) < 0f) wrong++;
                }
            bool numbers = model.Points.Concat(model.Normals).All(v => !float.IsNaN(v.x + v.y + v.z) && v.magnitude < 5f);
            That(whole && numbers && wrong == 0, $"{model.Name}: {total} whole faces that look to their lit side");
        }
        foreach (Data.Model wheel in wheels)
            That(wheel.Parts[0].Select(i => wheel.Places[i]).All(p => p.x > 0f && p.x < 1f && p.y > 0f && p.y < 1f), $"{wheel.Name}: the hub lies on the paint sheet");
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
            Material hull = Fakes.Paint("P220_skin (Instance)"), bay = Fakes.Paint("P220_bay (Instance)"), wing = Fakes.Paint("P220_skin (Instance)");
            // In flight the wing no longer hangs under the aircraft; only the game's own list of parts leads to it.
            LiveryBehaviour wearer = Fakes.Aircraft(flying, new[] { hull, bay }, new[] { wing });
            LiveryData livery = Fakes.Livery("P220_livery_pala");
            Texture2D old = livery.Texture;
            Wear(wearer, livery);
            if (!flying) That(Fakes.Of(hull)["_Livery"] == old, where + "the mod's livery shows until ours is unpacked");
            Finish();
            That(livery.Texture != old && Fakes.Of(hull)["_Livery"] == livery.Texture && Fakes.Of(wing)["_Livery"] == livery.Texture, where + "then every part wears ours");
            That(Fakes.Of(hull)["_Normal"] != null && Fakes.Of(wing)["_Normal"] == Fakes.Of(hull)["_Normal"] && Fakes.Of(wing)["_Metallic"] != null, where + "with our relief and gloss");
            That(!Fakes.Of(bay).ContainsKey("_Normal"), where + "the bays keep their own");
        }

        Material other = Fakes.Paint("P220_skin (Instance)");
        LiveryData theirs = Fakes.Livery("SomeWorkshopLivery");
        Texture2D picture = theirs.Texture;
        Wear(Fakes.Aircraft(false, new[] { other }, new Material[0]), theirs);
        Finish();
        That(theirs.Texture == picture && !Fakes.Of(other).ContainsKey("_Normal"), "a livery we don't know is left alone");

        Material again = Fakes.Paint("P220_skin (Instance)");
        LiveryData reloaded = Fakes.Livery("P220_livery_pala");
        Texture2D before = reloaded.Texture;
        Wear(Fakes.Aircraft(false, new[] { again }, new Material[0]), reloaded);
        That(reloaded.Texture != before && Fakes.Of(again)["_Livery"] == reloaded.Texture, "a livery the game loads again gets ours at once");
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void Swaps()
    {
        Mesh ours = Fakes.Mesh(5), oursRadar = Fakes.Mesh(1);
        AccessTools.Field(typeof(Shapes), "meshes").SetValue(null, new Dictionary<string, Mesh> { ["engine_1"] = ours, ["Radome"] = oursRadar });
        Mesh old = Fakes.Mesh(5), strange = Fakes.Mesh(4), hull = Fakes.Mesh(5);
        MeshFilter engine = Fakes.Filter("engine_1", old), changed = Fakes.Filter("engine_1", strange), other = Fakes.Filter("fuselage", hull), empty = Fakes.Filter("engine_1", null);
        int count = Shapes.Change(new[] { engine, changed, other, empty });
        That(count == 1 && Fakes.On(engine) == ours, "an engine gets our shape");
        That(Fakes.On(changed) == strange && Fakes.On(other) == hull && Fakes.On(empty) == null, "a part with other materials, another name or no shape is left alone");
        That(Shapes.Change(new[] { engine }) == 0, "a part is changed once");

        Mesh round = Fakes.Mesh(1), seal = Fakes.Mesh(1), leg = Fakes.Mesh(3);
        AccessTools.Field(typeof(Shapes), "meshes").SetValue(null, new Dictionary<string, Mesh> { ["belly_AL"] = round, ["wheel_seal_L"] = seal, ["Radome"] = oursRadar });
        MeshFilter belly = Fakes.Filter("belly_AL", Fakes.Mesh(2)), gear = Fakes.Filter("gear_L", leg);
        Material skin = Fakes.Paint("P220_skin"), metal = Fakes.Paint("P220_metal"), dark = Fakes.Paint("P220_dark");
        Fakes.Wears(skin, metal, dark);
        Shapes.Change(new[] { belly });
        Shapes.AddSeals(new[] { belly, gear });
        That(Fakes.Added.Count == 0, "no seal around a well that isn't ours");
        belly = Fakes.Filter("belly_AL", Fakes.Mesh(1));
        Shapes.Change(new[] { belly });
        Shapes.AddSeals(new[] { belly, gear });
        That(Fakes.Added.Count == 1 && Fakes.Added[0] == dark && Fakes.Has(seal), "a seal around our well, in the leg's dark material");

        new Harmony("check shapes").PatchAll(typeof(Shapes));
        foreach (string name in new[] { "P220Primrose(Clone)", "COIN(Clone)" })
        {
            Mesh theirs = Fakes.Mesh(1);
            MeshFilter radar = Fakes.Filter("Radome", theirs);
            WeaponManager loads = Fakes.Loads(name, radar);
            loads.UpdateColorables(null);
            That(Fakes.On(radar) == (name[0] == 'P' ? oursRadar : theirs), "the radar hung on " + name + (name[0] == 'P' ? " gets our shape" : " is left alone"));
        }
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
        private static readonly Dictionary<object, MeshFilter> beside = new Dictionary<object, MeshFilter>(new ByReference());

        internal static Mesh On(MeshFilter filter) => shapes[filter];

        internal static Mesh Mesh(int materials)
        {
            Mesh mesh = New<Mesh>();
            parts[mesh] = materials;
            return mesh;
        }

        internal static MeshFilter Filter(string name, Mesh mesh)
        {
            MeshFilter filter = New<MeshFilter>();
            names[filter] = name;
            shapes[filter] = mesh;
            return filter;
        }

        /// <summary>The materials of the only renderer that looking for one finds.</summary>
        internal static void Wears(params Material[] materials)
        {
            Renderer renderer = New<MeshRenderer>();
            worn[renderer] = materials;
            AccessTools.Field(typeof(GameObject), "Fake").SetValue(null, (Func<object, Type, object>)((_, type) => type == typeof(Renderer) ? renderer : null));
        }

        internal static readonly List<Material> Added = new List<Material>();

        internal static bool Has(Mesh mesh) => shapes.Values.Contains(mesh);

        internal static WeaponManager Loads(string aircraftName, MeshFilter load)
        {
            Aircraft aircraft = New<Aircraft>();
            names[aircraft] = aircraftName;
            Renderer renderer = New<MeshRenderer>();
            beside[renderer] = load;
            WeaponManager loads = New<WeaponManager>();
            AccessTools.Field(typeof(WeaponManager), "aircraft").SetValue(loads, aircraft);
            AccessTools.Field(typeof(WeaponManager), "skinnables").SetValue(loads, new List<Renderer> { renderer });
            return loads;
        }

        internal static void Install()
        {
            var harmony = new Harmony("fakes");
            Action<MethodBase, string> fake = (method, with) => harmony.Patch(method, new HarmonyMethod(typeof(Fakes), with));
            Type m = typeof(Material);
            fake(AccessTools.PropertyGetter(typeof(Renderer), "sharedMaterials"), nameof(Worn));
            fake(AccessTools.PropertySetter(typeof(Renderer), "sharedMaterial"), nameof(Put));
            fake(AccessTools.PropertyGetter(typeof(Renderer), "material"), nameof(First));
            fake(AccessTools.PropertyGetter(typeof(UnityEngine.Object), "name"), nameof(Name));
            fake(AccessTools.PropertySetter(typeof(UnityEngine.Object), "name"), nameof(Skip));
            fake(AccessTools.Method(m, "SetTexture", new[] { typeof(string), typeof(Texture) }), nameof(SetTexture));
            fake(AccessTools.Method(m, "SetFloat", new[] { typeof(string), typeof(float) }), nameof(Skip));
            fake(AccessTools.Method(typeof(Data), "Texture"), nameof(Upload));
            fake(AccessTools.Method(AccessTools.Inner(typeof(P220Fixes.Paint), "Loader"), "Create"), nameof(Skip));
            fake(AccessTools.Method(typeof(P220Fixes.Paint), "Renderers"), nameof(Below));
            fake(AccessTools.PropertyGetter(typeof(MeshFilter), "sharedMesh"), nameof(Shape));
            fake(AccessTools.PropertySetter(typeof(MeshFilter), "sharedMesh"), nameof(Reshape));
            fake(AccessTools.PropertyGetter(typeof(Mesh), "subMeshCount"), nameof(Parts));
            fake(AccessTools.Method(typeof(Shapes), "Filters"), nameof(Beside));
        }

        private static bool Worn(Renderer __instance, ref Material[] __result) { __result = worn[__instance]; return false; }
        private static bool Put(Material value) { Added.Add(value); return false; }
        private static bool First(Renderer __instance, ref Material __result) { __result = worn[__instance][0]; return false; }
        private static bool Name(object __instance, ref string __result) { names.TryGetValue(__instance, out __result); return false; }
        private static bool SetTexture(Material __instance, string name, Texture value) { materials[__instance][name] = value; return false; }
        private static bool Upload(ref Texture2D __result) { __result = New<Texture2D>(); return false; }
        private static bool Shape(MeshFilter __instance, ref Mesh __result) { __result = shapes[__instance]; return false; }
        private static bool Reshape(MeshFilter __instance, Mesh value) { shapes[__instance] = value; return false; }
        private static bool Parts(Mesh __instance, ref int __result) { __result = parts[__instance]; return false; }
        private static bool Beside(List<Renderer> renderers, ref IEnumerable<MeshFilter> __result) { __result = renderers.Select(r => beside[r]).ToArray(); return false; }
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
