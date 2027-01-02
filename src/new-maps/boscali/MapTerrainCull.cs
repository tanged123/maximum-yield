// Ported from Hollow-TerrainSystem (https://github.com/SanielX/Hollow-TerrainSystem @43ef217), MIT, Copyright (c) 2024 Alex K.
// Our change: the pieces are chosen on the processor (GroundPieces.cs), not by TerrainCull.compute.
using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace NewMaps;

/// <summary>The ground as one camera sees it: its level of detail, the list of its pieces on the graphics card and the call that draws them.</summary>
internal sealed class MapTerrainCull : IDisposable
{
    /// <summary>The most pieces one camera draws. Zoomed in on Hvitsund a view holds up to 12,600 at 1440 lines; past this the finest get coarser.</summary>
    internal const int VisibleCap = 16384;
    private const float ReflectionError = 8f;
    private static readonly int DrawVisibleId = Shader.PropertyToID("_BS_Visible"), DrawSeamsId = Shader.PropertyToID("_BS_Seams"),
        OriginId = Shader.PropertyToID("_BS_Origin"), CullCameraId = Shader.PropertyToID("_BS_CullCamera");

    private readonly MapTerrain terrain;
    private readonly GraphicsBuffer args, visible, seams;
    private readonly GraphicsBuffer shadowArgs, throwers, throwerSeams;   // null for a reflection, which shows no ground shadows
    private readonly GraphicsBuffer.IndirectDrawIndexedArgs[] draw = new GraphicsBuffer.IndirectDrawIndexedArgs[1];
    private readonly Plane[] planes = new Plane[6];
    private readonly bool isReflection;
    private readonly GroundDetail detail = new GroundDetail();
    private RenderParams render, shadows;
    internal readonly Camera Camera;
    internal int LastFrame;
    /// <summary>The pieces drawn. Smooth Frames reads this by name for its log.</summary>
    internal int Visible = -1;
    /// <summary>The pieces drawn once more for their shadow.</summary>
    internal int Throwers;
    internal int Frames;
    internal double CullMs, CullMaxMs;

    internal MapTerrainCull(MapTerrain terrain, Camera camera, Material material)
    {
        this.terrain = terrain;
        Camera = camera;
        isReflection = camera.cameraType == CameraType.Reflection;
        (args, visible, seams) = (Arguments("TerrainDrawArgs"), List("TerrainVisible"), List("TerrainSeams"));
        draw[0].indexCountPerInstance = TerrainQuadtree.PatchQuads * TerrainQuadtree.PatchQuads * 6;
        // The ground itself and its shadow are two draws, because far fewer pieces throw a shadow that is seen.
        render = Params(material, visible, seams, ShadowCastingMode.Off);
        if (isReflection) return;
        (shadowArgs, throwers, throwerSeams) = (Arguments("TerrainShadowArgs"), List("TerrainThrowers"), List("TerrainThrowerSeams"));
        shadows = Params(material, throwers, throwerSeams, ShadowCastingMode.ShadowsOnly);
    }

    private static GraphicsBuffer Arguments(string name) =>
        new GraphicsBuffer(GraphicsBuffer.Target.IndirectArguments, 1, GraphicsBuffer.IndirectDrawIndexedArgs.size) { name = name };

    private static GraphicsBuffer List(string name) => new GraphicsBuffer(GraphicsBuffer.Target.Structured, VisibleCap, 4) { name = name };

    private RenderParams Params(Material material, GraphicsBuffer pieces, GraphicsBuffer pieceSeams, ShadowCastingMode casting)
    {
        var props = new MaterialPropertyBlock();
        terrain.Bind(props);
        props.SetBuffer(DrawVisibleId, pieces);
        props.SetBuffer(DrawSeamsId, pieceSeams);
        return new RenderParams(material)
        {
            camera = Camera,
            layer = PhysicsLayers.Statics,
            renderingLayerMask = 3,
            shadowCastingMode = casting,
            receiveShadows = true,
            matProps = props,
        };
    }

    internal void Cull(Vector3 origin, Vector3 sun, float shadowDistance)
    {
        GroundPieces pieces = terrain.Pieces;
        Vector3 camera = Camera.transform.position - origin;
        (pieces.CameraX, pieces.CameraY, pieces.CameraZ) = (camera.x, camera.y, camera.z);
        GeometryUtility.CalculateFrustumPlanes(Camera, planes);
        for (int i = 0; i < 6; i++)
        {
            Vector3 n = planes[i].normal;
            pieces.Planes[4 * i] = n.x;
            pieces.Planes[4 * i + 1] = n.y;
            pieces.Planes[4 * i + 2] = n.z;
            pieces.Planes[4 * i + 3] = planes[i].distance + Vector3.Dot(n, origin);
        }
        pieces.SplitFactor = TerrainQuadtree.SplitFactor(Camera.pixelHeight, Camera.fieldOfView, isReflection ? ReflectionError : detail.PixelError);
        (pieces.SunX, pieces.SunY, pieces.SunZ) = (sun.x, sun.y, sun.z);
        pieces.SunReach = -sun.y > .05f ? -1f / sun.y : 0f;
        pieces.ShadowDistance = shadowDistance;
        pieces.Choose();

        Visible = pieces.Count;
        detail.Read(Visible);
        Upload(Visible, pieces.Visible, pieces.Seams, visible, seams, args);
        Place(ref render, origin, camera, shadowDistance);
        if (isReflection) return;
        Throwers = pieces.ThrowerCount;
        Upload(Throwers, pieces.Throwers, pieces.ThrowerSeams, throwers, throwerSeams, shadowArgs);
        Place(ref shadows, origin, camera, shadowDistance);
    }

    private void Upload(int count, uint[] nodes, uint[] nodeSeams, GraphicsBuffer toNodes, GraphicsBuffer toSeams, GraphicsBuffer toArgs)
    {
        if (count > 0)
        {
            toNodes.SetData(nodes, 0, 0, count);
            toSeams.SetData(nodeSeams, 0, 0, count);
        }
        draw[0].instanceCount = (uint)count;
        toArgs.SetData(draw);
    }

    private void Place(ref RenderParams which, Vector3 origin, Vector3 camera, float shadowDistance)
    {
        which.matProps.SetVector(OriginId, origin);
        which.matProps.SetVector(CullCameraId, new Vector4(camera.x, camera.y, camera.z, shadowDistance));
        which.worldBounds = new Bounds(origin + new Vector3(0f, terrain.MidHeight, 0f),
            new Vector3(terrain.MapMetres, terrain.HeightExtent, terrain.MapMetres));
    }

    internal void Draw()
    {
        Graphics.RenderPrimitivesIndexedIndirect(in render, MeshTopology.Triangles, terrain.Indices, args);
        if (Throwers > 0) Graphics.RenderPrimitivesIndexedIndirect(in shadows, MeshTopology.Triangles, terrain.Indices, shadowArgs);
    }

    public void Dispose()
    {
        args.Dispose();
        visible.Dispose();
        seams.Dispose();
        shadowArgs?.Dispose();
        throwers?.Dispose();
        throwerSeams?.Dispose();
    }
}
