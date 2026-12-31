using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using UnityEngine;

namespace SmoothFrames
{
    /// <summary>
    /// The game starts the sound of an open airbrake, of a charging power supply and of a rolling wheel again in every frame in which it isn't
    /// playing. When a mod has switched off the object that holds the sound, it never plays, so Unity writes "Can not play a
    /// disabled audio source" in every frame. Such a sound is now left alone; it couldn't be heard before either.
    /// </summary>
    internal static class SilentSounds
    {
        private static readonly (Type Type, string Method)[] Starters = { (typeof(Airbrake), "Update"), (typeof(PowerSupply), "FixedUpdate"), (typeof(LandingGear), "FixedUpdate") };
        private static readonly MethodInfo Play = AccessTools.Method(typeof(AudioSource), nameof(AudioSource.Play), Type.EmptyTypes);
        private static readonly HashSet<string> Reported = new HashSet<string>();

        public static void Install(Harmony harmony)
        {
            foreach ((Type type, string name) in Starters)
            {
                MethodInfo method = AccessTools.DeclaredMethod(type, name) ?? throw new MissingMethodException(type.Name, name);
                Plugin.Rewrite(harmony, method, typeof(SilentSounds), nameof(Replace));
            }
        }

        private static IEnumerable<CodeInstruction> Replace(IEnumerable<CodeInstruction> code)
        {
            int found = 0;
            foreach (CodeInstruction step in code)
            {
                if (step.Calls(Play))
                {
                    found++;
                    step.opcode = OpCodes.Call;
                    step.operand = AccessTools.Method(typeof(SilentSounds), nameof(PlayIfOn));
                }
                yield return step;
            }
            if (found == 0) throw new InvalidOperationException("It starts its sound in a different way.");
        }

        private static void PlayIfOn(AudioSource sound)
        {
            if (sound.isActiveAndEnabled) sound.Play();
            else if (Reported.Count < 20)
            {
                string name = $"{sound.name} of {sound.transform.root.name}";
                if (Reported.Add(name)) Plugin.Log.LogInfo($"Switched-off sound left alone: {name}.");
            }
        }
    }
}
