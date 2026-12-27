using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using BepInEx;
using BepInEx.Bootstrap;
using HarmonyLib;
using UnityEngine;

namespace PlaneBreakup;

/// <summary>
/// The Su-35S moves the shapes one sees onto a part of the game when that part breaks off. But its hull, its tail and each wing are
/// one shape: the hull never came apart, and a lost wingtip took the whole wing with it. Here they are swapped for pieces when the
/// first part comes off, and each piece goes with its own part. Until then the aircraft is the mod's own.
/// </summary>
internal static class Flanker
{
    internal const string Mod = "com.no.su35s.flanker", Controller = "Su35SMod.Su35SRuntimeController", Binding = "BindVisualNodes", Moves = "_visualsByPartName", Outside = "Su35S_Visual";

    private static Task<Pieces.Piece[]> reading;
    private static (Pieces.Piece piece, Mesh mesh)[] cut;
    private static FieldInfo moves;

    internal static string Patch(Harmony harmony)
    {
        if (!Chainloader.PluginInfos.TryGetValue(Mod, out PluginInfo mod)) return null;
        return Patch(harmony, mod.Instance.GetType().Assembly);
    }

    internal static string Patch(Harmony harmony, Assembly mod)
    {
        Type controller = mod.GetType(Controller) ?? throw new TypeLoadException(Controller);
        MethodInfo binding = AccessTools.DeclaredMethod(controller, Binding) ?? throw new MissingMethodException(Controller, Binding);
        moves = AccessTools.DeclaredField(controller, Moves) ?? throw new MissingFieldException(Controller, Moves);
        harmony.Patch(binding, postfix: new HarmonyMethod(typeof(Flanker), nameof(AfterBinding)));
        // In the background from the start, so that the first aircraft doesn't wait for it.
        reading = Task.Run(() => Pieces.Read(Pieces.Unpack("su35s.bin")));
        return "found";
    }

    /// <summary>The mod has just looked up its shapes, for an aircraft that flies. The hangar's stays whole.</summary>
    private static void AfterBinding(Component __instance) => Plugin.Try("Su-35S", () => Attach(__instance));

    private static string Attach(Component controller)
    {
        if (cut == null)
        {
            cut = reading.GetAwaiter().GetResult().Select(piece => (piece, piece.Build())).ToArray();
            foreach ((Pieces.Piece piece, _) in cut) piece.Forget();
            reading = null;
        }
        Transform root = controller.transform, outside = root.Find(Outside);
        if (outside == null) return Outside + " is missing, nothing changed";
        var parts = new Dictionary<string, UnitPart>(StringComparer.Ordinal);
        // The game's own list, because by now the parts may no longer hang on the aircraft.
        foreach (UnitPart part in controller.GetComponent<Aircraft>().partLookup) parts[part.transform == root ? "" : part.name] = part;
        var shapes = new Dictionary<string, MeshRenderer>(StringComparer.Ordinal);
        foreach (MeshRenderer shape in outside.GetComponentsInChildren<MeshRenderer>(true)) shapes[shape.name] = shape;
        // Looked up before anything changes, so that a new version of the mod keeps its own breakup instead of half of ours.
        string missing = Missing(cut.Select(entry => entry.piece), parts.Keys, shapes.Keys);
        if (missing != null) return missing + " is missing, nothing changed";
        LeaveToUs((IDictionary)moves.GetValue(controller), new HashSet<string>(cut.Select(entry => entry.piece.Source)));
        var wreck = new Wreck(cut, parts, shapes);
        foreach (string name in cut.Select(entry => entry.piece.Part).Distinct())
        {
            if (parts[name].IsDetached()) wreck.Lose(name);
            else parts[name].OnDetach += _ => Plugin.Try("Su-35S wreck", () => wreck.Lose(name));
        }
        return $"comes apart in {cut.Count(entry => entry.piece.Skin)} pieces";
    }

    /// <summary>The mod no longer moves the shapes that are in pieces now. It still moves everything else.</summary>
    internal static void LeaveToUs(IDictionary movesByPart, HashSet<string> cut)
    {
        foreach (List<Transform> shapes in movesByPart.Values) shapes.RemoveAll(shape => shape != null && cut.Contains(shape.name));
    }

    /// <summary>The first part of the game or shape of the mod that a piece needs and the aircraft doesn't have.</summary>
    internal static string Missing(IEnumerable<Pieces.Piece> pieces, ICollection<string> parts, ICollection<string> shapes) =>
        pieces.SelectMany(piece => new[] { (name: piece.Part, there: parts.Contains(piece.Part)), (name: piece.Source, there: shapes.Contains(piece.Source)) })
            .Where(need => !need.there).Select(need => need.name).FirstOrDefault();
}
