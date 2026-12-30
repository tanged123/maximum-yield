using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;
using UnityEngine.Rendering;

namespace Nightjar;

/// <summary>
/// The Nightjar's own cockpit, from Boscali Summer. Its two large screens show the KR-67's radar map and flight display, which the game
/// draws anyway; stick, throttle and warning lamps work through the game's own scripts. See <see cref="Instruments"/> for the rest.
/// </summary>
internal static class FlightDeck
{
    private static readonly AccessTools.FieldRef<Cockpit, Renderer> Screen = AccessTools.FieldRefAccess<Cockpit, Renderer>("tacScreenRender");

    /// <summary>The pilot's eye in the aircraft's axes (m). The flight deck is drawn around it.</summary>
    internal static readonly Vector3 Eye = new Vector3(0f, .9f, 8.39f);

    /// <summary>The hull ahead of this can be seen through the windows (m).</summary>
    internal const float NoseFrom = 9.4f;

    /// <summary>Where the stick turns, from the eye.</summary>
    private static readonly Vector3 StickAt = new Vector3(.32f, -.47f, .3f);

    /// <summary>The middle of the missile warning lamps, on the frame above the main screen, and how wide they are there.</summary>
    private static readonly Vector3 LampsAt = new Vector3(0f, -.021f, .646f);
    private const float LampsWide = .232f;

    /// <summary>Builds it, and returns what the game shows when somebody looks out of the cockpit.</summary>
    internal static Renderer[] Fit(Aircraft aircraft, Transform part, Cabin cabin)
    {
        Cockpit script = aircraft.GetComponentInChildren<Cockpit>(true);
        Renderer theirs = Screen(script);
        int layer = theirs.gameObject.layer;
        Material feed = theirs.sharedMaterial;
        Transform deck = Child("XF72_deck", part);
        deck.SetPositionAndRotation(aircraft.transform.TransformPoint(Eye), aircraft.transform.rotation);

        Transform stick = Child("stick", deck);
        stick.localPosition = StickAt;
        Swap(script, "joysticks", stick);
        // The throttle turns where the KR-67's does, which has moved along with the pilot.
        Transform throttleFrame = Child("throttle_frame", deck), throttle = Child("throttle", throttleFrame), old = Moved(script, "throttles");
        throttleFrame.SetPositionAndRotation(old.position, old.rotation);
        Swap(script, "throttles", throttle);

        var holders = new Dictionary<string, Transform>(StringComparer.Ordinal) { ["stick"] = stick, ["throttle"] = throttle };
        var axes = new Vector3[Instruments.Needles.Length];
        for (int i = 0; i < axes.Length; i++)
        {
            string name = Instruments.Needles[i];
            Model.Shape dial = cabin.Pieces.Select(piece => piece.Piece).Single(piece => piece.Group == "" && cabin.PictureOf(piece) == name).Shape;
            Transform needle = Child("needle_" + name, deck);
            needle.localPosition = Middle(dial);
            axes[i] = new Vector3(dial.Corners[3], dial.Corners[4], dial.Corners[5]).normalized;
            if (axes[i].z < 0f) axes[i] = -axes[i];
            holders.Add("needle_" + name, needle);
        }

        var shown = new List<Renderer>();
        var screens = new Dictionary<string, MeshRenderer>(StringComparer.Ordinal);
        foreach ((CabinData.Piece piece, Mesh mesh, Material material) in cabin.Pieces)
        {
            Transform thing = Child("XF72_deck_" + piece.Group, deck);
            thing.gameObject.layer = layer;
            if (holders.TryGetValue(piece.Group, out Transform holder)) thing.SetParent(holder, true);
            thing.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer renderer = thing.gameObject.AddComponent<MeshRenderer>();
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.sharedMaterial = piece.Group switch { "main" or "flight" => feed, "left" or "right" => cabin.Glass, _ => material };
            if (piece.Group is "main" or "flight" or "left" or "right") screens.Add(piece.Group, renderer);
            shown.Add(renderer);
        }
        Screen(script) = screens["main"];
        MoveLamps(part, deck, layer);
        deck.gameObject.AddComponent<Instruments>().Set(aircraft, screens["left"], screens["right"], Instruments.Needles.Select(name => holders["needle_" + name]).ToArray(), axes);
        return shown.ToArray();
    }

    /// <summary>
    /// The game lights these two strips itself when a missile or the ground comes close, so they aren't among the pieces that it shows
    /// with the cockpit.
    /// </summary>
    private static void MoveLamps(Transform part, Transform deck, int layer)
    {
        Transform missile = Airframe.Find(part, "warningLights"), ground = Airframe.Find(part, "warningLights_terrain"), holder = Child("lamps", deck);
        Bounds size = missile.GetComponent<MeshFilter>().sharedMesh.bounds;
        holder.position = missile.TransformPoint(size.center);
        foreach (Transform lamp in new[] { missile, ground })
        {
            lamp.SetParent(holder, true);
            lamp.gameObject.layer = layer;
            lamp.GetComponent<Renderer>().enabled = false;
        }
        holder.localPosition = LampsAt;
        holder.localScale = Vector3.one * (LampsWide / size.size.x);
    }

    /// <summary>What the game's script moves as the first of its sticks or throttles.</summary>
    private static Transform Moved(Cockpit script, string list) => (Transform)Transforms(script, list, out object first).GetValue(first);

    private static void Swap(Cockpit script, string list, Transform ours) => Transforms(script, list, out object first).SetValue(first, ours);

    private static System.Reflection.FieldInfo Transforms(Cockpit script, string list, out object first)
    {
        var all = (Array)AccessTools.Field(typeof(Cockpit), list).GetValue(script);
        if (all.Length != 1) throw new InvalidOperationException($"the KR-67's cockpit has {all.Length} {list} instead of one");
        first = all.GetValue(0);
        return AccessTools.Field(first.GetType(), "transform") ?? throw new MissingFieldException(list, "transform");
    }

    private static Vector3 Middle(Model.Shape shape)
    {
        Vector3 low = Vector3.one * 99f, high = -low;
        for (int i = 0; i < shape.Corners.Length; i += Model.Shape.Numbers)
        {
            var at = new Vector3(shape.Corners[i], shape.Corners[i + 1], shape.Corners[i + 2]);
            low = Vector3.Min(low, at);
            high = Vector3.Max(high, at);
        }
        return (low + high) * .5f;
    }

    private static Transform Child(string name, Transform parent)
    {
        Transform child = new GameObject(name).transform;
        child.SetParent(parent, false);
        return child;
    }
}
