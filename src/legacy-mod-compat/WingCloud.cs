using System;
using UnityEngine;

namespace LegacyModCompat
{
    /// <summary>
    /// The vapour over both wings of a JF-17, as one particle system. Each puff appears near the front of the wing, drifts back over it
    /// while it grows, and fades out before the rear edge. About 70 overlap over each wing, so no single one is seen. Made by
    /// <see cref="WingVapour"/>.
    /// </summary>
    internal sealed class WingCloud : MonoBehaviour
    {
        /// <summary>The game's layer "Effects". The mod's own layer is drawn twice from the cockpit.</summary>
        internal const int Layer = 10;

        /// <summary>Puffs a second over each wing.</summary>
        internal const float Rate = 170f;

        /// <summary>The longest that a puff lasts, in seconds.</summary>
        internal const float Longest = .5f;

        /// <summary>The mod draws its sheets at this opacity in the hardest turn.</summary>
        internal const float FullOpacity = .62f;

        /// <summary>How opaque the middle of one puff gets.</summary>
        private const float PuffOpacity = .13f;

        /// <summary>From farther away (m) the cloud is too small to see.</summary>
        private const float SeenFrom = 2000f;

        private const int MostPerFrame = 12, Picture = 128;

        private static readonly int Colour = Shader.PropertyToID("_BaseColor"), Map = Shader.PropertyToID("_BaseMap");
        private static Texture2D puff;

        private readonly System.Random random = new System.Random();
        private ParticleSystem puffs;
        private Material mods, ours;
        private MeshRenderer left, right;
        private float due;

        /// <summary>A new puff, in metres from the middle of the aircraft (x to the right, y up, z forward).</summary>
        internal struct Start
        {
            internal Vector3 Place, Speed;
            internal float Life, Size;
        }

        /// <summary>Takes strength and damage from the mod: its material's opacity and whether it shows the sheet of a wing.</summary>
        internal void Follow(Material sheets, MeshRenderer leftSheet, MeshRenderer rightSheet)
        {
            mods = sheets;
            left = leftSheet;
            right = rightSheet;
            // The mod's material already blends the right way. Only its picture, made for sheets, doesn't fit.
            ours = new Material(sheets) { name = "JF-17 wing cloud" };
            if (puff == null) puff = Draw();
            ours.SetTexture(Map, puff);
            ours.SetTextureScale(Map, Vector2.one);
            ours.SetTextureOffset(Map, Vector2.zero);

            puffs = gameObject.AddComponent<ParticleSystem>();
            ParticleSystem.MainModule main = puffs.main;
            main.simulationSpace = ParticleSystemSimulationSpace.Local; // it stays with the wing, as real vapour does
            main.maxParticles = (int)(2f * Rate * Longest) + 2 * MostPerFrame;
            main.startSpeed = 0f;
            ParticleSystem.EmissionModule emission = puffs.emission;
            emission.enabled = false; // only what LateUpdate asks for
            ParticleSystem.ShapeModule shape = puffs.shape;
            shape.enabled = false;
            ParticleSystem.SizeOverLifetimeModule size = puffs.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, .7f, 1f, 1f));
            ParticleSystem.ColorOverLifetimeModule fade = puffs.colorOverLifetime;
            fade.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, .25f), new GradientAlphaKey(.85f, .5f), new GradientAlphaKey(0f, 1f) });
            fade.color = gradient;

            ParticleSystemRenderer drawn = GetComponent<ParticleSystemRenderer>();
            drawn.sharedMaterial = ours;
            drawn.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            drawn.receiveShadows = false;
            drawn.maxParticleSize = 5f; // otherwise puffs shrink close to the camera
        }

        private void LateUpdate()
        {
            if (mods == null || left == null || right == null) return;
            bool overLeft = left.enabled, overRight = right.enabled;
            if (!overLeft && !overRight)
            {
                due = 0f;
                return;
            }
            float strength = Mathf.Clamp01(mods.GetColor(Colour).a / FullOpacity);
            float light = Light(RenderSettings.fogColor);
            // The whole cloud thickens and thins at once with the G load, also the puffs that are already there.
            ours.SetColor(Colour, new Color(.96f * light, .98f * light, light, strength));

            Camera eye = Camera.main;
            if (eye == null || (eye.transform.position - transform.position).sqrMagnitude > SeenFrom * SeenFrom) return;
            due = Mathf.Min(due + Rate * Time.deltaTime, MostPerFrame);
            for (; due >= 1f; due--)
            {
                if (overLeft) Emit(-1f, strength);
                if (overRight) Emit(1f, strength);
            }
        }

        private void Emit(float side, float strength)
        {
            Start start = Next(side, strength, Next, out float turn);
            puffs.Emit(new ParticleSystem.EmitParams
            {
                position = start.Place, velocity = start.Speed, startLifetime = start.Life, startSize = start.Size,
                rotation = turn * 360f, startColor = new Color(1f, 1f, 1f, PuffOpacity),
            }, 1);
        }

        // Not Unity's random numbers, which the game's own logic draws from.
        private float Next() => (float)random.NextDouble();

        /// <summary>Where a puff starts and how it moves. The wing's outline and place are the mod's: its sheets lie there.</summary>
        internal static Start Next(float side, float strength, Func<float> random, out float turn)
        {
            float along = Mathf.Pow(random(), 1.15f) * .9f + .02f; // 0 at the root, 1 at the tip, a little more near the root
            float front = Mathf.Lerp(1.45f, -.15f, along), rear = Mathf.Lerp(-2.45f, -2.05f, along);
            float life = Mathf.Lerp(.3f, Longest, random());
            float from = front - .15f - .5f * random() * (front - rear);
            float height = .16f + .16f * random() * (1f - .4f * along);
            turn = random();
            return new Start
            {
                Place = new Vector3(side * (1.45f + 3.05f * along), -.45f + height, .2f + from),
                Speed = new Vector3(0f, .25f * strength, .85f * (rear - from)) / life,
                Life = life,
                // The size at the end of its life. It starts at 0.7 of that.
                Size = 1.5f * Mathf.Lerp(.95f, 1.5f, random()) * (1f - .35f * along) * (.8f + .3f * strength),
            };
        }

        /// <summary>How bright the vapour is, from the colour of the air: white by day, dim at night.</summary>
        internal static float Light(Color air) => Mathf.Clamp(1.6f * (.3f * air.r + .59f * air.g + .11f * air.b), .12f, 1f);

        private static Texture2D Draw()
        {
            var picture = new Texture2D(Picture, Picture, TextureFormat.RGBA32, true) { name = "Soft puff", wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color32[Picture * Picture];
            for (int y = 0; y < Picture; y++)
                for (int x = 0; x < Picture; x++)
                    pixels[y * Picture + x] = new Color32(255, 255, 255, (byte)(255f * Opacity((x + .5f) / Picture, (y + .5f) / Picture)));
            picture.SetPixels32(pixels);
            picture.Apply(true, true);
            return picture;
        }

        /// <summary>One puff's picture: thickest in the middle, nothing at the rim, slightly uneven.</summary>
        internal static float Opacity(float x, float y)
        {
            float rim = Mathf.Clamp01(1f - 2f * Mathf.Sqrt((x - .5f) * (x - .5f) + (y - .5f) * (y - .5f)));
            float soft = Mathf.Pow(rim * rim * (3f - 2f * rim), 1.3f);
            float uneven = .62f * Mathf.PerlinNoise(4f * x + 7.3f, 4f * y + 2.9f) + .38f * Mathf.PerlinNoise(9f * x + 1.7f, 9f * y + 5.1f);
            return Mathf.Clamp01(soft * (.6f + .6f * uneven));
        }

        private void OnDestroy()
        {
            if (ours != null) Destroy(ours);
        }
    }
}
