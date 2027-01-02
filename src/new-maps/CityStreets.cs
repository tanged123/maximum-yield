using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using RoadPathfinding;
using UnityEngine;

namespace NewMaps;

/// <summary>
/// Streets that we add to Kaizen's city. The author built islands, buildings and bridges, but no roads, so the computer's vehicles drove
/// straight at their target, into walls and the sea. Here they get a road network through the gaps between the buildings and over the bridges
/// of the five islands from west to east, and low asphalt ramps where a bridge or a pavement ends in a step that no vehicle climbs.
/// The list is kaizen.streets.txt, inside the DLL.
/// </summary>
internal static class CityStreets
{
    /// <summary>A way for vehicles. Its ends are junctions: ends at the same place belong together.</summary>
    internal sealed class Street
    {
        public bool Bridge;
        public Vector3[] Points;
    }

    /// <summary>A sloped rectangle between the middles of two opposite edges.</summary>
    internal readonly struct Ramp
    {
        public readonly Vector3 From, To;
        public readonly float Width;
        public Ramp(Vector3 from, Vector3 to, float width) => (From, To, Width) = (from, to, width);

        /// <summary>The four corners, clockwise from above.</summary>
        public Vector3[] Corners()
        {
            Vector3 along = To - From;
            Vector3 right = new Vector3(along.z, 0f, -along.x) * (Width * .5f / (float)Math.Sqrt(along.x * along.x + along.z * along.z));
            return new[] { From - right, To - right, To + right, From + right };
        }
    }

    internal sealed class Plan
    {
        public readonly List<Street> Streets = new List<Street>();
        public readonly List<Ramp> Ramps = new List<Ramp>();
    }

    /// <summary>What we add to a map, or null.</summary>
    internal static Plan Of(string map)
    {
        using Stream list = Assembly.GetExecutingAssembly().GetManifestResourceStream(map + ".streets.txt");
        if (list == null) return null;
        using var reader = new StreamReader(list);
        return Read(reader);
    }

    internal static Plan Read(TextReader from)
    {
        var plan = new Plan();
        int number = 0;
        for (string line = from.ReadLine(); line != null; line = from.ReadLine())
        {
            number++;
            if (line.Length == 0 || line[0] == '#') continue;
            string[] words = line.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            float[] n = words.Skip(1).Select(word => float.Parse(word, CultureInfo.InvariantCulture)).ToArray();
            if (words[0] == "ramp" && n.Length == 7)
                plan.Ramps.Add(new Ramp(new Vector3(n[0], n[1], n[2]), new Vector3(n[3], n[4], n[5]), n[6]));
            else if ((words[0] == "street" || words[0] == "bridge") && n.Length >= 6 && n.Length % 3 == 0)
                plan.Streets.Add(new Street
                {
                    Bridge = words[0] == "bridge",
                    Points = Enumerable.Range(0, n.Length / 3).Select(i => new Vector3(n[3 * i], n[3 * i + 1], n[3 * i + 2])).ToArray(),
                });
            else throw new FormatException("line " + number + " of the streets is neither a street, a bridge nor a ramp");
        }
        return plan;
    }

    /// <summary>Adds the streets to the map's own roads. The game joins roads whose ends lie within 10 m.</summary>
    internal static void AddTo(RoadNetwork network, Plan plan)
    {
        if (plan == null) return;
        foreach (Street street in plan.Streets)
        {
            var road = new Road();
            foreach (Vector3 point in street.Points) road.AddPoint(new GlobalPosition(point.x, point.y, point.z));
            road.SetBridge(street.Bridge);
            road.CalcLength();
            network.roads.Add(road);
        }
    }

    /// <summary>Lays the ramps: one sheet of asphalt for all, which also carries the vehicles. MapTowns.DressRoads paints it by its name.</summary>
    internal static void Pave(Transform root, Plan plan, List<UnityEngine.Object> owned)
    {
        if (plan == null || plan.Ramps.Count == 0) return;
        Transform roads = root.Find("Roads");
        if (roads == null)
        {
            roads = new GameObject("Roads").transform;
            roads.SetParent(root, false);
        }
        Mesh mesh = Sheet(plan.Ramps);
        owned.Add(mesh);
        var sheet = new GameObject("service_ramps") { layer = PhysicsLayers.Statics };
        sheet.transform.SetParent(roads, false);
        sheet.AddComponent<MeshFilter>().sharedMesh = mesh;
        sheet.AddComponent<MeshRenderer>();
        sheet.AddComponent<MeshCollider>().sharedMesh = mesh;
    }

    private const float MetresPerTile = 8f;

    private static Mesh Sheet(List<Ramp> ramps)
    {
        Vector3[] corners = ramps.SelectMany(ramp => ramp.Corners()).ToArray();
        var mesh = new Mesh { name = "city_ramps" };
        mesh.vertices = corners;
        mesh.uv = corners.Select(corner => new Vector2(corner.x, corner.z) / MetresPerTile).ToArray();
        mesh.triangles = Triangles(ramps.Count);
        mesh.RecalculateNormals();
        mesh.RecalculateTangents();
        mesh.RecalculateBounds();
        return mesh;
    }

    /// <summary>Two triangles for each four corners, seen from above.</summary>
    internal static int[] Triangles(int ramps) =>
        Enumerable.Range(0, ramps).SelectMany(i => new[] { 0, 1, 2, 0, 2, 3 }.Select(corner => 4 * i + corner)).ToArray();
}
