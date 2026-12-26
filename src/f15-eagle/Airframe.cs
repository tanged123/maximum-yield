using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using F15exMtd;
using HarmonyLib;
using UnityEngine;
using UnityEngine.Rendering;

namespace F15Eagle
{
    /// <summary>
    /// The visible and physical airframe. The F-15EX/MTD's canards and conformal tanks are parts of their own with nothing
    /// attached to them, so those that an aircraft doesn't have go entirely, with their lift, drag, armour and fuel. All other
    /// parts keep their physics, hinges and scripts, and get the new model's shape.
    /// </summary>
    internal sealed class Airframe
    {
        private static readonly AccessTools.FieldRef<Aircraft, Renderer[]> Inside = AccessTools.FieldRefAccess<Aircraft, Renderer[]>("cockpitRenderers");
        private static readonly AccessTools.FieldRef<Aircraft, Renderer[]> Outside = AccessTools.FieldRefAccess<Aircraft, Renderer[]>("exteriorRenderers");
        private static readonly AccessTools.FieldRef<Canopy, Renderer[]> Glass = AccessTools.FieldRefAccess<Canopy, Renderer[]>("glassRenderers");
        private static readonly AccessTools.FieldRef<UnitPart, DamageMaterial> Damage = AccessTools.FieldRefAccess<UnitPart, DamageMaterial>("damageMaterial");
        private static readonly AccessTools.FieldRef<VaporEffect, VaporEmitter[]> Emitters = AccessTools.FieldRefAccess<VaporEffect, VaporEmitter[]>("emitters");
        private static readonly AccessTools.FieldRef<F15Vapor, AeroPart[]> VaporParts = AccessTools.FieldRefAccess<F15Vapor, AeroPart[]>("mountedParts");
        private static readonly AccessTools.FieldRef<F15CutFaces, AeroPart[]> CutOwners = AccessTools.FieldRefAccess<F15CutFaces, AeroPart[]>("owners");
        private static readonly AccessTools.FieldRef<F15CutFaces, AeroPart[]> CutNeighbours = AccessTools.FieldRefAccess<F15CutFaces, AeroPart[]>("neighbours");
        private static readonly AccessTools.FieldRef<F15CutFaces, int[]> CutStarts = AccessTools.FieldRefAccess<F15CutFaces, int[]>("neighbourStarts");
        private static readonly AccessTools.FieldRef<F15CutFaces, int[]> CutCounts = AccessTools.FieldRefAccess<F15CutFaces, int[]>("neighbourCounts");
        private static readonly AccessTools.FieldRef<F15CutFaces, MeshRenderer[]> CutSurfaces = AccessTools.FieldRefAccess<F15CutFaces, MeshRenderer[]>("surfaces");
        private static readonly FieldInfo Lights = AccessTools.Field(typeof(NavLights), "navLights");
        private static readonly FieldInfo LightObjects = AccessTools.Field(Lights.FieldType.GetElementType(), "objects");
        private static readonly FieldInfo LightRenderer = AccessTools.Field(Lights.FieldType.GetElementType(), "renderer");

        /// <summary>Gear doors that also show while the gear is up. The model has the others in both poses.</summary>
        private static readonly HashSet<string> Doors = new HashSet<string> { "LandingGear_17", "LandingGear_18", "LandingGear_21", "LandingGear_24" };

        private readonly Aircraft aircraft;
        private readonly Variant variant;
        private readonly Dictionary<string, AeroPart> parts;

        internal Airframe(Aircraft aircraft, Variant variant)
        {
            this.aircraft = aircraft;
            this.variant = variant;
            parts = PartsOf(aircraft);
        }

        /// <summary>
        /// Canards, and the conformal tanks where the aircraft has none. The mod kept the names these parts have on the game's
        /// KR-67.
        /// </summary>
        internal static string[] Surplus(Variant variant) =>
            variant.HasTanks ? new[] { "wingRoot_L", "wingRoot_R" } : new[] { "wingRoot_L", "wingRoot_R", "wing2_FL", "wing2_FR" };

        /// <summary>All parts by name. The one that carries the others is the aircraft itself and goes by "$".</summary>
        internal static Dictionary<string, AeroPart> PartsOf(Aircraft aircraft) => aircraft.GetComponentsInChildren<AeroPart>(true)
            .ToDictionary(part => part.transform == aircraft.transform ? "$" : part.name, StringComparer.Ordinal);

        /// <summary>True for a piece of the model that this aircraft wears.</summary>
        internal static bool Wears(Variant variant, Model.Piece piece) => variant.HasTanks || piece.Pivot != "pods" && !piece.Part.StartsWith("wing2_F", StringComparison.Ordinal);

        /// <summary>Takes off the parts that neither aircraft, or not this one, has.</summary>
        internal void TakeOff()
        {
            RemoveVapor();
            foreach (string name in Surplus(variant))
            {
                AeroPart part = Part(name);
                if (part.GetComponentsInChildren<UnitPart>(true).Length != 1) throw new InvalidOperationException($"{name} carries other parts");
                Remove(part.gameObject);
                parts.Remove(name);
            }
        }

        /// <summary>
        /// Replaces everything that shows from outside. The F-15EX's cockpit stays for the pilot's own view. The game switches
        /// between that and the pieces listed as the outside of the cockpit.
        /// </summary>
        internal Nozzles PutOn(Kit kit)
        {
            var ex = new ExModel(aircraft);
            int layer = StripBody();
            var shown = new List<(Model.Piece Piece, Mesh[] Meshes, MeshRenderer Renderer)>();

            // The model has its doors open and its wheels down, except for the pieces marked as closed.
            ex.MoveGear(1f);
            foreach ((Model.Piece piece, Mesh[] meshes) in kit.Pieces.Where(piece => !piece.Piece.Closed && Wears(variant, piece.Piece)))
                shown.Add((piece, meshes, Show(kit, piece, meshes[0], Holder(ex, piece), layer)));
            ex.MoveGear(0f);
            foreach ((Model.Piece piece, Mesh[] meshes) in kit.Pieces.Where(piece => piece.Piece.Closed))
                shown.Add((piece, meshes, Show(kit, piece, meshes[0], ex.Pivot(piece.Pivot), layer)));
            foreach ((Model.Piece piece, Mesh[] meshes, MeshRenderer open) in shown.Where(piece => piece.Piece.Closed || Doors.Contains(piece.Piece.Pivot ?? "")).ToArray())
            {
                GameObject holder = ex.ClosedDoors.FirstOrDefault(carrier => carrier.GetComponentInParent<AeroPart>(true) == Part(piece.Part))
                    ?? throw new InvalidOperationException($"no place for the closed doors of {piece.Part}");
                MeshRenderer closed = UnityEngine.Object.Instantiate(open, open.transform.parent, false);
                closed.name = open.name;
                closed.transform.SetParent(holder.transform, true);
                shown.Add((piece, meshes, closed));
            }

            Renderer[] skins = shown.Where(piece => piece.Piece.Sheet == "skin").Select(piece => (Renderer)piece.Renderer).ToArray();
            foreach (AeroPart part in parts.Values)
                if (Damage(part) != null) Damage(part).renderers = skins.Where(skin => skin.GetComponentInParent<AeroPart>(true) == part).ToList();
            aircraft.gameObject.AddComponent<Livery>().Set(skins, variant.Paint);

            Renderer[] canopy = Of(piece => piece.Pivot == "canopy");
            ex.CanopyOutside = canopy;
            Outside(aircraft) = canopy.Concat(Of(piece => piece.Part == "cockpit" && (piece.Sheet == "cockpit" || piece.Pivot == null && piece.Sheet == "glass"))).Distinct().ToArray();
            foreach (Canopy hatch in aircraft.GetComponentsInChildren<Canopy>(true))
                Glass(hatch) = Alive(Glass(hatch)).Concat(Outside(aircraft).Where(renderer => renderer.sharedMaterial.HasProperty("_Cracked_Amount"))).ToArray();
            Relight(Of(piece => piece.Pivot == "LandingGear_01" && piece.Sheet == "glass").Single());

            var swapped = shown.Where(piece => !IsNozzle(piece.Piece)).ToArray();
            Detail detail = aircraft.gameObject.AddComponent<Detail>();
            detail.Set(swapped.Select(piece => piece.Renderer.GetComponent<MeshFilter>()).ToArray(), swapped.SelectMany(piece => piece.Meshes).ToArray());
            return new Nozzles(detail, Nozzle("nozzle_L"), Nozzle("nozzle_R"));

            Renderer[] Of(Func<Model.Piece, bool> wanted) => shown.Where(piece => wanted(piece.Piece)).Select(piece => (Renderer)piece.Renderer).ToArray();

            (MeshFilter, Mesh[]) Nozzle(string part)
            {
                (_, Mesh[] meshes, MeshRenderer renderer) = shown.Single(piece => piece.Piece.Part == part);
                return (renderer.GetComponent<MeshFilter>(), meshes);
            }
        }

        internal static bool IsNozzle(Model.Piece piece) => piece.Part.StartsWith("nozzle_", StringComparison.Ordinal);

        /// <summary>What a piece hangs on.</summary>
        private Transform Holder(ExModel ex, Model.Piece piece) => piece.Pivot switch
        {
            null => Part(piece.Part).transform,
            "inside" => Part(piece.Part).transform,
            "pods" => Part(piece.Part).transform,
            "canopy" => ex.Canopy,
            _ => ex.Pivot(piece.Pivot)
        };

        /// <summary>Puts a piece where the model has it and lets it move with its holder from there.</summary>
        private MeshRenderer Show(Kit kit, Model.Piece piece, Mesh mesh, Transform holder, int layer)
        {
            var thing = new GameObject($"F15_{piece.Part}_{piece.Pivot ?? "skin"}_{piece.Sheet}") { layer = layer };
            thing.transform.SetParent(aircraft.transform, false);
            thing.transform.SetParent(holder, true);
            thing.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer renderer = thing.AddComponent<MeshRenderer>();
            bool glass = piece.Sheet == "glass";
            renderer.sharedMaterial = piece.Sheet == "skin" ? kit.Paint.Skins[variant.Paint] : !glass ? kit.Paint.Cockpit : piece.Pivot == "LandingGear_01" ? kit.LampGlass : kit.CanopyGlass;
            if (glass) renderer.shadowCastingMode = ShadowCastingMode.Off;
            return renderer;
        }

        /// <summary>Removes the F-15EX's body, wheels and outer cockpit, and says which layer they were on.</summary>
        private int StripBody()
        {
            var inside = new HashSet<Renderer>(Inside(aircraft));
            Renderer[] body = aircraft.GetComponentsInChildren<MeshRenderer>(true).Where(renderer => !inside.Contains(renderer) && ExModel.IsBody(renderer))
                .Concat(Outside(aircraft)).Where(renderer => renderer != null).Distinct().ToArray();
            if (body.Length < 50) throw new InvalidOperationException($"found only {body.Length} surfaces of the F-15EX's body");
            int layer = body[0].gameObject.layer;
            // Some lie under others and are gone by the time it's their turn.
            foreach (Renderer renderer in body)
                if (renderer != null) Remove(renderer.gameObject);
            F15Liveries liveries = aircraft.GetComponent<F15Liveries>();
            if (liveries != null) UnityEngine.Object.DestroyImmediate(liveries);
            return layer;
        }

        /// <summary>
        /// The game lights a lamp by changing its glass and switching on a beam and a glow. The nose wheel's lamps get the
        /// model's glass, and the glowing strips went with the old skin.
        /// </summary>
        private void Relight(Renderer noseLamp)
        {
            foreach (NavLights lights in aircraft.GetComponentsInChildren<NavLights>(true))
            {
                var left = new List<object>();
                foreach (object light in (Array)Lights.GetValue(lights))
                {
                    if (!Gone((UnityEngine.Object)LightRenderer.GetValue(light)))
                    {
                        left.Add(light);
                        continue;
                    }
                    GameObject[] beams = Alive((GameObject[])LightObjects.GetValue(light) ?? Array.Empty<GameObject>());
                    if (beams.Length == 0) continue;
                    LightObjects.SetValue(light, beams);
                    // Both lamps are one piece of glass, which only one of them may change.
                    LightRenderer.SetValue(light, noseLamp);
                    noseLamp = null;
                    left.Add(light);
                }
                Array all = Array.CreateInstance(Lights.FieldType.GetElementType(), left.Count);
                for (int i = 0; i < left.Count; i++) all.SetValue(left[i], i);
                Lights.SetValue(lights, all);
            }
        }

        /// <summary>
        /// Lists every reference on the aircraft that points at something taken off. The parts known to need care are
        /// cleaned up, so this should find nothing that matters, and says where to look if a new version adds something.
        /// </summary>
        internal void ReportLooseEnds()
        {
            var loose = new SortedDictionary<string, int>();
            foreach (MonoBehaviour script in aircraft.GetComponentsInChildren<MonoBehaviour>(true))
                if (script != null) Look(script, script.GetType().Name, 0);
            Plugin.Log.LogInfo(loose.Count == 0 ? $"Nothing on the {variant.Code} points at a removed piece." : $"{variant.Code}, left pointing at removed pieces: {string.Join(", ", loose.Select(place => $"{place.Key} ({place.Value})"))}");

            void Look(object holder, string path, int depth)
            {
                for (Type type = holder.GetType(); type != null && type != typeof(MonoBehaviour) && type != typeof(object); type = type.BaseType)
                    foreach (FieldInfo field in type.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                        Value(field.GetValue(holder), $"{path}.{field.Name}", depth);
            }

            void Value(object value, string path, int depth)
            {
                if (value is UnityEngine.Object thing)
                {
                    if (Gone(thing)) loose[path] = loose.TryGetValue(path, out int count) ? count + 1 : 1;
                }
                else if (value is IList list)
                {
                    if (!value.GetType().IsArray || !value.GetType().GetElementType().IsPrimitive)
                        foreach (object item in list) Value(item, path, depth);
                }
                // Small classes that the game stores inside its scripts, such as a joint or a lamp.
                else if (value != null && depth < 2 && value.GetType().IsDefined(typeof(SerializableAttribute), false) && value.GetType().Assembly != typeof(object).Assembly)
                    Look(value, path, depth + 1);
            }
        }

        /// <summary>True for a reference to a destroyed object, but not for one that was always empty.</summary>
        private static bool Gone(UnityEngine.Object thing) => !(thing is null) && thing == null;

        private AeroPart Part(string name) => parts.TryGetValue(name, out AeroPart part) ? part : throw new InvalidOperationException($"no part named {name}");

        private static void Remove(GameObject thing) => UnityEngine.Object.DestroyImmediate(thing);

        /// <summary>The mist over the canards. The mod pairs each emitter with the part it sits on, by position in two lists.</summary>
        private void RemoveVapor()
        {
            VaporEffect effect = aircraft.GetComponentInChildren<VaporEffect>(true);
            F15Vapor vapor = aircraft.GetComponent<F15Vapor>();
            if (effect == null || vapor == null) return;
            VaporEmitter[] emitters = Emitters(effect);
            AeroPart[] mounts = VaporParts(vapor);
            if (emitters.Length != mounts.Length) throw new InvalidOperationException("the vapour lists differ in length");
            int[] kept = Enumerable.Range(0, emitters.Length)
                .Where(i => emitters[i]?.particles == null || !emitters[i].particles.name.StartsWith("canardVapor", StringComparison.Ordinal)).ToArray();
            foreach (int i in Enumerable.Range(0, emitters.Length).Except(kept).ToArray()) Remove(emitters[i].particles.gameObject);
            Emitters(effect) = kept.Select(i => emitters[i]).ToArray();
            VaporParts(vapor) = kept.Select(i => mounts[i]).ToArray();
        }

        internal void CleanReferences()
        {
            Inside(aircraft) = Alive(Inside(aircraft));
            Outside(aircraft) = Alive(Outside(aircraft));
            foreach (AeroPart part in parts.Values)
            {
                Damage(part)?.renderers?.RemoveAll(renderer => renderer == null);
                if (part.Joints != null) part.Joints = part.Joints.Where(joint => joint != null && !Gone(joint.connectedPart) && !Gone(joint.tensor)).ToArray();
            }
            CloseCuts(aircraft.GetComponent<F15CutFaces>());
        }

        private static T[] Alive<T>(IEnumerable<T> things) where T : UnityEngine.Object => things.Where(thing => thing != null).ToArray();

        /// <summary>
        /// The broken edges that show when a neighbouring part is lost. A neighbour that isn't there would count as lost, so
        /// the canards and tanks leave these lists, and edges that faced only them go too.
        /// </summary>
        private static void CloseCuts(F15CutFaces cuts)
        {
            if (cuts == null) return;
            var owners = new List<AeroPart>();
            var neighbours = new List<AeroPart>();
            var starts = new List<int>();
            var counts = new List<int>();
            var surfaces = new List<MeshRenderer>();
            for (int i = 0; i < CutSurfaces(cuts).Length; i++)
            {
                MeshRenderer surface = CutSurfaces(cuts)[i];
                if (surface == null) continue;
                AeroPart[] left = CutNeighbours(cuts).Skip(CutStarts(cuts)[i]).Take(CutCounts(cuts)[i]).Where(part => part != null).ToArray();
                if (left.Length == 0)
                {
                    Remove(surface.gameObject);
                    continue;
                }
                owners.Add(CutOwners(cuts)[i]);
                surfaces.Add(surface);
                starts.Add(neighbours.Count);
                counts.Add(left.Length);
                neighbours.AddRange(left);
            }
            CutOwners(cuts) = owners.ToArray();
            CutNeighbours(cuts) = neighbours.ToArray();
            CutStarts(cuts) = starts.ToArray();
            CutCounts(cuts) = counts.ToArray();
            CutSurfaces(cuts) = surfaces.ToArray();
        }
    }
}
