using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace Looks.Jets;

/// <summary>
/// Fills the blank parts of the B-1B's cockpit: switch panels below the instruments, beside both seats and ahead of the throttles, pedals,
/// grips on the sticks, and fittings on the walls. Everything of the mod's stays.
/// </summary>
internal sealed class FlightDeck
{
    /// <summary>What model/lancer_cabin.py wrote. The grips are drawn about the sticks' own pivots.</summary>
    private const string Shapes = "b1b_deck.bin", Paint = "b1b_deck_paint.bin", Labels = "b1b_deck_labels.bin";

    internal static readonly string[] Files = { Shapes, Paint, Labels };

    /// <summary>Each of our shapes, the mod's pivot that it hangs on, and whether it wears the labels.</summary>
    private static readonly (string shape, string pivot, bool labelled)[] places =
    {
        ("tub", "B1B_Cockpit_Root", false), ("panels", "B1B_Cockpit_Root", true), ("stick left", "Stick_L_1P", false), ("stick right", "Stick_R_1P", false),
    };

    private static FlightDeck deck;

    private readonly Look look;
    private readonly Part part;
    private ModelFile shapes;
    private Material paint, labels;

    internal FlightDeck(Look look)
    {
        this.look = look;
        part = new Part(look, "cockpit");
    }

    internal void Install(Harmony harmony, Assembly mod)
    {
        deck = this;
        shapes = new ModelFile(look.At(Shapes), "B-1B");
        harmony.Patch(Find.Method(mod, "B1B.B1BCockpit", "Bind"), postfix: Find.Own(typeof(FlightDeck), nameof(AfterBind)));
    }

    /// <summary>The mod has built its cockpit into an aircraft and gives back the pivots.</summary>
    private static void AfterBind(Aircraft aircraft, Transform[] __result) => deck.part.Do(() => deck.Fill(aircraft, __result));

    private void Fill(Aircraft aircraft, Transform[] pivots)
    {
        // Without a cockpit, for example on a server, the mod gives back none.
        if (aircraft == null || pivots == null || pivots.Length == 0) return;
        Dictionary<string, Mesh> meshes = shapes.All.ToDictionary(model => model.Name, model => model.Mesh);
        Transform[] on = Array.ConvertAll(places, place => pivots.FirstOrDefault(pivot => pivot != null && pivot.name == place.pivot));
        Renderer like = on[0] == null ? null : on[0].GetComponentsInChildren<Renderer>(true).FirstOrDefault(renderer => renderer.name == "Cockpit_1P_Tub");
        if (like == null || on.Any(pivot => pivot == null))
        {
            look.Warn("cockpit: a part of the mod's is missing, nothing added");
            return;
        }
        if (paint == null)
        {
            paint = Plain("Looks B-1B cockpit");
            labels = Plain("Looks B-1B cockpit labels");
            Dress();
        }
        Inside.Exchange(aircraft, new Renderer[0], places.Select((place, i) => Inside.Show(meshes[place.shape], place.labelled ? labels : paint, on[i], like)).ToArray());
        look.Say($"cockpit: {places.Length} shapes added");
    }

    /// <summary>Dark grey until the pictures are there.</summary>
    private static Material Plain(string name)
    {
        var material = new Material(Shader.Find("Universal Render Pipeline/Lit") ?? throw new InvalidOperationException("the game has no Lit shader")) { name = name };
        material.SetColor("_BaseColor", new Color(.03f, .03f, .035f));
        material.SetFloat("_Smoothness", .25f);
        return material;
    }

    private void Dress() => Pictures.Want(this, new[] { new Pictures.Source(look.At(Paint), linear: false), new Pictures.Source(look.At(Labels), linear: false) }, () =>
    {
        foreach ((Material material, string file) in new[] { (paint, Paint), (labels, Labels) })
        {
            material.SetTexture("_BaseMap", Pictures.Get(look.At(file)));
            material.SetColor("_BaseColor", Color.white);
        }
    }, part.Stop);
}
