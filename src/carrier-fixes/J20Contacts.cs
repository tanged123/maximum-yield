namespace CarrierFixes;

/// <summary>
/// The J-20 checks its joints at every physics step, and switches its own flight controls off for good when one is stronger
/// than its author made it. <see cref="JointHold"/> does exactly that, so the jet then flew straight into the sea. The
/// check also keeps neighbouring parts from colliding, which stays as it was last set while the check is skipped.
/// </summary>
internal static class J20Contacts
{
    /// <returns>False, which skips the J-20's check, while its joints are held.</returns>
    internal static bool BeforeRefresh(Aircraft ___aircraft) => !JointHold.IsHeld(___aircraft);
}
