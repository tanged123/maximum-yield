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
    /// Makes a squadron's paint reach all of a jet that can be seen. NO Aces High paints the one livery sheet that the game's own
    /// aircraft have. Some mods hide the aircraft they were made from once it flies (KR-44, F-35A), so the paint and the emblems
    /// go to the hidden one. Some have no livery sheet (X-02S, CFA-44, Su-35S, JF-17) and get emblems only, some have a second one
    /// for the wings (KR-67-X2), and some lay their own paint over the material's (Su-34). For the first three this shows
    /// NO Aces High a copy of what can be seen, with all sheets on one, and puts the paint it makes on each surface.
    /// <see cref="LiveryOverlay"/> does the last. Other aircraft are left alone.
    /// </summary>
    internal static class VisibleSkin
    {
        /// <summary>A jet hides what is inside it in its first frames.</summary>
        private const int Settle = 3;
        /// <summary>Seconds for a livery to load, as long as NO Aces High waits.</summary>
        private const float Patience = 15f;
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
            harmony.Patch(mod.Cover, prefix: Own(nameof(BeforeCover)));
            SkinCopy.Wake = FarJets(AppDomain.CurrentDomain.GetAssemblies().Select(one => one.GetType("NO_OPT.Client.ClientPresentationManager")).FirstOrDefault(type => type != null));
        }

        /// <param name="sleeper">What switches far units off in NO_Optimisation, or null without that mod.</param>
        internal static Action<Aircraft> FarJets(Type sleeper)
        {
            if (sleeper == null) return _ => { };
            MethodInfo wake = AccessTools.DeclaredMethod(sleeper, "Wake", new[] { typeof(Unit) });
            if (wake != null) return (Action<Unit>)Delegate.CreateDelegate(typeof(Action<Unit>), wake);
            log.LogWarning("NO_Optimisation switches far aircraft off in another way, so some aces that arrive far away get emblems only.");
            return _ => { };
        }

        /// <summary>Everything used of NO Aces High here. Throws if an update renamed something, and then nothing is changed.</summary>
        internal sealed class Members
        {
            internal readonly MethodInfo Dress, GetAirframe, Read, Print, Hang, Cover, ReadBack;
            internal readonly FieldInfo Dressed, Skin, SkinNames, Design, DesignSurface, Recipe, Style, Base, Belly;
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
                Dress = Method(forge, "Dress"); GetAirframe = Method(forge, "GetAirframe"); Hang = Method(forge, "Hang"); Cover = Method(forge, "Cover"); ReadBack = Method(forge, "ReadBack");
                Read = Method(surface, "Read"); Print = Method(surface, "Print");
                Dressed = Field(forge, "Dressed"); Skin = Field(made, "Skin"); SkinNames = Field(made, "SkinNames"); Design = Field(made, "Design");
                Recipe = Field(design, "Recipe"); DesignSurface = Field(design, "Surface"); Style = Field(Find("LiveryRecipe"), "Style"); Base = Field(style, "Base"); Belly = Field(style, "Belly");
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
            // The mods lay their own paint over a jet once its livery is there.
            var livery = aircraft == null ? null : aircraft.GetComponentInChildren<LiveryBehaviour>(true);
            for (float until = Time.unscaledTime + Patience; livery != null && livery.IsLoading && Time.unscaledTime < until;) yield return null;
            yield return null;
            SkinCopy copy = null;
            Dictionary<Renderer, string> liveries = null;
            if (aircraft != null && !Try(() =>
            {
                copy = CopyFor(aircraft);
                if (copy != null && copy.Liveries) liveries = copy.LiveriesOn(aircraft);
            })) yield break;
            yield return dress;
            if (aircraft != null) Try(() => PutOn(aircraft, copy, liveries));
        }

        private static SkinCopy CopyFor(Aircraft aircraft)
        {
            GameObject made = aircraft.definition.unitPrefab;
            if (copies.TryGetValue(made, out SkinCopy known)) return known;
            // Something hides the whole jet right now. That says nothing about its kind, so the next one is looked at again.
            if (SkinCopy.Seen(aircraft).Count == 0)
            {
                log.LogWarning($"{aircraft.definition.unitName}: no part of an ace's jet is drawn, so its paint goes on as NO Aces High does it.");
                return null;
            }
            Trouble trouble = SkinCopy.TroubleWith(aircraft);
            SkinCopy copy = trouble == Trouble.None ? null : new SkinCopy(aircraft, trouble);
            if (copy != null)
                log.LogInfo($"{aircraft.definition.unitName} {Reason(trouble)}: aces' paint and emblems go on the {copy.Pieces.Count} parts that show, from {copy.Sheets.Count} sheets.");
            return copies[made] = copy;
        }

        private static string Reason(Trouble trouble) => trouble switch
        {
            Trouble.HidesItsOwn => "hides the aircraft it was made from",
            Trouble.NoLiveries => "has a skin without the game's liveries",
            _ => "has more than one livery sheet",
        };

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
                Vector2[] at = mod.Corners.Select(corner => (Vector2)corner.GetValue(triangle)).ToArray();
                Vector2 away = SkinSheets.Away(at[0], at[1], at[2]);
                for (int i = 0; i < at.Length; i++) mod.Corners[i].SetValue(triangle, layout.Place(sheet, at[i] - away));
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
            if (!copies.TryGetValue(a.definition.unitPrefab, out SkinCopy copy) || copy == null)
            {
                Try(() => FollowShapes(a, (Array)mod.Renderers.GetValue(s)));
                return;
            }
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

        /// <summary>
        /// Some jets show a simpler shape from afar, which has another name than the one that was read. Aces arrive far away, so the
        /// mod would find no part for any emblem. Each part gets the name of the shape that it shows on this jet.
        /// </summary>
        private static void FollowShapes(Aircraft aircraft, Array pieces)
        {
            ILookup<string, MeshRenderer> surfaces = ByName(SkinCopy.All<MeshRenderer>(aircraft));
            foreach (object piece in pieces)
            {
                var known = Known(piece);
                string shown = ShapeNow(surfaces[known.Name], known.Part, known.Shape, known.InPart);
                if (shown != known.Shape) mod.MeshName.SetValue(piece, shown);
            }
        }

        /// <summary>
        /// The mod paints the surfaces whose shape it knows by name, from a list made for the first jet of a flight. Jets of one flight
        /// can show different shapes, and one with none of the known ones kept its own paint. So each jet gets its own list.
        /// </summary>
        private static void BeforeCover(ref IEnumerable<Renderer> renderers, object made)
        {
            List<Renderer> all = renderers.ToList();
            renderers = all;
            Try(() =>
            {
                var pieces = (Array)mod.Renderers.GetValue(mod.DesignSurface.GetValue(mod.Design.GetValue(made)));
                mod.SkinNames.SetValue(made, NamesOn(all, pieces.Cast<object>().Select(Known)));
            });
        }

        /// <summary>The mod's names for the skin of a jet: each part with the shape that was read and the one that it shows now.</summary>
        internal static HashSet<string> NamesOn(IEnumerable<Renderer> jet, IEnumerable<(string Name, string Part, string Shape, Matrix4x4 InPart)> pieces)
        {
            ILookup<string, MeshRenderer> surfaces = ByName(jet.OfType<MeshRenderer>());
            return new HashSet<string>(pieces.SelectMany(piece => new[] { piece.Shape, ShapeNow(surfaces[piece.Name], piece.Part, piece.Shape, piece.InPart) }
                .Select(shape => piece.Name + "/" + Plain(shape))));
        }

        private static (string Name, string Part, string Shape, Matrix4x4 InPart) Known(object piece) =>
            ((string)mod.Name.GetValue(piece), (string)mod.Part.GetValue(piece), (string)mod.MeshName.GetValue(piece), (Matrix4x4)mod.InPart.GetValue(piece));

        private static ILookup<string, MeshRenderer> ByName(IEnumerable<MeshRenderer> surfaces) => surfaces.Where(surface => surface != null).ToLookup(surface => surface.name);

        private static string Plain(string shape) => shape.Replace(" Instance", "");

        /// <summary>The name of the shape that a part shows now, or the wanted one if it is there or nothing fits.</summary>
        /// <param name="surfaces">Everything on the jet with the part's name.</param>
        internal static string ShapeNow(IEnumerable<MeshRenderer> surfaces, string part, string wanted, Matrix4x4 inPart)
        {
            var found = new List<(string Shape, MeshRenderer Surface, UnitPart Part)>();
            foreach (MeshRenderer surface in surfaces)
            {
                MeshFilter filter = surface.GetComponent<MeshFilter>();
                UnitPart holder = surface.GetComponentInParent<UnitPart>(true);
                if (filter == null || filter.sharedMesh == null || (holder != null && holder.name != part)) continue;
                if (Plain(filter.sharedMesh.name) == Plain(wanted)) return wanted;
                found.Add((filter.sharedMesh.name, surface, holder));
            }
            if (found.Count == 0) return wanted;
            return found.Count == 1 ? found[0].Shape : found.OrderBy(one => Away(one.Surface, one.Part)).First().Shape;

            float Away(MeshRenderer surface, UnitPart holder) => holder == null ? float.MaxValue
                : ((Vector3)(holder.transform.worldToLocalMatrix * surface.transform.localToWorldMatrix).GetColumn(3) - (Vector3)inPart.GetColumn(3)).sqrMagnitude;
        }

        private static void PutOn(Aircraft aircraft, SkinCopy copy, Dictionary<Renderer, string> liveries)
        {
            object made = ((IDictionary)mod.Dressed.GetValue(null))[aircraft];
            var skin = made == null ? null : (Texture2D)mod.Skin.GetValue(made);
            if (skin == null) return;
            if (copy == null)
            {
                LiveryOverlay.Wear(aircraft, SkinCopy.All<Renderer>(aircraft).Where(surface => Shows(surface, skin)).ToDictionary(surface => surface, _ => skin), true, log);
                return;
            }
            if (copy.Layout == null) return;
            object style = mod.Style.GetValue(mod.Recipe.GetValue(mod.Design.GetValue(made)));
            SquadronCoat.Wear(aircraft, copy, liveries, skin, (Color)mod.Base.GetValue(style), (Color)mod.Belly.GetValue(style), log);
        }

        /// <summary>True if NO Aces High put the paint in this surface's material. A mod's own can still lie over it.</summary>
        private static bool Shows(Renderer surface, Texture2D skin) =>
            surface.sharedMaterials.Any(material => material != null && material.HasProperty(LiveryOverlay.Livery) && material.GetTexture(LiveryOverlay.Livery) == skin);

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
