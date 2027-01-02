using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using BepInEx.Bootstrap;
using HarmonyLib;
using UnityEngine;

namespace LegacyModCompat
{
    /// <summary>
    /// Gives the J-20A's vapour in hard turns a sense of speed. Its mod fills the air over wings, canards and back with round puffs of up
    /// to 2 m that move at 1 m/s, so they look like cotton wool stuck to the aircraft. The mod goes on deciding where vapour forms and how
    /// much, by angle of attack, speed and damage. Only what one particle looks like and how it moves changes, to <see cref="VapourStreaks"/>.
    /// </summary>
    internal static class DragonVapour
    {
        internal const string Dragon = "reasonix.j20.single-dll";

        private const string Space = "Reasonix.J20.WingVapor.", Part = "reasonix.j20.wing-vapor";

        /// <summary>A streak's width in metres over the wings and the body. The canards, where the mod's puffs are small too, get 0.6 of that.</summary>
        private const float Thinnest = .55f, Widest = 1.15f, Small = .6f;

        /// <summary>The mod's puffs over the canards are at most this big (m), all others bigger.</summary>
        private const float SmallPuff = 1.2f;

        /// <summary>Streaks are smaller and shorter-lived than the mod's puffs, so there have to be more of them.</summary>
        private const float More = 2.5f;

        private const int Most = 384;

        /// <summary>How opaque the middle of one streak gets: over the wings, over the body, along the edge in front of the wing.</summary>
        private const float Wing = .42f, Body = .2f, Edge = .3f;

        private static PropertyInfo targets;
        private static FieldInfo particles, renderer, body, spec, edge;
        private static Material paint;
        private static bool told;

        internal static void Install(Harmony harmony)
        {
            if (!Chainloader.PluginInfos.ContainsKey(Dragon)) return;
            // The mod unpacks its vapour plugin from inside its own file, so that one is found by its own name.
            if (!Chainloader.PluginInfos.TryGetValue(Part, out var mod)) throw new InvalidOperationException("its vapour plugin didn't start");
            Hook(harmony, mod.Instance.GetType().Assembly);
        }

        /// <summary>Looks everything up first, so that a changed version of the mod is left alone as a whole.</summary>
        internal static void Hook(Harmony harmony, Assembly mod)
        {
            Type set = mod.GetType(Space + "EnhancementSet", true), target = mod.GetType(Space + "VaporTarget", true);
            targets = AccessTools.DeclaredProperty(set, "Targets");
            if (targets == null || targets.PropertyType != target.MakeArrayType()) throw new MissingMemberException(set.FullName, "Targets");
            particles = Field(target, "particles", typeof(ParticleSystem));
            renderer = Field(target, "renderer", typeof(ParticleSystemRenderer));
            body = Field(target, "dorsal", typeof(bool));
            spec = Field(target, "spec", mod.GetType(Space + "VaporBindingSpec", true));
            edge = Field(spec.FieldType, "lerx", typeof(bool));
            ConstructorInfo built = set.GetConstructors().Single();
            if (built.GetParameters().FirstOrDefault()?.ParameterType != typeof(Aircraft)) throw new MissingMethodException(set.FullName, "the constructor");
            harmony.Patch(built, postfix: new HarmonyMethod(typeof(DragonVapour), nameof(AfterBuild)));
        }

        private static FieldInfo Field(Type type, string name, Type holds)
        {
            FieldInfo field = AccessTools.DeclaredField(type, name);
            if (field == null || field.FieldType != holds) throw new MissingFieldException(type.FullName, name);
            return field;
        }

        // The mod reads each emitter's rate right after this, as the most that it will ever emit.
        private static void AfterBuild(object __instance, Aircraft __0)
        {
            try
            {
                Vector3 back = -__0.transform.forward;
                foreach (object target in (IEnumerable)targets.GetValue(__instance))
                    Change((ParticleSystem)particles.GetValue(target), (ParticleSystemRenderer)renderer.GetValue(target), back,
                        (bool)edge.GetValue(spec.GetValue(target)) ? Edge : (bool)body.GetValue(target) ? Body : Wing);
                if (told) return;
                told = true;
                Plugin.Log.LogInfo("The J-20A's wing vapour streams backwards");
            }
            catch (Exception e)
            {
                Plugin.Log.LogError($"The J-20A's wing vapour stays as its mod makes it: {e}");
            }
        }

        private static void Change(ParticleSystem system, ParticleSystemRenderer drawn, Vector3 back, float opacity)
        {
            if (paint == null) paint = VapourStreaks.Paint(drawn.sharedMaterial, "J-20A wing vapour");
            VapourStreaks.Shape(system, drawn, paint);

            ParticleSystem.MainModule main = system.main;
            float scale = main.startSize.constantMax < SmallPuff ? Small : 1f;
            main.startSize3D = false;
            main.startSize = new ParticleSystem.MinMaxCurve(scale * Thinnest, scale * Widest);
            main.startLifetime = new ParticleSystem.MinMaxCurve(VapourStreaks.Shortest, VapourStreaks.Longest);
            main.startSpeed = 0f;
            main.maxParticles = Most;
            Color colour = main.startColor.color;
            colour.a = opacity;
            main.startColor = colour;
            ParticleSystem.EmissionModule emission = system.emission;
            emission.rateOverTimeMultiplier *= More;
            ParticleSystem.RotationOverLifetimeModule turning = system.rotationOverLifetime;
            turning.enabled = false;
            ParticleSystem.ShapeModule shape = system.shape;
            if (shape.normalOffset > Above) shape.normalOffset = Above;

            // Each emitter is turned its own way, as it sits on a wing, a flap or a canard.
            Vector3 flow = system.transform.InverseTransformDirection(back) * VapourStreaks.Speed;
            ParticleSystem.VelocityOverLifetimeModule way = system.velocityOverLifetime;
            way.enabled = true;
            way.space = ParticleSystemSimulationSpace.Local;
            way.x = flow.x;
            way.y = flow.y;
            way.z = flow.z;
            way.speedModifier = new ParticleSystem.MinMaxCurve(.8f, 1.25f);
        }

        /// <summary>How far above the skin (m) vapour forms. The mod's puffs needed 40 cm because they were so big.</summary>
        private const float Above = .18f;
    }
}
