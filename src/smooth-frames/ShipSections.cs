using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using UnityEngine;
using Object = UnityEngine.Object;

namespace SmoothFrames
{
    /// <summary>
    /// For every Fathom frigate and Dynamo-S destroyer that is put to sea, Undertow reads its hull and cuts it into the sections
    /// it can break into, which stops the game for 0.5 to 0.9 seconds. Every ship of a class gets the same sections, so here
    /// they are cut once, by Undertow's own code, on a hull that nobody sees while the mission loads. Each ship then gets the
    /// finished models. A ship whose hull isn't the one that was cut is still cut by Undertow.
    /// </summary>
    internal static class ShipSections
    {
        private const string Space = "Undertow.Content.";

        private static Type sectionsType, pieceType;
        private static ConstructorInfo newSections;
        private static MethodInfo cut, readHull, interior, letGo, fitting;
        private static FieldInfo pieces, seams, structure, plating, view, owned, meshOwner, seamOwn, seamOther, seamCap;
        private static Type seamType;

        /// <summary>The cut sections of the destroyer and of the frigate.</summary>
        private static readonly Dictionary<bool, Cut> Finished = new Dictionary<bool, Cut>();

        /// <summary>One model of a section: the shell, or a torn end towards another section.</summary>
        private sealed class Model
        {
            public string Section, Name;
            public int Level;
            public Mesh Mesh;
            /// <summary>Seen only once the two sections have come apart.</summary>
            public bool End;
        }

        private sealed class Cut
        {
            public List<(string Name, Mesh Mesh, Matrix4x4 Place)>[] Hull;
            public readonly List<Model> Models = new List<Model>();
            /// <summary>The section an end belongs to, the one it faces, and the end's place in <see cref="Models"/>.</summary>
            public readonly List<(string Own, string Other, int End)> Seams = new List<(string, string, int)>();
            public HashSet<string> Sections;
        }

        public static bool Install(Harmony harmony)
        {
            Type skin = SceneSearch.FindType(Space + "SurfaceHullSkin");
            if (skin == null) return false; // not installed
            sectionsType = Need(skin.Assembly.GetType(Space + "SurfaceHullSections"), "SurfaceHullSections");
            pieceType = Need(sectionsType.GetNestedType("Piece", AccessTools.all), "Piece");
            seamType = Need(sectionsType.GetNestedType("Seam", AccessTools.all), "Seam");
            newSections = Need(AccessTools.DeclaredConstructor(sectionsType, new[] { typeof(Transform), typeof(GameObject) }), "its constructor");
            cut = Need(AccessTools.DeclaredMethod(sectionsType, "RebuildFromCarvedHull", new[] { typeof(LODGroup), typeof(bool) }), "RebuildFromCarvedHull");
            letGo = Need(AccessTools.DeclaredMethod(sectionsType, "DisposePieceMeshes", new[] { pieceType }), "DisposePieceMeshes");
            interior = Need(AccessTools.DeclaredMethod(sectionsType, "Interior", Type.EmptyTypes), "Interior");
            fitting = Need(AccessTools.DeclaredMethod(sectionsType, "IsReplacedStaticFitting", new[] { typeof(string) }), "IsReplacedStaticFitting");
            readHull = Need(AccessTools.DeclaredMethod(skin, "RebuildHullFromExport", new[] { typeof(Transform), typeof(string), typeof(int).MakeByRefType() }), "RebuildHullFromExport");
            pieces = Need(AccessTools.DeclaredField(sectionsType, "pieces"), "pieces");
            seams = Need(AccessTools.DeclaredField(sectionsType, "seams"), "seams");
            structure = Need(AccessTools.DeclaredField(sectionsType, "structure"), "structure");
            plating = Need(AccessTools.DeclaredField(sectionsType, "plating"), "plating");
            view = Need(AccessTools.DeclaredField(pieceType, "View"), "View");
            owned = Need(AccessTools.DeclaredField(pieceType, "OwnedMeshes"), "OwnedMeshes");
            meshOwner = Need(AccessTools.DeclaredField(skin.Assembly.GetType(Space + "SectionMeshLifetime"), "Owned"), "Owned");
            seamOwn = Need(AccessTools.DeclaredField(seamType, "Own"), "Own");
            seamOther = Need(AccessTools.DeclaredField(seamType, "Other"), "Other");
            seamCap = Need(AccessTools.DeclaredField(seamType, "Cap"), "Cap");
            harmony.Patch(cut, prefix: new HarmonyMethod(typeof(ShipSections), nameof(Before)), postfix: new HarmonyMethod(typeof(ShipSections), nameof(After)));
            Plugin.Log.LogInfo("Undertow's ships are cut into sections once per class, while the first mission loads.");
            return true;
        }

        private static T Need<T>(T found, string name) where T : class => found ?? throw new MissingMemberException("Undertow", name);

        /// <summary>The work for the loading screen: read and cut one hull of each class.</summary>
        public static IEnumerable<bool> Steps()
        {
            Type kinds = Need(sectionsType.Assembly.GetType(Space + "SurfaceClass"), "SurfaceClass");
            foreach (object kind in (IEnumerable)Need(AccessTools.DeclaredField(kinds, "All"), "All").GetValue(null))
            {
                bool frigate = (string)AccessTools.DeclaredField(kinds, "Key").GetValue(kind) == "UT_Fathom";
                var hull = (GameObject)AccessTools.DeclaredField(kinds, "Hull").GetValue(kind);
                var sections = (GameObject)AccessTools.DeclaredField(kinds, "Sections").GetValue(kind);
                if (!hull || !sections || Finished.ContainsKey(frigate)) continue;

                // Nothing under an inactive object wakes up.
                var dock = new GameObject("Smooth Frames ship sections") { hideFlags = HideFlags.HideAndDontSave };
                dock.SetActive(false);
                try
                {
                    Transform ship = Object.Instantiate(hull, dock.transform, false).transform;
                    ship.localPosition = Vector3.zero;
                    ship.localRotation = Quaternion.identity;
                    ship.localScale = Vector3.one;
                    var given = new object[] { ship, (string)AccessTools.DeclaredField(kinds, "ArtFolder").GetValue(kind), 0 };
                    if ((int)readHull.Invoke(null, given) == 0) continue; // Undertow doesn't cut such a hull either
                    yield return true;

                    object stand = newSections.Invoke(new object[] { dock.transform, ship.gameObject });
                    var named = (IDictionary)pieces.GetValue(stand);
                    foreach (Transform section in sections.transform)
                    {
                        object piece = Activator.CreateInstance(pieceType, true);
                        view.SetValue(piece, Object.Instantiate(section.gameObject, dock.transform, false));
                        named.Add(section.name.Substring("Section_".Length), piece);
                    }
                    yield return true;
                    cut.Invoke(stand, new object[] { ship.GetComponentInChildren<LODGroup>(true), frigate });
                }
                finally { Object.Destroy(dock); }
                yield return true;
            }
        }

        private static bool Before(object __instance, LODGroup intactLods, bool frigate, out bool __state)
        {
            __state = false;
            try
            {
                var named = (IDictionary)pieces.GetValue(__instance);
                if (!Finished.TryGetValue(frigate, out Cut done))
                {
                    // Only a ship that has all its sections can stand for the others.
                    __state = named.Values.Cast<object>().All(piece => (GameObject)view.GetValue(piece));
                    return true;
                }
                if (!Fits(done, named, intactLods)) return true;
                Give(__instance, named, done, intactLods);
                return false;
            }
            catch (Exception e)
            {
                Finished.Remove(frigate);
                __state = false;
                Plugin.Log.LogWarning("Undertow cuts this ship itself. " + e);
                return true; // Undertow begins by clearing away what is there
            }
        }

        private static void After(object __instance, LODGroup intactLods, bool frigate, bool __state)
        {
            if (!__state) return;
            try { Finished[frigate] = Keep((IDictionary)pieces.GetValue(__instance), (IList)seams.GetValue(__instance), intactLods); }
            catch (Exception e) { Plugin.Log.LogWarning("Undertow's ships are still cut one by one. " + e); }
        }

        private static List<(string, Mesh, Matrix4x4)>[] Describe(LODGroup lods)
        {
            Matrix4x4 toHull = lods.transform.worldToLocalMatrix;
            return lods.GetLODs().Select(level => level.renderers
                .Select(r => (r.name, r.GetComponent<MeshFilter>().sharedMesh, toHull * r.localToWorldMatrix)).ToList()).ToArray();
        }

        private static bool Fits(Cut done, IDictionary named, LODGroup lods)
        {
            if (!done.Sections.SetEquals(named.Keys.Cast<string>()) || done.Models.Any(m => !m.Mesh)) return false;
            List<(string Name, Mesh Mesh, Matrix4x4 Place)>[] hull = Describe(lods);
            return hull.Length == done.Hull.Length && hull.Zip(done.Hull, (a, b) => a.Count == b.Count
                && a.Zip(b, (x, y) => x.Name == y.Name && x.Mesh == y.Mesh && Near(x.Place, y.Place)).All(same => same)).All(same => same);
        }

        /// <summary>A ship far from the middle of the map is placed to about a millimetre.</summary>
        private static bool Near(Matrix4x4 a, Matrix4x4 b)
        {
            for (int i = 0; i < 16; i++)
                if (!(Mathf.Abs(a[i] - b[i]) < (i < 12 ? 0.001f : 0.02f))) return false;
            return true;
        }

        /// <summary>Notes what Undertow has made, and takes the models over, so that they outlive the ship.</summary>
        private static Cut Keep(IDictionary named, IList joints, LODGroup lods)
        {
            var done = new Cut { Hull = Describe(lods), Sections = new HashSet<string>(named.Keys.Cast<string>()) };
            var names = new Dictionary<object, string>();
            var places = new Dictionary<Renderer, int>();
            foreach (DictionaryEntry entry in named)
            {
                names[entry.Value] = (string)entry.Key;
                LOD[] levels = ((GameObject)view.GetValue(entry.Value)).GetComponent<LODGroup>().GetLODs();
                for (int level = 0; level < levels.Length; level++)
                    foreach (Renderer r in levels[level].renderers)
                    {
                        places[r] = done.Models.Count;
                        done.Models.Add(new Model { Section = (string)entry.Key, Name = r.name, Level = level, Mesh = r.GetComponent<MeshFilter>().sharedMesh, End = r.name.StartsWith("Cap_", StringComparison.Ordinal) });
                    }
            }
            foreach (object joint in joints)
                done.Seams.Add((names[seamOwn.GetValue(joint)], names[seamOther.GetValue(joint)], places[(Renderer)seamCap.GetValue(joint)]));

            foreach (object piece in named.Values)
            {
                var mine = (IDictionary)owned.GetValue(piece);
                foreach (object owner in mine.Values) meshOwner.SetValue(owner, null);
                mine.Clear();
            }
            return done;
        }

        /// <summary>What Undertow's method does, with the finished models.</summary>
        private static void Give(object ship, IDictionary named, Cut done, LODGroup lods)
        {
            var joints = (IList)seams.GetValue(ship);
            joints.Clear();
            foreach (object piece in named.Values)
            {
                letGo.Invoke(null, new[] { piece });
                var shown = (GameObject)view.GetValue(piece);
                if (!shown) continue;
                foreach (Renderer r in shown.GetComponentsInChildren<Renderer>(true)) r.forceRenderingOff = true;
            }

            LOD[] hull = lods.GetLODs();
            var made = new Renderer[done.Models.Count];
            for (int level = 0; level < hull.Length; level++)
            {
                var skins = new List<Material>();
                foreach (Renderer r in hull[level].renderers)
                {
                    if (IsFitting(r.name)) continue;
                    Material[] own = r.sharedMaterials;
                    int count = r.GetComponent<MeshFilter>().sharedMesh.subMeshCount;
                    for (int i = 0; i < count; i++)
                        if (!skins.Contains(own[i])) skins.Add(own[i]);
                    if (count > 0 && !(Material)plating.GetValue(ship) && r.name.EndsWith("_hull", StringComparison.Ordinal)) plating.SetValue(ship, own[0]);
                }
                var inside = (Material)structure.GetValue(ship);
                var outside = (Material)plating.GetValue(ship);
                Material[] shell = skins.ToArray(), end = { inside ? inside : (Material)interior.Invoke(null, null), outside ? outside : skins[0] };
                for (int i = 0; i < made.Length; i++)
                {
                    Model model = done.Models[i];
                    if (model.Level != level) continue;
                    var parent = (GameObject)view.GetValue(named[model.Section]);
                    if (parent) made[i] = Put(model, parent, model.End ? end : shell);
                }
            }
            foreach (DictionaryEntry entry in named)
            {
                var shown = (GameObject)view.GetValue(entry.Value);
                if (!shown) continue;
                LODGroup group = shown.GetComponent<LODGroup>();
                LOD[] levels = group.GetLODs();
                for (int level = 0; level < hull.Length; level++)
                    levels[level].renderers = made.Where((r, i) => r && done.Models[i].Level == level && done.Models[i].Section == (string)entry.Key).ToArray();
                group.SetLODs(levels);
                group.RecalculateBounds();
            }
            foreach ((string own, string other, int cap) in done.Seams)
            {
                if (!made[cap]) continue;
                object joint = Activator.CreateInstance(seamType, true);
                seamOwn.SetValue(joint, named[own]);
                seamOther.SetValue(joint, named[other]);
                seamCap.SetValue(joint, made[cap]);
                joints.Add(joint);
            }
        }

        /// <summary>Parts that Undertow draws separately, such as missile hatches.</summary>
        private static bool IsFitting(string name) => (bool)fitting.Invoke(null, new object[] { name });

        private static Renderer Put(Model model, GameObject parent, Material[] materials)
        {
            var place = new GameObject(model.Name) { layer = parent.layer };
            place.transform.SetParent(parent.transform, false);
            place.AddComponent<MeshFilter>().sharedMesh = model.Mesh;
            MeshRenderer shown = place.AddComponent<MeshRenderer>();
            shown.sharedMaterials = materials;
            shown.forceRenderingOff = model.End;
            return shown;
        }
    }
}
