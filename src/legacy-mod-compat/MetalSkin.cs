using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using UnityEngine;

namespace LegacyModCompat
{
    /// <summary>
    /// The game tells metal from concrete by the physics material of what was hit: "Metal" on aircraft, none on concrete and
    /// buildings. Some modded airframes have none, so bullets throw concrete dust from them, and since the game does no damage
    /// between two equal materials, scraping along concrete doesn't hurt them.
    ///
    /// Bullets: every aircraft part without a material counts as metal. This changes nothing but the effect.
    /// Sound: parts of modded aircraft without a hit sound get the game's.
    /// Scraping: the parts of the aircraft in <see cref="Scrapes"/> count as metal when they hit the ground or a building.
    /// They don't get the material itself, because their mods' racks and bombs have none either: each that touched its own
    /// aircraft would then damage it.
    /// </summary>
    internal static class MetalSkin
    {
        /// <summary>
        /// Aircraft that may be damaged by scraping, by jsonKey. Only those that clear the runway at least as well as the
        /// game's own on ordinary take-offs and landings; the README has the measurements and the ones that don't.
        /// </summary>
        internal static readonly HashSet<string> Scrapes = new HashSet<string>
        {
            "A55BEvictor_Local", "SuperBuccaneerS1A_Local",
            "jp_superheavy_ground_test", "jp_bg280_bomber", // Courier and Bastion
        };

        /// <summary>The game's Ibis has no hit sounds either. That is the game's own choice.</summary>
        private const string Silent = "UtilityHelo1";

        /// <summary>Prefab name of the game's aircraft that lends its material and sound.</summary>
        private const string Donor = "Fighter1";

        private static readonly AccessTools.FieldRef<UnitPart, AudioClip> HitSound = AccessTools.FieldRefAccess<UnitPart, AudioClip>("hitSound");
        private static readonly HashSet<string> Reported = new HashSet<string>();

        private static PhysicsMaterial metal;
        private static AudioClip sound;

        /// <summary>Call once the game's aircraft are loaded.</summary>
        internal static void Install(Harmony harmony)
        {
            AeroPart part = PrefabRepairs.FindVanilla(Donor).unitPrefab.GetComponentsInChildren<AeroPart>(true).First(p => HitSound(p) && SurfaceOf(p));
            metal = SurfaceOf(part);
            sound = HitSound(part);
            harmony.PatchAll(typeof(MetalSkin));
        }

        private static PhysicsMaterial SurfaceOf(AeroPart part)
        {
            Collider collider = part.GetComponent<Collider>();
            return collider ? collider.sharedMaterial : null;
        }

        /// <summary>Last, so that other mods' changes to the same method find it as the game has it.</summary>
        [HarmonyPatch(typeof(BulletSim.Bullet), nameof(BulletSim.Bullet.TrajectoryTrace))]
        [HarmonyTranspiler]
        [HarmonyPriority(Priority.Last)]
        private static IEnumerable<CodeInstruction> AskForSurface(IEnumerable<CodeInstruction> code)
        {
            MethodInfo asked = AccessTools.PropertyGetter(typeof(Collider), nameof(Collider.sharedMaterial));
            int found = 0;
            foreach (CodeInstruction step in code)
            {
                if (step.Calls(asked))
                {
                    found++;
                    step.opcode = OpCodes.Call;
                    step.operand = AccessTools.Method(typeof(MetalSkin), nameof(Surface));
                }
                yield return step;
            }
            if (found == 0) Plugin.Log.LogWarning("Bullets no longer ask what they hit. Some modded aircraft look like concrete when hit.");
        }

        internal static PhysicsMaterial Surface(Collider hit)
        {
            PhysicsMaterial surface = hit.sharedMaterial;
            return !surface && hit.TryGetComponent(out AeroPart _) ? metal : surface;
        }

        /// <summary>
        /// The game compares the material of what a part hit with the part's own. Only the second question is redirected.
        /// </summary>
        [HarmonyPatch(typeof(AeroPart), "OnCollisionEnter")]
        [HarmonyTranspiler]
        private static IEnumerable<CodeInstruction> AskForOwnSurface(IEnumerable<CodeInstruction> code)
        {
            MethodInfo own = AccessTools.PropertyGetter(typeof(Collision), nameof(Collision.thisCollider));
            MethodInfo asked = AccessTools.PropertyGetter(typeof(Collider), nameof(Collider.sharedMaterial));
            bool afterOwn = false, found = false;
            foreach (CodeInstruction step in code)
            {
                if (afterOwn && step.Calls(asked))
                {
                    found = true;
                    yield return new CodeInstruction(OpCodes.Ldarg_1);
                    step.opcode = OpCodes.Call;
                    step.operand = AccessTools.Method(typeof(MetalSkin), nameof(SurfaceInCollision));
                }
                afterOwn = step.Calls(own);
                yield return step;
            }
            if (!found) Plugin.Log.LogWarning("Aircraft parts no longer ask what they are made of. Some modded aircraft take no scraping damage.");
        }

        internal static PhysicsMaterial SurfaceInCollision(Collider own, Collision collision) =>
            // Only the ground and buildings have no body.
            OwnSurface(own, collision.body == null);

        internal static PhysicsMaterial OwnSurface(Collider own, bool hitTheGround)
        {
            PhysicsMaterial surface = own.sharedMaterial;
            return !surface && hitTheGround && own.TryGetComponent(out AeroPart part) && Scrapes.Contains(KeyOf(part.parentUnit)) ? metal : surface;
        }

        private static string KeyOf(Unit unit) => unit && unit.definition ? unit.definition.jsonKey ?? "" : "";

        /// <summary>All parts are still below the aircraft here; in flight the game detaches them.</summary>
        [HarmonyPatch(typeof(Aircraft), nameof(Aircraft.Awake))]
        [HarmonyPostfix]
        private static void GiveSounds(Aircraft __instance)
        {
            string key = KeyOf(__instance);
            if (key == Silent) return;
            try
            {
                int sounds = __instance.GetComponentsInChildren<AeroPart>(true).Count(GiveSound);
                if (sounds > 0 && Reported.Add(key)) Plugin.Log.LogInfo($"{key}: the game's hit sound on {sounds} parts that had none");
            }
            catch (Exception e)
            {
                Plugin.Log.LogError($"{key} may be silent when hit: {e}");
            }
        }

        /// <summary>Whether the part had no sound of its own and got the game's.</summary>
        internal static bool GiveSound(AeroPart part)
        {
            if (HitSound(part)) return false;
            HitSound(part) = sound;
            return true;
        }
    }
}
