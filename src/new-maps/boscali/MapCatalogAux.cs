using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using BepInEx.Bootstrap;
using Cysharp.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using NuclearOption.SavedMission;
using UnityEngine;
using UnityEngine.Rendering;

namespace NewMaps;

using Mission = NuclearOption.SavedMission.Mission;

internal static class MapKitCatalog
{
    private const int MaxBytes = 32 * 1024 * 1024;
    private static readonly KitManifest none = new KitManifest();
    private static AssetBundle bundle;
    private static AssetBundle instanceBundle;
    private static Shader instanceShader;
    private static ComputeShader instanceCullShader;
    private static GameObject root;
    private static KitManifest manifest;
    private static bool tried, dressed;
    private static bool triedInstanceShader;

    private static void LoadInstanceBundle()
    {
        if (triedInstanceShader) return;
        triedInstanceShader = true;
        instanceBundle = AssetStore.OpenBundle("scenery-instancing.bundle", MaxBytes);
        if (instanceBundle == null) return;
        Shader shader = instanceBundle.LoadAsset<Shader>("Assets/Map/SceneryInstancing/MapSceneryInstanced.shader");
        instanceShader = shader != null && shader.isSupported ? shader : null;
        ComputeShader cull = instanceBundle.LoadAsset<ComputeShader>("Assets/Map/SceneryInstancing/SceneryCull.compute");
        if (cull != null && SystemInfo.supportsComputeShaders
            && cull.HasKernel("CSCullSingle") && cull.HasKernel("CSCullSplit") && cull.HasKernel("CSCullLod3"))
            instanceCullShader = cull;
    }

    public static Shader InstanceShader
    {
        get
        {
            LoadInstanceBundle();
            return instanceShader;
        }
    }

    public static ComputeShader InstanceCullShader
    {
        get
        {
            LoadInstanceBundle();
            return instanceCullShader;
        }
    }

    public static KitManifest Manifest
    {
        get
        {
            Open();
            return manifest ?? none;
        }
    }

    public static GameObject Prototype(string kind, int variant)
    {
        Open();
        Transform found = root != null ? root.transform.Find("kit_" + kind + "_" + variant) : null;
        return found != null ? found.gameObject : null;
    }

    private static Material FindKitMaterial(GameObject target)
    {
        if (target == null) return null;
        foreach (MeshRenderer r in target.GetComponentsInChildren<MeshRenderer>(true))
        {
            Material m = r != null ? r.sharedMaterial : null;
            if (m != null && m.name == "KitModel") return m;
        }
        return null;
    }

    private static readonly int DetailTexId = Shader.PropertyToID("_DetailTex");
    private static readonly int DetailNormalId = Shader.PropertyToID("_DetailNormal");
    private static readonly int DecalTexId = Shader.PropertyToID("_DecalTex");
    private static readonly int[] SlotIds =
    {
        Shader.PropertyToID("_TexA"), Shader.PropertyToID("_TexB"),
        Shader.PropertyToID("_TexC"), Shader.PropertyToID("_TexD"),
    };
    private static readonly int[] NormalSlotIds =
    {
        Shader.PropertyToID("_TexAN"), Shader.PropertyToID("_TexBN"),
        Shader.PropertyToID("_TexCN"), Shader.PropertyToID("_TexDN"),
    };
    private static readonly int TexGainId = Shader.PropertyToID("_TexGain");
    private static readonly int AtlasId = Shader.PropertyToID("_Atlas");

    public static void Dress()
    {
        if (dressed) return;
        Open();
        Material material = FindKitMaterial(root);
        if (material == null) return;
        Plugin.Logger?.LogInfo("Scenery kit surfaces: detail " +
            (material.GetTexture(DetailTexId) != null ? "on" : "off") +
            ", normal " + (material.GetTexture(DetailNormalId) != null ? "on" : "off") +
            ", decals " + (material.GetTexture(DecalTexId) != null ? "on" : "off") +
            ", textured " + (material.IsKeywordEnabled("_TEXTURED") ? "on" : "off") +
            ", detailKw " + (material.IsKeywordEnabled("_DETAIL") ? "on" : "off") + ".");
        string[] wanted = { "concrete_paving_b", "hangar_b", "gabion_b", "rocky_b" };
        float[] gain = { 2.45f, 2.1f, 2.3f, 2.2f };
        string[] wantedNormals = { "concrete_paving_n", "hangar_n", "gabion_n", "rocky_n" };
        var found = new Texture2D[4];
        var foundNormals = new Texture2D[4];
        foreach (Texture2D texture in Resources.FindObjectsOfTypeAll<Texture2D>())
        {
            int at = Array.IndexOf(wanted, texture.name);
            if (at >= 0 && found[at] == null) found[at] = texture;
            int nat = Array.IndexOf(wantedNormals, texture.name);
            if (nat >= 0 && foundNormals[nat] == null) foundNormals[nat] = texture;
        }
        if (found[0] == null && found[1] == null && found[2] == null && found[3] == null)
        {
            Plugin.Logger?.LogInfo("Scenery kit keeps its plain colours for now: the game has not loaded base textures yet.");
            return;
        }
        Vector4 gains = Vector4.one;
        for (int i = 0; i < 4; i++)
        {
            Texture2D tex = found[i];
            if (i == 3 && tex == null) tex = found[0];
            if (tex != null && material.HasProperty(SlotIds[i]))
            {
                material.SetTexture(SlotIds[i], tex);
                gains[i] = gain[i];
            }
            else gains[i] = 1f;
            Texture2D nrm = foundNormals[i];
            if (nrm != null && material.HasProperty(NormalSlotIds[i])) material.SetTexture(NormalSlotIds[i], nrm);
        }
        material.SetVector(TexGainId, gains);
        dressed = found[0] != null && found[1] != null && found[2] != null;
        var foundAlbedoNames = new List<string>(4);
        var foundNormalNames = new List<string>(4);
        for (int i = 0; i < 4; i++)
        {
            if (found[i] != null) foundAlbedoNames.Add(wanted[i]);
            if (foundNormals[i] != null) foundNormalNames.Add(wantedNormals[i]);
        }
        Plugin.Logger?.LogInfo("Scenery kit dressed: albedo [" +
            string.Join(", ", foundAlbedoNames) + "], normals [" +
            string.Join(", ", foundNormalNames) + "].");
    }

    public static void Close()
    {
        if (bundle != null) bundle.Unload(false);
        if (instanceBundle != null) instanceBundle.Unload(false);
        bundle = null;
        instanceBundle = null;
        instanceShader = null;
        instanceCullShader = null;
        triedInstanceShader = false;
        root = null;
        manifest = null;
        tried = dressed = false;
        MapSharedTextures.Close();
    }

    private static int AtlasFlag(string kind, bool instanced)
    {
        Transform found = root.transform.Find("kit_" + kind + "_0");
        MeshRenderer renderer = found != null ? found.GetComponentInChildren<MeshRenderer>(true) : null;
        Material material = renderer != null ? renderer.sharedMaterial : null;
        if (material == null || !material.HasProperty(AtlasId) || material.GetFloat(AtlasId) < .5f) return 0;
        return !instanced || (InstanceShader != null && InstanceShader.FindPropertyIndex("_Atlas") >= 0) ? 1 : 0;
    }

    private static void Open()
    {
        if (tried) return;
        tried = true;
        try
        {
            bool shipped = AssetStore.Has("mapkit.bskit");
            bundle = AssetStore.OpenBundle("mapkit.bskit", MaxBytes);
            root = bundle != null ? bundle.LoadAsset<GameObject>("MapKit") : null;
            var text = bundle != null ? bundle.LoadAsset<TextAsset>("kit") : null;
            manifest = text != null ? KitManifest.Parse(text.text) : null;
            if (root == null || manifest == null || manifest.kinds == null)
            {
                Plugin.Logger?.LogWarning("No scenery kit: " + (!shipped ? "mapkit.bskit is not in this build."
                    : bundle == null ? "Unity could not open mapkit.bskit."
                    : "mapkit.bskit has no MapKit prefab or kit list."));
                Close();
                tried = true;
                return;
            }
            var validKinds = new List<KitManifest.Kind>(manifest.kinds.Length);
            int totalVariants = 0;
            for (int i = 0; i < manifest.kinds.Length; i++)
            {
                KitManifest.Kind k = manifest.kinds[i];
                if (k == null || string.IsNullOrEmpty(k.name)) continue;
                validKinds.Add(k);
                totalVariants += k.variants;
            }
            manifest.kinds = validKinds.ToArray();
            Plugin.Logger?.LogInfo("Scenery kit opened: " + manifest.kinds.Length + " kinds, " + totalVariants + " shapes." +
                " Atlas: mirror_field (instanced) _Atlas = " + AtlasFlag("mirror_field", true) + ", cargo_ship (solid) _Atlas = " + AtlasFlag("cargo_ship", false) + ".");
        }
        catch (Exception error)
        {
            Plugin.Logger?.LogError("The scenery kit could not be opened: " + error.Message);
            Close();
            tried = true;
        }
    }
}

/// <summary>Shared map texture bundle (map-shared-tex.bundle in maps-shared.bsa): holds deduplicated city plot/district
/// textures and procedural biome ground skins so individual .bsmap bundles don't embed 4x duplicate copies.</summary>
internal static class MapSharedTextures
{
    private const int MaxBytes = 32 * 1024 * 1024;
    private static AssetBundle bundle;
    private static bool tried;

    private static AssetBundle Bundle
    {
        get
        {
            if (tried) return bundle;
            tried = true;
            bundle = AssetStore.OpenBundle("map-shared-tex.bundle", MaxBytes);
            if (bundle != null)
                Plugin.Logger?.LogInfo("Shared map textures opened (map-shared-tex.bundle).");
            return bundle;
        }
    }

    internal static Texture2D Load(string assetName)
    {
        AssetBundle b = Bundle;
        return b != null && !string.IsNullOrEmpty(assetName) ? b.LoadAsset<Texture2D>(assetName) : null;
    }

    internal static bool LoadSkin(string biome, string name, out Texture2D albedo, out Texture2D normal)
    {
        albedo = null;
        normal = null;
        AssetBundle b = Bundle;
        if (b == null || string.IsNullOrEmpty(name)) return false;
        string canonical = CanonicalSkinName(biome, name);
        albedo = b.LoadAsset<Texture2D>("skin_" + canonical + "_b");
        normal = b.LoadAsset<Texture2D>("skin_" + canonical + "_n");
        if (albedo == null && !string.Equals(canonical, name, StringComparison.Ordinal))
        {
            albedo = b.LoadAsset<Texture2D>("skin_" + name + "_b");
            normal = b.LoadAsset<Texture2D>("skin_" + name + "_n");
        }
        return albedo != null;
    }

    internal static string CanonicalSkinName(string biome, string name)
    {
        if (string.Equals(name, "sand", StringComparison.Ordinal))
            return string.Equals(biome, "tropical", StringComparison.OrdinalIgnoreCase) ? "tropical_sand" : "sand";
        if (string.Equals(name, "dunes", StringComparison.Ordinal))
            return string.Equals(biome, "tropical", StringComparison.OrdinalIgnoreCase) ? "tropical_dunes"
                : string.Equals(biome, "arctic", StringComparison.OrdinalIgnoreCase) ? "arctic_dunes" : "dunes";
        if (string.Equals(name, "rock", StringComparison.Ordinal))
            return string.Equals(biome, "arctic", StringComparison.OrdinalIgnoreCase) ? "arctic_rock" : "rock";
        return name;
    }

    private static readonly int DetailTexId = Shader.PropertyToID("_DetailTex");
    private static readonly int AtlasTexId = Shader.PropertyToID("_AtlasTex");
    private static readonly int AtlasNormalId = Shader.PropertyToID("_AtlasNormal");

    internal static void BindPlotMaterials(Transform root, MapEntry entry)
    {
        if (root == null || entry == null || Bundle == null) return;
        var clones = new Dictionary<Material, Material>();
        foreach (MeshRenderer renderer in root.GetComponentsInChildren<MeshRenderer>(true))
        {
            if (renderer == null) continue;
            Material src = renderer.sharedMaterial;
            if (src == null) continue;
            string name = src.name;
            bool isStreet = string.Equals(name, "MapStreet", StringComparison.Ordinal);
            string kind = name.StartsWith("MapPlot_", StringComparison.Ordinal) ? name.Substring("MapPlot_".Length) : null;
            if (!isStreet && string.IsNullOrEmpty(kind)) continue;

            if (!clones.TryGetValue(src, out Material bound))
            {
                bound = new Material(src) { name = src.name, hideFlags = HideFlags.DontUnloadUnusedAsset };
                if (isStreet)
                {
                    if (bound.HasProperty(DetailTexId) && bound.GetTexture(DetailTexId) == null)
                    {
                        Texture2D street = Load("district_street");
                        if (street != null) bound.SetTexture(DetailTexId, street);
                    }
                }
                else
                {
                    if (bound.HasProperty(AtlasTexId) && bound.GetTexture(AtlasTexId) == null)
                    {
                        Texture2D albedo = Load("plot_" + kind + "_b");
                        if (albedo != null) bound.SetTexture(AtlasTexId, albedo);
                    }
                    if (bound.HasProperty(AtlasNormalId) && bound.GetTexture(AtlasNormalId) == null)
                    {
                        Texture2D nrm = Load("plot_" + kind + "_n");
                        if (nrm != null) bound.SetTexture(AtlasNormalId, nrm);
                    }
                    if (bound.HasProperty(DetailTexId) && bound.GetTexture(DetailTexId) == null)
                    {
                        Texture2D dist = Load("district_" + kind);
                        if (dist != null) bound.SetTexture(DetailTexId, dist);
                    }
                }
                clones[src] = bound;
                entry.Owned.Add(bound);
            }
            renderer.sharedMaterial = bound;
        }
    }

    internal static void Close()
    {
        if (bundle != null) bundle.Unload(false);
        bundle = null;
        tried = false;
    }
}

/// <summary>Associates compressed forest_native TextAssets with their map's TerrainField so ScatterLoad can reconstruct
/// Y on the fly without retaining decoded Vector3[] arrays in RAM.</summary>
internal static class MapForestCache
{
    private sealed class Entry
    {
        internal AssetBundle Owner;
        internal TerrainField Field;
    }

    private static readonly Dictionary<TextAsset, Entry> Entries = new Dictionary<TextAsset, Entry>();

    internal static void Bind(TextAsset asset, AssetBundle owner, TerrainField field)
    {
        if (asset == null) return;
        Entries[asset] = new Entry { Owner = owner, Field = field };
    }

    internal static TerrainField FieldFor(TextAsset asset)
    {
        if (asset != null && Entries.TryGetValue(asset, out Entry e)) return e.Field;
        return MapCatalog.Loaded()?.Field;
    }

    internal static void Remove(AssetBundle owner)
    {
        if (owner == null || Entries.Count == 0) return;
        var stale = new List<TextAsset>();
        foreach (KeyValuePair<TextAsset, Entry> kv in Entries)
            if (kv.Key == null || kv.Value.Owner == owner) stale.Add(kv.Key);
        for (int i = 0; i < stale.Count; i++)
        {
            Entries.Remove(stale[i]);
            BurntForests.Forget(stale[i]);
        }
    }

    internal static void Clear() => Entries.Clear();
}

internal static class MapHorizon
{
    internal static void Attach(Transform root)
    {
        Transform horizon = root != null ? root.Find("Horizon") : null;
        if (horizon == null) return;
        horizon.gameObject.layer = 0;
        foreach (Collider solid in horizon.GetComponentsInChildren<Collider>(true)) solid.enabled = false;
        foreach (Renderer drawn in horizon.GetComponentsInChildren<Renderer>(true))
        {
            drawn.shadowCastingMode = ShadowCastingMode.Off;
            drawn.receiveShadows = false;
            drawn.lightProbeUsage = LightProbeUsage.Off;
        }
        MapCatalog.Log?.LogInfo("horizon attached: " + horizon.childCount + " sectors");
    }
}

internal static class MapVault
{
    /// <summary>The vault comes in a bundle of its own beside the map's: the prefab "Vault", already in its place on the map.</summary>
    public static void Attach(Transform root, string mapId)
    {
        AssetBundle bundle = AssetStore.Bundle(mapId + ".vault.bundle");
        GameObject prefab = bundle != null ? bundle.LoadAsset<GameObject>("Vault") : null;
        if (prefab == null) return;
        GameObject vault = UnityEngine.Object.Instantiate(prefab, root, false);
        vault.name = "Vault";
        foreach (Transform part in vault.GetComponentsInChildren<Transform>(true)) part.gameObject.layer = PhysicsLayers.Statics;
        vault.AddComponent<VaultView>();
        MapCatalog.Log?.LogInfo("vault attached: " + vault.transform.childCount + " parts");
    }
}

/// <summary>What a vault costs and how it looks to each camera: nothing is drawn from far outside, close detail only close up,
/// and while a camera renders from deep inside, the sun, the sky's light and the fog are out. This client only.</summary>
internal sealed class VaultView : MonoBehaviour
{
    private const float HalfWidth = 270f, Height = 122f, Seen = 9000f, MouthSeen = 25000f, Near = 1100f;   // the bore, its deepest hangar
    private static readonly int From = Shader.PropertyToID("_BS_VaultFrom"), Along = Shader.PropertyToID("_BS_VaultAlong");
    private Renderer[] far, near;
    private bool[] mouth;
    private float length;
    internal float Length => length;
    private readonly CameraDark camera = new CameraDark();

    private void OnEnable()
    {
        int n = transform.childCount;
        far = new Renderer[n];
        near = new Renderer[n];
        mouth = new bool[n];
        for (int i = 0; i < n; i++)
        {
            Transform part = transform.GetChild(i), detail = part.Find("near");
            far[i] = part.GetComponent<Renderer>();
            near[i] = detail != null ? detail.GetComponent<Renderer>() : null;
            mouth[i] = part.name == "north" || part.name == "south";
            length = Mathf.Max(length, part.localPosition.z);
        }
        RenderPipelineManager.beginCameraRendering += Begin;
        RenderPipelineManager.endCameraRendering += End;
    }

    private void OnDisable()
    {
        RenderPipelineManager.beginCameraRendering -= Begin;
        RenderPipelineManager.endCameraRendering -= End;
        camera.Restore();
    }

    private void LateUpdate()
    {
        Camera view = Camera.main;
        if (view == null) return;
        Vector3 at = transform.InverseTransformPoint(view.transform.position);
        bool inside = Deep(at) > 0f;
        // From outside the bore shows only through a mouth, so only to a camera out in front of one.
        float north = at.magnitude, south = new Vector3(at.x, at.y, at.z - length).magnitude;
        bool bore = inside || (at.z < 0f && north < Seen) || (at.z > length && south < Seen);
        for (int i = 0; i < far.Length; i++)
        {
            float gap = Mathf.Abs(at.z - far[i].transform.localPosition.z - (mouth[i] ? 0f : 120f));
            if (mouth[i]) gap = far[i].transform.localPosition.z > 0f ? south : north;
            bool shown = mouth[i] ? gap < MouthSeen : bore;
            if (far[i].enabled != shown) far[i].enabled = shown;
            if (near[i] == null) continue;
            shown &= gap < Near;
            if (near[i].enabled != shown) near[i].enabled = shown;
        }
    }

    /// <summary>Metres in from the nearer mouth of a point in the vault's own space; 0 outside.</summary>
    private float Deep(Vector3 at) =>
        Mathf.Abs(at.x) < HalfWidth && at.y > -5f && at.y < Height ? Mathf.Max(0f, Mathf.Min(at.z, length - at.z)) : 0f;

    // Far enough in that cloud would only be drawn over the walls.
    private bool Sheltered(Camera view) => Deep(transform.InverseTransformPoint(view.transform.position)) > 200f;

    // Around one camera's rendering, not per frame: the game and the weather keep writing these, each from what it last read.
    private void Begin(ScriptableRenderContext context, Camera view)
    {
        camera.Restore();
        float dark = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(30f, 650f, Deep(transform.InverseTransformPoint(view.transform.position))));
        Vector3 from = transform.position, way = transform.forward;
        Shader.SetGlobalVector(From, new Vector4(from.x, from.y, from.z, length));
        Shader.SetGlobalVector(Along, new Vector4(way.x, way.y, way.z, dark));
        LevelInfo level = LevelInfo.i;
        if (dark <= 0f || level == null) return;
        camera.Apply(level, dark, dark, Sheltered(view), new Color(.95f, .86f, .72f), new Color(.62f, .57f, .49f), new Color(.42f, .39f, .35f), .15f, 3e-5f, new Color(.42f, .4f, .37f));
    }

    private void End(ScriptableRenderContext context, Camera view) => camera.Restore();
}
