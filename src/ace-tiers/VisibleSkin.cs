using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

namespace AceTiers
{
    /// <summary>
    /// Some mods build their aircraft around one of the game's and hide that one only once it flies, such as the KR-44 with a
    /// KR-67 inside. NO Aces High measures the aircraft before that. It then paints the hidden one, and hangs the emblems in the
    /// air where its wings and fins would be. This shows it a copy of what can really be seen on the first such jet of a flight,
    /// and puts the paint it makes on the visible surfaces, which don't use the game's livery shader. Other aircraft are left alone.
    /// </summary>
    internal static class VisibleSkin
    {
        /// <summary>A jet hides what is inside it in its first frames.</summary>
        private const int Settle = 3;
        private const int Samples = 6000;
        /// <summary>The KR-44's skin has 0.39 to 0.87 of its area in the open, the F-35A's bays have 0.07.</summary>
        private const float Openness = 0.2f;
        /// <summary>Metres. A ray starts just off the skin and ends well outside of any jet.</summary>
        private const float Near = 0.02f, Far = 60f;

        private static ManualLogSource log;
        private static Members mod;
        private static bool failed;

        /// <summary>What was found about each kind of aircraft. Null: it shows the shape it was made from.</summary>
        private static readonly Dictionary<GameObject, SkinCopy> copies = new Dictionary<GameObject, SkinCopy>();

        internal static void Apply(Harmony harmony, Assembly aces, ManualLogSource logger)
        {
            log = logger;
            mod = new Members(aces);
            HarmonyMethod Own(string name) => new HarmonyMethod(typeof(VisibleSkin), name);
            harmony.Patch(mod.Dress, postfix: Own(nameof(AfterDress)));
            harmony.Patch(mod.GetAirframe, postfix: Own(nameof(AfterGetAirframe)));
            harmony.Patch(mod.Read, prefix: Own(nameof(BeforeRead)));
            harmony.Patch(mod.Print, prefix: Own(nameof(BeforePrint)));
            harmony.Patch(mod.Hang, prefix: Own(nameof(BeforeHang)));
        }

        /// <summary>Everything used of NO Aces High here. Throws if an update renamed something, and then nothing is changed.</summary>
        internal sealed class Members
        {
            internal readonly MethodInfo Dress, GetAirframe, Read, Print, Hang, ReadBack;
            internal readonly FieldInfo Dressed, Skin, Design, Recipe, Style, Base, Belly;
            internal readonly FieldInfo Surface, DetailMap, DetailSize, Triangles, Renderers, FixedPaint;
            internal readonly FieldInfo Name, Part, MeshName, InPart, Owner;
            internal readonly FieldInfo[] Corners, Points;
            internal readonly PropertyInfo Rays;
            internal readonly MethodInfo Cast;
            private readonly MethodInfo clone = AccessTools.Method(typeof(object), "MemberwiseClone");

            internal Members(Assembly aces)
            {
                Type Find(string name) => aces.GetType("NOAcesHigh." + name, true);
                Type forge = Find("LiveryForge"), surface = Find("LiverySurface"), airframe = Find("LiveryAirframe"), design = Find("LiveryDesign");
                Type made = Nested(forge, "Made"), piece = Nested(surface, "Rend"), triangle = Nested(Find("LiveryMap"), "Tri"), style = Find("LiveryStyle");
                Dress = Method(forge, "Dress"); GetAirframe = Method(forge, "GetAirframe"); Hang = Method(forge, "Hang"); ReadBack = Method(forge, "ReadBack");
                Read = Method(surface, "Read"); Print = Method(surface, "Print");
                Dressed = Field(forge, "Dressed"); Skin = Field(made, "Skin"); Design = Field(made, "Design");
                Recipe = Field(design, "Recipe"); Style = Field(Find("LiveryRecipe"), "Style"); Base = Field(style, "Base"); Belly = Field(style, "Belly");
                Surface = Field(airframe, "Surface"); DetailMap = Field(airframe, "Detail"); DetailSize = Field(airframe, "DetailSize");
                Triangles = Field(surface, "Skin"); Renderers = Field(surface, "Renderers"); FixedPaint = Field(surface, "FixedPaint");
                Name = Field(piece, "Name"); Part = Field(piece, "Part"); MeshName = Field(piece, "MeshName"); InPart = Field(piece, "InPart");
                Owner = Field(triangle, "Rend");
                Points = new[] { Field(triangle, "A"), Field(triangle, "B"), Field(triangle, "C") };
                Rays = AccessTools.DeclaredProperty(surface, "Rays") ?? throw new MissingMemberException(surface.Name, "Rays");
                Cast = Method(Rays.PropertyType, "Cast");
                Corners = new[] { Field(triangle, "A0"), Field(triangle, "B0"), Field(triangle, "C0") };
            }

            internal object Copy(object thing) => clone.Invoke(thing, null);

            private static Type Nested(Type type, string name) => type.GetNestedType(name, AccessTools.all) ?? throw new TypeLoadException(type.Name + "." + name);
            private static MethodInfo Method(Type type, string name) => AccessTools.DeclaredMethod(type, name) ?? throw new MissingMethodException(type.Name, name);
            private static FieldInfo Field(Type type, string name) => AccessTools.DeclaredField(type, name) ?? throw new MissingFieldException(type.Name, name);
        }

        // ---- The hooks

        private static void AfterDress(Aircraft a, ref IEnumerator __result) => __result = Dressing(a, __result);

        private static IEnumerator Dressing(Aircraft aircraft, IEnumerator dress)
        {
            for (int frame = 0; frame < Settle; frame++) yield return null;
            SkinCopy copy = null;
            if (aircraft != null && !Try(() => copy = CopyFor(aircraft))) yield break;
            yield return dress;
            if (copy != null && aircraft != null) Try(() => PutOn(aircraft, copy));
        }

        private static SkinCopy CopyFor(Aircraft aircraft)
        {
            GameObject made = aircraft.definition.unitPrefab;
            if (copies.TryGetValue(made, out SkinCopy known)) return known;
            SkinCopy copy = SkinCopy.HidesItsOwn(aircraft) ? new SkinCopy(aircraft) : null;
            if (copy != null) log.LogInfo($"{aircraft.definition.unitName} hides the aircraft it was made from: aces' paint and emblems go on the {copy.Pieces.Count} parts that show.");
            return copies[made] = copy;
        }

        private static void BeforeRead(ref GameObject prefab)
        {
            if (prefab != null && copies.TryGetValue(prefab, out SkinCopy copy) && copy != null) prefab = copy.Root;
        }

        /// <summary>The mod keeps shapes on disk under this name, so it must not depend on how the jet was flying.</summary>
        private static bool BeforePrint(GameObject prefab, ref string __result)
        {
            SkinCopy copy = prefab == null ? null : copies.TryGetValue(prefab, out SkinCopy known) ? known : copies.Values.FirstOrDefault(c => c != null && c.Root == prefab);
            if (copy == null) return true;
            __result = copy.Print;
            return false;
        }

        private static void AfterGetAirframe(AircraftDefinition def, ref IEnumerator __result)
        {
            if (!copies.TryGetValue(def.unitPrefab, out SkinCopy copy) || copy == null) return;
            FieldInfo done = AccessTools.Field(__result.GetType(), "done");
            if (done == null) return;
            var answer = (Delegate)done.GetValue(__result);
            var caught = new Caught();
            done.SetValue(__result, Delegate.CreateDelegate(answer.GetType(), caught, typeof(Caught).GetMethod(nameof(Caught.Take))));
            __result = Paintable(__result, copy, caught, answer);
        }

        private sealed class Caught
        {
            internal object Airframe;
            public void Take(object airframe) => Airframe = airframe;
        }

        /// <summary>The mod only paints aircraft with the game's livery shader. This gives it one sheet to paint for all of the jet's own.</summary>
        private static IEnumerator Paintable(IEnumerator read, SkinCopy copy, Caught caught, Delegate answer)
        {
            yield return read;
            while (copy.Busy) yield return null;
            if (caught.Airframe != null && copy.Airframe == null)
            {
                copy.Busy = true;
                List<int> outer = null;
                Task<List<int>> look = Task.Run(() => Outer(mod, caught.Airframe, copy.SheetOf, copy.Sheets.Count));
                while (!look.IsCompleted) yield return null;
                if (!Try(() => outer = look.GetAwaiter().GetResult()) || outer.Count == 0)
                {
                    copy.Busy = false;
                    answer.DynamicInvoke(caught.Airframe);
                    yield break;
                }
                var layout = new SkinSheets(outer.Count, copy.SheetOf.Where(part => outer.Contains(part.Value)).ToDictionary(part => part.Key, part => outer.IndexOf(part.Value)));
                var pictures = new Color32[outer.Count][];
                for (int i = 0; i < pictures.Length; i++)
                {
                    int sheet = i;
                    yield return (IEnumerator)mod.ReadBack.Invoke(null, new object[] { copy.Sheets[outer[i]], layout.Tile, layout.Tile, (Action<Color32[]>)(picture => pictures[sheet] = picture) });
                }
                Task<object> work = Task.Run(() => Join(mod, caught.Airframe, layout, pictures));
                while (!work.IsCompleted) yield return null;
                if (Try(() => copy.Airframe = work.GetAwaiter().GetResult())) copy.Layout = layout;
                copy.Busy = false;
            }
            answer.DynamicInvoke(copy.Airframe ?? caught.Airframe);
        }

        /// <summary>The sheets that face the open air. The F-35A has one for the inside of its bays, which keeps its paint.</summary>
        internal static List<int> Outer(Members mod, object airframe, Dictionary<string, int> sheetOf, int count)
        {
            object surface = mod.Surface.GetValue(airframe), rays = mod.Rays.GetValue(surface);
            int[] sheets = ((Array)mod.Renderers.GetValue(surface)).Cast<object>().Select(piece => sheetOf.TryGetValue((string)mod.Name.GetValue(piece), out int sheet) ? sheet : -1).ToArray();
            var triangles = (IList)mod.Triangles.GetValue(surface);
            var open = new float[count];
            var all = new float[count];
            // A few thousand triangles tell enough.
            for (int i = 0; i < triangles.Count; i += Math.Max(1, triangles.Count / Samples))
            {
                object triangle = triangles[i];
                int sheet = sheets[(ushort)mod.Owner.GetValue(triangle)];
                if (sheet < 0) continue;
                Vector3[] at = mod.Points.Select(point => (Vector3)point.GetValue(triangle)).ToArray();
                Vector3 facing = Vector3.Cross(at[1] - at[0], at[2] - at[0]), middle = (at[0] + at[1] + at[2]) / 3f;
                float area = facing.magnitude;
                if (area <= 0f) continue;
                facing /= area;
                all[sheet] += area;
                if (Free(facing) || Free(-facing)) open[sheet] += area;

                bool Free(Vector3 way) => (float)mod.Cast.Invoke(rays, new object[] { middle, way, Near, Far, 0 }) >= Far;
            }
            return Enumerable.Range(0, count).Where(sheet => open[sheet] > all[sheet] * Openness).ToList();
        }

        /// <summary>The same shape with its paint sheets side by side on one large one.</summary>
        internal static object Join(Members mod, object airframe, SkinSheets layout, Color32[][] pictures)
        {
            object surface = mod.Copy(mod.Surface.GetValue(airframe));
            var pieces = ((Array)mod.Renderers.GetValue(surface)).Cast<object>().Select(mod.Copy).ToArray();
            int[] sheets = pieces.Select(piece => layout.SheetOf((string)mod.Name.GetValue(piece))).ToArray();
            var triangles = (IList)mod.Triangles.GetValue(surface);
            var moved = (IList)Activator.CreateInstance(triangles.GetType(), triangles.Count);
            foreach (object triangle in triangles)
            {
                int sheet = sheets[(ushort)mod.Owner.GetValue(triangle)];
                foreach (FieldInfo corner in mod.Corners) corner.SetValue(triangle, layout.Place(sheet, (Vector2)corner.GetValue(triangle)));
                moved.Add(triangle);
            }
            mod.Triangles.SetValue(surface, moved);
            var own = Array.CreateInstance(mod.Renderers.FieldType.GetElementType(), pieces.Length);
            Array.Copy(pieces, own, pieces.Length);
            mod.Renderers.SetValue(surface, own);
            mod.FixedPaint.SetValue(surface, false);

            object joined = mod.Copy(airframe);
            mod.Surface.SetValue(joined, surface);
            mod.DetailSize.SetValue(joined, layout.Size);
            mod.DetailMap.SetValue(joined, layout.Detail(pictures));
            return joined;
        }

        /// <summary>The mod looks for each part by its names on the jet at hand. The copy's are its own, so it gets this jet's first.</summary>
        private static void BeforeHang(Aircraft a, object s)
        {
            if (!copies.TryGetValue(a.definition.unitPrefab, out SkinCopy copy) || copy == null) return;
            Try(() =>
            {
                Dictionary<string, SkinPiece> here = SkinCopy.Named(SkinCopy.Seen(a));
                foreach (object piece in (Array)mod.Renderers.GetValue(s))
                {
                    if (!copy.Ids.TryGetValue(piece, out string id)) copy.Ids.Add(piece, id = (string)mod.Name.GetValue(piece));
                    if (!here.TryGetValue(id, out SkinPiece found)) continue;
                    UnitPart part = found.Surface.GetComponentInParent<UnitPart>(true);
                    mod.Name.SetValue(piece, found.Surface.name);
                    mod.MeshName.SetValue(piece, found.Surface.GetComponent<MeshFilter>().sharedMesh.name);
                    mod.Part.SetValue(piece, part != null ? part.name : "");
                    mod.InPart.SetValue(piece, part != null ? part.transform.worldToLocalMatrix * found.Surface.transform.localToWorldMatrix : Matrix4x4.identity);
                }
            });
        }

        private static void PutOn(Aircraft aircraft, SkinCopy copy)
        {
            object made = ((IDictionary)mod.Dressed.GetValue(null))[aircraft];
            var skin = made == null ? null : (Texture2D)mod.Skin.GetValue(made);
            if (skin == null || copy.Layout == null) return;
            object style = mod.Style.GetValue(mod.Recipe.GetValue(mod.Design.GetValue(made)));
            SquadronCoat.Wear(aircraft, copy, skin, (Color)mod.Base.GetValue(style), (Color)mod.Belly.GetValue(style), log);
        }

        private static bool Try(Action work)
        {
            try { work(); return true; }
            catch (Exception ex)
            {
                if (!failed) log.LogError("The paint of an ace's jet can't go on the parts that show: " + ex);
                failed = true;
                return false;
            }
        }
    }
}
