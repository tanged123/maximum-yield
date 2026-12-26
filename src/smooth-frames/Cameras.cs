using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Text;
using UnityEngine;
using UnityEngine.Rendering;

namespace SmoothFrames
{
    /// <summary>
    /// Counts what each camera draws: every one of them goes through the whole scene again, so a small picture in the
    /// cockpit can cost as much as the main view.
    /// </summary>
    internal static class Cameras
    {
        private sealed class View
        {
            public string Name, Short;
            public int Frames;
            public long Time;
        }

        private static readonly Dictionary<int, View> views = new Dictionary<int, View>();
        private static long started;

        /// <summary>The cameras that drew since the list was last cleared.</summary>
        public static readonly List<string> DrawnThisFrame = new List<string>();

        public static void Install()
        {
            RenderPipelineManager.beginCameraRendering += Begin;
            RenderPipelineManager.endCameraRendering += End;
        }

        public static void Remove()
        {
            RenderPipelineManager.beginCameraRendering -= Begin;
            RenderPipelineManager.endCameraRendering -= End;
        }

        public static void Reset()
        {
            views.Clear();
            DrawnThisFrame.Clear();
        }

        private static void Begin(ScriptableRenderContext context, Camera camera) => started = Stopwatch.GetTimestamp();

        private static void End(ScriptableRenderContext context, Camera camera)
        {
            long time = Stopwatch.GetTimestamp() - started;
            int id = camera.GetInstanceID();
            if (!views.TryGetValue(id, out View view)) views[id] = view = new View { Name = Describe(camera), Short = "camera " + camera.name };
            view.Frames++;
            view.Time += time;
            DrawnThisFrame.Add(view.Short);
        }

        private static string Describe(Camera camera)
        {
            Transform parent = camera.transform.parent;
            string place = parent == null ? "" : $" on {parent.name}, {camera.transform.root.name}";
            string target = camera.targetTexture == null ? "the screen" : $"{camera.targetTexture.name} with {camera.targetTexture.depth} bits of depth";
            return $"{camera.name}{place}: {camera.pixelWidth}x{camera.pixelHeight} to {target}, sees {camera.farClipPlane:F0} m, layers {camera.cullingMask:X8}";
        }

        /// <summary>A line for each camera that drew, the most expensive first.</summary>
        public static void Write(StringBuilder text, int frames)
        {
            text.Append("-- cameras, ms a frame on the main thread, share of the frames they drew in\n");
            foreach (View view in views.Values.OrderByDescending(v => v.Time))
                text.Append($"{Meter.Ms(view.Time) / frames:F3}\t{(double)view.Frames / frames:P0}\t{view.Name}\n");
        }
    }
}
