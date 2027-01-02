using System;

namespace NewMaps;

/// <summary>How many pixels the drawn ground may be off its true shape, for one camera. It rises a little where a view holds more pieces of
/// ground than the budget, and falls again where there is room.
/// It only ever glides: a hundredth a reading, and never past <see cref="Coarsest"/>. A change of the whole view's detail at once is seen as
/// mountains that rebuild themselves. Boscali Summer doubled it, up to 127 pixels, on any reading above 12,000. In the game such readings came
/// now and then from views that hold a few hundred pieces, and each one flattened every mountain for seconds.</summary>
internal sealed class GroundDetail
{
    internal const float Finest = 2f, Coarsest = 4f, Step = 1.01f;
    internal const int Budget = 3000;   // pieces, with those that only throw a shadow into the picture
    /// <summary>More than the three maps hold in any ordinary view (6,800 at 1440 lines), so a reading above it is worth a line in the log.</summary>
    internal const int Unlikely = 12000;

    internal float PixelError { get; private set; } = Finest;

    internal void Read(int pieces)
    {
        if (pieces > Budget) PixelError = Math.Min(Coarsest, PixelError * Step);
        else if (pieces < Budget * 4 / 5) PixelError = Math.Max(Finest, PixelError / Step);
    }
}
