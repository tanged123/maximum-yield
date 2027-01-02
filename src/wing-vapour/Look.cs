using UnityEngine;

namespace WingVapour;

/// <summary>What the streaks are drawn with.</summary>
internal static class Look
{
    /// <summary>What the game draws its own smoke with. Clouds cover it, which no other see-through shader in the game does.</summary>
    private const string Smoke = "CloudAware/Particles/Lit";

    // The game ships each shader only with the combinations of keywords its own materials use. This is one of them; with any other set
    // Unity silently takes a near one, which may not be see-through.
    private static readonly string[] Keywords = { "_NORMALMAP", "_RECEIVE_SHADOWS_OFF", "_SOFTPARTICLES_ON", "_SURFACE_TYPE_TRANSPARENT" };

    /// <summary>The game's layer "Effects": drawn once, also from the cockpit.</summary>
    private const int Layer = 10;

    private const int Picture = 128, MostStreaks = 1200;

    private static Material paint;

    /// <summary>
    /// A particle system that moves with the aircraft and only shows what it is told to. Its name avoids "vapour", "vortex" and the like:
    /// some mods look for such names under their aircraft and move or shrink what they find.
    /// </summary>
    internal static ParticleSystem Make(Transform aircraft)
    {
        var holder = new GameObject("MY airflow streaks") { layer = Layer };
        holder.transform.SetParent(aircraft, false);
        ParticleSystem streaks = holder.AddComponent<ParticleSystem>();
        ParticleSystem.MainModule main = streaks.main;
        main.simulationSpace = ParticleSystemSimulationSpace.Local; // it stays with the wing, as real vapour does
        main.maxParticles = MostStreaks;
        main.startSpeed = 0f;
        main.gravityModifier = 0f;
        main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate; // otherwise old streaks wait off screen and show up late
        ParticleSystem.EmissionModule emission = streaks.emission;
        emission.enabled = false;
        ParticleSystem.ShapeModule shape = streaks.shape;
        shape.enabled = false;

        ParticleSystem.SizeOverLifetimeModule size = streaks.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, .6f, 1f, 1f));
        ParticleSystem.ColorOverLifetimeModule fade = streaks.colorOverLifetime;
        fade.enabled = true;
        var gradient = new Gradient();
        gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, .2f), new GradientAlphaKey(.7f, .5f), new GradientAlphaKey(0f, 1f) });
        fade.color = gradient;

        var drawn = holder.GetComponent<ParticleSystemRenderer>();
        if (paint == null) paint = Paint();
        drawn.sharedMaterial = paint;
        drawn.renderMode = ParticleSystemRenderMode.Stretch;
        drawn.lengthScale = Flow.Length;
        drawn.velocityScale = 0f;
        drawn.cameraVelocityScale = 0f;
        drawn.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        drawn.receiveShadows = false;
        drawn.maxParticleSize = 5f; // otherwise streaks shrink close to the camera
        streaks.Play();
        return streaks;
    }

    private static Material Paint()
    {
        Shader smoke = Shader.Find(Smoke);
        if (smoke == null) throw new MissingReferenceException("The game has no shader " + Smoke);
        var made = new Material(smoke) { name = "Airflow streaks", shaderKeywords = Keywords, renderQueue = 3001, hideFlags = HideFlags.DontUnloadUnusedAsset };
        // Values of the game's own material "smoke_foreground".
        made.SetTexture("_BaseMap", Draw());
        made.SetColor("_BaseColor", Color.white);
        made.SetFloat("_Surface", 1f);
        made.SetFloat("_ZWrite", 0f);
        made.SetFloat("_SrcBlend", 5f);
        made.SetFloat("_DstBlend", 10f);
        made.SetFloat("_SrcBlendAlpha", 1f);
        made.SetFloat("_DstBlendAlpha", 10f);
        made.SetFloat("_Smoothness", 0f);
        made.SetFloat("_Metallic", 0f);
        made.SetFloat("_SoftParticlesEnabled", 1f);
        // The game's smoke fades out within a metre of a surface, which would hide vapour that hugs the wing. Here it is 20 cm.
        made.SetVector("_SoftParticleFadeParams", new Vector4(0f, 5f, 0f, 0f));
        made.SetVector("_CameraFadeParams", new Vector4(0f, float.PositiveInfinity, 0f, 0f));
        return made;
    }

    private static Texture2D Draw()
    {
        var picture = new Texture2D(Picture, Picture, TextureFormat.RGBA32, true)
            { name = "Airflow streak", wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontUnloadUnusedAsset };
        var pixels = new Color32[Picture * Picture];
        for (int y = 0; y < Picture; y++)
            for (int x = 0; x < Picture; x++)
                pixels[y * Picture + x] = new Color32(255, 255, 255, (byte)(255f * Opacity((x + .5f) / Picture, (y + .5f) / Picture)));
        picture.SetPixels32(pixels);
        picture.Apply(true, true);
        return picture;
    }

    /// <summary>The picture before it is stretched: nothing at the rim, and uneven, which the stretching turns into fine lines.</summary>
    private static float Opacity(float x, float y)
    {
        float rim = Mathf.Clamp01(1.6f - 3.2f * Mathf.Sqrt((x - .5f) * (x - .5f) + (y - .5f) * (y - .5f)));
        float uneven = .55f * Mathf.PerlinNoise(5f * x + 7.3f, 5f * y + 2.9f) + .45f * Mathf.PerlinNoise(11f * x + 1.7f, 11f * y + 5.1f);
        return rim * rim * (3f - 2f * rim) * Mathf.Clamp01(1.6f * uneven - .1f);
    }
}
