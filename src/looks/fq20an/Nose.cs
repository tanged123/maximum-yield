using System;
using System.Threading.Tasks;
using UnityEngine;

namespace Looks.Fq20an;

/// <summary>The closed nose of one aircraft. It has a picture of its own, painted again for every livery that the aircraft puts on.</summary>
internal sealed class Nose : MonoBehaviour
{
    private static readonly string[] Slots = { "_Livery", "_Basecolor" };

    private Texture2D own;
    private Painting painting;

    /// <summary>
    /// The game has just put the livery's own picture on the nose, where it doesn't fit. The last paint goes back on at once, and the
    /// new one a moment later.
    /// </summary>
    internal void Wear(Texture livery)
    {
        Show();
        if (painting != null) Destroy(painting);
        painting = null;
        if (livery == null) return;
        painting = gameObject.AddComponent<Painting>();
        painting.Begin(DroneNoseLook.Paint(livery), pixels =>
        {
            if (own == null) own = DroneNoseLook.Empty("nose of one aircraft");
            Fill(own, pixels);
            Show();
        });
    }

    private void Show()
    {
        Material worn = GetComponent<Renderer>().material;
        foreach (string slot in Slots) worn.SetTexture(slot, own != null ? own : DroneNoseLook.Standard);
    }

    internal static void Fill(Texture2D picture, Color32[] pixels)
    {
        picture.SetPixels32(pixels);
        picture.Apply(true, false);
    }

    private void OnDestroy()
    {
        if (own != null) Destroy(own);
    }
}

/// <summary>Waits for a paint that is being made in the background, hands it over and goes.</summary>
internal sealed class Painting : MonoBehaviour
{
    private Task<Color32[]> work;
    private Action<Color32[]> then;

    internal void Begin(Task<Color32[]> started, Action<Color32[]> done)
    {
        work = started;
        then = done;
    }

    private void Update()
    {
        if (work == null || !work.IsCompleted) return;
        DroneNoseLook.Try(() => then(work.GetAwaiter().GetResult()));
        work = null;
        Destroy(this);
    }
}
