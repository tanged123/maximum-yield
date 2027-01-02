// Runs the plugin on the game's real cockpit code outside the game, with stand-ins for Unity's materials.
// run.sh stubs Unity's native calls first.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.Serialization;
using System.Text;
using BepInEx.Configuration;
using BepInEx.Logging;
using Blueprinter;
using LegacyModCompat;
using HarmonyLib;
using UnityEngine;
using Plugin = LegacyModCompat.Plugin;

internal static class Check
{
    private const string InsideGlass = "Shader Graphs/canopy_int", OutsideGlass = "Shader Graphs/glass";
    private static readonly Color Chicane = new Color(0.18f, 0.25f, 0.24f, 0.25f), White = new Color(1, 1, 1, 1);

    private static int failures;

    private static int Main(string[] args)
    {
        AppDomain.CurrentDomain.AssemblyResolve += (_, e) =>
        {
            string file = Path.GetFullPath(Path.Combine("lib", new AssemblyName(e.Name).Name + ".dll"));
            return File.Exists(file) ? Assembly.LoadFrom(file) : null;
        };
        Run(args[0]);
        WingVapour();
        Console.WriteLine(failures == 0 ? "All checks passed" : failures + " checks FAILED");
        return failures == 0 ? 0 : 1;
    }

    /// <summary>The JF-17's and the J-20A's vapour: the hooks on the real mods, and where the streaks go. How they look only shows in the game.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void WingVapour()
    {
        Type effects = Assembly.LoadFrom(Path.GetFullPath("JF17_Compat035.dll")).GetType("JF17Compat035.JF17AceCombatAirflowFX", true);
        bool refused = false;
        try { LegacyModCompat.WingVapour.Hook(new Harmony("vapour.other"), typeof(Aircraft)); }
        catch (MissingMemberException) { refused = true; }
        That(refused, "a JF-17 whose vapour is built differently keeps it");
        LegacyModCompat.WingVapour.Hook(new Harmony("vapour"), effects);
        That(Harmony.GetPatchInfo(AccessTools.DeclaredMethod(effects, "BuildEffects")).Postfixes.Count == 1, "the JF-17's vapour is hooked where the mod builds it");

        var random = new System.Random(1);
        bool over = true;
        for (int i = 0; i < 2000; i++)
        {
            float side = i % 2 == 0 ? 1f : -1f;
            WingCloud.Start streak = WingCloud.Next(side, i % 3 / 2f, () => (float)random.NextDouble());
            Vector3 end = streak.Place + streak.Speed * streak.Life;
            // The mod's sheets reach from 1.45 to 4.5 m sideways and from 1.65 m before to 2.25 m behind the middle of the aircraft.
            over &= streak.Place.x * side > 1.4f && streak.Place.x * side < 4.6f && streak.Place.z < 1.7f && streak.Place.z > -2.3f && end.z > -7f && end.z < streak.Place.z
                && streak.Place.y > -.4f && end.y < .2f && streak.Life > 0f && streak.Life <= VapourStreaks.Longest && streak.Size > .15f && streak.Size < 1.1f;
        }
        That(over, "every streak starts over the wing that the mod's sheets covered and runs backwards");
        That(WingCloud.Light(new Color(.7f, .8f, .9f)) == 1f && WingCloud.Light(Color.black) < .2f, "the cloud is white by day and dim at night");

        Assembly dragon = Packed(Path.GetFullPath("J20.dll"), "J20.Runtime.Reasonix.J20.WingVapor.dll");
        refused = false;
        try { DragonVapour.Hook(new Harmony("dragon.other"), typeof(Aircraft).Assembly); }
        catch (TypeLoadException) { refused = true; }
        That(refused, "a J-20A whose vapour is built differently keeps it");
        DragonVapour.Hook(new Harmony("dragon"), dragon);
        That(Harmony.GetPatchInfo(dragon.GetType("Reasonix.J20.WingVapor.EnhancementSet").GetConstructors()[0]).Postfixes.Count == 1,
            "the J-20A's vapour is hooked where the mod builds it");
        That(VapourStreaks.Opacity(.5f, 0f) == 0f && VapourStreaks.Opacity(0f, .5f) == 0f, "a streak has no hard edge");

        string broken = "";
        foreach (Type type in new[] { typeof(LegacyModCompat.WingVapour), typeof(WingCloud), typeof(VapourStreaks), typeof(DragonVapour) })
            foreach (MethodInfo method in type.GetMethods(BindingFlags.Instance | BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                if (!method.IsGenericMethodDefinition)
                    try { RuntimeHelpers.PrepareMethod(method.MethodHandle); }
                    catch (Exception e) { broken += " " + method.Name + ": " + e.Message; }
        That(broken == "", "the cloud fits this game" + broken);
    }

    /// <summary>A plugin that a mod carries inside its own file.</summary>
    private static Assembly Packed(string mod, string name)
    {
        using (Stream packed = Assembly.LoadFrom(mod).GetManifestResourceStream(name))
        {
            var bytes = new MemoryStream();
            packed.CopyTo(bytes);
            return Assembly.Load(bytes.ToArray());
        }
    }

    private static void That(bool ok, string what)
    {
        Console.WriteLine((ok ? "ok    " : "FAIL  ") + what);
        if (!ok) failures++;
    }

    /// <summary>Which game parts a mod gets when it asks for one by its old name.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void Renames()
    {
        const string sound = "UnityEngine.AudioClip, UnityEngine.AudioModule", surface = "UnityEngine.PhysicMaterial, UnityEngine.PhysicsModule";
        That(Asked("jf17mod", "bulletImpact1", sound).name == "bulletImpact_armour1", "the JF-17 gets the game's hit sound");
        AssetRef metal = Asked("jf17mod", "Metal", surface);
        That(metal.name == "Metal" && metal.type == "UnityEngine.PhysicsMaterial, UnityEngine.PhysicsModule", "and its metal surface, under the type's new name");
        That(Asked("a55bevictor", "Metal", surface).type == surface, "the A-55B, which has no metal airframe, is left alone");
    }

    /// <summary>What the game takes a modded airframe for, by the surface that its bullets and collisions ask about.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void Surfaces()
    {
        PhysicsMaterial metal = New<PhysicsMaterial>(), terrain = New<PhysicsMaterial>();
        AudioClip thud = New<AudioClip>(), own = New<AudioClip>();
        AccessTools.Field(typeof(MetalSkin), "metal").SetValue(null, metal);
        AccessTools.Field(typeof(MetalSkin), "sound").SetValue(null, thud);
        MethodInfo trace = AccessTools.Method(typeof(BulletSim.Bullet), "TrajectoryTrace"), asked = AccessTools.PropertyGetter(typeof(Collider), "sharedMaterial"),
            answered = AccessTools.Method(typeof(MetalSkin), "Surface");
        var before = PatchProcessor.GetOriginalInstructions(trace);
        new Harmony("surfaces").PatchAll(typeof(MetalSkin));
        var after = PatchProcessor.GetCurrentInstructions(trace);
        That(before.Count(c => c.Calls(asked)) > 0 && after.Count(c => c.Calls(answered)) == before.Count(c => c.Calls(asked)) && !after.Any(c => c.Calls(asked)),
            "bullets ask the plugin what they hit");

        Fakes.InstallSurfaces();
        FieldInfo fake = typeof(GameObject).GetField("Fake");
        object earlier = fake.GetValue(null);
        AeroPart part = New<AeroPart>();
        bool airframe = true;
        fake.SetValue(null, (Func<object, Type, object>)((model, wanted) => wanted == typeof(AeroPart) && airframe ? part : null));
        Collider bare = New<BoxCollider>(), ground = New<BoxCollider>();
        Fakes.Surface[ground] = terrain;
        That(MetalSkin.Surface(bare) == metal, "an airframe part without a material counts as metal");
        That(MetalSkin.Surface(ground) == terrain, "a material of its own is kept");
        airframe = false;
        That(MetalSkin.Surface(bare) == null, "concrete stays concrete");

        MethodInfo collide = AccessTools.Method(typeof(AeroPart), "OnCollisionEnter");
        That(PatchProcessor.GetCurrentInstructions(collide).Count(c => c.Calls(AccessTools.Method(typeof(MetalSkin), "SurfaceInCollision"))) == 1
            && PatchProcessor.GetCurrentInstructions(collide).Count(c => c.Calls(asked)) == PatchProcessor.GetOriginalInstructions(collide).Count(c => c.Calls(asked)) - 1,
            "a part that hits something asks the plugin about itself, and the game about the other");
        airframe = true;
        part.parentUnit = New<Aircraft>();
        part.parentUnit.definition = New<AircraftDefinition>();
        part.parentUnit.definition.jsonKey = MetalSkin.Scrapes.First();
        That(MetalSkin.OwnSurface(bare, true) == metal, "an aircraft on the list scrapes along the ground as metal");
        That(MetalSkin.OwnSurface(bare, false) == null, "but its own racks and bombs don't damage it");
        part.parentUnit.definition.jsonKey = "Centurion";
        That(MetalSkin.OwnSurface(bare, true) == null, "an aircraft that isn't on the list takes no scraping damage");
        airframe = false;
        That(MetalSkin.OwnSurface(bare, true) == null, "nor do wheels");
        fake.SetValue(null, earlier);

        FieldInfo sound = AccessTools.Field(typeof(UnitPart), "hitSound");
        That(MetalSkin.GiveSound(part) && (AudioClip)sound.GetValue(part) == thud, "a part without a hit sound gets the game's");
        sound.SetValue(part, own);
        That(!MetalSkin.GiveSound(part) && (AudioClip)sound.GetValue(part) == own, "its own sound is kept");
    }

    private static AssetRef Asked(string bundle, string name, string type)
    {
        AssetPatch patch = new AssetPatch { GameAsset = new LocationRef { asset = new AssetRef { name = name, type = type } } };
        AccessTools.Method(typeof(AssetRenames), "Prefix").Invoke(null, new object[] { new LoadedBundle { bundleName = bundle }, patch });
        return patch.GameAsset.asset;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void Run(string resources)
    {
        // Some machines only have the game's code, not its big files.
        byte[] assets = File.Exists(resources) ? File.ReadAllBytes(resources) : null;
        if (assets == null) Console.WriteLine("NOT CHECKED: whether the game's shaders have what the repair copies, because " + resources + " is missing");
        else foreach (string property in GlassRepair.Numbers.Concat(GlassRepair.SharedPictures).Append(GlassRepair.Colour).Append(InsideGlass))
            That(assets.AsSpan().IndexOf(Encoding.ASCII.GetBytes(property)) >= 0, "the game's shaders have " + property);

        Renames();
        Fakes.Install();
        AccessTools.Field(typeof(Plugin), "Log").SetValue(null, new ManualLogSource("check"));
        AccessTools.PropertySetter(typeof(BepInEx.Paths), "BepInExConfigPath").Invoke(null, new object[] { Path.GetFullPath("bepinex.cfg") });
        Surfaces();
        WarningLights();
        MissingPaint();
        GunPod();
        Hulls();
        Settings();
        ConfigEntry<bool> hide = CanopyGlass.Hide;

        Material donor = Fakes.Glass(InsideGlass, Chicane, 16f, "dirt");
        AircraftDefinition definition = New<AircraftDefinition>();
        definition.unitPrefab = Fakes.Model("AttackHelo1", donor);
        Encyclopedia encyclopedia = New<Encyclopedia>();
        encyclopedia.aircraft = new List<AircraftDefinition> { null, definition };
        Fakes.Encyclopedia = encyclopedia;

        Material foggy = Fakes.Glass(InsideGlass, White, 6f, null), clear = Fakes.Glass(InsideGlass, new Color(0.3f, 0.2f, 0.1f, 0.35f), 6f, null),
            outside = Fakes.Glass(OutsideGlass, White, 6f, null), dirty = Fakes.Glass(InsideGlass, White, 6f, "own dirt");
        // As in flight: the cockpit has been detached, so only the game's own list still leads to its renderers.
        Renderer foggyPane = Fakes.Pane(foggy, null), clearPane = Fakes.Pane(clear), otherPane = Fakes.Pane(outside, dirty);
        Aircraft aircraft = InCockpit(foggyPane, null, clearPane, otherPane);
        Renderer outsidePane = Fakes.Pane(outside), gamePane = Fakes.Pane(clear);
        Aircraft twice = InCockpit(clearPane, null, outsidePane, gamePane);
        foreach (Renderer pane in new[] { clearPane, outsidePane }) pane.gameObject.layer = GlassRepair.CockpitAndOutside;
        gamePane.gameObject.layer = GlassRepair.CockpitOnly;
        twice.SetCockpitRenderers(false);
        That(clearPane.gameObject.layer == GlassRepair.CockpitAndOutside, "leaving a cockpit moves no glass");
        twice.SetCockpitRenderers(true);
        That(clearPane.gameObject.layer == GlassRepair.CockpitOnly, "glass that both cameras draw goes to the cockpit camera alone");
        That(gamePane.gameObject.layer == GlassRepair.CockpitOnly, "glass that is there already stays");
        That(outsidePane.gameObject.layer == GlassRepair.CockpitAndOutside, "and so does everything that isn't the inside of a canopy");

        aircraft.SetCockpitRenderers(false);
        That(Fakes.Of(foggy).Colour == White, "nothing changes when the camera leaves a cockpit");
        aircraft.SetCockpitRenderers(true);
        That(Fakes.Of(foggy).Colour == Chicane, "foggy glass gets the Chicane's colour");
        That(GlassRepair.Numbers.All(n => Fakes.Of(foggy).Numbers[n] == 16f), "and its numbers");
        That(GlassRepair.SharedPictures.All(p => Fakes.Of(foggy).Pictures[p] == Fakes.Of(donor).Pictures[p]), "and the pictures it lacks");
        That(GlassRepair.SharedPictures.All(p => Fakes.Of(dirty).Pictures[p] != Fakes.Of(donor).Pictures[p]), "pictures it has are kept");
        That(Fakes.Of(clear).Colour.a == 0.35f && Fakes.Of(clear).Numbers["_PowerMin"] == 6f, "glass that is already clear is left alone");
        That(Fakes.Of(outside).Colour == White, "so are other shaders");
        That(Fakes.Of(donor).Colour == Chicane, "and the Chicane");
        That(Fakes.Shown.Contains(foggyPane), "the glass is shown");

        hide.Value = true;
        aircraft.SetCockpitRenderers(true);
        That(!Fakes.Shown.Contains(foggyPane) && !Fakes.Shown.Contains(otherPane), "the setting hides repaired glass");
        That(Fakes.Shown.Contains(clearPane), "but no other");
        hide.Value = false;
        aircraft.SetCockpitRenderers(true);
        That(Fakes.Shown.Contains(foggyPane), "and shows it again when switched off");

        Material orphan = Fakes.Glass(InsideGlass, White, 6f, null);
        encyclopedia.aircraft.Clear();
        Renderer orphanPane = Fakes.Pane(orphan);
        InCockpit(orphanPane).SetCockpitRenderers(true);
        That(Fakes.Of(orphan).Colour == White && Fakes.Shown.Contains(orphanPane), "without the Chicane the cockpit still opens, unrepaired");
    }

    /// <summary>The Cold War Naval Pack's own choice of a hull, with and without the Atlas Class Arsenal Ship in the game's list.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void Hulls()
    {
        Assembly pack = Assembly.LoadFrom(Path.GetFullPath("ColdWarNavalPack.dll"));
        MethodInfo choose = AccessTools.Method(pack.GetType("ColdWarNaval.Catalog"), "StockShip");
        Harmony parts = new Harmony("parts");
        parts.Patch(AccessTools.Method(typeof(GameObject), "GetComponentInChildren", new[] { typeof(Type), typeof(bool) }),
            new HarmonyMethod(typeof(Check), nameof(AnyShipPart)));

        ShipDefinition dynamo = Hull("Destroyer1", 150f), atlas = Hull("baanish_arsenal_188", 247f);
        Encyclopedia list = New<Encyclopedia>();
        list.ships = new List<ShipDefinition> { dynamo, atlas };
        Func<float, string> Chosen = length => ((ShipDefinition)choose.Invoke(null, new object[] { list, length }))?.jsonKey;
        That(Chosen(251f) == atlas.jsonKey, "by itself the Naval Pack builds the 251 m Orlan on the Atlas");
        OrlanHull.Install(new Harmony("hulls"), pack);
        That(Chosen(251f) == dynamo.jsonKey, "now it gets the game's destroyer");
        That(Chosen(186.4f) == dynamo.jsonKey, "like the pack's other ships");
        list.ships.Remove(dynamo);
        That(Chosen(251f) == atlas.jsonKey, "without that destroyer the pack's own choice stands");
        list.ships.Clear();
        That(Chosen(251f) == null, "and no ship stays no ship");
        parts.UnpatchSelf();
    }

    // Every ship here has the radar and the hull part that the pack looks for.
    private static bool AnyShipPart(Type __0, ref Component __result)
    {
        __result = (Component)FormatterServices.GetUninitializedObject(__0);
        return false;
    }

    private static ShipDefinition Hull(string key, float length)
    {
        ShipDefinition ship = New<ShipDefinition>();
        ship.jsonKey = key;
        ship.length = length;
        ship.shipType = (ShipType)3; // what the pack looks for first
        ship.unitPrefab = New<GameObject>();
        return ship;
    }

    /// <summary>The game's own terrain warning, for an aircraft with cockpit warning lights and one without.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void WarningLights()
    {
        Fakes.InstallWarning();
        Aircraft bare = New<Aircraft>(), complete = New<Aircraft>();
        complete.cockpitWarningLights = New<CockpitWarningLights>();
        Func<Action, bool> Fails = action => { try { action(); return false; } catch (NullReferenceException) { return true; } };
        That(Fails(() => New<PhysicalTerrainWarning>().Initialize(bare)), "the game's terrain warning fails in an aircraft without warning lights");

        new Harmony("check").PatchAll(typeof(MissingWarningLights));
        PhysicalTerrainWarning skipped = New<PhysicalTerrainWarning>(), kept = New<PhysicalTerrainWarning>();
        That(!Fails(() => skipped.Initialize(bare)), "now it doesn't");
        That(Fakes.SwitchedOff == 1, "and is switched off there");
        var destroy = (Action)Delegate.CreateDelegate(typeof(Action), skipped, AccessTools.Method(typeof(PhysicalTerrainWarning), "Unsubscribe"));
        That(!Fails(destroy), "and can be destroyed again");
        kept.Initialize(complete);
        That(Fakes.SwitchedOff == 1 && AccessTools.Field(typeof(CockpitWarningLights), "OnTerrainWarningOn").GetValue(complete.cockpitWarningLights) != null,
            "an aircraft with warning lights keeps its terrain warning");
        That(!Fails(() => New<PhysicalTerrainWarning>().Initialize(null)), "no aircraft at all is left to the game");
    }

    /// <summary>Installs the repair, with and without settings of the plugin that did it before.</summary>
    private static void Settings()
    {
        var harmony = new Harmony("check");
        Func<string, string, bool> start = (folder, before) =>
        {
            Directory.CreateDirectory(folder);
            string old = Path.Combine(folder, "tanged123.cockpitglass.cfg");
            if (before != null) File.WriteAllText(old, before);
            harmony.UnpatchSelf();
            CanopyGlass.Install(harmony, new ConfigFile(Path.GetFullPath(Path.Combine(folder, "tanged123.legacymodcompat.cfg")), false));
            That(before == null || File.ReadAllText(old) == before, folder + ": the earlier plugin's file stays as it was");
            return CanopyGlass.Hide.Value;
        };
        const string hidden = "[Glass]\n\nHide Repaired Glass = true\n";
        That(start("changed", hidden), "a changed setting of the earlier plugin carries over");
        CanopyGlass.Hide.Value = false;
        That(!start("changed", hidden), "but only at the first start");
        That(!start("unchanged", "[Glass]\n\nHide Repaired Glass = false\n"), "an unchanged one changes nothing");
        That(!start("new", null), "without the earlier plugin the glass is shown");
    }

    private static Aircraft InCockpit(params Renderer[] cockpit)
    {
        Aircraft aircraft = New<Aircraft>();
        AccessTools.Field(typeof(Aircraft), "cockpitRenderers").SetValue(aircraft, cockpit);
        AccessTools.Field(typeof(Aircraft), "exteriorRenderers").SetValue(aircraft, new Renderer[0]);
        return aircraft;
    }

    private static T New<T>() => (T)FormatterServices.GetUninitializedObject(typeof(T));

    /// <summary>The Fenrir's built-in gun, and any other weapon, as the game mounts them.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void GunPod()
    {
        new Harmony("check").PatchAll(typeof(HiddenGunPod));
        That(Harmony.GetPatchInfo(AccessTools.Method(typeof(Hardpoint), "SpawnMount")).Prefixes.Count == 1, "the gun pod is emptied before the game copies it");
        GameObject pod = Fakes.Pod(out MeshFilter body, out SkinnedMeshRenderer barrels), other = Fakes.Pod(out MeshFilter otherBody, out _);
        Mount("gun_30mm_rotary_pod", other);
        Mount(null, null);
        That(Fakes.Shapes.Count == 0, "the Brawler's pod keeps its shapes, and an empty mounting point is no trouble");
        Mount(HiddenGunPod.Gun, pod);
        That(Fakes.Shapes.Count == 2 && Fakes.Shapes[body] != null && Fakes.Shapes[body] == Fakes.Shapes[barrels], "every shape of the Fenrir's becomes the empty one");
        Fakes.Shapes.Clear();
        Mount(HiddenGunPod.Gun, pod);
        That(Fakes.Shapes.Count == 0, "once is enough");
    }

    private static void Mount(string key, GameObject prefab)
    {
        WeaponMount weapon = null;
        if (key != null)
        {
            weapon = New<WeaponMount>();
            weapon.jsonKey = key;
            weapon.prefab = prefab;
        }
        AccessTools.Method(typeof(HiddenGunPod), "Prefix").Invoke(null, new object[] { new NuclearOption.SavedMission.Loadout.Mount(weapon) });
    }

    /// <summary>A hit on a ship's part that shows its damage on a model the mod doesn't have.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void MissingPaint()
    {
        FieldInfo paint = AccessTools.Field(typeof(UnitPart), "damageMaterial");
        Func<Renderer[], ShipPart> Part = renderers =>
        {
            ShipPart part = New<ShipPart>();
            paint.SetValue(part, new DamageMaterial { renderers = renderers.ToList(), indices = new byte[1] });
            AccessTools.Field(typeof(UnitPart), "damageEffects").SetValue(part, new List<DamageEffect>());
            AccessTools.Field(typeof(ShipPart), "damageControlActive").SetValue(part, true);
            part.hitPoints = 100;
            return part;
        };
        Func<ShipPart, bool> Fails = part => { try { part.ApplyDamage(0, 1, 0, 0); return false; } catch (NullReferenceException) { return true; } };
        ShipPart turret = Part(new Renderer[] { null, null });
        That(Fails(turret), "the game fails at a hit on a turret whose models are missing");
        That(PrefabRepairs.ForgetMissingPaint(turret) && !Fails(turret), "now it doesn't");
        Renderer hull = Fakes.Pane();
        ShipPart whole = Part(new[] { hull });
        That(!PrefabRepairs.ForgetMissingPaint(whole) && ((DamageMaterial)paint.GetValue(whole)).renderers.Single() == hull, "a part with its models keeps them");
    }

    /// <summary>Keeps the values that Unity would hold natively.</summary>
    private static class Fakes
    {
        internal sealed class Values
        {
            internal Shader Shader;
            internal Color Colour;
            internal readonly Dictionary<string, float> Numbers = new Dictionary<string, float>();
            internal readonly Dictionary<string, Texture> Pictures = new Dictionary<string, Texture>();
        }

        private static readonly Dictionary<object, Values> Materials = new Dictionary<object, Values>(new ByReference());
        private static readonly Dictionary<object, string> Names = new Dictionary<object, string>(new ByReference());
        private static readonly Dictionary<object, Renderer[]> Models = new Dictionary<object, Renderer[]>(new ByReference());
        private static readonly Dictionary<object, Material[]> Panes = new Dictionary<object, Material[]>(new ByReference());

        internal static readonly HashSet<object> Shown = new HashSet<object>(new ByReference());

        internal static Encyclopedia Encyclopedia;

        internal static readonly Dictionary<object, PhysicsMaterial> Surface = new Dictionary<object, PhysicsMaterial>(new ByReference());

        internal static void InstallSurfaces()
        {
            new Harmony("fakes").Patch(AccessTools.PropertyGetter(typeof(Collider), "sharedMaterial"), new HarmonyMethod(typeof(Fakes), nameof(SurfaceOf)));
        }

        private static bool SurfaceOf(Collider __instance, ref PhysicsMaterial __result) { Surface.TryGetValue(__instance, out __result); return false; }

        /// <summary>The warning's looks need Unity, its subscriptions don't.</summary>
        internal static void InstallWarning()
        {
            var harmony = new Harmony("fakes");
            foreach (string looks in new[] { "WarningOff", "RefreshSettings" })
                harmony.Patch(AccessTools.DeclaredMethod(typeof(PhysicalTerrainWarning), looks), new HarmonyMethod(typeof(Fakes), nameof(Nothing)));
            harmony.Patch(AccessTools.PropertyGetter(typeof(Component), "gameObject"), new HarmonyMethod(typeof(Fakes), nameof(AnyObject)));
            harmony.Patch(AccessTools.Method(typeof(GameObject), "SetActive"), new HarmonyMethod(typeof(Fakes), nameof(SetActive)));
        }

        internal static int SwitchedOff;

        private static bool Nothing() => false;
        private static bool AnyObject(Component __instance, ref GameObject __result)
        {
            if (!Objects.TryGetValue(__instance, out __result)) Objects[__instance] = __result = New<GameObject>();
            return false;
        }

        private static readonly Dictionary<object, GameObject> Objects = new Dictionary<object, GameObject>(new ByReference());
        private static readonly Dictionary<object, int> Layers = new Dictionary<object, int>(new ByReference());
        private static bool GetLayer(GameObject __instance, ref int __result) { Layers.TryGetValue(__instance, out __result); return false; }
        private static bool SetLayer(GameObject __instance, int value) { Layers[__instance] = value; return false; }
        private static bool SetActive(bool value) { if (!value) SwitchedOff++; return false; }

        internal static Values Of(Material material) => Materials[material];

        internal static Material Glass(string shader, Color colour, float number, string picture)
        {
            var values = new Values { Shader = New<Shader>(), Colour = colour };
            Names[values.Shader] = shader;
            foreach (string name in GlassRepair.Numbers) values.Numbers[name] = number;
            foreach (string name in GlassRepair.SharedPictures) values.Pictures[name] = picture == null ? null : New<Texture2D>();
            Material material = New<Material>();
            Materials[material] = values;
            return material;
        }

        internal static GameObject Model(string name, params Material[] materials)
        {
            GameObject model = New<GameObject>();
            Names[model] = name;
            Models[model] = new[] { Pane(materials) };
            return model;
        }

        internal static Renderer Pane(params Material[] materials)
        {
            Renderer pane = New<MeshRenderer>();
            Panes[pane] = materials;
            return pane;
        }

        internal static void Install()
        {
            typeof(GameObject).GetField("Fake").SetValue(null, (Func<object, Type, object>)((model, wanted) =>
                Pods.TryGetValue(model, out Array[] shapes) ? shapes.FirstOrDefault(s => s.GetType() == wanted) :
                wanted == typeof(Renderer[]) ? Models.TryGetValue(model, out Renderer[] renderers) ? renderers : new Renderer[0] : null));
            var harmony = new Harmony("fakes");
            Action<MethodInfo, string> Fake = (method, with) => harmony.Patch(method, new HarmonyMethod(typeof(Fakes), with));
            Type m = typeof(Material);
            Fake(AccessTools.PropertyGetter(typeof(Encyclopedia), "i"), nameof(TheEncyclopedia));
            Fake(AccessTools.PropertyGetter(typeof(Renderer), "sharedMaterials"), nameof(SharedMaterials));
            Fake(AccessTools.PropertySetter(typeof(Renderer), "enabled"), nameof(Enable));
            Fake(AccessTools.PropertyGetter(typeof(GameObject), "layer"), nameof(GetLayer));
            Fake(AccessTools.PropertySetter(typeof(GameObject), "layer"), nameof(SetLayer));
            foreach (Type shape in new[] { typeof(MeshFilter), typeof(SkinnedMeshRenderer) })
                Fake(AccessTools.PropertySetter(shape, "sharedMesh"), nameof(SetShape));
            Fake(AccessTools.PropertyGetter(typeof(UnityEngine.Object), "name"), nameof(Name));
            Fake(AccessTools.PropertyGetter(m, "shader"), nameof(ShaderOf));
            Fake(AccessTools.Method(m, "GetColor", new[] { typeof(string) }), nameof(GetColor));
            Fake(AccessTools.Method(m, "SetColor", new[] { typeof(string), typeof(Color) }), nameof(SetColor));
            Fake(AccessTools.Method(m, "GetFloat", new[] { typeof(string) }), nameof(GetFloat));
            Fake(AccessTools.Method(m, "SetFloat", new[] { typeof(string), typeof(float) }), nameof(SetFloat));
            Fake(AccessTools.Method(m, "GetTexture", new[] { typeof(string) }), nameof(GetTexture));
            Fake(AccessTools.Method(m, "SetTexture", new[] { typeof(string), typeof(Texture) }), nameof(SetTexture));
        }

        private static bool TheEncyclopedia(ref Encyclopedia __result) { __result = Encyclopedia; return false; }
        private static bool SharedMaterials(Renderer __instance, ref Material[] __result) { __result = Panes[__instance]; return false; }
        private static bool Enable(Renderer __instance, bool value) { if (value) Shown.Add(__instance); else Shown.Remove(__instance); return false; }
        internal static readonly Dictionary<object, Mesh> Shapes = new Dictionary<object, Mesh>(new ByReference());
        private static readonly Dictionary<object, Array[]> Pods = new Dictionary<object, Array[]>(new ByReference());
        private static bool SetShape(object __instance, Mesh value) { Shapes[__instance] = value; return false; }

        internal static GameObject Pod(out MeshFilter body, out SkinnedMeshRenderer barrels)
        {
            GameObject pod = New<GameObject>();
            Pods[pod] = new Array[] { new[] { body = New<MeshFilter>() }, new[] { barrels = New<SkinnedMeshRenderer>() } };
            return pod;
        }

        private static bool Name(object __instance, ref string __result) { Names.TryGetValue(__instance, out __result); return false; }
        private static bool ShaderOf(Material __instance, ref Shader __result) { __result = Of(__instance).Shader; return false; }
        private static bool GetColor(Material __instance, ref Color __result) { __result = Of(__instance).Colour; return false; }
        private static bool SetColor(Material __instance, Color value) { Of(__instance).Colour = value; return false; }
        private static bool GetFloat(Material __instance, string name, ref float __result) { __result = Of(__instance).Numbers[name]; return false; }
        private static bool SetFloat(Material __instance, string name, float value) { Of(__instance).Numbers[name] = value; return false; }
        private static bool GetTexture(Material __instance, string name, ref Texture __result) { __result = Of(__instance).Pictures[name]; return false; }
        private static bool SetTexture(Material __instance, string name, Texture value) { Of(__instance).Pictures[name] = value; return false; }

        private sealed class ByReference : IEqualityComparer<object>
        {
            bool IEqualityComparer<object>.Equals(object a, object b) => ReferenceEquals(a, b);
            int IEqualityComparer<object>.GetHashCode(object o) => RuntimeHelpers.GetHashCode(o);
        }
    }
}
