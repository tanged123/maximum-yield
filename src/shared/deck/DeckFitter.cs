using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using UnityEngine;
using UnityEngine.Rendering;

namespace MaximumYield.Shared.Deck;

/// <summary>
/// Puts an aircraft's own cockpit in the place of the one that it was copied with. The screens show what the game draws for the copied
/// aircraft, and the game's own scripts move the first stick and throttle. <see cref="DeckGauges"/> does the rest.
/// </summary>
internal static class DeckFitter
{
    private static readonly AccessTools.FieldRef<Cockpit, Renderer> Screen = AccessTools.FieldRefAccess<Cockpit, Renderer>("tacScreenRender");
    private static readonly AccessTools.FieldRef<TargetCam, Renderer> CameraScreen = AccessTools.FieldRefAccess<TargetCam, Renderer>("targetScreenRenderer");
    private static readonly AccessTools.FieldRef<Aircraft, Renderer[]> Inside = AccessTools.FieldRefAccess<Aircraft, Renderer[]>("cockpitRenderers");

    /// <summary>Moves these, all children of one part, so that the pilot's eye comes to where the cockpit was drawn for.</summary>
    internal static void Seat(Aircraft aircraft, DeckKit kit, IEnumerable<Transform> crew)
    {
        Vector3 shift = aircraft.transform.TransformPoint(Vector(kit.Data.Eye)) - ((Unit)aircraft).cockpitViewPoint.position;
        foreach (Transform thing in crew) thing.position += shift;
    }

    /// <summary>
    /// Builds the cockpit on this part and empties the copied one. What the pilot sees of the hull has to be added to the game's list
    /// by the caller, if it isn't seen from inside anyway.
    /// </summary>
    /// <param name="kept">What stays of the copied cockpit, such as a throttle where the author made none.</param>
    internal static Renderer[] Fit(Aircraft aircraft, Transform part, DeckKit kit, params Renderer[] kept)
    {
        Cockpit script = aircraft.GetComponentInChildren<Cockpit>(true);
        Renderer theirs = Screen(script);
        int layer = theirs.gameObject.layer;
        Material feed = theirs.sharedMaterial;
        foreach (Renderer old in Inside(aircraft).Append(theirs).Except(kept))
        {
            old.enabled = false;
            if (old.TryGetComponent(out MeshFilter filter)) filter.sharedMesh = null;
        }

        Transform deck = Child("own_cockpit", part);
        deck.SetPositionAndRotation(aircraft.transform.position, aircraft.transform.rotation);
        Transform[] movers = new Transform[kit.Data.Movers.Count];
        for (int i = 0; i < movers.Length; i++)
        {
            DeckData.Mover mover = kit.Data.Movers[i];
            // Its own axes are the aircraft's, so that a turn about the drawn line needs no further thought.
            Transform frame = Child(mover.Name + "_frame", mover.Parent < 0 ? deck : movers[mover.Parent]);
            frame.SetPositionAndRotation(aircraft.transform.TransformPoint(Vector(mover.At)), aircraft.transform.rotation);
            movers[i] = Child(mover.Name, frame);
        }
        Take(script, "joysticks", kit, movers, Drive.Stick);
        Take(script, "throttles", kit, movers, Drive.Throttle);

        var shown = new List<Renderer>();
        for (int i = 0; i < kit.Meshes.Length; i++)
        {
            DeckData.Piece piece = kit.Data.Pieces[i];
            DeckData.Finish finish = kit.Data.Finishes[piece.Finish];
            Transform thing = Child("own_cockpit_" + finish.Name, deck);
            if (piece.Mover >= 0) thing.SetParent(movers[piece.Mover], true);
            thing.gameObject.layer = layer;
            thing.gameObject.AddComponent<MeshFilter>().sharedMesh = kit.Meshes[i];
            MeshRenderer renderer = thing.gameObject.AddComponent<MeshRenderer>();
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.sharedMaterial = finish.Look == DeckData.Look.Screen ? feed : kit.Materials[piece.Finish];
            // The game shows these when somebody looks out of the cockpit, and hides them again afterwards.
            renderer.enabled = false;
            shown.Add(renderer);
        }

        Renderer[] Of(DeckData.Page page) => shown.Where((_, i) => kit.Data.Finishes[kit.Data.Pieces[i].Finish].Look == DeckData.Look.Screen && kit.Data.Pieces[i].Page == page).ToArray();
        Renderer[] camera = Of(DeckData.Page.WithCamera), plain = Of(DeckData.Page.WithoutCamera);
        Renderer main = plain.Concat(Of(DeckData.Page.Always)).FirstOrDefault() ?? throw new InvalidOperationException("the cockpit has no screen");
        Screen(script) = main;
        foreach (TargetCam eye in aircraft.GetComponentsInChildren<TargetCam>(true))
            if (CameraScreen(eye) == theirs) CameraScreen(eye) = main;
        Inside(aircraft) = shown.Concat(kept).ToArray();
        deck.gameObject.AddComponent<DeckGauges>().Set(aircraft, script, main, plain, camera, kit.Data.Movers, movers);
        return Inside(aircraft);
    }

    /// <summary>
    /// Puts the strips that light up when a missile or the ground comes close to a new place, seen from the aircraft. They are as wide as
    /// the copied cockpit's screen, so they can shrink. The game goes on lighting them itself.
    /// </summary>
    internal static void MoveWarnings(Transform root, Transform part, Transform missile, Transform ground, Vector3 place, Vector3 size)
    {
        Transform holder = Child("own_warnings", part);
        holder.SetPositionAndRotation(missile.TransformPoint(missile.GetComponent<MeshFilter>().sharedMesh.bounds.center), root.rotation);
        missile.SetParent(holder, true);
        ground.SetParent(holder, true);
        holder.position = root.TransformPoint(place);
        holder.localScale = size;
    }

    /// <summary>
    /// The game draws the inside of a cockpit over everything else, so somebody in the next seat would vanish behind it. The pilot sees
    /// a copy of them that belongs to the cockpit. Call it after <see cref="Fit"/>.
    /// </summary>
    internal static void ShowNeighbour(Aircraft aircraft, Transform part, Transform seat)
    {
        Transform beside = UnityEngine.Object.Instantiate(seat.gameObject, part, true).transform;
        beside.name = "own_cockpit_neighbour";
        foreach (MonoBehaviour script in beside.GetComponentsInChildren<MonoBehaviour>(true)) UnityEngine.Object.DestroyImmediate(script);
        foreach (Collider shape in beside.GetComponentsInChildren<Collider>(true)) UnityEngine.Object.DestroyImmediate(shape);
        int layer = Inside(aircraft)[0].gameObject.layer;
        Renderer[] near = beside.GetComponentsInChildren<Renderer>(true);
        foreach (Renderer thing in near)
        {
            thing.gameObject.layer = layer;
            thing.shadowCastingMode = ShadowCastingMode.Off;
            thing.enabled = false;
        }
        Inside(aircraft) = Inside(aircraft).Concat(near).ToArray();
    }

    /// <summary>All of the game's sticks or throttles move ours from now on. If there is none, they go on moving their own.</summary>
    private static void Take(Cockpit script, string list, DeckKit kit, Transform[] movers, Drive drive)
    {
        int ours = kit.Data.Movers.FindIndex(mover => mover.Drive == drive);
        if (ours < 0) return;
        var all = (Array)AccessTools.Field(typeof(Cockpit), list).GetValue(script);
        for (int i = 0; i < all.Length; i++)
        {
            object one = all.GetValue(i);
            FieldInfo moved = AccessTools.Field(one.GetType(), "transform") ?? throw new MissingFieldException(list, "transform");
            moved.SetValue(one, movers[ours]);
        }
    }

    internal static Vector3 Vector(float[] numbers) => new Vector3(numbers[0], numbers[1], numbers[2]);

    internal static Transform Child(string name, Transform parent)
    {
        Transform child = new GameObject(name).transform;
        child.SetParent(parent, false);
        return child;
    }
}
