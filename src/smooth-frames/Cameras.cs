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
            public string Name, Short, Open;
            public int Frames;
            public long Time;
        }

        /// <summary>By camera and what was open while it drew.</summary>
        private static readonly Dictionary<(int, string), View> views = new Dictionary<(int, string), View>();
        private static readonly Dictionary<string, int> openFor = new Dictionary<string, int>();
        private static int counted = -1;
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
            openFor.Clear();
            DrawnThisFrame.Clear();
        }

        private static void Begin(ScriptableRenderContext context, Camera camera) => started = Stopwatch.GetTimestamp();

        private static void End(ScriptableRenderContext context, Camera camera)
        {
            long time = Stopwatch.GetTimestamp() - started;
            string open = Menus.Open();
            if (counted != Time.frameCount)
            {
                counted = Time.frameCount;
                openFor.TryGetValue(open, out int before);
                openFor[open] = before + 1;
            }
            (int, string) key = (camera.GetInstanceID(), open);
            if (!views.TryGetValue(key, out View view)) views[key] = view = new View { Name = Describe(camera), Short = "camera " + camera.name, Open = open };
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
            foreach (IGrouping<string, View> camera in views.Values.GroupBy(v => v.Name).OrderByDescending(g => g.Sum(v => v.Time)))
                text.Append($"{Meter.Ms(camera.Sum(v => v.Time)) / frames:F3}\t{(double)camera.Sum(v => v.Frames) / frames:P0}\t{camera.Key}\n");
            if (openFor.Count < 2 && !openFor.Keys.Any(o => o.Contains("RTS"))) return;
            text.Append("-- the same by what was open, ms in a frame like that, frames\n");
            foreach (View view in views.Values.Where(v => openFor[v.Open] >= 30).OrderBy(v => v.Name).ThenBy(v => v.Open))
                text.Append($"{Meter.Ms(view.Time) / openFor[view.Open]:F3}\t{openFor[view.Open]}\t{view.Open}: {view.Name}\n");
        }
    }
}
