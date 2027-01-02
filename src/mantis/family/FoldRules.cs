namespace Mantis.Family;

/// <summary>When the carrier version folds its wings. Nothing here needs the game.</summary>
internal static class FoldRules
{
    /// <summary>It folds when it has come to rest with the engine idle, and spreads as soon as it gets power or rolls away.</summary>
    internal static bool Stands(float speed, float throttle, bool isFolded) => speed < (isFolded ? 4f : 1f) && throttle < 0.3f;
}
