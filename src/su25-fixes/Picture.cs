using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;

namespace Su25Fixes;

/// <summary>One picture: unpacked in the background, then kept for as long as the game runs.</summary>
internal sealed class Picture
{
    private readonly string file;
    private readonly bool linear;
    private Task<byte[]> unpacking;

    internal Texture2D Texture { get; private set; }

    internal Picture(string file, bool linear)
    {
        this.file = file;
        this.linear = linear;
        unpacking = Task.Run(() => Data.Unpack(file));
    }

    internal bool Unpacked => unpacking != null && unpacking.IsCompleted;

    internal void Upload()
    {
        Texture = Data.Texture(unpacking.GetAwaiter().GetResult(), "Su-25 Fixes " + file, linear);
        unpacking = null;
    }
}

/// <summary>Calls steps every frame until they are done.</summary>
internal sealed class Loader : MonoBehaviour
{
    private static Loader current;
    private static readonly List<Func<bool>> steps = new List<Func<bool>>();

    /// <param name="step">Returns false when it has nothing left to do. The same step runs only once at a time.</param>
    internal static void Start(Func<bool> step)
    {
        if (!steps.Contains(step)) steps.Add(step);
        if (current != null) return;
        var carrier = new GameObject("Su-25 Fixes") { hideFlags = HideFlags.HideAndDontSave };
        DontDestroyOnLoad(carrier);
        current = carrier.AddComponent<Loader>();
    }

    private void Update()
    {
        steps.RemoveAll(step => !step());
        if (steps.Count > 0) return;
        current = null;
        Destroy(gameObject);
    }
}
