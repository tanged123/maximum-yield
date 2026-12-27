using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using HarmonyLib;
using UnityEngine;
using UnityEngine.Rendering;

namespace PoeingLooks;

/// <summary>Hands Poeing Pack our files when it asks for its own, and adds to its materials what it doesn't have: relief, gloss and bare metal.</summary>
internal static class Swap
{
    /// <summary>Parts of the P-5's model that belong to its cockpit. model/atlas.py uses the same list.</summary>
    private static readonly Regex CockpitPart = new Regex(@"\$deck|\$column|wheelGrip|hrottle|edal|\$gearHandle|Lever|CDU");

    /// <summary>The picture of the P-5's wells, struts and other small parts. Their models stay the mod's.</summary>
    private const string Fittings = "neptune-fittings.png";

    private static readonly HashSet<string> models = new HashSet<string>(), pictures = new HashSet<string>();
    private static readonly Dictionary<string, Plane> planes = new Dictionary<string, Plane>();
    private static readonly HashSet<object> cockpitParts = new HashSet<object>();
    private static readonly HashSet<Material> ours = new HashSet<Material>();
    private static readonly Dictionary<string, Texture2D> shared = new Dictionary<string, Texture2D>();
    private static string folder;
    private static Charts charts;
    private static Material cockpit;
    private static FieldInfo sections;

    /// <summary>The mod's own list of the pictures it shows on damaged parts, by file name.</summary>
    private static Dictionary<string, Texture2D> damaged;

    internal static void Install(Harmony harmony, Assembly poeing, string files, IEnumerable<Plane> chosen)
    {
        folder = files;
        foreach (Plane plane in chosen)
        {
            planes[plane.Surface] = plane;
            models.UnionWith(plane.Models);
            pictures.UnionWith(plane.Pictures);
            if (plane.Charts != null) charts = new Charts(File.ReadAllLines(Path.Combine(folder, plane.Charts)));
        }
        Type model = poeing.GetType("PoeingPack.Model", true), badges = poeing.GetType("PoeingPack.BdfInsignia", true), damage = poeing.GetType("PoeingPack.DamageSkin", true);
        sections = Need(AccessTools.Field(model, "sections"), "Model.sections");
        Need(AccessTools.Field(model, "paint"), "Model.paint");
        Need(AccessTools.Field(damage, "filters"), "DamageSkin.filters");
        damaged = Need(AccessTools.Field(damage, "damagedPaint")?.GetValue(null) as Dictionary<string, Texture2D>, "DamageSkin.damagedPaint");
        harmony.Patch(Need(AccessTools.DeclaredMethod(model, "Open"), "Model.Open"), prefix: Mine(nameof(Open)));
        harmony.Patch(Need(AccessTools.DeclaredMethod(model, "Texture"), "Model.Texture"), prefix: Mine(nameof(Texture)));
        harmony.Patch(Need(AccessTools.DeclaredConstructor(model, new[] { typeof(string), typeof(string), typeof(Texture2D) }), "Model"), postfix: Mine(nameof(Made)));
        harmony.Patch(Need(AccessTools.DeclaredMethod(model, "Show"), "Model.Show"), postfix: Mine(nameof(Shown)));
        harmony.Patch(Need(AccessTools.DeclaredMethod(damage, "State"), "DamageSkin.State"), postfix: Mine(nameof(Damaged)));
        harmony.Patch(Need(AccessTools.GetDeclaredConstructors(badges).SingleOrDefault(c => !c.IsStatic), "BdfInsignia"), postfix: Mine(nameof(Badge)));
        if (charts != null) harmony.Patch(Need(AccessTools.DeclaredMethod(badges, "YalProjection"), "BdfInsignia.YalProjection"), prefix: Mine(nameof(BadgePlace)));
    }

    private static HarmonyMethod Mine(string name) => new HarmonyMethod(typeof(Swap), name);

    private static T Need<T>(T member, string name) where T : class => member ?? throw new MissingMemberException(name + " is missing");

    private static bool Open(string key, ref Stream __result)
    {
        if (!models.Contains(key)) return true;
        __result = new FileStream(Path.Combine(folder, key), FileMode.Open, FileAccess.Read, FileShare.Read, 1 << 20, FileOptions.SequentialScan);
        return false;
    }

    private static bool Texture(string fileName, ref Texture2D __result)
    {
        if (!pictures.Contains(fileName)) return true;
        __result = Load(Plane.OnDisk(fileName));
        return false;
    }

    private static Texture2D Load(string file) => Picture.Read(Path.Combine(folder, file)).Upload(file);

    /// <summary>
    /// The mod reads the picture of a damaged aircraft when one is first hit, which holds up the fight: up to 22 MB. This puts
    /// them on its list while a mission loads. The aircraft's own paint is read while the game starts.
    /// </summary>
    internal static IEnumerable<bool> Steps()
    {
        foreach (string picture in pictures.Where(name => name.StartsWith("wear-", StringComparison.Ordinal)))
        {
            if (damaged.ContainsKey(picture)) continue;
            damaged.Add(picture, Load(Plane.OnDisk(picture)));
            yield return true;
        }
    }

    private static Texture2D Shared(string file)
    {
        if (!shared.TryGetValue(file, out Texture2D texture) || texture == null) shared[file] = texture = Load(file);
        return texture;
    }

    /// <summary>The mod has read a model and made its paint.</summary>
    private static void Made(object __instance, string surface, Material ___paint)
    {
        if (surface == Fittings) CloseWells((IDictionary)sections.GetValue(__instance));
        if (!planes.TryGetValue(surface, out Plane plane)) return;
        if (plane.Cockpit != null)
        {
            if (cockpit == null)
            {
                Texture2D sheet = Shared(plane.Cockpit);
                cockpit = new Material(___paint) { name = "Poeing Looks " + plane.Name + " cockpit", mainTexture = sheet };
                cockpit.SetTexture("_BaseMap", sheet);
            }
            foreach (DictionaryEntry part in (IDictionary)sections.GetValue(__instance))
                if (CockpitPart.IsMatch((string)part.Key)) cockpitParts.Add(part.Value);
        }
        ___paint.SetTexture("_BumpMap", Shared(plane.Relief));
        ___paint.SetFloat("_BumpScale", 1f);
        ___paint.EnableKeyword("_NORMALMAP");
        ___paint.SetTexture("_MetallicGlossMap", Shared(plane.Gloss));
        ___paint.SetFloat("_Smoothness", 1f);
        ___paint.EnableKeyword("_METALLICSPECGLOSSMAP");
        ours.Add(___paint);
    }

    /// <summary>Some walls of the P-5's wheel wells only face outwards, so from below one looked past them into the bare hull.</summary>
    private static void CloseWells(IDictionary parts)
    {
        foreach (DictionaryEntry part in parts)
        {
            if (!((string)part.Key).StartsWith("well ", StringComparison.Ordinal)) continue;
            Traverse points = Traverse.Create(part.Value).Field("points"), normals = Traverse.Create(part.Value).Field("normals"),
                uv = Traverse.Create(part.Value).Field("uv"), indices = Traverse.Create(part.Value).Field("indices");
            Vector3[] p = points.GetValue<Vector3[]>(), n = normals.GetValue<Vector3[]>();
            Vector2[] u = uv.GetValue<Vector2[]>();
            int[] faces = indices.GetValue<int[]>();
            points.SetValue(p.Concat(p).ToArray());
            normals.SetValue(n.Concat(n.Select(v => -v)).ToArray());
            uv.SetValue(u.Concat(u).ToArray());
            indices.SetValue(faces.Concat(faces.Reverse().Select(i => i + p.Length)).ToArray());
        }
    }

    /// <summary>The mod has put a part on an aircraft.</summary>
    private static void Shown(object s, Renderer __result, Material ___paint)
    {
        if (__result == null || !ours.Contains(___paint)) return;
        if (cockpitParts.Contains(s))
        {
            Material[] materials = __result.sharedMaterials;
            for (int i = 0; i < materials.Length; i++)
                if (materials[i] == ___paint) materials[i] = cockpit;
            __result.sharedMaterials = materials;
        }
        else if (__result.sharedMaterials.Contains(___paint)) AddTangents(__result.GetComponent<MeshFilter>());
    }

    /// <summary>The mod shows a more damaged version of a part. There are hundreds, so they are made ready for the relief only when seen.</summary>
    private static void Damaged(MeshFilter[] ___filters)
    {
        foreach (MeshFilter filter in ___filters) AddTangents(filter);
    }

    private static void AddTangents(MeshFilter filter)
    {
        Mesh mesh = filter == null ? null : filter.sharedMesh;
        if (mesh != null && mesh.isReadable && !mesh.HasVertexAttribute(VertexAttribute.Tangent)) mesh.RecalculateTangents();
    }

    /// <summary>The badge's material is a copy of the paint, but its picture is the badge alone.</summary>
    private static void Badge(Material ___Paint)
    {
        ___Paint.SetTexture("_BumpMap", null);
        ___Paint.DisableKeyword("_NORMALMAP");
        ___Paint.SetTexture("_MetallicGlossMap", null);
        ___Paint.DisableKeyword("_METALLICSPECGLOSSMAP");
        ___Paint.SetFloat("_Metallic", 0f);
        ___Paint.SetFloat("_Smoothness", .4f);
    }

    private static bool BadgePlace(object area, Vector2 uv, ref Vector2 __result)
    {
        __result = charts.Badge(area.ToString(), uv);
        return false;
    }
}
