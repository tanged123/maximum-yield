using System;

namespace Sparrowhawk;

/// <summary>
/// How hard the rotors push at each speed. Rotors have a certain power, so they push hardest in the hover and weakly at speed, where
/// the VT-7's jets push the same all the way. Speeds in m/s, forces in newtons. model/speeds.py works out from these how fast it flies.
/// </summary>
internal static class SpeedRules
{
    internal static readonly (float Speed, float Force)[] Thrust = { (0f, 122000f), (40f, 116000f), (70f, 98000f), (100f, 72000f), (130f, 54000f), (167f, 41000f), (200f, 20000f), (240f, 0f) };

    /// <summary>What the engines and rotors at each wingtip add to the drag area (m²).</summary>
    internal const float TipDrag = .9f;
}
