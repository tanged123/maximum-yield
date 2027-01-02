// Reads the real carrier.bin and dresses a stand-in of the Cursor with it, with the game's own classes, outside the game.
// The stand-in has the parts that the Cursor's own file has; Unity itself is src/looks/check/Engine.cs.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HarmonyLib;
using LightCarrier;
using NuclearOption.SavedMission;
using UnityEngine;

internal static class Check
{
    /// <summary>The Cursor's parts that have a shape, each with the one it hangs on. Every far shape hangs on its near one.</summary>
    private static readonly string[] parts =
    {
        "hull_F:", "bow:hull_F", "hull_FFL:hull_F", "bridge:hull_FFL", "radar:bridge", "hull_FFR:hull_F", "hull_FL:", "hull_FR:", "hull_R:", "hull_RL:hull_R", "hull_RRL:hull_RL",
        "elevator2:hull_RRL", "elevator:hull_RRL", "waterjet_L:hull_RL", "hull_RR:hull_R", "hull_RRR:hull_RR", "waterjet_R:hull_RR",
    };

    private static int failed;

    private static void That(bool right, string what)
    {
        Console.WriteLine((right ? "ok    " : "FAIL  ") + what);
        if (!right) failed++;
    }

    private static int Main()
    {
        try
        {
            CarrierFile file = CarrierFile.Read("carrier.bin");
            File_(file);
            Ship_(file);
            var harmony = new Harmony("check");
            Plugin.Apply(harmony);
            That(harmony.GetPatchedMethods().Count() == 2, "the game has the two methods that it patches");
        }
        catch (Exception problem)
        {
            That(false, "stopped: " + problem);
        }
        Console.WriteLine(failed == 0 ? "All checks passed" : failed + " checks FAILED");
        return failed == 0 ? 0 : 1;
    }

    private static void File_(CarrierFile file)
    {
        That(file.Shapes.Count > 20 && file.Shapes.Any(shape => shape.Far), file.Shapes.Count + " shapes, near and far");
        That(file.Shapes.All(shape => shape.Points.Length <= 65535 && shape.Faces.All(faces => faces.Corners.Length % 3 == 0 && faces.Corners.All(i => i >= 0 && i < shape.Points.Length))), "every face has its points, and few enough for small numbers");
        That(file.Shapes.All(shape => shape.Normals.All(normal => Math.Abs(normal.magnitude - 1f) < .01f)), "every point faces somewhere");
        That(file.Shapes.Where(shape => shape.Far).Sum(shape => shape.Points.Length) * 4 < file.Shapes.Where(shape => !shape.Far).Sum(shape => shape.Points.Length), "the far ones are much simpler");
        That(file.Blocks.All(block => block.Points.Length <= 255 && block.Corners.Length / 3 <= 255), "every block is small enough for the game's physics");

        using (var cut = new MemoryStream(File.ReadAllBytes("carrier.bin").Take(200000).ToArray()))
        {
            bool stopped = false;
            try { CarrierFile.Read(cut); }
            catch (Exception) { stopped = true; }
            That(stopped, "half a file is refused");
        }
    }

    private static Node Node(string name, Node parent, Vector3 place = default(Vector3))
    {
        Node node = Engine.Of(new GameObject(name));
        node.Parent = parent;
        node.Position = place;
        if (parent != null) parent.Children.Add(node);
        return node;
    }

    private static Node Shaped(string name, Node parent)
    {
        Node node = Node(name, parent);
        foreach (Type type in new[] { typeof(MeshFilter), typeof(MeshRenderer), typeof(MeshCollider) }) Engine.Add(node, type);
        return node;
    }

    private static void Ship_(CarrierFile file)
    {
        Node root = Shaped(Build.Cursor, null);
        Shaped(Build.Cursor + "_LOD1", root);
        Shaped("lights_external", root);
        var made = new Dictionary<string, Node> { [""] = root };
        foreach (string[] part in parts.Select(part => part.Split(':')))
        {
            made[part[0]] = Shaped("smallCarrier1_" + part[0], made[part[1]]);
            Shaped("smallCarrier1_" + part[0] + "_LOD1", made[part[0]]);
        }
        Engine.Add<Ship>(root);
        var deck = Engine.Add<Airbase>(root);
        var saved = new SavedAirbase { UniqueName = "LFD" };
        AccessTools.Field(typeof(Airbase), "airbaseSettings").SetValue(deck, saved);
        Node service = Node("servicePointF", made["hull_F"]);
        AccessTools.Field(typeof(Airbase), "servicePoints").SetValue(deck, new[] { service.Transform });
        deck.runways = new[] { true, false }.Select(takeoff => new Airbase.Runway { Takeoff = takeoff, Landing = !takeoff, Start = Node("start", root).Transform, End = Node("end", root).Transform }).ToArray();
        Node eyes = Node("eyes", made["bridge"], new Vector3(-12.4f, 6.6f, 28.1f)), dish = Node("scanner", made["radar"], new Vector3(-12.6f, 13.58f, 27f));
        AccessTools.Field(typeof(TargetDetector), "scanner").SetValue(Engine.Add<TargetDetector>(made["bridge"]), eyes.Transform);
        AccessTools.Field(typeof(TargetDetector), "scanner").SetValue(Engine.Add<Radar>(made["radar"]), dish.Transform);

        Dictionary<string, Material> paints = file.Shapes.SelectMany(shape => shape.Faces).Select(faces => faces.Paint).Distinct().ToDictionary(paint => paint, paint => new Material(Shader.Find(paint)));
        Console.WriteLine("      paints: " + string.Join(", ", paints.Keys));
        int solids = Engine.Below(root).Sum(node => node.Components.OfType<MeshCollider>().Count());
        Build.Dress(root.Transform, file, paints);
        That(file.Shapes.All(shape => made.Count > 0 && Engine.Below(root).Any(node => node.Name == shape.Part && node.Components.OfType<MeshFilter>().Single().sharedMesh != null)), "every shape found its part");
        That(Engine.Below(root).Where(node => file.Shapes.Any(shape => shape.Part == node.Name)).All(node => node.Components.OfType<MeshRenderer>().Single().sharedMaterials.Length == node.Components.OfType<MeshFilter>().Single().sharedMesh.subMeshCount), "one paint for each set of faces");
        int ramp = file.Blocks.Count(block => block.Part != "smallCarrier1_bridge" && block.Part != "smallCarrier1_radar");
        That(ramp > 0 && Engine.Below(root).Sum(node => node.Components.OfType<MeshCollider>().Count()) == solids + ramp, ramp + " blocks for the ski-jump on top of the hull's own, the island's in place of the old one");

        Build.LayDeck(root.Object);
        Airbase.Runway run = deck.runways[0];
        Vector3 way = run.End.position - run.Start.position;
        That(run.SkiJump && way.y / way.magnitude < .03f, "a ski-jump that the game still counts as level");
        That(deck.runways[1].Start.position.y == deck.runways[1].End.position.y && !deck.runways[1].SkiJump, "a flat landing");
        That(saved.UniqueName != "LFD" && saved.DisplayName == Build.Name, "a name of its own for its deck");
        That(Mathf.Abs(service.Transform.position.x - Layout.ServiceX) < .01f && eyes.Transform.position.y == Layout.BridgeEyes && dish.Transform.position.y == Layout.RadarHeight, "service point and eyes in their places");

        // The blocks are the parts' own, so they are moved back to where they are on the ship.
        Vector3[] jump = file.Blocks.Where(block => block.Part != "smallCarrier1_bridge" && block.Part != "smallCarrier1_radar").SelectMany(block => block.Points.Select(point => point + Place(block.Part))).ToArray();
        float lip = jump.Max(point => point.y), from = jump.Min(point => point.z), to = jump.Max(point => point.z);
        Console.WriteLine($"      the ski-jump's blocks reach from {from:0.0} to {to:0.0} m and {lip:0.00} m high");
        That(Math.Abs(from - Layout.RampStart) < .3f && Math.Abs(to - Layout.RampEnd) < .3f, "the ski-jump stands where the layout has it");
        That(Layout.Deck + Layout.Climb <= lip + .01f && jump.Min(point => point.x) < Layout.Lane - Layout.LaneWidth / 2f + 1f && jump.Max(point => point.x) > Layout.Lane + Layout.LaneWidth / 2f - 1f, "and is as wide as the lane and no lower than its end");
        That(new[] { "smallCarrier1_bridge", "smallCarrier1_radar" }.All(name => file.Blocks.Where(block => block.Part == name).SelectMany(block => block.Points).Any()), "the island has blocks");
    }

    /// <summary>Where the Cursor's file has the three parts that carry the ski-jump.</summary>
    private static Vector3 Place(string part)
    {
        return part == Build.Cursor ? Vector3.zero : part == "smallCarrier1_hull_F" ? new Vector3(0f, 0f, 23.115f) : new Vector3(0f, -.091f, 39.635f);
    }
}
