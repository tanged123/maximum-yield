using UnityEngine;
using UnityEngine.Rendering;

namespace HuntsmanFixes;

/// <summary>Red double-flash beacon on the decoy's tail, in the rhythm of the jet's own. Goes away with the decoy.</summary>
internal sealed class DecoyBeacon : MonoBehaviour
{
    private const float PeriodS = 1.2f;
    private const float GlowSizeM = 0.6f;
    private const float MinGlowPixels = 14f;
    private const float LightIntensity = 3f;

    private static readonly Vector3 Tail = new Vector3(0f, 0f, -0.2f);
    private static readonly Color Red = new Color(1f, 0.08f, 0.04f);

    private static Mesh quad;
    private static Material material;

    private GameObject glow;
    private MeshRenderer glowRenderer;
    private Light lamp;
    private float born;

    private void Awake()
    {
        if (quad == null)
            quad = MakeQuad();
        if (material == null)
            material = MakeMaterial();

        born = Time.time;
        glow = new GameObject("ECHO beacon") { layer = gameObject.layer };
        glow.transform.SetParent(transform, false);
        glow.AddComponent<MeshFilter>().sharedMesh = quad;
        glowRenderer = glow.AddComponent<MeshRenderer>();
        glowRenderer.sharedMaterial = material;
        glowRenderer.shadowCastingMode = ShadowCastingMode.Off;
        glowRenderer.receiveShadows = false;
        glowRenderer.enabled = false;

        lamp = glow.AddComponent<Light>();
        lamp.type = LightType.Point;
        lamp.color = Red;
        lamp.range = 5f;
        lamp.shadows = LightShadows.None;
        lamp.intensity = 0f;
    }

    private void LateUpdate()
    {
        float level = Flash(Time.time - born);
        Camera view = Camera.main;
        glowRenderer.enabled = level > 0f && view != null;
        lamp.intensity = LightIntensity * level;
        if (!glowRenderer.enabled)
            return;

        // Face the camera, sit just in front of the decoy, and never shrink to a speck at the far end of the cable.
        Transform eye = view.transform;
        Vector3 tail = transform.TransformPoint(Tail);
        Vector3 toEye = eye.position - tail;
        float distance = toEye.magnitude;
        float size = Mathf.Max(GlowSizeM, distance * CableWidth.WidthPerMetre(view.fieldOfView, view.pixelHeight, MinGlowPixels));
        glow.transform.SetPositionAndRotation(tail + toEye.normalized * Mathf.Min(0.3f, distance * 0.5f), eye.rotation);
        glow.transform.localScale = Vector3.one * (size * Mathf.Lerp(0.6f, 1f, level));
        // Above 1 so the game's bloom picks it up.
        Color color = Red * (4f * level);
        color.a = 1f;
        material.SetColor("_BaseColor", color);
    }

    private void OnDestroy()
    {
        if (glow != null)
            Destroy(glow);
    }

    /// <summary>Brightness 0-1: two short flashes at the start of every period, each fading out.</summary>
    internal static float Flash(float time)
    {
        float t = Mathf.Repeat(time, PeriodS);
        return Mathf.Max(Pulse(t), Pulse(t - 0.18f));
    }

    private static float Pulse(float t) => t < 0f ? 0f : Mathf.Clamp01(1f - Mathf.Max(0f, t - 0.05f) / 0.09f);

    private static Mesh MakeQuad()
    {
        var mesh = new Mesh { name = "ECHO beacon quad" };
        mesh.vertices = new[] { new Vector3(-0.5f, -0.5f), new Vector3(-0.5f, 0.5f), new Vector3(0.5f, 0.5f), new Vector3(0.5f, -0.5f) };
        mesh.uv = new[] { new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(1f, 0f) };
        mesh.colors = new[] { Color.white, Color.white, Color.white, Color.white };
        mesh.triangles = new[] { 0, 1, 2, 0, 2, 3 };
        mesh.RecalculateBounds();
        return mesh;
    }

    private static Material MakeMaterial()
    {
        var made = new Material(DecoyLook.FindShader("Universal Render Pipeline/Particles/Unlit")) { name = "ECHO beacon" };
        made.SetTexture("_BaseMap", MakeGlow(64));
        // Additive, using the transparent variant that ships with the game.
        made.SetFloat("_Surface", 1f);
        made.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        made.SetFloat("_DstBlend", (float)BlendMode.One);
        made.SetFloat("_ZWrite", 0f);
        made.SetFloat("_Cull", (float)CullMode.Off);
        made.SetOverrideTag("RenderType", "Transparent");
        made.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        made.SetShaderPassEnabled("DepthOnly", false);
        made.SetShaderPassEnabled("DepthNormals", false);
        made.SetShaderPassEnabled("ShadowCaster", false);
        made.renderQueue = (int)RenderQueue.Transparent;
        return made;
    }

    private static Texture2D MakeGlow(int size)
    {
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { name = "ECHO beacon glow", wrapMode = TextureWrapMode.Clamp };
        var pixels = new Color[size * size];
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            float dx = (x + 0.5f) / size * 2f - 1f, dy = (y + 0.5f) / size * 2f - 1f;
            float inside = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy));
            pixels[y * size + x] = new Color(1f, 1f, 1f, inside * inside * inside);
        }
        texture.SetPixels(pixels);
        texture.Apply(false, true);
        return texture;
    }
}
