using System;
using UnityEngine;

namespace LegacyModCompat
{
    /// <summary>
    /// How vapour over a wing looks here: thin streaks along the airflow that rush backwards and are gone within about a tenth of a
    /// second, like the game's own. Used for the JF-17 (<see cref="WingCloud"/>) and the J-20A (<see cref="DragonVapour"/>).
    /// </summary>
    internal static class VapourStreaks
    {
        /// <summary>How fast a streak moves back over the aircraft, in m/s.</summary>
        internal const float Speed = 45f;

        /// <summary>How long a streak lasts, in seconds.</summary>
        internal const float Shortest = .06f, Longest = .14f;

        /// <summary>How many times longer than wide a streak is.</summary>
        internal const float Length = 5f;

        private const int Picture = 128;

        internal static readonly int Map = Shader.PropertyToID("_BaseMap");
        private static readonly int Bumps = Shader.PropertyToID("_BumpMap"), SoftEdge = Shader.PropertyToID("_SoftParticleFadeParams");
        private static Texture2D wisp;

        /// <summary>A copy of a mod's vapour material with our picture. The mod's already blends and takes light the right way.</summary>
        internal static Material Paint(Material mods, string name)
        {
            if (wisp == null) wisp = Draw();
            var ours = new Material(mods) { name = name };
            ours.SetTexture(Map, wisp);
            ours.SetTextureScale(Map, Vector2.one);
            ours.SetTextureOffset(Map, Vector2.zero);
            if (ours.HasProperty(Bumps)) ours.SetTexture(Bumps, null);
            // The game's smoke fades out within a metre of a surface, which would hide vapour that hugs the wing. Here it is 20 cm.
            if (ours.HasProperty(SoftEdge)) ours.SetVector(SoftEdge, new Vector4(0f, 5f, 0f, 0f));
            return ours;
        }

        /// <summary>Stretches the particles along their way, and lets each appear quickly, widen and fade.</summary>
        internal static void Shape(ParticleSystem particles, ParticleSystemRenderer drawn, Material paint)
        {
            ParticleSystem.SizeOverLifetimeModule size = particles.sizeOverLifetime;
            size.enabled = true;
            size.separateAxes = false;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, .6f, 1f, 1f));
            ParticleSystem.ColorOverLifetimeModule fade = particles.colorOverLifetime;
            fade.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, .2f), new GradientAlphaKey(.7f, .5f), new GradientAlphaKey(0f, 1f) });
            fade.color = gradient;

            drawn.sharedMaterial = paint;
            drawn.renderMode = ParticleSystemRenderMode.Stretch;
            drawn.lengthScale = Length;
            drawn.velocityScale = 0f;
            drawn.cameraVelocityScale = 0f;
            drawn.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            drawn.receiveShadows = false;
            drawn.maxParticleSize = 5f; // otherwise streaks shrink close to the camera
        }

        private static Texture2D Draw()
        {
            var picture = new Texture2D(Picture, Picture, TextureFormat.RGBA32, true) { name = "Vapour wisp", wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color32[Picture * Picture];
            for (int y = 0; y < Picture; y++)
                for (int x = 0; x < Picture; x++)
                    pixels[y * Picture + x] = new Color32(255, 255, 255, (byte)(255f * Opacity((x + .5f) / Picture, (y + .5f) / Picture)));
            picture.SetPixels32(pixels);
            picture.Apply(true, true);
            return picture;
        }

        /// <summary>The picture before it is stretched: nothing at the rim, and uneven, which the stretching turns into fine lines.</summary>
        internal static float Opacity(float x, float y)
        {
            float rim = Mathf.Clamp01(1f - 2f * Mathf.Sqrt((x - .5f) * (x - .5f) + (y - .5f) * (y - .5f)));
            float uneven = .55f * Mathf.PerlinNoise(5f * x + 7.3f, 5f * y + 2.9f) + .45f * Mathf.PerlinNoise(11f * x + 1.7f, 11f * y + 5.1f);
            return Mathf.Clamp01(rim * rim * (3f - 2f * rim) * Mathf.Clamp01(1.9f * uneven - .2f));
        }
    }
}
