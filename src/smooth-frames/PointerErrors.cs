using System.Collections.Generic;
using System.Linq;
using System.Threading;
using UnityEngine;

namespace SmoothFrames
{
    /// <summary>
    /// Unity sometimes writes hundreds of "Invalid memory pointer" errors while the view is in a cockpit, without saying
    /// what they are about. They come from geometry that is made anew every frame. This writes down which lines,
    /// trails and particles were drawn when they began, so that sessions can be compared.
    /// </summary>
    internal sealed class PointerErrors : MonoBehaviour
    {
        private const string Text = "Invalid memory pointer was detected in ThreadsafeLinearAllocator";
        private const float Quiet = 5;
        private const int MostReports = 5, NamesShown = 40;

        private static readonly HashSet<string> Remade = new HashSet<string> { "LineRenderer", "TrailRenderer", "ParticleSystemRenderer", "VFXRenderer", "BillboardRenderer", "SpriteRenderer" };

        private int count;
        private int reported, reports;
        private float last = float.NegativeInfinity;

        // Unity may write from any thread, so this only counts.
        private void OnEnable() => Application.logMessageReceivedThreaded += Received;
        private void OnDisable() => Application.logMessageReceivedThreaded -= Received;

        private void Received(string text, string trace, LogType type)
        {
            if (text.StartsWith(Text, System.StringComparison.Ordinal)) Interlocked.Increment(ref count);
        }

        private void Update()
        {
            int now = Volatile.Read(ref count);
            if (now == reported) return;
            reported = now;
            bool begins = Time.unscaledTime - last > Quiet;
            last = Time.unscaledTime;
            if (!begins || ++reports > MostReports) return;

            CameraStateManager view = SceneSingleton<CameraStateManager>.i;
            string following = view && view.followingUnit ? view.followingUnit.unitName : "nothing";
            IEnumerable<string> drawn = FindObjectsByType<Renderer>(FindObjectsSortMode.None)
                .Where(renderer => renderer.isVisible && Remade.Contains(renderer.GetType().Name))
                .GroupBy(renderer => $"{renderer.GetType().Name} {renderer.name} of {renderer.transform.root.name}")
                .OrderBy(group => group.Key).Take(NamesShown).Select(group => $"{group.Count()} {group.Key}");
            Plugin.Log.LogWarning($"Unity's memory pointer errors began ({now} so far), view {view?.currentState?.GetType().Name} of {following}. Drawn: {string.Join("; ", drawn)}");
        }
    }
}
