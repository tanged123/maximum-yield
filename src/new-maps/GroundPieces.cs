using System;

namespace NewMaps;

/// <summary>Chooses the pieces of ground one camera draws: it walks the map's quadtree from the top, leaves out what the camera can't see and
/// splits what is near or rough. Boscali Summer did this on the graphics card. There the count ran away in the game (35 million pieces where
/// 6,600 are right), the list filled with rubbish, and the finest pieces, the steep mountains, found no room in it: holes you could see the
/// sky through. Here the list can't overflow: when it is nearly full a piece stays coarse instead of being left out.
/// The rules and the packing of the seams are the ones of its TerrainCull.compute. No Unity here, so check/Check.cs can test it.</summary>
internal sealed class GroundPieces
{
    /// <summary>Ground that rises above the sea is split all the way down inside this distance, whatever its error.</summary>
    internal const float AlwaysFine = 1200f;
    private const float DeepSea = -150f;    // ground wholly below this is never seen in detail
    private const float Shallows = -30f;    // the deepest sea floor on which a shadow is seen

    private readonly float[] nodes;         // lowest, highest, error for each node, as TerrainQuadtree.BuildNodes writes them
    private readonly int maxDepth;
    private readonly float originX, originZ, mapMetres;
    private readonly int[] split;           // the walk in which a node was last split
    private readonly uint[] queue, levelBases;
    private readonly uint[] spread;         // TerrainQuadtree.Spread of every column and row: half of a node's place in its level
    private readonly uint[] chosen;         // the chosen nodes in the order of the walk, and for each its level, its ring and whether it throws a shadow
    private readonly byte[] levels, rings;
    private readonly bool[] throwing;
    private readonly int[] ringStart = new int[Rings + 1];
    private int walk;

    /// <summary>The chosen nodes' numbers, nearest first, and for each how many levels coarser its neighbours are: east, west, north, south, a
    /// byte each. Nearest first, because a mountain's pixels are expensive: the graphics card skips what stands behind ground it has drawn.</summary>
    internal readonly uint[] Visible, Seams;
    internal int Count { get; private set; }
    /// <summary>The ones among them whose shadow can reach a place nearer than <see cref="ShadowDistance"/>. Past it no shadow is drawn, so the
    /// others, mostly nine in ten, needn't be drawn again for each part of the shadow map.</summary>
    internal readonly uint[] Throwers, ThrowerSeams;
    internal int ThrowerCount { get; private set; }

    // What the camera sees, in metres of the map. A plane is its normal (x, y, z) and distance; inside is positive.
    internal float CameraX, CameraY, CameraZ, SplitFactor;
    internal readonly float[] Planes = new float[24];
    /// <summary>The way the sunlight travels, and one over the sine of its height; SunReach 0 for no shadows.</summary>
    internal float SunX, SunY, SunZ, SunReach, ShadowDistance;

    internal GroundPieces(float[] nodes, int maxDepth, float originX, float originZ, float mapMetres, int most)
    {
        if (nodes == null || nodes.Length != TerrainQuadtree.NodeCount(maxDepth) * 3) throw new ArgumentException("the quadtree needs 3 numbers for each of its nodes");
        if (most < 1) throw new ArgumentOutOfRangeException(nameof(most));
        this.nodes = nodes;
        this.maxDepth = maxDepth;
        this.originX = originX;
        this.originZ = originZ;
        this.mapMetres = mapMetres;
        split = new int[nodes.Length / 3];
        queue = new uint[most];
        levelBases = new uint[maxDepth + 2];
        for (int d = 0; d < levelBases.Length; d++) levelBases[d] = TerrainQuadtree.LevelBase(d);
        spread = new uint[1 << maxDepth];
        for (int i = 0; i < spread.Length; i++) spread[i] = TerrainQuadtree.Spread((uint)i);
        Visible = new uint[most];
        Seams = new uint[most];
        Throwers = new uint[most];
        ThrowerSeams = new uint[most];
        chosen = new uint[most];
        levels = new byte[most];
        rings = new byte[most];
        throwing = new bool[most];
    }

    internal void Choose()
    {
        walk++;
        Count = 0;
        // Level by level, so that a full list costs the finest detail everywhere a little, not one place everything.
        // The queue is a ring: what waits and what is chosen never come to more than the list holds.
        int first = 0, waiting = 1, depth = 0, leftOfLevel = 1;
        uint levelBase = 0;
        queue[0] = 0;
        float size = mapMetres;
        while (waiting > 0)
        {
            uint node = queue[first];
            first = first + 1 == queue.Length ? 0 : first + 1;
            waiting--;
            leftOfLevel--;
            uint place = node - levelBase;
            if (Wanted(node, (int)TerrainQuadtree.Compact(place), (int)TerrainQuadtree.Compact(place >> 1), size, depth, out bool fine, out float distance, out bool throws))
            {
                if (fine && Count + waiting + 4 <= queue.Length)
                {
                    split[node] = walk;
                    uint child = levelBases[depth + 1] + place * 4;
                    for (uint k = 0; k < 4; k++, waiting++)
                    {
                        int at = first + waiting;
                        queue[at < queue.Length ? at : at - queue.Length] = child + k;
                    }
                }
                else
                {
                    levels[Count] = (byte)depth;
                    rings[Count] = Ring(distance);
                    throwing[Count] = throws;
                    chosen[Count++] = node;
                }
            }
            if (leftOfLevel > 0) continue;
            leftOfLevel = waiting;
            levelBase = levelBases[++depth];
            size *= .5f;
        }
        NearestFirst();
    }

    private const int Rings = 160, RingsOfOneMetre = 127 * 8;

    /// <summary>Rings around the camera, eight for each doubling of the distance: near enough to a true order, and sorted in one pass.</summary>
    internal static byte Ring(float distance) => (byte)Math.Min(Math.Max((BitConverter.SingleToInt32Bits(distance) >> 20) - RingsOfOneMetre, 0), Rings - 1);

    private void NearestFirst()
    {
        Array.Clear(ringStart, 0, ringStart.Length);
        for (int i = 0; i < Count; i++) ringStart[rings[i] + 1]++;
        for (int ring = 0; ring < Rings; ring++) ringStart[ring + 1] += ringStart[ring];
        for (int i = 0; i < Count; i++)
        {
            int at = ringStart[rings[i]]++;
            Visible[at] = chosen[i];
            Seams[at] = SeamsOf(chosen[i], levels[i]);
        }
        ThrowerCount = 0;
        for (int i = 0; i < Count; i++)
        {
            if (!throwing[i]) continue;
            Throwers[ThrowerCount] = chosen[i];
            ThrowerSeams[ThrowerCount++] = SeamsOf(chosen[i], levels[i]);
        }
    }

    private bool Wanted(uint node, int x, int z, float size, int depth, out bool fine, out float distance, out bool throws)
    {
        float west = originX + x * size, south = originZ + z * size, east = west + size, north = south + size;
        float low = nodes[node * 3], high = nodes[node * 3 + 1];
        float dx = Math.Max(Math.Max(west - CameraX, CameraX - east), 0f), dy = Math.Max(Math.Max(low - CameraY, CameraY - high), 0f),
            dz = Math.Max(Math.Max(south - CameraZ, CameraZ - north), 0f);
        distance = (float)Math.Sqrt(dx * dx + dy * dy + dz * dz);
        fine = depth < maxDepth && !(depth >= 3 && high < DeepSea) && distance < Math.Max(high > 0f ? AlwaysFine : 0f, nodes[node * 3 + 2] * SplitFactor);
        throws = Throws(west, low, south, east, high, north);
        if (InView(west, low, south, east, high, north)) return true;
        // Out of view, but its shadow may fall into the picture.
        if (ShadowDistance <= 0f || high <= 0f || SunReach <= 0f || distance > ShadowDistance) return false;
        float reach = Math.Min((high - Math.Max(nodes[0], 0f)) * SunReach, ShadowDistance);
        if (reach < 0f) reach = 0f;
        float sx = SunX * reach, sy = SunY * reach, sz = SunZ * reach;
        return throws = InView(west + Math.Min(sx, 0f), low + Math.Min(sy, 0f), south + Math.Min(sz, 0f), east + Math.Max(sx, 0f), high + Math.Max(sy, 0f), north + Math.Max(sz, 0f));
    }

    /// <summary>Whether the box, drawn out along the sunlight down to the shallows, comes nearer than the shadow distance.
    /// With the sun too low to say how far a shadow reaches, every box does.</summary>
    private bool Throws(float west, float low, float south, float east, float high, float north)
    {
        if (ShadowDistance <= 0f) return false;
        if (SunReach <= 0f) return true;
        float reach = Math.Max(high - Math.Max(nodes[0], Shallows), 0f) * SunReach, sx = SunX * reach, sy = SunY * reach, sz = SunZ * reach;
        float dx = Math.Max(Math.Max(west + Math.Min(sx, 0f) - CameraX, CameraX - east - Math.Max(sx, 0f)), 0f),
            dy = Math.Max(Math.Max(low + Math.Min(sy, 0f) - CameraY, CameraY - high - Math.Max(sy, 0f)), 0f),
            dz = Math.Max(Math.Max(south + Math.Min(sz, 0f) - CameraZ, CameraZ - north - Math.Max(sz, 0f)), 0f);
        return dx * dx + dy * dy + dz * dz <= ShadowDistance * ShadowDistance;
    }

    private bool InView(float west, float low, float south, float east, float high, float north)
    {
        for (int i = 0; i < 24; i += 4)
        {
            float a = Planes[i], b = Planes[i + 1], c = Planes[i + 2];
            if (a * (a > 0f ? east : west) + b * (b > 0f ? high : low) + c * (c > 0f ? north : south) + Planes[i + 3] <= 0f) return false;
        }
        return true;
    }

    private uint SeamsOf(uint node, int depth)
    {
        uint place = node - levelBases[depth];
        int x = (int)TerrainQuadtree.Compact(place), z = (int)TerrainQuadtree.Compact(place >> 1);
        return Coarser(depth, x + 1, z) | Coarser(depth, x - 1, z) << 8 | Coarser(depth, x, z + 1) << 16 | Coarser(depth, x, z - 1) << 24;
    }

    /// <summary>How many levels coarser than this depth the ground at this place of the level is; 0 where it is as fine or finer, or off the map.
    /// A piece is as coarse as its first parent that was not split, and every parent of a split node is split, so the search goes upwards.</summary>
    private uint Coarser(int depth, int x, int z)
    {
        int cells = 1 << depth;
        if (x < 0 || z < 0 || x >= cells || z >= cells) return 0;
        uint place = spread[x] | spread[z] << 1, coarser = 0;
        for (int parent = depth - 1; parent >= 0; parent--, coarser++)
        {
            place >>= 2;
            if (split[levelBases[parent] + place] == walk) break;
        }
        return coarser;
    }
}
