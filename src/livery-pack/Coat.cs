using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Cysharp.Threading.Tasks;
using HarmonyLib;
using NuclearOption.AddressableScripts.ModFoldersImpl;
using UnityEngine;

namespace LiveryPack;

/// <summary>
/// Paints one aircraft whose mod does its own painting and ignores livery files. Works on copies of the mod's materials and
/// gives the originals back when the player picks one of the mod's own liveries.
/// </summary>
internal sealed class Coat : MonoBehaviour
{
    private const string Mark = "Livery Pack ";

    /// <summary>Seconds between two looks at the aircraft.</summary>
    private const float Interval = 0.1f;

    /// <summary>
    /// Counted in looks and not in seconds, because an aircraft often arrives while the game stands still for a moment.
    /// Some mods react to a new livery a little later and would paint over ours, or build the aircraft in steps (Watch). The KR-44
    /// has nothing of its own yet when the game puts the livery on (Patience).
    /// </summary>
    private const int Watch = 20, Patience = 600;

    /// <summary>Aircraft whose livery is on its way.</summary>
    private static readonly HashSet<Aircraft> loading = new HashSet<Aircraft>();

    private readonly List<(Renderer Surface, int Slot, Material Before, Material Ours)> worn = new List<(Renderer, int, Material, Material)>();
    private readonly List<UnityEngine.Object> made = new List<UnityEngine.Object>();
    /// <summary>Our copy of each of the mod's materials, or null for those that aren't paint.</summary>
    private readonly Dictionary<Material, Material> copies = new Dictionary<Material, Material>();
    private Aircraft aircraft;
    private Coating coating;
    private LiveryData livery;
    private string wanted;
    private float next;
    private int looks;
    /// <summary>False while the aircraft wears one of its mod's own liveries.</summary>
    private bool on;

    internal static void Wear(Aircraft aircraft, LiveryData livery)
    {
        string name = Own(aircraft.NetworkLiveryKey);
        Coat coat = aircraft.GetComponent<Coat>();
        if (name == null)
        {
            if (coat != null) coat.TakeOff();
            return;
        }
        Coating coating = coat != null ? coat.coating : Coating.For(aircraft.definition.jsonKey);
        if (coating == null || livery == null || livery.Texture == null) return;
        if (coat == null)
        {
            coat = aircraft.gameObject.AddComponent<Coat>();
            coat.aircraft = aircraft;
            coat.coating = coating;
        }
        coat.TakeOff();
        coat.livery = livery;
        coat.wanted = name;
        coat.Begin();
    }

    /// <summary>A mod's own livery doesn't always pass through the game's loader, and the game doesn't load the same one twice.</summary>
    internal static void Chosen(Aircraft aircraft)
    {
        Coat coat = aircraft.GetComponent<Coat>();
        string name = Own(aircraft.NetworkLiveryKey);
        if (coat == null || (name != null && name != coat.wanted))
        {
            Coating kind = name == null || GameManager.IsHeadless || aircraft.definition == null ? null : Coating.For(aircraft.definition.jsonKey);
            if (kind != null && kind.SkipsLoader) Load(aircraft).Forget();
            return;
        }
        if (name == null) coat.TakeOff();
        else if (name == coat.wanted && !coat.on && coat.livery != null) coat.Begin();
    }

    /// <summary>The game makes everything on the pylons anew when the loadout changes, such as the E-9's radome, and that needs paint too.</summary>
    internal static void Refitted(Aircraft aircraft)
    {
        Coat coat = aircraft != null ? aircraft.GetComponent<Coat>() : null;
        if (coat != null && coat.worn.Count > 0) coat.PutOn();
    }

    /// <summary>Loads the livery for a mod that keeps the game from doing so. One at a time, since a new one lets go of the last.</summary>
    private static async UniTaskVoid Load(Aircraft aircraft)
    {
        if (!loading.Add(aircraft)) return;
        try
        {
            LiveryKey key;
            LiveryData livery;
            do
            {
                key = aircraft.NetworkLiveryKey;
                livery = await aircraft.GetLiveryBehaviour().GetLiveryData(key);
            }
            while (aircraft != null && !aircraft.NetworkLiveryKey.Equals(key) && Own(aircraft.NetworkLiveryKey) != null);
            if (aircraft != null) Wear(aircraft, livery);
        }
        catch (Exception problem) { Plugin.Log.LogWarning("A livery could not be loaded: " + problem); }
        finally { loading.Remove(aircraft); }
    }

    /// <summary>The folder name if the livery is one of this pack's own. Others were never made for these aircraft.</summary>
    private static string Own(LiveryKey key) =>
        key.Type == LiveryKey.KeyType.AppData && key.AppDataName != null && key.AppDataName.StartsWith("MY_", StringComparison.Ordinal) ? key.AppDataName : null;

    private void Begin()
    {
        on = true;
        looks = Patience;
        PutOn();
    }

    /// <summary>Paints every surface that doesn't wear the livery yet.</summary>
    private void PutOn()
    {
        worn.RemoveAll(w => w.Surface == null);
        coating.Look(aircraft);
        int before = worn.Count;
        var done = new HashSet<(Renderer, int)>(worn.Select(w => (w.Surface, w.Slot)));
        foreach (Renderer surface in Surfaces())
        {
            Material[] slots = surface.sharedMaterials;
            for (int slot = 0; slot < (coating.EverySlot ? slots.Length : Math.Min(slots.Length, 1)); slot++)
            {
                Material theirs = slots[slot];
                if (theirs == null || done.Contains((surface, slot))) continue;
                Material ours = Ours(theirs);
                if (ours == null) continue;
                Put(surface, slot, ours);
                worn.Add((surface, slot, theirs, ours));
            }
        }
        coating.Refresh(Painted(), livery);
        coating.Mark(Painted(), wanted, made);
        if (worn.Count == before) return;
        looks = Watch;
        Plugin.Log.LogInfo($"{wanted} on {Painted().Count()} surfaces of the {aircraft.definition.unitName}.");
    }

    /// <summary>Of the aircraft and of its parts, which the game takes out of it when they are close to the camera.</summary>
    private IEnumerable<Renderer> Surfaces() => GetComponentsInChildren<Renderer>(true)
        .Concat(aircraft.partLookup.Where(part => part != null).SelectMany(part => part.GetComponentsInChildren<Renderer>(true))).Distinct();

    private Material Ours(Material theirs)
    {
        if (copies.TryGetValue(theirs, out Material ours)) return ours;
        ours = coating.Paint(theirs, livery, made);
        if (ours != null)
        {
            ours.name = Mark + theirs.name;
            made.Add(ours);
        }
        copies.Add(theirs, ours);
        return ours;
    }

    /// <summary>Puts ours back where the mod painted since. What it painted is what it expects to find when ours comes off.</summary>
    private void Repaint()
    {
        coating.Look(aircraft);
        for (int i = 0; i < worn.Count; i++)
        {
            (Renderer surface, int slot, _, _) = worn[i];
            Material theirs = In(surface, slot);
            if (theirs == null || IsOurs(theirs)) continue;
            Material ours = Ours(theirs);
            if (ours == null) continue;
            Put(surface, slot, ours);
            worn[i] = (surface, slot, theirs, ours);
        }
    }

    private void TakeOff()
    {
        on = false;
        foreach ((Renderer surface, int slot, Material before, Material _) in worn)
        {
            if (!IsOurs(In(surface, slot))) continue;
            Put(surface, slot, before);
            coating.Clean(surface);
        }
        if (worn.Count > 0) coating.Restore(aircraft);
        worn.Clear();
        copies.Clear();
        LetGo();
        // Unity only destroys at the end of the frame. Until then the old pictures still look alive, and the next livery, which
        // often follows at once, would take them for its own and end up on memory that is gone.
        coating = Coating.For(aircraft.definition.jsonKey);
    }

    private IEnumerable<Renderer> Painted() => worn.Select(w => w.Surface).Distinct();

    /// <returns>Null if the surface is gone, or has lost that slot to a rebuild.</returns>
    private static Material In(Renderer surface, int slot) => surface == null ? null : surface.sharedMaterials.ElementAtOrDefault(slot);

    private static void Put(Renderer surface, int slot, Material material)
    {
        Material[] slots = surface.sharedMaterials;
        slots[slot] = material;
        surface.sharedMaterials = slots;
    }

    /// <summary>A damaged part gets its own copy of the material from the game, which keeps the name.</summary>
    private static bool IsOurs(Material material) => material != null && material.name.StartsWith(Mark, StringComparison.Ordinal);

    private void LateUpdate()
    {
        if (!on || Time.unscaledTime < next) return;
        next = Time.unscaledTime + Interval;
        // The KR-44 builds itself anew when its cockpit goes.
        if (looks == 0 && worn.Exists(w => w.Surface == null)) looks = Watch;
        if (looks > 0)
        {
            looks--;
            Repaint();
            PutOn();
            if (looks == 0 && worn.Count == 0) Plugin.Log.LogWarning($"{wanted} found nothing to paint on the {aircraft.definition.unitName}.");
        }
        else coating.Refresh(Painted(), livery);
    }

    private void OnDestroy() => LetGo();

    private void LetGo()
    {
        foreach (UnityEngine.Object thing in made)
            if (!Tiles.LetGo(thing)) Destroy(thing);
        made.Clear();
    }
}

/// <summary>Where one mod keeps its paint.</summary>
internal abstract class Coating
{
    private static readonly Dictionary<string, Func<Coating>> Known = new Dictionary<string, Func<Coating>>
    {
        ["F35A_Vector2080"] = () => new F35(), ["MY_F35B"] = () => new F35(), ["PALA_KR44_Revenant"] = () => new Kr44(), ["HeavyLiftTandem1"] = () => new Goliath(),
        ["F15E_StrikeEagle"] = () => new Eagle(), ["F15C_Eagle"] = () => new Eagle(),
        ["E9_Blackout"] = () => new Poeing(), ["P5_Mako"] = () => new Poeing(), ["YAL1"] = () => new Poeing(),
        ["Su35S"] = () => new Sheet("M_Su35S_Body"),
        ["UT_Angler"] = () => new Sheet("UT_LiveryAtlas_UT_Angler"), ["UT_Skua"] = () => new Sheet("UT_LiveryAtlas_UT_Skua"),
        ["JP_KR67_X2"] = () => new Ifrit(), ["F35C_LightningII"] = () => new F35C(), ["AC7_YF23_BlackWidowII"] = () => new Listed("Livery", "painted"),
        ["XFA33B_Fenrir"] = () => new Listed("FenrirPaint", "surfaces"), ["CFA44_Nosferatu"] = () => new Listed("CfaLiveries"),
        ["JAS39E_Gripen"] = () => new Listed("JAS39ELiveries"), ["Mirage4000"] = () => new Listed("Mirage4000Liveries"), ["Su47_Berkut"] = () => new Listed("Su47Liveries"),
        ["F15EX_MTD"] = () => new Listed("F15Liveries"), ["F16XL"] = () => new Listed("F16XLLiveries"), ["RafaleM_AC8"] = () => new Listed("RafaleMLiveries"),
        ["Su33_FlankerD"] = () => new Listed("Su33Liveries"), ["Su57_Felon"] = () => new Listed("Su57Liveries"), ["MY_Su57M"] = () => new Listed("Su57Liveries"),
        ["MiG31B"] = () => new Listed("MiG31BLiveries"),
        ["EA36_AC8"] = () => new Listed("EA36Liveries"), ["ASFX_ShindenII"] = () => new Listed("ASFXLiveries"), ["X02S_StrikeWyvern"] = () => new Listed("X02SLiveries"),
        ["ADA01B_Adler"] = () => new Listed("ADA01BLiveries"), ["ADF01_FALKEN"] = () => new Listed("ADF01Liveries"), ["XFA27_Scarface"] = () => new Listed("XFA27Liveries"),
        ["B1B_Lancer"] = () => new Listed("B1BLiveries"), ["MY_B1R"] = () => new Listed("B1BLiveries"), ["C31F_Transport"] = () => new Transport(), ["ka50_blackshark"] = () => new BlackShark(),
        ["ADFX02_Morgan"] = () => new Listed("ADFX02Liveries"), ["ADF11F_Raven"] = () => new Listed("ADF11FLiveries"),
        ["MQ53Mantis"] = () => new Mantis(), ["MY_MQ53N"] = () => new Mantis(), ["MY_RQ53"] = () => new Mantis(), ["MY_MQ53L"] = () => new Mantis(),
    };

    /// <summary>The name that livery files use for an aircraft. The F-35A has the FS-12's, whose liveries don't fit, and the VL-85 none. Undertow's two may have that of the aircraft they were made from.</summary>
    private static readonly Dictionary<string, string> Tags = new Dictionary<string, string>
    {
        ["F35A_Vector2080"] = "F-35A", ["HeavyLiftTandem1"] = "VL-85 Goliath", ["F15E_StrikeEagle"] = "F-15 Eagle", ["F15C_Eagle"] = "F-15 Eagle",
        ["PALA_KR44_Revenant"] = "KR-44 Revenant", ["UT_Angler"] = "SH-52 Angler", ["UT_Skua"] = "MR-7 Skua",
    };

    internal static Coating For(string key) => key != null && Known.TryGetValue(key, out Func<Coating> make) ? make() : null;

    internal static void Tag(AircraftDefinition aircraft)
    {
        if (aircraft != null && aircraft.jsonKey != null && Tags.TryGetValue(aircraft.jsonKey, out string tag)) aircraft.WorkshopTag = tag;
    }

    /// <summary>Before each look for surfaces without the livery, for a mod that tells which ones are skin.</summary>
    internal virtual void Look(Aircraft aircraft) { }

    /// <returns>A painted copy, or null if this material isn't paint. Anything else it makes goes into <paramref name="made"/>.</returns>
    internal abstract Material Paint(Material before, LiveryData livery, List<UnityEngine.Object> made);

    /// <summary>For a mod whose surfaces are of several materials, with the skin in any of them. Elsewhere it is always the first.</summary>
    internal virtual bool EverySlot => false;

    /// <summary>For a mod that doesn't let the game load liveries for its aircraft.</summary>
    internal virtual bool SkipsLoader => false;

    /// <summary>For a mod that sets the picture on each surface again when it changes.</summary>
    internal virtual void Refresh(IEnumerable<Renderer> surfaces, LiveryData livery) { }

    /// <summary>For a mod that puts one side's badge on top of every paint.</summary>
    internal virtual void Mark(IEnumerable<Renderer> surfaces, string folder, List<UnityEngine.Object> made) { }

    internal virtual void Clean(Renderer surface) { }

    /// <summary>Once the mod's materials are back on, for a mod that couldn't put its own livery on while they were gone.</summary>
    internal virtual void Restore(Aircraft aircraft) { }

    protected static void SetPicture(Material material, Texture picture) => material.SetTexture(material.HasProperty("_BaseMap") ? "_BaseMap" : "_MainTex", picture);

    /// <summary>In the game's aircraft shader the paint is in two places. A mod that didn't find that shader uses a plain one.</summary>
    protected static void SetSkin(Material material, Texture picture)
    {
        if (!material.HasProperty("_Basecolor"))
        {
            SetPicture(material, picture);
            return;
        }
        material.SetTexture("_Basecolor", picture);
        material.SetTexture("_Livery", picture);
    }

    /// <summary>A skin of one material that has no place for the game's liveries, so that the game's own way does nothing.</summary>
    private sealed class Sheet : Coating
    {
        private readonly string skin;

        internal Sheet(string skin) => this.skin = skin;

        internal override bool EverySlot => true;

        internal override Material Paint(Material before, LiveryData livery, List<UnityEngine.Object> made)
        {
            if (!before.name.StartsWith(skin, StringComparison.Ordinal)) return null;
            var ours = new Material(before);
            SetPicture(ours, livery.Texture);
            return ours;
        }
    }

    /// <summary>All skin is on the first of three pictures. The rails and their supports keep the mod's paint.</summary>
    private sealed class F35 : Coating
    {
        private static readonly Type Mod = AppDomain.CurrentDomain.GetAssemblies().Select(assembly => assembly.GetType("Vector2080.AggressorLivery", false)).FirstOrDefault(type => type != null);
        private static readonly FieldInfo Standard = Mod == null ? null : AccessTools.Field(Mod, "Originals"), Others = Mod == null ? null : AccessTools.Field(Mod, "made");

        internal override Material Paint(Material before, LiveryData livery, List<UnityEngine.Object> made)
        {
            if (!before.HasProperty("_BaseMap")) return null;
            Texture picture = before.GetTexture("_BaseMap");
            if (picture == null || !Skins().Contains(picture)) return null;
            var ours = new Material(before);
            SetPicture(ours, livery.Texture);
            return ours;
        }

        /// <summary>The standard skin and those of the mod's other liveries, which it loads when one is first worn.</summary>
        private static IEnumerable<Texture> Skins()
        {
            var sets = new List<Material[]> { Standard?.GetValue(null) as Material[] };
            if (Others?.GetValue(null) is Dictionary<string, Material[]> loaded) sets.AddRange(loaded.Values);
            return sets.Where(set => set != null && set.Length > 0 && set[0] != null).Select(set => set[0].mainTexture);
        }
    }

    /// <summary>The modpack's own F-15 uses the game's aircraft shader, or a plain one if that wasn't found.</summary>
    private sealed class Eagle : Coating
    {
        internal override Material Paint(Material before, LiveryData livery, List<UnityEngine.Object> made)
        {
            if (!before.name.StartsWith("F-15 ", StringComparison.Ordinal) || before.name.StartsWith("F-15 cockpit", StringComparison.Ordinal)) return null;
            var ours = new Material(before);
            SetPicture(ours, livery.Texture);
            return ours;
        }
    }

    /// <summary>
    /// Six pictures, 1001 to 1005 and 1007. The livery file holds them in two columns and three rows, from the top left, and the
    /// graphics card cuts them out. Small parts have one plain colour each: the livery's first for grey ones, its second for blue ones.
    /// </summary>
    private sealed class Kr44 : Coating
    {
        private static readonly Tiles Sheet = new Tiles(2, 3, 2048);
        private const string Prefix = "144 ";
        private static readonly string[] Tiles = { "1001", "1002", "1003", "1004", "1005", "1007" };
        private static readonly string[] Grey = { "Fillet enamel", "R8 pylon satin", "Breakwater", "Pearl grey" }, Blue = { "Duct • enamel", "Ice blue" };

        internal override Material Paint(Material before, LiveryData livery, List<UnityEngine.Object> made)
        {
            int start = before.name.LastIndexOf(Prefix, StringComparison.Ordinal);
            if (start < 0) return null;
            string name = before.name.Substring(start + Prefix.Length);
            int tile = Array.FindIndex(Tiles, t => name.StartsWith(t, StringComparison.Ordinal));
            int colour = Grey.Any(g => name.StartsWith(g, StringComparison.Ordinal)) ? 0 : Blue.Any(b => name.StartsWith(b, StringComparison.Ordinal)) ? 1 : -1;
            if (tile < 0 && (colour < 0 || livery.Colors == null || livery.Colors.Length <= colour)) return null;
            var ours = new Material(before);
            if (tile < 0) ours.SetColor(ours.HasProperty("_BaseColor") ? "_BaseColor" : "_Color", livery.Colors[colour].Color);
            else SetPicture(ours, Sheet.Cut(livery.Texture, tile, made));
            return ours;
        }
    }

    /// <summary>A mod that keeps a list of the surfaces it paints itself, on a component of the aircraft.</summary>
    private class Listed : Coating
    {
        /// <summary>Tanks and pods with a picture of their own, which the F-15EX paints along.</summary>
        private static readonly string[] Attached = { " CFT", " Pods" };
        private readonly string component, field;
        /// <summary>Relief and gloss. This pack's Looks exchanges them a moment after the mod has made its material, when ours is already a copy.</summary>
        private static readonly string[] Later = { "_Normal", "_BumpMap", "_Metallic", "_MetallicGlossMap" };
        private readonly HashSet<Material> skin = new HashSet<Material>();
        private readonly List<(Material Theirs, Material Ours)> pairs = new List<(Material, Material)>();
        private bool missed;

        internal Listed(string component, string field = "paintedSurfaces")
        {
            this.component = component;
            this.field = field;
        }

        internal override void Look(Aircraft aircraft)
        {
            skin.Clear();
            MonoBehaviour painter = aircraft.GetComponents<MonoBehaviour>().FirstOrDefault(part => part != null && part.GetType().Name == component);
            if (painter == null) return;
            if (AccessTools.Field(painter.GetType(), field)?.GetValue(painter) is Renderer[] surfaces) Take(painter, surfaces);
            else if (!missed) Plugin.Log.LogWarning($"{component} no longer lists its surfaces in {field}, so this pack's liveries don't show on the {aircraft.definition.unitName}.");
            missed = true;
        }

        protected virtual void Take(MonoBehaviour painter, Renderer[] surfaces)
        {
            foreach (Renderer surface in surfaces)
                if (surface != null && surface.sharedMaterial != null) skin.Add(surface.sharedMaterial);
        }

        internal override Material Paint(Material before, LiveryData livery, List<UnityEngine.Object> made)
        {
            if (!skin.Contains(before) || Attached.Any(name => before.name.Contains(name))) return null;
            var ours = new Material(before);
            SetSkin(ours, livery.Texture);
            pairs.Add((before, ours));
            return ours;
        }

        internal override void Refresh(IEnumerable<Renderer> surfaces, LiveryData livery)
        {
            foreach ((Material theirs, Material ours) in pairs)
            {
                if (theirs == null || ours == null) continue;
                foreach (string name in Later)
                    if (theirs.HasTexture(name) && theirs.GetTexture(name) != ours.GetTexture(name)) ours.SetTexture(name, theirs.GetTexture(name));
            }
        }
    }

    /// <summary>Five pictures, 1001 to 1005, in three columns and two rows from the top left.</summary>
    private sealed class F35C : Listed
    {
        private static readonly Tiles Sheet = new Tiles(3, 2, 1024);
        private readonly Dictionary<Material, int> tiles = new Dictionary<Material, int>();

        internal F35C() : base("F35CLiveries") { }

        protected override void Take(MonoBehaviour painter, Renderer[] surfaces)
        {
            tiles.Clear();
            var places = (int[])AccessTools.Field(painter.GetType(), "paintedTileIndices").GetValue(painter);
            for (int i = 0; i < surfaces.Length; i++)
                if (surfaces[i] != null && surfaces[i].sharedMaterial != null) tiles[surfaces[i].sharedMaterial] = places[i];
        }

        internal override Material Paint(Material before, LiveryData livery, List<UnityEngine.Object> made)
        {
            if (!tiles.TryGetValue(before, out int tile)) return null;
            var ours = new Material(before);
            SetSkin(ours, Sheet.Cut(livery.Texture, tile, made));
            return ours;
        }
    }

    /// <summary>
    /// The KR-67-X2's hull wears the KR-67's layout and its wings one of their own: the left and the right half of our sheets. The
    /// mod sets the wings' picture on each surface.
    /// </summary>
    private sealed class Ifrit : Coating
    {
        private const string Hull = "Multirole1_skin", Wing = "KR-67-X2 | skin";
        private static readonly Tiles Sheet = new Tiles(2, 1, 2048);
        private static readonly int Picture = Shader.PropertyToID("_Livery");
        private readonly MaterialPropertyBlock block = new MaterialPropertyBlock();
        private Texture wing;

        internal override Material Paint(Material before, LiveryData livery, List<UnityEngine.Object> made)
        {
            bool isWing = before.name.StartsWith(Wing, StringComparison.Ordinal);
            if (!isWing && !before.name.StartsWith(Hull, StringComparison.Ordinal)) return null;
            var ours = new Material(before);
            Texture half = Sheet.Cut(livery.Texture, isWing ? 1 : 0, made, isWing ? 1 : 0);
            if (isWing) wing = half;
            SetSkin(ours, half);
            return ours;
        }

        internal override void Refresh(IEnumerable<Renderer> surfaces, LiveryData livery)
        {
            foreach (Renderer surface in surfaces)
            {
                if (wing == null || surface == null || !surface.HasPropertyBlock() || surface.sharedMaterial == null || !surface.sharedMaterial.name.Contains(Wing)) continue;
                surface.GetPropertyBlock(block, 0);
                Texture now = block.GetTexture(Picture);
                if (now == null || now == wing) continue;
                block.SetTexture(Picture, wing);
                surface.SetPropertyBlock(block, 0);
            }
        }
    }

    /// <summary>The C-31F's body and wings: the left and the right half of our sheets. Its mod paints them by their place on the aircraft.</summary>
    private sealed class Transport : Coating
    {
        private static readonly string[] Skins = { "C31F_Body_skin", "C31F_Wing_skin" };
        private static readonly Tiles Sheet = new Tiles(2, 1, 2048);

        internal override bool SkipsLoader => true;
        internal override bool EverySlot => true;

        internal override Material Paint(Material before, LiveryData livery, List<UnityEngine.Object> made)
        {
            int tile = Array.FindIndex(Skins, name => before.name.StartsWith(name, StringComparison.Ordinal));
            if (tile < 0) return null;
            var ours = new Material(before);
            SetPicture(ours, Sheet.Cut(livery.Texture, tile, made));
            return ours;
        }
    }

    /// <summary>
    /// The MQ-53 Mantis and its versions: hull, intake, tail and all other pieces, four squares in our sheets, row by row from the
    /// top left. Our Mantis plugin gives each its own material, numbered like the squares (src/mantis/look/Paint.cs). Only the hull
    /// needs the full size. The damage of a part is set on its surface and not in the material, so it stays.
    /// </summary>
    private sealed class Mantis : Coating
    {
        private const string Skin = "MQ53 Paint ";
        private static readonly Tiles Sheet = new Tiles(2, 2, 2048);

        internal override bool EverySlot => true;

        internal override Material Paint(Material before, LiveryData livery, List<UnityEngine.Object> made)
        {
            if (!before.name.StartsWith(Skin, StringComparison.Ordinal)) return null;
            int square = before.name[Skin.Length] - '0';
            RenderTexture picture = Sheet.Cut(livery.Texture, square, made, square == 0 ? 0 : 1);
            picture.wrapMode = TextureWrapMode.Repeat; // the intake's goes on at the other edge
            var ours = new Material(before);
            foreach (string slot in new[] { "_Basecolor", "_BasecolorDmg", "_Livery" })
                if (ours.HasProperty(slot)) ours.SetTexture(slot, picture);
            return ours;
        }
    }

    /// <summary>
    /// The Ka-50's nose, middle, tail and wings: four squares in our sheets, row by row from the top left. None of them has a relief or
    /// repeats its picture, so each material looks at its square of the whole sheet, and nothing has to be cut. The mod's pictures are
    /// upside down. It sets them on each surface, and finds the surfaces by the names of their materials.
    /// </summary>
    private sealed class BlackShark : Coating
    {
        private static readonly string[] Skins = { "ka_50_nos_d", "ka_50_puzo_d", "ka_50_hvost_d", "ka_50_krilo_d" };
        private static readonly int Picture = Shader.PropertyToID("_BaseMap"), OldPicture = Shader.PropertyToID("_MainTex");
        private static readonly MethodInfo Apply = AppDomain.CurrentDomain.GetAssemblies().Where(assembly => assembly.GetName().Name.StartsWith("Ka50", StringComparison.OrdinalIgnoreCase))
            .SelectMany(AccessTools.GetTypesFromAssembly).Where(type => type.Name == "Schemes").Select(type => AccessTools.Method(type, "Apply", new[] { typeof(Aircraft), typeof(int) })).FirstOrDefault(method => method != null);
        private readonly MaterialPropertyBlock block = new MaterialPropertyBlock();

        internal override bool SkipsLoader => true;

        internal override Material Paint(Material before, LiveryData livery, List<UnityEngine.Object> made)
        {
            int square = Array.FindIndex(Skins, name => before.name.StartsWith(name, StringComparison.OrdinalIgnoreCase));
            if (square < 0) return null;
            var ours = new Material(before);
            foreach (string picture in new[] { "_BaseMap", "_MainTex" })
            {
                if (!ours.HasProperty(picture)) continue;
                ours.SetTexture(picture, livery.Texture);
                ours.SetTextureScale(picture, new Vector2(0.5f, -0.5f));
                ours.SetTextureOffset(picture, new Vector2(square % 2 * 0.5f, 1f - square / 2 * 0.5f));
            }
            return ours;
        }

        internal override void Refresh(IEnumerable<Renderer> surfaces, LiveryData livery)
        {
            foreach (Renderer surface in surfaces)
            {
                if (surface == null || !surface.HasPropertyBlock()) continue;
                surface.GetPropertyBlock(block);
                Texture now = block.GetTexture(Picture);
                if (now == null || now == livery.Texture) continue;
                block.SetTexture(Picture, livery.Texture);
                block.SetTexture(OldPicture, livery.Texture);
                surface.SetPropertyBlock(block);
            }
        }

        internal override void Restore(Aircraft aircraft)
        {
            LiveryKey key = aircraft.NetworkLiveryKey;
            Apply?.Invoke(null, new object[] { aircraft, key.Type == LiveryKey.KeyType.Builtin ? key.Index : 0 });
        }
    }

    /// <summary>
    /// The VL-85 sets a picture and a tint on each panel again whenever its damage changes. The tint is the livery's first colour,
    /// white in ours, darkened by the damage, so only the picture has to be replaced.
    /// </summary>
    private sealed class Goliath : Coating
    {
        private static readonly int Picture = Shader.PropertyToID("_BaseMap"), Tint = Shader.PropertyToID("_BaseColor");
        private readonly MaterialPropertyBlock block = new MaterialPropertyBlock();

        internal override Material Paint(Material before, LiveryData livery, List<UnityEngine.Object> made)
        {
            if (!before.name.StartsWith("Goliath_skin", StringComparison.Ordinal)) return null;
            var ours = new Material(before);
            SetPicture(ours, livery.Texture);
            ours.SetColor(Tint, Color.white);
            return ours;
        }

        internal override void Refresh(IEnumerable<Renderer> surfaces, LiveryData livery)
        {
            foreach (Renderer surface in surfaces)
            {
                if (surface == null || !surface.HasPropertyBlock()) continue;
                surface.GetPropertyBlock(block);
                Texture now = block.GetTexture(Picture);
                if (now == null || now == livery.Texture) continue;
                block.SetTexture(Picture, livery.Texture);
                surface.SetPropertyBlock(block);
            }
        }

        /// <summary>The mod sets it again when the next livery arrives.</summary>
        internal override void Clean(Renderer surface) => surface.SetPropertyBlock(null);
    }

    /// <summary>
    /// The E-9, P-5 and YAL-1. Their liveries are made for the layout and relief of this pack's Looks, so without that plugin
    /// they keep the mod's paint. The mod shows damage with a scorched picture of its own paint, which ours replaces.
    /// </summary>
    private sealed class Poeing : Coating
    {
        private static readonly string[] Paints = { "YAL-1 eagle.jpg", "YAL-1 neptune.jpg", "neptune-naval.jpg", "P-5 neptune gear covers", "YAL-1 paint.png" };
        private static readonly int Picture = Shader.PropertyToID("_BaseMap"), OldPicture = Shader.PropertyToID("_MainTex");
        /// <summary>Surfaces with a badge have three materials: paint, inside, badge.</summary>
        private const int BadgeSlot = 2;
        private const string ModBadge = " BDF insignia";
        private readonly MaterialPropertyBlock block = new MaterialPropertyBlock();
        private Material badge, boscali;

        internal override bool SkipsLoader => true;

        internal override Material Paint(Material before, LiveryData livery, List<UnityEngine.Object> made)
        {
            if (!Paints.Any(name => before.name.StartsWith(name, StringComparison.Ordinal)) || !before.HasProperty("_BumpMap") || before.GetTexture("_BumpMap") == null) return null;
            var ours = new Material(before) { mainTexture = livery.Texture };
            SetPicture(ours, livery.Texture);
            return ours;
        }

        internal override void Refresh(IEnumerable<Renderer> surfaces, LiveryData livery)
        {
            foreach (Renderer surface in surfaces)
            {
                if (surface == null || !surface.HasPropertyBlock()) continue;
                surface.GetPropertyBlock(block, 0);
                Texture now = block.GetTexture(Picture);
                if (now == null || now == livery.Texture) continue;
                block.SetTexture(Picture, livery.Texture);
                block.SetTexture(OldPicture, livery.Texture);
                surface.SetPropertyBlock(block, 0);
            }
        }

        /// <summary>The mod's badge is always Boscali's. On a Primeva paint it becomes Primeva's, in the same places.</summary>
        internal override void Mark(IEnumerable<Renderer> surfaces, string folder, List<UnityEngine.Object> made)
        {
            if (!folder.EndsWith("_PALA", StringComparison.Ordinal)) return;
            foreach (Renderer surface in surfaces)
            {
                if (surface == null) continue;
                Material[] materials = surface.sharedMaterials;
                if (materials.Length != 3 || materials[BadgeSlot] == null || !materials[BadgeSlot].name.EndsWith(ModBadge, StringComparison.Ordinal)) continue;
                if (badge == null)
                {
                    boscali = materials[BadgeSlot];
                    made.Add(badge = Primeva(boscali));
                }
                materials[BadgeSlot] = badge;
                surface.sharedMaterials = materials;
            }
        }

        private static Material Primeva(Material before)
        {
            var ours = new Material(before) { name = "Primeva insignia" };
            Rect from = Place(Logo("Boscali")), to = Place(Logo("Primeva"));
            var scale = new Vector2(to.width / from.width, to.height / from.height);
            int picture = ours.HasProperty(Picture) ? Picture : OldPicture;
            ours.SetTexture(picture, Logo("Primeva").texture);
            ours.SetTextureScale(picture, scale);
            ours.SetTextureOffset(picture, to.position - from.position * scale);
            return ours;
        }

        private static Sprite Logo(string side) => Encyclopedia.i.TryGetFaction(side, out Faction faction) && faction.factionColorLogo != null ? faction.factionColorLogo : throw new MissingMemberException(side, "logo");

        /// <summary>Where the whole logo, with its clear margin, lies on its picture (0 to 1). The mod places its badge the same way.</summary>
        private static Rect Place(Sprite logo)
        {
            Vector2[] corners = logo.vertices, places = logo.uv;
            var shape = new Bounds(corners[0], Vector3.zero);
            var picture = new Bounds(places[0], Vector3.zero);
            for (int i = 1; i < corners.Length; i++)
            {
                shape.Encapsulate(corners[i]);
                picture.Encapsulate(places[i]);
            }
            Vector2 perUnit = new Vector2(picture.size.x / shape.size.x, picture.size.y / shape.size.y);
            return new Rect((Vector2)picture.min - ((Vector2)shape.min + logo.pivot / logo.pixelsPerUnit) * perUnit, logo.rect.size / logo.pixelsPerUnit * perUnit);
        }

        internal override void Clean(Renderer surface)
        {
            surface.SetPropertyBlock(null, 0);
            Material[] materials = surface.sharedMaterials;
            if (badge == null || materials.Length != 3 || materials[BadgeSlot] != badge) return;
            materials[BadgeSlot] = boscali;
            surface.sharedMaterials = materials;
        }
    }
}

/// <summary>The places in the game where a livery is listed, chosen and put on, and where new parts arrive that need it.</summary>
[HarmonyPatch]
internal static class Hooks
{
    [HarmonyPatch(typeof(LoadoutSelector), nameof(LoadoutSelector.GetLiveryOptions)), HarmonyPrefix]
    private static void BeforeList(AircraftDefinition aircraft) => Coating.Tag(aircraft);

    /// <summary>
    /// Nobody flies under the other side's name, unless the player picks it in the hangar (HangarChoice.cs). The game goes by a livery's own side, which many mods and Workshop liveries leave
    /// open. If nothing else is left, they stay.
    /// </summary>
    [HarmonyPatch(typeof(LoadoutSelector), nameof(LoadoutSelector.GetLiveryOptions)), HarmonyPostfix]
    private static void AfterList(List<(LiveryKey key, string label)> resultsList, AircraftDefinition aircraft, string aircraftFaction)
    {
        Try(() => LiveryList.Tidy(resultsList, aircraft));
        bool Other((LiveryKey key, string label) option) => AiPaint.OtherSide(option.label, option.key.AppDataName, aircraftFaction);
        if (!resultsList.TrueForAll(Other)) resultsList.RemoveAll(Other);
    }

    [HarmonyPatch(typeof(Skins), nameof(Skins.CanLoad), new[] { typeof(LiveryKey), typeof(AircraftDefinition), typeof(string), typeof(string) }, new[] { ArgumentType.Normal, ArgumentType.Normal, ArgumentType.Normal, ArgumentType.Out })]
    [HarmonyPrefix]
    private static void BeforeLoad(AircraftDefinition aircraft) => Coating.Tag(aircraft);

    /// <summary>
    /// Our livery files may name an aircraft by its key, or several with commas. Names on screen change, and many mods don't give the
    /// game a name of their own for livery files.
    /// </summary>
    [HarmonyPatch(typeof(LiveryMetaData), nameof(LiveryMetaData.CheckAircraft)), HarmonyPostfix]
    private static void AfterCheck(LiveryMetaData __instance, AircraftDefinition aircraft, ref bool __result)
    {
        if (!__result && aircraft != null && !string.IsNullOrEmpty(aircraft.jsonKey) && __instance.Aircraft != null) __result = Array.IndexOf(__instance.Aircraft.Split(','), aircraft.jsonKey) >= 0;
    }

    [HarmonyPatch(typeof(LiveryBehaviour), "SetLivery"), HarmonyPrefix]
    private static void BeforePaint(Aircraft ___aircraft) => Try(() => WholeSkin.Before(___aircraft));

    [HarmonyPatch(typeof(LiveryBehaviour), "SetLivery"), HarmonyPostfix]
    private static void AfterPaint(Aircraft ___aircraft, LiveryData livery) => Try(() =>
    {
        WholeSkin.After(___aircraft, livery);
        Coat.Wear(___aircraft, livery);
        Trim.Match(___aircraft, livery);
    });

    [HarmonyPatch(typeof(Aircraft), nameof(Aircraft.SetLiveryKey)), HarmonyPostfix]
    private static void AfterChoice(Aircraft __instance) => Try(() => Coat.Chosen(__instance));

    [HarmonyPatch(typeof(WeaponManager), nameof(WeaponManager.SpawnWeapons)), HarmonyPostfix]
    private static void AfterRefit(Aircraft ___aircraft) => Try(() =>
    {
        Coat.Refitted(___aircraft);
        Trim.Refitted(___aircraft);
    });

    private static void Try(Action work)
    {
        try { work(); }
        catch (Exception problem) { Plugin.Log.LogWarning("A livery could not be put on: " + problem); }
    }
}
