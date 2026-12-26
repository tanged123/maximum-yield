using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace GroundTraffic.Simulation;

/// <summary>An airfield to simulate: runways, taxiways, hangars and stands.</summary>
internal sealed class Airfield
{
    internal string Name;
    internal List<Strip> Strips = new();
    internal List<Point[]> Exits = new();
    internal List<(Point At, Point Facing)> Hangars = new();
    internal List<Point> Stands = new();
    internal bool AllowTaxiDuringTakeoffs;
    private readonly List<Point> nodes = new();
    private readonly List<(int From, int To, List<Point> Points)> roads = new();

    internal void AddRoad(params Point[] points) => roads.Add((Node(points[0]), Node(points[^1]), points.ToList()));

    /// <summary>As the game does it: ends of roads within 10 m of each other are one junction.</summary>
    private int Node(Point at)
    {
        int found = nodes.FindIndex(node => (node - at).Length < 10f);
        if (found >= 0) return found;
        nodes.Add(at);
        return nodes.Count - 1;
    }

    internal List<Point> FindRoute(Point from, Point to)
    {
        (int road, int index) = NearestPoint(from);
        (int lastRoad, int lastIndex) = NearestPoint(to);
        if (road < 0) return new List<Point> { to };
        var route = new List<Point>();
        if (road == lastRoad)
        {
            List<Point> points = roads[road].Points;
            for (int i = index; i != lastIndex; i += Math.Sign(lastIndex - index)) route.Add(points[i]);
            route.Add(points[lastIndex]);
            route.Add(to);
            return route;
        }
        var distance = Enumerable.Repeat(float.MaxValue, nodes.Count).ToArray();
        var via = new (int Node, int Road)[nodes.Count];
        distance[roads[road].From] = Along(road, 0, index);
        distance[roads[road].To] = Along(road, index, roads[road].Points.Count - 1);
        via[roads[road].From] = via[roads[road].To] = (-1, road);
        var open = new HashSet<int>(Enumerable.Range(0, nodes.Count));
        while (open.Count > 0)
        {
            int node = open.MinBy(i => distance[i]);
            open.Remove(node);
            if (distance[node] == float.MaxValue) break;
            for (int r = 0; r < roads.Count; r++)
            {
                int other = roads[r].From == node ? roads[r].To : roads[r].To == node ? roads[r].From : -1;
                if (other < 0) continue;
                float length = distance[node] + Along(r, 0, roads[r].Points.Count - 1);
                if (length >= distance[other]) continue;
                distance[other] = length;
                via[other] = (node, r);
            }
        }
        float viaFrom = distance[roads[lastRoad].From] + Along(lastRoad, 0, lastIndex);
        float viaTo = distance[roads[lastRoad].To] + Along(lastRoad, lastIndex, roads[lastRoad].Points.Count - 1);
        int at = viaFrom <= viaTo ? roads[lastRoad].From : roads[lastRoad].To;
        if (distance[at] == float.MaxValue) return null;
        List<Point> tail = viaFrom <= viaTo ? roads[lastRoad].Points.Take(lastIndex + 1).ToList()
            : roads[lastRoad].Points.Skip(lastIndex).Reverse().ToList();
        var legs = new List<List<Point>>();
        while (via[at].Node >= 0)
        {
            (int before, int r) = via[at];
            legs.Add(roads[r].To == at ? roads[r].Points : Enumerable.Reverse(roads[r].Points).ToList());
            at = before;
        }
        route.AddRange(at == roads[road].To ? roads[road].Points.Skip(index) : roads[road].Points.Take(index + 1).Reverse());
        legs.Reverse();
        foreach (List<Point> leg in legs) route.AddRange(leg);
        route.AddRange(tail);
        route.Add(to);
        return route;
    }

    private (int Road, int Index) NearestPoint(Point to)
    {
        (int, int) best = (-1, 0);
        float nearest = float.MaxValue;
        for (int r = 0; r < roads.Count; r++)
            for (int i = 0; i < roads[r].Points.Count; i++)
                if ((roads[r].Points[i] - to).Length is var length && length < nearest) (nearest, best) = (length, (r, i));
        return best;
    }

    private float Along(int road, int from, int to)
    {
        float length = 0f;
        for (int i = from + 1; i <= to; i++) length += (roads[road].Points[i] - roads[road].Points[i - 1]).Length;
        return length;
    }

    /// <summary>Reads airfields that were taken out of the game's maps. They are the game's data, so they are not in the repo.</summary>
    internal static List<Airfield> Read(string path)
    {
        var fields = new List<Airfield>();
        using JsonDocument file = JsonDocument.Parse(File.ReadAllText(path));
        foreach (JsonElement source in file.RootElement.EnumerateArray())
        {
            var field = new Airfield { Name = Path.GetFileNameWithoutExtension(path) + " " + source.GetProperty("go").GetString(), AllowTaxiDuringTakeoffs = source.GetProperty("allowTaxi").GetInt32() != 0 };
            foreach (JsonElement runway in source.GetProperty("runways").EnumerateArray())
            {
                field.Strips.Add(new Strip(Flat(runway.GetProperty("start")), Flat(runway.GetProperty("end")), runway.GetProperty("width").GetSingle()));
                field.Exits.Add(runway.GetProperty("exits").EnumerateArray().Select(Flat).ToArray());
            }
            foreach (JsonElement road in source.GetProperty("roads").EnumerateArray())
                field.AddRoad(road.EnumerateArray().Select(Flat).ToArray());
            foreach (JsonElement hangar in source.GetProperty("hangars").EnumerateArray())
            {
                Point at = Flat(hangar.GetProperty("pos"));
                // Helipads and the hangars of a neighbouring airfield have no taxiway here.
                if (field.NearestPoint(at) is var (road, index) && road >= 0 && (field.roads[road].Points[index] - at).Length < 60f)
                    field.Hangars.Add((at, Flat(hangar.GetProperty("fwd"))));
            }
            field.Stands.AddRange(source.GetProperty("sp").EnumerateArray().Select(Flat));
            fields.Add(field);
        }
        return fields;
    }

    private static Point Flat(JsonElement p) => new(p[0].GetSingle(), p[2].GetSingle());

    /// <summary>A made-up airfield: hangars on both sides of one runway end, like the worst of the game's.</summary>
    internal static Airfield BothSides()
    {
        var field = new Airfield { Name = "Both sides" };
        field.Strips.Add(new Strip(new Point(0, 0), new Point(0, 2000), 50));
        field.Exits.Add(new[] { new Point(0, 700), new Point(0, 1300) });
        field.AddRoad(new Point(-300, -40), new Point(-200, -20), new Point(-100, 0), new Point(-20, 0), new Point(0, 0));
        field.AddRoad(new Point(-300, 60), new Point(-200, 20), new Point(-100, 0));
        field.AddRoad(new Point(300, -40), new Point(200, -20), new Point(100, 0), new Point(20, 0), new Point(0, 0));
        field.AddRoad(new Point(300, 60), new Point(200, 20), new Point(100, 0));
        field.AddRoad(new Point(0, 700), new Point(60, 740), new Point(150, 700), new Point(150, 400), new Point(150, 100), new Point(100, 0));
        field.AddRoad(new Point(0, 1300), new Point(60, 1260), new Point(150, 1200), new Point(150, 700));
        field.AddRoad(new Point(150, 700), new Point(250, 700));
        field.Hangars.AddRange(new[] { (new Point(-300, -40), new Point(1, 0)), (new Point(-300, 60), new Point(1, 0)),
            (new Point(300, -40), new Point(-1, 0)), (new Point(300, 60), new Point(-1, 0)) });
        field.Stands.Add(new Point(250, 700));
        return field;
    }

    /// <summary>A made-up airfield with two runways that cross, and a taxiway across one of them.</summary>
    internal static Airfield Crossing()
    {
        var field = new Airfield { Name = "Crossing runways" };
        field.Strips.Add(new Strip(new Point(0, 0), new Point(0, 2000), 50));
        field.Strips.Add(new Strip(new Point(-700, 500), new Point(700, 500), 40));
        field.Exits.Add(new[] { new Point(0, 1200) });
        field.Exits.Add(new[] { new Point(300, 500) });
        field.AddRoad(new Point(200, -100), new Point(120, -40), new Point(20, 0), new Point(0, 0));
        field.AddRoad(new Point(200, 300), new Point(200, 200), new Point(200, 100), new Point(120, -40));
        field.AddRoad(new Point(200, 900), new Point(200, 700), new Point(200, 500), new Point(200, 300));
        field.AddRoad(new Point(0, 1200), new Point(100, 1150), new Point(200, 1050), new Point(200, 900));
        field.AddRoad(new Point(200, 900), new Point(400, 900), new Point(720, 800), new Point(740, 550), new Point(700, 500));
        field.AddRoad(new Point(300, 500), new Point(280, 400), new Point(200, 300));
        field.AddRoad(new Point(200, 300), new Point(350, 300));
        field.Hangars.AddRange(new[] { (new Point(200, -100), new Point(-1, 0)), (new Point(200, 900), new Point(0, -1)),
            (new Point(400, 900), new Point(1, 0)), (new Point(350, 300), new Point(-1, 0)) });
        field.Stands.Add(new Point(350, 300));
        return field;
    }
}
