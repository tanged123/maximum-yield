namespace Rosomakha;

/// <summary>
/// How the FS-20 grows into the KR-37. Everything that weighs, lifts, pushes or slows it grows by <see cref="Weight"/>, so it speeds up
/// and holds its height like the FS-20. Its parts move apart by <see cref="Span"/> and <see cref="Length"/>, so it turns more slowly.
/// Only numbers. model/speeds.py reads them and works out how it flies and hovers.
/// </summary>
internal static class SizeRules
{
    internal const float Weight = 2.5f;

    /// <summary>How much further out from the middle, and forwards or back, each part's weight and lift sit.</summary>
    internal const float Span = 1.9f, Length = 1.5f;

    /// <summary>Of both engines together, in newtons. The game's jet for the FS-20 has one engine, and one stands for both here.</summary>
    internal const float Thrust = 240000f, Afterburner = 95000f;

    /// <summary>What the lift fans take from the engines (N).</summary>
    internal const float FanLoss = 60000f;

    /// <summary>What the stick changes in the hover: the lift of the fans to pitch, and of the jets at the wingtips to roll (N).</summary>
    internal const float HoverPitch = -95000f, HoverRoll = 26000f;
}
