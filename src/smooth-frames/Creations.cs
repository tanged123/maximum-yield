using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using UnityEngine;
using UnityEngine.Experimental.Rendering;

namespace SmoothFrames
{
    /// <summary>
    /// Notes who makes new pictures, buffers and meshes for the graphics card, and which objects and effects start.
    /// Making and freeing graphics memory can stop the game for a moment, and that time shows up as waiting and not in
    /// the script that asked for it. Effects make theirs inside the engine, so only their names can tell.
    /// </summary>
    internal static class Creations
    {
        /// <summary>Finding the caller takes about a tenth of a millisecond, so it is not done for more than this many a minute.</summary>
        internal const int CallersAMinute = 600;

        /// <summary>What was made in the frame that is running, such as "new mesh by Mod.Class.Method".</summary>
        public static readonly HashSet<string> ThisFrame = new HashSet<string>();
        private static int callers;

        public static void Install()
        {
            var harmony = new Harmony("tanged123.smoothframes.creations");
            foreach ((string what, MethodBase method) in Find())
            {
                if (method == null) { Plugin.Log.LogWarning($"\"{what}\" can't be watched, Unity has changed."); continue; }
                Names[method] = what;
                harmony.Patch(method, prefix: new HarmonyMethod(typeof(Creations), nameof(Made)));
            }
            foreach (MethodInfo method in Spawners()) harmony.Patch(method, prefix: new HarmonyMethod(typeof(Creations), nameof(Spawned)));
            harmony.Patch(AccessTools.Method(typeof(ParticleSystem), nameof(ParticleSystem.Play), new[] { typeof(bool) }),
                prefix: new HarmonyMethod(typeof(Creations), nameof(Played)));
        }

        private static readonly Dictionary<MethodBase, string> Names = new Dictionary<MethodBase, string>();

        /// <summary>The methods that all other ways to make one of these go through.</summary>
        internal static IEnumerable<(string What, MethodBase Method)> Find()
        {
            Type texture = typeof(RenderTexture);
            yield return ("new mesh", AccessTools.Constructor(typeof(Mesh), Type.EmptyTypes));
            yield return ("new buffer", AccessTools.Method(typeof(GraphicsBuffer), "InternalInitialization"));
            yield return ("new compute buffer", AccessTools.Constructor(typeof(ComputeBuffer), new[] { typeof(int), typeof(int), typeof(ComputeBufferType), typeof(ComputeBufferMode), typeof(int) }));
            yield return ("new render texture", AccessTools.Constructor(texture, new[] { typeof(RenderTextureDescriptor) }));
            yield return ("new render texture", AccessTools.Constructor(texture, new[] { typeof(int), typeof(int), typeof(GraphicsFormat), typeof(GraphicsFormat), typeof(int) }));
            yield return ("new render texture", AccessTools.Method(texture, "Initialize"));
            yield return ("temporary render texture", AccessTools.Method(texture, nameof(RenderTexture.GetTemporary), new[] { typeof(RenderTextureDescriptor) }));
            yield return ("temporary render texture", AccessTools.Method(texture, "GetTemporaryImpl"));
            yield return ("render texture freed", AccessTools.Method(texture, nameof(RenderTexture.Release)));
        }

        /// <summary>The methods that every way of copying an object at once goes through. The first argument is the object.</summary>
        internal static IEnumerable<MethodInfo> Spawners() =>
            AccessTools.GetDeclaredMethods(typeof(UnityEngine.Object)).Where(m => m.ReturnType == typeof(UnityEngine.Object)
                && (m.Name.StartsWith("Internal_CloneSingle") || m.Name.StartsWith("Internal_InstantiateSingle")) && !m.Name.EndsWith("_Injected"));

        public static void Reset() => callers = 0;

        private static void Spawned(UnityEngine.Object __0)
        {
            if (__0 != null) ThisFrame.Add("spawned " + Plain(__0.name));
        }

        private static void Played(ParticleSystem __instance)
        {
            if (__instance != null) ThisFrame.Add("effect " + Plain(__instance.transform.root.name) + "/" + __instance.name);
        }

        private static string Plain(string name) => name.Replace("(Clone)", "").Trim();

        private static void Made(MethodBase __originalMethod)
        {
            if (!Names.TryGetValue(__originalMethod, out string what)) return;
            ThisFrame.Add(callers++ < CallersAMinute ? what + " by " + Caller(new StackTrace(2, false)) : what);
        }

        /// <summary>The first method that belongs to the game or a mod.</summary>
        internal static string Caller(StackTrace stack)
        {
            foreach (StackFrame frame in stack.GetFrames() ?? new StackFrame[0])
            {
                MethodBase method = frame.GetMethod();
                Type type = method?.DeclaringType;
                if (type == null || type == typeof(Creations)) continue;
                string space = type.Namespace ?? "";
                if (space.StartsWith("UnityEngine") && !space.StartsWith("UnityEngine.Rendering") || space.StartsWith("System") || space.StartsWith("HarmonyLib")) continue;
                return type.FullName + "." + method.Name;
            }
            return "the engine";
        }
    }
}
