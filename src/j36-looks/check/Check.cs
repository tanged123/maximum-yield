// Runs the plugin on the game's real livery code outside the game, with stand-ins for Unity's objects.
// run.sh stubs Unity's native calls first.
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.Serialization;
using System.Threading;
using Api = Blueprinter.Api;
using HarmonyLib;
using J36Looks;
using MaximumYield.Shared;
using UnityEngine;

internal static class Check
{
    private const string Relief = "J36_Skin_BaseNormal_2K", Colour = "J36_Skin_BaseColor_2K", Colour2 = "J36_Skin_Mix2_BaseColor_2K";
    private static int failures;

    private static int Main(string[] args)
    {
        AppDomain.CurrentDomain.AssemblyResolve += (_, e) =>
        {
            string file = Path.GetFullPath(Path.Combine("lib", new AssemblyName(e.Name).Name + ".dll"));
            return File.Exists(file) ? Assembly.LoadFrom(file) : null;
        };
        Run(args[0]);
        Console.WriteLine(failures == 0 ? "All checks passed" : failures + " checks FAILED");
        return failures == 0 ? 0 : 1;
    }

    private static void That(bool ok, string what)
    {
        Console.WriteLine((ok ? "ok    " : "FAIL  ") + what);
        if (!ok) failures++;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void Run(string folder)
    {
        foreach (string file in Skin.Files) Whole(Path.Combine(folder, file));
        Fakes.Install();

        var ours = new Dictionary<string, Texture2D>();
        foreach (bool worked in Skin.Load(folder, ours)) if (!worked) Thread.Sleep(1);
        That(ours.Count == 5 && ours.Values.Distinct().Count() == 5, "five pictures are loaded, each its own");

        Material skin = Fakes.Paint(("_Normal", Relief), ("_Basecolor", Colour), ("_NormalDmg", "J36_Skin01_NormalDmg_2K"), ("_AO", null));
        Material gear = Fakes.Paint(("_BaseMap", "J36_Gear_Base"));
        Texture damage = Fakes.Of(skin)["_NormalDmg"], paint = Fakes.Of(gear)["_BaseMap"];
        That(Skin.Dress(new[] { skin, gear, null, skin }, ours) == 1, "one of two materials is skin");
        That(Fakes.Of(skin)["_Normal"] == ours[Relief] && Fakes.Of(skin)["_Basecolor"] == ours[Colour], "it gets our pictures");
        That(Fakes.Of(skin)["_NormalDmg"] == damage && Fakes.Of(gear)["_BaseMap"] == paint, "damage and landing gear stay the mod's");
        bool said = false;
        try { Skin.Dress(new[] { gear }, ours); }
        catch (InvalidOperationException) { said = true; }
        That(said, "a changed mod is reported");

        // The battle behind the main menu loads first, then Blueprinter adds the J-36 and says it is ready.
        int begun = 0;
        Encyclopedia.Lookup = new Dictionary<string, UnitDefinition>();
        J36Looks.Plugin.WhenModsAreIn(() => { begun++; That(Skin.Installed, "the J-36 is there when the plugin looks for it"); });
        That(begun == 0 && !Skin.Installed, "it doesn't look before Blueprinter is done");
        Blueprinters(Api.State.ApplyingOps);
        That(begun == 0, "nor while it is at work");
        AircraftDefinition definition = New<AircraftDefinition>();
        definition.unitPrefab = New<GameObject>();
        Fakes.Alive(definition.unitPrefab);
        Encyclopedia.Lookup["Eroge_J36_Yulong"] = definition;
        Blueprinters(Api.State.Ready);
        Blueprinters(Api.State.ApplyingOps);
        Blueprinters(Api.State.Ready);
        That(begun == 1, "it looks once");
        J36Looks.Plugin.WhenModsAreIn(() => begun++);
        That(begun == 2, "it looks at once if Blueprinter was done earlier");

        Skin.Install(new Harmony("check"));
        LiveryData early = Fakes.Livery(Colour);
        Texture2D theirs = early.Texture;
        Fakes.Wear(early);
        That(early.Texture == theirs, "before our pictures are there, a livery stays the mod's");
        Skin.Ready = ours;
        foreach (string name in new[] { Colour, Colour2 })
        {
            LiveryData livery = Fakes.Livery(name);
            Fakes.Wear(livery);
            That(livery.Texture == ours[name], name + " becomes ours when it is put on");
        }
        LiveryData other = Fakes.Livery("SomeWorkshopLivery");
        theirs = other.Texture;
        Fakes.Wear(other);
        That(other.Texture == theirs, "a livery from elsewhere stays");
        That(AccessTools.Method(typeof(GameManager), nameof(GameManager.SetGameState)).GetParameters().Single().Name == "gameState", "the game still says when a mission starts to load");
    }

    private static void Blueprinters(Api.State state) => AccessTools.Method(typeof(Api), "SetState").Invoke(null, new object[] { state });

    private static void Whole(string file)
    {
        var all = new MemoryStream();
        using (var unpacked = new GZipStream(File.OpenRead(file), CompressionMode.Decompress)) unpacked.CopyTo(all);
        byte[] head = all.ToArray();
        int size = BitConverter.ToUInt16(head, 1), expected = 0;
        for (int s = size; s >= 1; s /= 2) expected += Math.Max(1, s / 4) * Math.Max(1, s / 4) * 16;
        That(head[0] == 7 && size == 2048 && BitConverter.ToInt32(head, 3) == expected && all.Length == 7 + expected, Path.GetFileName(file) + ": 2048 pixels, every smaller size is there");
    }

    private static T New<T>() => (T)FormatterServices.GetUninitializedObject(typeof(T));

    /// <summary>Keeps what Unity would hold natively.</summary>
    private static class Fakes
    {
        private static readonly Dictionary<object, Dictionary<string, Texture>> materials = new Dictionary<object, Dictionary<string, Texture>>(new ByReference());
        private static readonly Dictionary<object, string> names = new Dictionary<object, string>(new ByReference());

        internal static Dictionary<string, Texture> Of(Material material) => materials[material];

        /// <summary>Unity calls an object null once its native half is gone, and these never had one.</summary>
        internal static void Alive(UnityEngine.Object thing) => AccessTools.Field(typeof(UnityEngine.Object), "m_CachedPtr").SetValue(thing, new IntPtr(1));

        internal static Material Paint(params (string slot, string picture)[] worn)
        {
            Material material = New<Material>();
            materials[material] = worn.ToDictionary(w => w.slot, w => w.picture == null ? null : (Texture)Picture(w.picture));
            return material;
        }

        private static Texture2D Picture(string name)
        {
            Texture2D picture = New<Texture2D>();
            names[picture] = name;
            return picture;
        }

        internal static LiveryData Livery(string name)
        {
            LiveryData livery = New<LiveryData>();
            livery.Texture = Picture(name);
            return livery;
        }

        internal static void Wear(LiveryData livery)
        {
            Aircraft aircraft = New<Aircraft>();
            AccessTools.Field(typeof(Unit), "partLookup").SetValue(aircraft, new List<UnitPart>());
            LiveryBehaviour wearer = New<LiveryBehaviour>();
            wearer.Setup(aircraft);
            AccessTools.Method(typeof(LiveryBehaviour), "SetLivery").Invoke(wearer, new object[] { livery });
        }

        internal static void Install()
        {
            var harmony = new Harmony("fakes");
            Action<MethodBase, string> fake = (method, with) => harmony.Patch(method, new HarmonyMethod(typeof(Fakes), with));
            fake(AccessTools.PropertyGetter(typeof(UnityEngine.Object), "name"), nameof(Name));
            fake(AccessTools.Method(typeof(Material), "SetTexture", new[] { typeof(string), typeof(Texture) }), nameof(SetTexture));
            fake(AccessTools.Method(typeof(Material), "GetTexture", new[] { typeof(string) }), nameof(GetTexture));
            fake(AccessTools.Method(typeof(Material), "GetTexturePropertyNames", new Type[0]), nameof(Slots));
            fake(AccessTools.Method(typeof(PackedPicture), "Create"), nameof(Create));
            fake(AccessTools.Method(typeof(PackedPicture), "Write"), nameof(Skip));
            fake(AccessTools.Method(typeof(PackedPicture), "HandOver"), nameof(Skip));
        }

        private static bool Name(object __instance, ref string __result) { __result = names.TryGetValue(__instance, out string name) ? name : ""; return false; }
        private static bool SetTexture(Material __instance, string name, Texture value) { materials[__instance][name] = value; return false; }
        private static bool GetTexture(Material __instance, string name, ref Texture __result) { __result = materials[__instance][name]; return false; }
        private static bool Slots(Material __instance, ref string[] __result) { __result = materials[__instance].Keys.ToArray(); return false; }
        private static bool Create(ref Texture2D ___texture) { ___texture = New<Texture2D>(); return false; }
        private static bool Skip() => false;

        private sealed class ByReference : IEqualityComparer<object>
        {
            bool IEqualityComparer<object>.Equals(object a, object b) => ReferenceEquals(a, b);
            int IEqualityComparer<object>.GetHashCode(object o) => RuntimeHelpers.GetHashCode(o);
        }
    }
}
