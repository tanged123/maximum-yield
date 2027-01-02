using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Object = UnityEngine.Object;

namespace NewMaps;

/// <summary>
/// Land that we add to a map: level ground beside Kaizen's two floats, each with a copy of the map's own airport, so that a side that starts
/// there has room to build and a runway. The author's files stay as they are. The ground is raised when the map opens, before the
/// plugin makes the collider and the drawn terrain of it, so it costs no memory beyond the two airfields' own objects.
/// </summary>
internal static class NewLand
{
    /// <summary>A rectangle of level ground, in map metres.</summary>
    internal readonly struct Plot
    {
        public readonly float West, East, South, North;
        public Plot(float west, float east, float south, float north) => (West, East, South, North) = (west, east, south, north);

        /// <summary>How far outside a place is, 0 inside.</summary>
        public float Away(float x, float z)
        {
            float dx = Math.Max(0f, Math.Max(West - x, x - East)), dz = Math.Max(0f, Math.Max(South - z, z - North));
            return (float)Math.Sqrt(dx * dx + dz * dz);
        }
    }

    /// <summary>One airfield and the ground it stands on. The field is the map's first one again, turned to <see cref="Heading"/>.</summary>
    internal sealed class Site
    {
        public string Name;
        public float X, Z;
        public int Heading;
        public Plot[] Ground;
    }

    /// <summary>5 cm under the floats' decks, so that vehicles drive across and the deck still covers the ground below it.</summary>
    internal const float Level = 12.95f;

    /// <summary>The shore: metres from the edge of the level ground, height.</summary>
    private static readonly (float away, float height)[] Shore = { (0f, Level), (20f, 10f), (40f, 3f), (60f, -6f), (80f, -20f), (120f, -60f) };

    // Each site: a long plot with the runway, and a second one that reaches under the southern edge of the float's deck. North of them
    // is the ships' channel (z -95 to 95), and the floats' quays and the sides of their hulls stay in the water.
    private static readonly Site[] Kaizen =
    {
        new Site { Name = "Republic Field", X = -15900f, Z = -2400f, Heading = 0, Ground = new[] { new Plot(-16300f, -14900f, -4500f, -300f), new Plot(-14900f, -14300f, -4500f, -1330f) } },
        new Site { Name = "PALA Field", X = 15900f, Z = -2400f, Heading = 180, Ground = new[] { new Plot(14900f, 16300f, -4500f, -300f), new Plot(14300f, 14900f, -4500f, -1330f) } },
    };

    internal static Site[] Of(string map) => map == "kaizen" ? Kaizen : Array.Empty<Site>();

    /// <summary>Lists the new airfields behind the map's own, so that those keep their numbers and their buildings keep their names.</summary>
    internal static void Plan(MapManifest map)
    {
        Site[] sites = Of(map.id);
        if (sites.Length == 0 || map.strips == null || map.strips.Length == 0) return;
        MapManifest.Strip model = map.strips[0];
        MapManifest.Structure[] facilities = (map.structures ?? Array.Empty<MapManifest.Structure>()).Where(s => s != null && s.airbase == 0).ToArray();
        var strips = new List<MapManifest.Strip>(map.strips);
        var structures = new List<MapManifest.Structure>(map.structures ?? Array.Empty<MapManifest.Structure>());
        foreach (Site site in sites)
        {
            int turn = site.Heading - model.heading;
            (float x, float z) Move(float x, float z)
            {
                (float dx, float dz) = Turned(x - model.x, z - model.z, turn);
                return (site.X + dx, site.Z + dz);
            }
            // Points are x, y, z, and some have more numbers behind them, of which the first is a heading.
            float[] Points(float[] from, int size)
            {
                var to = (float[])(from ?? Array.Empty<float>()).Clone();
                for (int i = 0; i + size <= to.Length; i += size)
                {
                    (to[i], to[i + 2]) = Move(to[i], to[i + 2]);
                    to[i + 1] += Level - model.y;
                    if (size > 3) to[i + 3] = (to[i + 3] + turn + 360f) % 360f;
                }
                return to;
            }
            strips.Add(new MapManifest.Strip
            {
                name = site.Name, role = model.role, surface = model.surface, donor = model.donor, x = site.X, y = Level, z = site.Z, heading = site.Heading,
                length = model.length, width = model.width, padLength = model.padLength, padWidth = model.padWidth, pave = model.pave, oneWay = model.oneWay,
                taxi = Points(model.taxi, 3), service = Points(model.service, 3), exits = Points(model.exits, 4), pad = Points(model.pad, 4), Added = true,
            });
            foreach (MapManifest.Structure facility in facilities)
            {
                (float x, float z) = Move(facility.x, facility.z);
                structures.Add(new MapManifest.Structure
                {
                    type = facility.type, side = facility.side, scenery = facility.scenery, airbase = strips.Count - 1,
                    x = x, y = facility.y + Level - model.y, z = z, yaw = (facility.yaw + turn + 360f) % 360f,
                });
            }
        }
        map.strips = strips.ToArray();
        map.structures = structures.ToArray();
    }

    /// <summary>A way turned clockwise, as seen from above, by a multiple of 90 degrees, without rounding.</summary>
    private static (float x, float z) Turned(float x, float z, int degrees) => ((degrees % 360 + 360) % 360) switch
    {
        90 => (z, -x),
        180 => (-x, -z),
        270 => (-z, x),
        _ => (x, z),
    };

    /// <summary>The height of our ground at a place, or its slope under water; the map's own ground counts where it is higher.</summary>
    internal static float Height(Site site, float x, float z)
    {
        float away = site.Ground.Min(plot => plot.Away(x, z));
        for (int i = 1; i < Shore.Length; i++)
            if (away <= Shore[i].away)
                return Shore[i - 1].height + (Shore[i].height - Shore[i - 1].height) * (away - Shore[i - 1].away) / (Shore[i].away - Shore[i - 1].away);
        return float.NegativeInfinity;
    }

    /// <summary>Raises the map's height samples. Returns how many were raised.</summary>
    internal static int Raise(string map, ushort[] samples, int res, float cell, float floor, float span)
    {
        int raised = 0;
        float origin = -res * cell * .5f + cell * .5f, reach = Shore[Shore.Length - 1].away;
        int Texel(float metres) => Math.Min(res - 1, Math.Max(0, (int)((metres - origin) / cell)));
        foreach (Site site in Of(map))
            for (int j = Texel(site.Ground.Min(p => p.South) - reach); j <= Texel(site.Ground.Max(p => p.North) + reach); j++)
                for (int i = Texel(site.Ground.Min(p => p.West) - reach); i <= Texel(site.Ground.Max(p => p.East) + reach); i++)
                {
                    float height = Height(site, origin + i * cell, origin + j * cell);
                    if (height <= floor) continue;
                    var sample = (ushort)((height - floor) / span * 65535f);
                    if (sample <= samples[j * res + i]) continue;
                    samples[j * res + i] = sample;
                    raised++;
                }
        return raised;
    }

    /// <summary>Gives each new airfield the paving of the map's first one. Has to run before that one is built, which changes it.</summary>
    internal static void Pave(Transform airfields, MapManifest map)
    {
        Transform model = airfields != null ? airfields.Find("strip_0") : null;
        if (model == null) return;
        for (int n = 0; n < map.strips.Length; n++)
        {
            MapManifest.Strip strip = map.strips[n];
            if (!strip.Added) continue;
            Transform pad = Object.Instantiate(model.gameObject, airfields).transform;
            pad.name = "strip_" + n;
            pad.SetPositionAndRotation(new Vector3(strip.x, strip.y, strip.z), Quaternion.Euler(0f, strip.heading, 0f));
            Transform marks = pad.Find("marks");
            if (marks != null && marks.TryGetComponent(out MeshFilter filter) && filter.sharedMesh != null && filter.sharedMesh.isReadable)
                filter.sharedMesh = WithoutNumbers(filter.sharedMesh, strip.length * .5f, MapCatalog.Find(map.prefabName)?.Owned);
        }
    }

    // The painted numbers name the first runway's heading, which isn't ours. They lie 46 to 60 m from both ends, beside nothing else.
    private static Mesh WithoutNumbers(Mesh from, float end, List<Object> owned)
    {
        Mesh mesh = Object.Instantiate(from);
        mesh.name = from.name + "_plain";
        owned?.Add(mesh);
        Vector3[] vertices = mesh.vertices;
        for (int part = 0; part < mesh.subMeshCount; part++)
        {
            int[] all = mesh.GetTriangles(part);
            var kept = new List<int>(all.Length);
            for (int i = 0; i + 2 < all.Length; i += 3)
                if (!IsNumber(vertices[all[i]], end) || !IsNumber(vertices[all[i + 1]], end) || !IsNumber(vertices[all[i + 2]], end))
                    kept.AddRange(new[] { all[i], all[i + 1], all[i + 2] });
            mesh.SetTriangles(kept, part);
        }
        return mesh;
    }

    private static bool IsNumber(Vector3 at, float end) => Math.Abs(at.x) < 7f && end - Math.Abs(at.z) is > 46f and < 60f;

    /// <summary>Tells the sea and the map's small pictures of the new land. These are compressed and only on the graphics card, so whole blocks are
    /// copied from places of the same picture that show what we need: Kaizen's round field is level ground without anything on it.</summary>
    internal static void Paint(MapEntry entry, Texture2D oceanColour, Texture2D oceanDepth, Texture2D ground)
    {
        Site[] sites = Of(entry.Manifest.id);
        float metres = entry.Manifest.sizeX;
        Texture2D chart = entry.Details.MapImage != null ? entry.Details.MapImage.texture : null;
        if (chart != null && chart.width == ChartSide && chart.height == ChartSide)
            foreach (Site site in sites)
                foreach ((int x, int y, (int x, int y) from) in Chart(site, entry.Manifest.strips[0].length, metres))
                    Graphics.CopyTexture(chart, 0, 0, from.x, from.y, Block, Block, chart, 0, 0, x, y);
        foreach (Site site in sites)
            foreach (Plot plot in site.Ground)
            {
                Cover(oceanColour, plot, metres);
                Cover(oceanDepth, plot, metres);
                if (ground == null || !ground.isReadable) continue;
                Color earth = ground.GetPixel(Pixel(FieldX, metres, ground.width), Pixel(FieldZ, metres, ground.height));
                for (int y = Pixel(plot.South, metres, ground.height); y <= Pixel(plot.North, metres, ground.height); y++)
                    for (int x = Pixel(plot.West, metres, ground.width); x <= Pixel(plot.East, metres, ground.width); x++) ground.SetPixel(x, y, earth);
            }
        if (sites.Length > 0 && ground != null && ground.isReadable) ground.Apply(true);
    }

    private const int ChartSide = 2048, Block = 4;

    // Where the map's drawing of the first airport has a piece of each shore, of plain land and of the runway, in its pixels from the south-west.
    private static readonly (int x, int y) WestShore = (956, 1264), EastShore = (1088, 1264), SouthShore = (980, 1248), NorthShore = (1000, 1304), Land = (1040, 1256), Runway = (1008, 1288);

    /// <summary>The pieces of the map's drawing that show the new land: where each goes, and where it is copied from.</summary>
    internal static IEnumerable<(int x, int y, (int x, int y) from)> Chart(Site site, float runway, float metres)
    {
        float Metres(int pixel) => ((pixel + Block * .5f) / ChartSide - .5f) * metres;
        bool Dry(int x, int y) => site.Ground.Any(plot => plot.Away(Metres(x), Metres(y)) == 0f);
        for (int y = 0; y < ChartSide; y += Block)
            for (int x = 0; x < ChartSide; x += Block)
                if (Dry(x, y))
                    yield return (x, y, !Dry(x - Block, y) ? WestShore : !Dry(x + Block, y) ? EastShore : !Dry(x, y - Block) ? SouthShore : !Dry(x, y + Block) ? NorthShore
                        : Math.Abs(Metres(x) - site.X) <= Block * .5f * metres / ChartSide && Math.Abs(Metres(y) - site.Z) < runway * .5f ? Runway : Land);
    }

    private const float FieldX = -12700f, FieldZ = 9300f;

    private static int Pixel(float metres, float size, int pixels) => Mathf.Clamp(Mathf.FloorToInt((metres / size + .5f) * pixels), 0, pixels - 1);

    // Smaller steps of the picture are only seen from so far away that the land is a few pixels wide.
    private static void Cover(Texture2D picture, Plot plot, float metres)
    {
        if (picture == null) return;
        for (int mip = 0; mip < Math.Min(picture.mipmapCount, 5); mip++)
        {
            int side = picture.width >> mip;
            int from = Pixel(FieldX, metres, side) / 4 * 4, fromY = Pixel(FieldZ, metres, side) / 4 * 4;
            int x1 = (Pixel(plot.East, metres, side) + 1) / 4 * 4, y1 = (Pixel(plot.North, metres, side) + 1) / 4 * 4;
            for (int y = (Pixel(plot.South, metres, side) + 3) / 4 * 4; y < y1; y += 4)
                for (int x = (Pixel(plot.West, metres, side) + 3) / 4 * 4; x < x1; x += 4)
                    Graphics.CopyTexture(picture, 0, mip, from, fromY, 4, 4, picture, 0, mip, x, y);
        }
    }
}
