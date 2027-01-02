using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace Looks.Variants;

/// <summary>
/// The two-tone grey, the jammer under the belly and the aerials of the Su-34MP, which our plugin Plane Variants makes from the Su-34. That
/// mod asks twice a second which of its pictures the aircraft wears, by number, so ours gets a number of its own.
/// </summary>
internal sealed class JammerLook : Look
{
    internal const string ModId = "su34.fullback";
    private const string Key = "MY_Su34MP", Paint = "grey.bin", Shapes = "su34mp.bin";
    private const int Ours = 3401;

    private static readonly Dictionary<string, (Color Colour, float Smooth)> paints = new Dictionary<string, (Color, float)>
    {
        ["pod"] = (new Color(.44f, .47f, .485f), .35f), ["cream"] = (new Color(.62f, .63f, .62f), .3f), ["black"] = (new Color(.05f, .05f, .055f), .3f),
    };

    private static JammerLook look;
    private readonly Part paint, pod;
    private Extras shapes;
    private bool said;

    internal JammerLook()
    {
        paint = new Part(this, "paint");
        pod = new Part(this, "shapes");
    }

    internal override string Name => "Su-34MP";
    internal override string Folder => "su34mp";
    internal override string Mod => ModId;
    internal override IEnumerable<string> Files => new[] { Paint, Shapes };

    internal override IReadOnlyList<Switch> Switches { get; } = new[]
    {
        new Switch(Switch.Aircraft, "Su-34MP Fullback", "A two-tone grey paint, a jammer under the belly and aerials on the back."),
    };

    internal override void Start(Harmony harmony, Assembly mod)
    {
        look = this;
        shapes = new Extras(At(Shapes), Name, paints, Extras.On.Shapes);
        harmony.Patch(Find.Method(mod, "Su34.Su34Runtime", "SkinIndex"), postfix: Find.Own(typeof(JammerLook), nameof(AfterNumber)));
        harmony.Patch(Find.Method(mod, "Su34.Materials", "Skin", new[] { typeof(int) }), prefix: Find.Own(typeof(JammerLook), nameof(BeforePicture)));
        harmony.Patch(Find.Method(typeof(Aircraft), nameof(Aircraft.Awake)), postfix: Find.Own(typeof(JammerLook), nameof(AfterAwake)));
    }

    internal override IEnumerable<bool> Steps() => Find.Aircraft(Key) == null ? base.Steps() : shapes.Steps();

    private static bool IsOurs(Aircraft aircraft) => aircraft != null && aircraft.definition != null && aircraft.definition.jsonKey == Key;

    /// <summary>Until our picture is there, the aircraft wears the mod's grey.</summary>
    private static void AfterNumber(Aircraft ___aircraft, ref int __result)
    {
        if (look.paint.Stopped || !IsOurs(___aircraft)) return;
        int answer = __result;
        look.paint.Do(() =>
        {
            string file = look.At(Paint);
            if (Pictures.Get(file) != null) answer = Ours;
            else Pictures.Want(look, new[] { new Pictures.Source(file, linear: false) }, () => look.Say("paint: on"), look.paint.Stop);
        });
        __result = answer;
    }

    private static bool BeforePicture(int __0, ref Texture2D __result)
    {
        if (__0 != Ours) return true;
        __result = Pictures.Get(look.At(Paint));
        return false;
    }

    private static void AfterAwake(Aircraft __instance)
    {
        if (IsOurs(__instance)) look.pod.Do(() => look.Attach(__instance));
    }

    private void Attach(Aircraft aircraft)
    {
        var shown = new List<Renderer>();
        Renderer hull = aircraft.GetComponentsInChildren<Renderer>(true).FirstOrDefault();
        string missing = hull == null ? "the hull" : shapes.Attach(aircraft, hull, shown);
        if (!said) Say(missing != null ? $"shapes: {missing} is missing, so it looks like a Su-34" : $"shapes: {shown.Count} on top of the Su-34's");
        said = true;
    }
}
