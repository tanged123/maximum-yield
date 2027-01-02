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
    private readonly GraphicsBuffer.IndirectDrawIndexedArgs[] draw = new GraphicsBuffer.IndirectDrawIndexedArgs[1];
    private readonly Plane[] planes = new Plane[6];
    private readonly bool isReflection;
    private readonly GroundDetail detail = new GroundDetail();
    private RenderParams render;
    internal readonly Camera Camera;
    internal int LastFrame;
    /// <summary>The pieces drawn. Smooth Frames reads this by name for its log.</summary>
    internal int Visible = -1;
    internal int Frames;
    internal double CullMs, CullMaxMs;

    internal MapTerrainCull(MapTerrain terrain, Camera camera, Material material)
    {
        this.terrain = terrain;
        Camera = camera;
        isReflection = camera.cameraType == CameraType.Reflection;
        args = new GraphicsBuffer(GraphicsBuffer.Target.IndirectArguments, 1, GraphicsBuffer.IndirectDrawIndexedArgs.size) { name = "TerrainDrawArgs" };
        visible = new GraphicsBuffer(GraphicsBuffer.Target.Structured, VisibleCap, 4) { name = "TerrainVisible" };
        seams = new GraphicsBuffer(GraphicsBuffer.Target.Structured, VisibleCap, 4) { name = "TerrainSeams" };
        draw[0].indexCountPerInstance = TerrainQuadtree.PatchQuads * TerrainQuadtree.PatchQuads * 6;
        var props = new MaterialPropertyBlock();
        terrain.Bind(props);
        props.SetBuffer(DrawVisibleId, visible);
        props.SetBuffer(DrawSeamsId, seams);
        render = new RenderParams(material)
        {
            camera = camera,
            layer = PhysicsLayers.Statics,
            renderingLayerMask = 3,
            shadowCastingMode = isReflection ? ShadowCastingMode.Off : ShadowCastingMode.On,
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
        if (Visible > 0)
        {
            visible.SetData(pieces.Visible, 0, 0, Visible);
            seams.SetData(pieces.Seams, 0, 0, Visible);
        }
        draw[0].instanceCount = (uint)Visible;
        args.SetData(draw);

        render.matProps.SetVector(OriginId, origin);
        render.matProps.SetVector(CullCameraId, new Vector4(camera.x, camera.y, camera.z, shadowDistance));
        render.worldBounds = new Bounds(origin + new Vector3(0f, terrain.MidHeight, 0f),
            new Vector3(terrain.MapMetres, terrain.HeightExtent, terrain.MapMetres));
    }

    internal void Draw() => Graphics.RenderPrimitivesIndexedIndirect(in render, MeshTopology.Triangles, terrain.Indices, args);

    public void Dispose()
    {
        args.Dispose();
        visible.Dispose();
        seams.Dispose();
    }
}
