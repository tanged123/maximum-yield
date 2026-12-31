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

    /// <summary>A copy of the parts of a flying jet that can be seen, laid out as on the jet. It is never shown.</summary>
    internal sealed class SkinCopy
    {
        private static readonly int Livery = Shader.PropertyToID("_Livery"), Picture = Shader.PropertyToID("_BaseMap");
        /// <summary>Glass and other see-through things are drawn after this.</summary>
        private const int Solid = 2500;
        /// <summary>A sheet with a smaller share of the surface than this is for a rail or a lamp and keeps its paint.</summary>
        private const float Smallest = 0.02f;
        private const string Cutout = "_ALPHATEST_ON", MarkName = "NOAH mark";
        /// <summary>Parts that NO Aces High doesn't take for skin either.</summary>
        private static readonly string[] Inside = { "cockpit", "seat", "pilot", "gear", "wheel", "tire", "strut", "glass", "canopy", "nozzle", "deck", "pylon", "weapon" };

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

        internal SkinCopy(Aircraft aircraft)
        {
            List<SkinPiece> seen = Seen(aircraft);
            Pieces = Named(seen).Values.OrderBy(piece => piece.Id, StringComparer.Ordinal).ToList();
            Sheets = SheetsOf(seen);
            SheetOf = Pieces.Where(piece => Sheets.Contains(Sheet(piece.Surface.sharedMaterial))).ToDictionary(piece => piece.Id, piece => Sheets.IndexOf(Sheet(piece.Surface.sharedMaterial)));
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
                part.AddComponent<MeshRenderer>().sharedMaterials = piece.Surface.sharedMaterials;
                foreach (char letter in $"{piece.Id}/{piece.Shape.vertexCount};") print = (print ^ letter) * 1099511628211UL;
            }
            Print = print.ToString("x16");
        }

        /// <summary>The paint sheets of one jet. Two jets of a kind can wear different liveries of their mod.</summary>
        internal Dictionary<Texture, int> On(Aircraft aircraft)
        {
            var sheets = new Dictionary<Texture, int>();
            foreach (KeyValuePair<string, SkinPiece> piece in Named(Seen(aircraft)))
            {
                Texture sheet = Sheet(piece.Value.Surface.sharedMaterial);
                int place = Layout.SheetOf(piece.Key);
                if (sheet != null && place >= 0) sheets[sheet] = place;
            }
            return sheets;
        }

        /// <summary>True if most of what wears the game's livery isn't drawn, and something else is.</summary>
        internal static bool HidesItsOwn(Aircraft aircraft)
        {
            float shown = 0f, hidden = 0f;
            foreach (MeshRenderer surface in All(aircraft))
            {
                if (Shape(surface) == null || !surface.sharedMaterials.Any(m => m != null && m.HasProperty(Livery) && m.GetTexture(Livery) != null)) continue;
                if (surface.forceRenderingOff) hidden += Extent(surface);
                else if (surface.enabled && surface.gameObject.activeInHierarchy) shown += Extent(surface);
            }
            return hidden > shown && SheetsOf(Seen(aircraft)).Count > 0;
        }

        /// <summary>Solid parts that are drawn now, without weapons.</summary>
        internal static List<SkinPiece> Seen(Aircraft aircraft)
        {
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

        /// <summary>The picture with a surface's paint, or null if it has the game's livery or a plain colour.</summary>
        internal static Texture Sheet(Material material) =>
            material == null || material.HasProperty(Livery) || !material.HasProperty(Picture) ? null : material.GetTexture(Picture);

        /// <summary>Of the jet and of its parts, which the game takes out of it when they are close to the camera.</summary>
        internal static IEnumerable<T> All<T>(Aircraft aircraft) where T : Renderer =>
            aircraft.GetComponentsInChildren<T>(true).Concat((aircraft.partLookup ?? new List<UnitPart>()).Where(part => part != null).SelectMany(part => part.GetComponentsInChildren<T>(true))).Distinct();

        private static IEnumerable<MeshRenderer> All(Aircraft aircraft) => All<MeshRenderer>(aircraft);

        private static List<Texture> SheetsOf(List<SkinPiece> pieces)
        {
            var skin = pieces.Where(piece => Sheet(piece.Surface.sharedMaterial) != null && !Inside.Any(word => piece.Id.IndexOf(word, StringComparison.OrdinalIgnoreCase) >= 0)).ToList();
            float all = skin.Sum(piece => Extent(piece.Surface));
            return skin.GroupBy(piece => Sheet(piece.Surface.sharedMaterial)).Select(group => (Sheet: group.Key, Share: group.Sum(piece => Extent(piece.Surface)) / all))
                .Where(sheet => sheet.Share >= Smallest).OrderByDescending(sheet => sheet.Share).Take(16).Select(sheet => sheet.Sheet).OrderBy(sheet => sheet.name, StringComparer.Ordinal).ToList();
        }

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
