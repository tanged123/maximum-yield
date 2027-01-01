using System;
using UnityEngine;

namespace LegacyModCompat
{
    /// <summary>
    /// The vapour over both wings of a JF-17, as one particle system. Each streak appears near the front of the wing, rushes back over it
    /// and fades out around the rear edge. About 50 overlap over each wing, so no single one is seen. Made by <see cref="WingVapour"/>.
    /// </summary>
    internal sealed class WingCloud : MonoBehaviour
    {
        /// <summary>The game's layer "Effects". The mod's own layer is drawn twice from the cockpit.</summary>
        internal const int Layer = 10;

        /// <summary>Streaks a second over each wing.</summary>
        internal const float Rate = 600f;

        /// <summary>The mod draws its sheets at this opacity in the hardest turn.</summary>
        internal const float FullOpacity = .62f;

        /// <summary>How opaque the middle of one streak gets.</summary>
        private const float StreakOpacity = .34f;

        /// <summary>From farther away (m) the cloud is too small to see.</summary>
        private const float SeenFrom = 2000f;

        private const int MostPerFrame = 40;

        private static readonly int Colour = Shader.PropertyToID("_BaseColor");

        private readonly System.Random random = new System.Random();
        private ParticleSystem streaks;
        private Material mods, ours;
        private MeshRenderer left, right;
        private float due;

        /// <summary>A new streak, in metres from the middle of the aircraft (x to the right, y up, z forward).</summary>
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
            ours = VapourStreaks.Paint(sheets, "JF-17 wing vapour");

            streaks = gameObject.AddComponent<ParticleSystem>();
            ParticleSystem.MainModule main = streaks.main;
            main.simulationSpace = ParticleSystemSimulationSpace.Local; // it stays with the wing, as real vapour does
            main.maxParticles = (int)(2f * Rate * VapourStreaks.Longest) + 2 * MostPerFrame;
            main.startSpeed = 0f;
            ParticleSystem.EmissionModule emission = streaks.emission;
            emission.enabled = false; // only what LateUpdate asks for
            ParticleSystem.ShapeModule shape = streaks.shape;
            shape.enabled = false;
            VapourStreaks.Shape(streaks, GetComponent<ParticleSystemRenderer>(), ours);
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
            // The whole cloud thickens and thins at once with the G load, also the streaks that are already there.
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
            Start start = Next(side, strength, Next);
            streaks.Emit(new ParticleSystem.EmitParams
            {
                position = start.Place, velocity = start.Speed, startLifetime = start.Life, startSize = start.Size,
                startColor = new Color(1f, 1f, 1f, StreakOpacity),
            }, 1);
        }

        // Not Unity's random numbers, which the game's own logic draws from.
        private float Next() => (float)random.NextDouble();

        /// <summary>Where a streak starts and how it moves. The wing's outline and place are the mod's: its sheets lie there.</summary>
        internal static Start Next(float side, float strength, Func<float> random)
        {
            float along = Mathf.Pow(random(), 1.15f) * .9f + .02f; // 0 at the root, 1 at the tip, a little more near the root
            float front = Mathf.Lerp(1.45f, -.15f, along), rear = Mathf.Lerp(-2.45f, -2.05f, along);
            float from = front - .1f - .6f * random() * (front - rear);
            float height = .1f + .2f * random() * (1f - .4f * along);
            return new Start
            {
                Place = new Vector3(side * (1.45f + 3.05f * along), -.45f + height, .2f + from),
                Speed = new Vector3(0f, .5f * strength, -VapourStreaks.Speed * Mathf.Lerp(.8f, 1.25f, random())),
                Life = Mathf.Lerp(VapourStreaks.Shortest, VapourStreaks.Longest * .75f, random()), // the wing is shorter than the J-20A's
                Size = Mathf.Lerp(.5f, .95f, random()) * (1f - .3f * along) * (.8f + .3f * strength), // the width at the end of its life
            };
        }

        /// <summary>How bright the vapour is, from the colour of the air: white by day, dim at night.</summary>
        internal static float Light(Color air) => Mathf.Clamp(1.6f * (.3f * air.r + .59f * air.g + .11f * air.b), .12f, 1f);

        private void OnDestroy()
        {
            if (ours != null) Destroy(ours);
        }
    }
}
