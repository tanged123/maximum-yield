using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using UnityEngine;

namespace AceTiers
{
    /// <summary>One part of a jet that can be seen, by a name that is the same on every jet of its kind.</summary>
    internal sealed class SkinPiece
    {
        internal MeshRenderer Surface;
        internal Mesh Shape;
        internal string Id;
    }

    /// <summary>Why NO Aces High can't paint a kind of jet as it is.</summary>
    internal enum Trouble
    {
        None,
        /// <summary>It hides the aircraft it was made from, and that one would get the paint.</summary>
        HidesItsOwn,
        /// <summary>Its skin has no place for the game's liveries, so it would get emblems only.</summary>
        NoLiveries,
        /// <summary>Its skin has several sheets, such as one for the wings, and only the largest would be painted.</summary>
        SeveralSheets,
    }

    /// <summary>A copy of the parts of a flying jet that can be seen, laid out as on the jet. It is never shown.</summary>
    internal sealed class SkinCopy
    {
        private const string Livery = LiveryOverlay.Livery, Picture = "_BaseMap";
        /// <summary>Glass and other see-through things are drawn after this.</summary>
        private const int Solid = 2500;
        /// <summary>A sheet with a smaller share of the surface than this is for a rail or a lamp and keeps its paint.</summary>
        private const float Smallest = 0.02f;
        /// <summary>Of the surface. A second sheet with less is a nozzle's or a pod's, and NO Aces High takes a livery with less for no skin.</summary>
        private const float Second = 0.1f, Skin = 0.12f;
        private const string Cutout = "_ALPHATEST_ON", MarkName = "NOAH mark";
        /// <summary>Parts that NO Aces High doesn't take for skin either.</summary>
        private static readonly string[] Inside = { "cockpit", "seat", "pilot", "gear", "wheel", "tire", "strut", "glass", "canopy", "nozzle", "deck", "pylon", "weapon" };
        /// <summary>In the names of materials and pictures that belong inside a jet. The same words in a part's name can mean its skin.</summary>
        private static readonly string[] Structure = { "structure", "mechanical", "interior", "metal", "honeycomb" };
        private static readonly MaterialPropertyBlock own = new MaterialPropertyBlock();

        internal readonly GameObject Root;
        /// <summary>Every picture on a fair share of the surface, and which part has which.</summary>
        internal readonly List<Texture> Sheets;
        internal readonly Dictionary<string, int> SheetOf;
        /// <summary>The sheets that get the squadron's paint. Null until the shape was read.</summary>
        internal SkinSheets Layout;
        internal readonly List<SkinPiece> Pieces;
        internal readonly string Print;
        /// <summary>The copy's name of each of the mod's parts, which carry the names of the jet that was dressed last.</summary>
        internal readonly ConditionalWeakTable<object, string> Ids = new ConditionalWeakTable<object, string>();
        internal object Airframe;
        internal bool Busy;
        /// <summary>The jet's skin has the game's livery shader. Otherwise it has its mod's materials.</summary>
        internal readonly bool Liveries;

        internal SkinCopy(Aircraft aircraft, Trouble trouble)
        {
            Liveries = trouble == Trouble.SeveralSheets;
            List<SkinPiece> seen = Seen(aircraft);
            Pieces = Named(seen).Values.OrderBy(piece => piece.Id, StringComparer.Ordinal).ToList();
            Sheets = SheetsOf(seen, Liveries, trouble != Trouble.HidesItsOwn).Select(sheet => sheet.Sheet).OrderBy(sheet => sheet.name, StringComparer.Ordinal).ToList();
            SheetOf = Pieces.Where(piece => Sheets.Contains(Sheet(piece.Surface, Liveries))).ToDictionary(piece => piece.Id, piece => Sheets.IndexOf(Sheet(piece.Surface, Liveries)));
            Material one = trouble == Trouble.HidesItsOwn ? null : OneLivery();
            Root = new GameObject("Ace Tiers copy of " + aircraft.definition.unitName);
            Root.SetActive(false);
            UnityEngine.Object.DontDestroyOnLoad(Root);
            Matrix4x4 toJet = aircraft.transform.worldToLocalMatrix;
            ulong print = 14695981039346656037UL;
            foreach (SkinPiece piece in Pieces)
            {
                var part = new GameObject(piece.Id);
                part.transform.SetParent(Root.transform, false);
                Matrix4x4 at = toJet * piece.Surface.transform.localToWorldMatrix;
                part.transform.localPosition = at.GetColumn(3);
                part.transform.localRotation = at.rotation;
                part.transform.localScale = at.lossyScale;
                part.AddComponent<MeshFilter>().sharedMesh = piece.Shape;
                part.AddComponent<MeshRenderer>().sharedMaterials = one != null && SheetOf.ContainsKey(piece.Id) ? new[] { one } : piece.Surface.sharedMaterials;
                foreach (char letter in $"{piece.Id}/{piece.Shape.vertexCount};") print = (print ^ letter) * 1099511628211UL;
            }
            Print = print.ToString("x16");
        }

        /// <summary>
        /// One material for all of the skin. NO Aces High takes everything for skin that has the same livery as the largest part. Of
        /// a jet without liveries it would leave out the parts that are named after the cockpit or the gear bays.
        /// </summary>
        private Material OneLivery()
        {
            Material like = Liveries ? Pieces.First(piece => SheetOf.ContainsKey(piece.Id)).Surface.sharedMaterial : GameSkin();
            if (like == null) return null;
            var one = new Material(like) { name = "Ace Tiers skin" };
            one.SetTexture(Livery, Sheets[0]);
            return one;
        }

        /// <summary>Any material with the game's livery shader. It is only read, never shown.</summary>
        internal static Func<Material> GameSkin = () => Encyclopedia.i.aircraft.Where(jet => jet != null && jet.unitPrefab != null)
            .SelectMany(jet => jet.unitPrefab.GetComponentsInChildren<MeshRenderer>(true)).Select(surface => surface.sharedMaterial)
            .FirstOrDefault(material => material != null && material.HasProperty(Livery));

        /// <summary>The paint sheets of one jet. Two jets of a kind can wear different liveries of their mod.</summary>
        internal Dictionary<Texture, int> On(Aircraft aircraft)
        {
            var sheets = new Dictionary<Texture, int>();
            foreach (KeyValuePair<string, SkinPiece> piece in Named(Seen(aircraft)))
            {
                Texture sheet = Sheet(piece.Value.Surface, false);
                int place = Layout.SheetOf(piece.Key);
                if (sheet != null && place >= 0) sheets[sheet] = place;
            }
            return sheets;
        }

        /// <summary>
        /// The sheet of every surface with the game's livery, by the name of a part that has it. To be asked before NO Aces High
        /// paints: afterwards the materials of all sheets can show the same picture.
        /// </summary>
        internal Dictionary<Renderer, string> LiveriesOn(Aircraft aircraft)
        {
            var parts = new Dictionary<Texture, string>();
            foreach (KeyValuePair<string, SkinPiece> piece in Named(Seen(aircraft)))
                if (SheetOf.ContainsKey(piece.Key) && Sheet(piece.Value.Surface, true) is Texture sheet && sheet != null && !parts.ContainsKey(sheet)) parts.Add(sheet, piece.Key);
            var on = new Dictionary<Renderer, string>();
            foreach (Renderer surface in All<Renderer>(aircraft))
                if (Sheet(surface, true) is Texture sheet && sheet != null && parts.TryGetValue(sheet, out string part)) on.Add(surface, part);
            return on;
        }

        internal static Trouble TroubleWith(Aircraft aircraft)
        {
            if (HidesItsOwn(aircraft)) return Trouble.HidesItsOwn;
            List<SkinPiece> seen = Seen(aircraft);
            float all = seen.Sum(piece => Extent(piece.Surface));
            float liveries = seen.Where(piece => Sheet(piece.Surface, true) != null).Sum(piece => Extent(piece.Surface));
            if (liveries <= all * Skin) return SheetsOf(seen, false, true).Count > 0 ? Trouble.NoLiveries : Trouble.None;
            return SheetsOf(seen, true, true).Count(sheet => sheet.Share >= Second) > 1 ? Trouble.SeveralSheets : Trouble.None;
        }

        /// <summary>True if most of what wears the game's livery isn't drawn, and something else is.</summary>
        private static bool HidesItsOwn(Aircraft aircraft)
        {
            Wake(aircraft);
            float shown = 0f, hidden = 0f;
            foreach (MeshRenderer surface in All(aircraft))
            {
                if (Shape(surface) == null || !surface.sharedMaterials.Any(m => m != null && m.HasProperty(Livery) && m.GetTexture(Livery) != null)) continue;
                if (surface.forceRenderingOff) hidden += Extent(surface);
                else if (surface.enabled && surface.gameObject.activeInHierarchy) shown += Extent(surface);
            }
            return hidden > shown && SheetsOf(Seen(aircraft), false, false).Count > 0;
        }

        /// <summary>
        /// Draws a far jet again. NO_Optimisation switches off every part of aircraft more than 15 km from the camera, where aces
        /// arrive, and then a jet looks as if it had no skin at all. It switches a far jet off again by itself within half a second.
        /// </summary>
        internal static Action<Aircraft> Wake = _ => { };

        /// <summary>Solid parts that are drawn now, without weapons.</summary>
        internal static List<SkinPiece> Seen(Aircraft aircraft)
        {
            Wake(aircraft);
            var pylons = new HashSet<Transform>();
            if (aircraft.weaponManager != null && aircraft.weaponManager.hardpointSets != null)
                foreach (Hardpoint point in aircraft.weaponManager.hardpointSets.Where(set => set?.hardpoints != null).SelectMany(set => set.hardpoints))
                    if (point != null && point.transform != null) pylons.Add(point.transform);
            var pieces = new List<SkinPiece>();
            foreach (MeshRenderer surface in All(aircraft))
            {
                if (!surface.enabled || surface.forceRenderingOff || !surface.gameObject.activeInHierarchy || surface.name == MarkName) continue;
                Mesh shape = Shape(surface);
                Material material = surface.sharedMaterial;
                if (shape == null || material == null || material.renderQueue > Solid || material.IsKeywordEnabled(Cutout) || Carried(surface.transform, aircraft.transform, pylons)) continue;
                pieces.Add(new SkinPiece { Surface = surface, Shape = shape, Id = $"{surface.transform.parent?.name} {surface.name} {shape.name}" });
            }
            return pieces;
        }

        /// <summary>By name. Parts that can't be told apart are left out, because a mark could land on the wrong one.</summary>
        internal static Dictionary<string, SkinPiece> Named(List<SkinPiece> pieces) =>
            pieces.GroupBy(piece => piece.Id).Where(same => same.Count() == 1).ToDictionary(same => same.Key, same => same.First());

        /// <summary>The picture with a surface's paint, or null if it has none of the asked kind.</summary>
        /// <param name="liveries">Look for the game's livery. Otherwise for the picture of a material without a place for one.</param>
        internal static Texture Sheet(Renderer surface, bool liveries)
        {
            Material material = surface.sharedMaterial;
            if (!liveries) return Sheet(material);
            if (material == null || !material.HasProperty(Livery)) return null;
            return Laid(surface, 0) ?? material.GetTexture(Livery);
        }

        internal static Texture Sheet(Material material) =>
            material == null || material.HasProperty(Livery) || !material.HasProperty(Picture) ? null : material.GetTexture(Picture);

        /// <summary>The livery that a mod laid over one surface. It hides the one in the material, which NO Aces High paints.</summary>
        internal static Texture Laid(Renderer surface, int slot)
        {
            if (!surface.HasPropertyBlock()) return null;
            surface.GetPropertyBlock(own, slot);
            if (own.isEmpty) surface.GetPropertyBlock(own);
            Texture laid = own.GetTexture(Livery);
            return laid != null ? laid : null;
        }

        /// <summary>Of the jet and of its parts, which the game takes out of it when they are close to the camera.</summary>
        internal static IEnumerable<T> All<T>(Aircraft aircraft) where T : Renderer =>
            aircraft.GetComponentsInChildren<T>(true).Concat((aircraft.partLookup ?? new List<UnitPart>()).Where(part => part != null).SelectMany(part => part.GetComponentsInChildren<T>(true))).Distinct();

        private static IEnumerable<MeshRenderer> All(Aircraft aircraft) => All<MeshRenderer>(aircraft);

        /// <param name="careful">Leave out a sheet whose own name says that it isn't skin, such as the cockpit's.</param>
        private static List<(Texture Sheet, float Share)> SheetsOf(List<SkinPiece> pieces, bool liveries, bool careful)
        {
            var skin = pieces.Where(piece => Sheet(piece.Surface, liveries) is Texture sheet && sheet != null && !IsInside(piece.Id)
                && !(careful && new[] { sheet.name, piece.Surface.sharedMaterial.name }.Any(name => IsInside(name) || Has(name, Structure)))).ToList();
            float all = skin.Sum(piece => Extent(piece.Surface));
            return skin.GroupBy(piece => Sheet(piece.Surface, liveries)).Select(group => (Sheet: group.Key, Share: group.Sum(piece => Extent(piece.Surface)) / all))
                .Where(sheet => sheet.Share >= Smallest).OrderByDescending(sheet => sheet.Share).Take(16).ToList();
        }

        private static bool IsInside(string name) => Has(name, Inside);
        private static bool Has(string name, string[] words) => words.Any(word => name.IndexOf(word, StringComparison.OrdinalIgnoreCase) >= 0);

        private static bool Carried(Transform thing, Transform jet, HashSet<Transform> pylons)
        {
            for (Transform at = thing; at != null && at != jet; at = at.parent)
                if (pylons.Contains(at)) return true;
            return false;
        }

        /// <summary>A mod can show a simpler shape from afar. The F-35A keeps the full one beside it.</summary>
        private static Mesh Shape(MeshRenderer surface)
        {
            MeshFilter filter = surface.GetComponent<MeshFilter>();
            if (filter == null || filter.sharedMesh == null) return null;
            Component levels = surface.GetComponent("Lod");
            return levels != null && levels.GetType().GetField("full", BindingFlags.Instance | BindingFlags.Public)?.GetValue(levels) is Mesh full && full != null ? full : filter.sharedMesh;
        }

        private static float Extent(MeshRenderer surface) => Vector3.Scale(Shape(surface).bounds.size, surface.transform.lossyScale).sqrMagnitude;
    }
}
