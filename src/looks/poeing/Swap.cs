using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using HarmonyLib;
using MaximumYield.Shared;
using UnityEngine;
using UnityEngine.Rendering;

namespace Looks.Poeing;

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
    private static Look look;
    private static Part part;
    private static Charts charts;
    private static Material cockpit;
    private static FieldInfo sections;

    /// <summary>The mod's own list of the pictures it shows on damaged parts, by file name.</summary>
    private static Dictionary<string, Texture2D> damaged;

    internal static void Install(Harmony harmony, Assembly poeing, Look owner, IEnumerable<Plane> chosen)
    {
        look = owner;
        part = new Part(owner, "models and paint");
        foreach (Plane plane in chosen)
        {
            planes[plane.Surface] = plane;
            models.UnionWith(plane.Models);
            pictures.UnionWith(plane.Pictures);
            if (plane.Charts != null) charts = new Charts(File.ReadAllLines(look.At(plane.Charts)));
        }
        Type model = Find.Type(poeing, "PoeingPack.Model"), badges = Find.Type(poeing, "PoeingPack.BdfInsignia"), damage = Find.Type(poeing, "PoeingPack.DamageSkin");
        sections = Find.Field(model, "sections");
        // Harmony hands these to the patches below, but would only say so when one of them runs.
        Find.Field(model, "paint");
        Find.Field(damage, "filters");
        damaged = Find.Field(damage, "damagedPaint").GetValue(null) as Dictionary<string, Texture2D> ?? throw new MissingFieldException(damage.FullName, "damagedPaint");
        ConstructorInfo made = AccessTools.DeclaredConstructor(model, new[] { typeof(string), typeof(string), typeof(Texture2D) }) ?? throw new MissingMethodException(model.FullName, ".ctor");
        ConstructorInfo badge = AccessTools.GetDeclaredConstructors(badges).SingleOrDefault(c => !c.IsStatic) ?? throw new MissingMethodException(badges.FullName, ".ctor");
        harmony.Patch(Find.Method(model, "Open"), prefix: Mine(nameof(Open)));
        harmony.Patch(Find.Method(model, "Texture"), prefix: Mine(nameof(Texture)));
        harmony.Patch(made, postfix: Mine(nameof(Made)));
        harmony.Patch(Find.Method(model, "Show"), postfix: Mine(nameof(Shown)));
        harmony.Patch(Find.Method(damage, "State"), postfix: Mine(nameof(Damaged)));
        harmony.Patch(badge, postfix: Mine(nameof(Badge)));
        if (charts != null) harmony.Patch(Find.Method(badges, "YalProjection"), prefix: Mine(nameof(BadgePlace)));
    }

    private static HarmonyMethod Mine(string name) => Find.Own(typeof(Swap), name);

    private static bool Open(string key, ref Stream __result)
    {
        if (!models.Contains(key)) return true;
        Stream ours = null;
        part.Do(() => ours = new FileStream(look.At(key), FileMode.Open, FileAccess.Read, FileShare.Read, 1 << 20, FileOptions.SequentialScan));
        if (ours == null) return true;
        __result = ours;
        return false;
    }

    private static bool Texture(string fileName, ref Texture2D __result)
    {
        if (!pictures.Contains(fileName)) return true;
        Texture2D ours = null;
        part.Do(() => ours = Load(Plane.OnDisk(fileName)));
        if (ours == null) return true;
        __result = ours;
        return false;
    }

    /// <summary>These files aren't packed, because the mod reads them while the game starts.</summary>
    private static Texture2D Load(string file)
    {
        using NativeBytes data = NativeBytes.Read(look.At(file));
        var reader = new Reader(data, file);
        reader.Kind("PLTX");
        TextureFormat format = Sheet.Format(reader.Byte());
        bool linear = reader.Byte() != 0;
        int width = reader.Short(), height = reader.Short();
        var picture = new Sheet(format, linear, width, height, reader.Stretch(Sheet.Size(format, width, height)));
        reader.End();
        return picture.Upload("Poeing " + file, TextureWrapMode.Clamp, sharpness: 8);
    }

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
    private static void Made(object __instance, string surface, Material ___paint) => part.Do(() => Finish(__instance, surface, ___paint));

    private static void Finish(object model, string surface, Material paint)
    {
        if (surface == Fittings) CloseWells((IDictionary)sections.GetValue(model));
        if (!planes.TryGetValue(surface, out Plane plane)) return;
        if (plane.Cockpit != null)
        {
            if (cockpit == null)
            {
                Texture2D sheet = Shared(plane.Cockpit);
                cockpit = new Material(paint) { name = "Looks Poeing " + plane.Name + " cockpit", mainTexture = sheet };
                cockpit.SetTexture("_BaseMap", sheet);
            }
            foreach (DictionaryEntry part in (IDictionary)sections.GetValue(model))
                if (CockpitPart.IsMatch((string)part.Key)) cockpitParts.Add(part.Value);
        }
        paint.SetTexture("_BumpMap", Shared(plane.Relief));
        paint.SetFloat("_BumpScale", 1f);
        paint.EnableKeyword("_NORMALMAP");
        paint.SetTexture("_MetallicGlossMap", Shared(plane.Gloss));
        paint.SetFloat("_Smoothness", 1f);
        paint.EnableKeyword("_METALLICSPECGLOSSMAP");
        ours.Add(paint);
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
    private static void Shown(object s, Renderer __result, Material ___paint) => part.Do(() => Wear(s, __result, ___paint));

    private static void Wear(object section, Renderer shown, Material paint)
    {
        if (shown == null || !ours.Contains(paint)) return;
        if (cockpitParts.Contains(section))
        {
            Material[] materials = shown.sharedMaterials;
            for (int i = 0; i < materials.Length; i++)
                if (materials[i] == paint) materials[i] = cockpit;
            shown.sharedMaterials = materials;
        }
        else if (shown.sharedMaterials.Contains(paint)) AddTangents(shown.GetComponent<MeshFilter>());
    }

    /// <summary>The mod shows a more damaged version of a part. There are hundreds, so they are made ready for the relief only when seen.</summary>
    private static void Damaged(MeshFilter[] ___filters) => part.Do(() =>
    {
        foreach (MeshFilter filter in ___filters) AddTangents(filter);
    });

    private static void AddTangents(MeshFilter filter)
    {
        Mesh mesh = filter == null ? null : filter.sharedMesh;
        if (mesh != null && mesh.isReadable && !mesh.HasVertexAttribute(VertexAttribute.Tangent)) mesh.RecalculateTangents();
    }

    /// <summary>The badge's material is a copy of the paint, but its picture is the badge alone.</summary>
    private static void Badge(Material ___Paint) => part.Do(() =>
    {
        ___Paint.SetTexture("_BumpMap", null);
        ___Paint.DisableKeyword("_NORMALMAP");
        ___Paint.SetTexture("_MetallicGlossMap", null);
        ___Paint.DisableKeyword("_METALLICSPECGLOSSMAP");
        ___Paint.SetFloat("_Metallic", 0f);
        ___Paint.SetFloat("_Smoothness", .4f);
    });

    private static bool BadgePlace(object area, Vector2 uv, ref Vector2 __result)
    {
        __result = charts.Badge(area.ToString(), uv);
        return false;
    }
}
