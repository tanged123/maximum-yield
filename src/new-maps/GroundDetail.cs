using System;

namespace NewMaps;

/// <summary>How many pixels the drawn ground may be off its true shape, for one camera. It rises a little where a view holds more pieces of
/// ground than the budget, and falls again where there is room.
/// It only ever glides: a hundredth a frame, and never past <see cref="Coarsest"/>. A change of the whole view's detail at once is seen as
/// mountains that rebuild themselves. Boscali Summer doubled it, up to 127 pixels, whenever its count ran away (see <see cref="GroundPieces"/>),
/// and each time that flattened every mountain for seconds.</summary>
internal sealed class GroundDetail
{
    internal const float Finest = 2f, Coarsest = 4f, Step = 1.01f;
    internal const int Budget = 3000;   // pieces, with those that only throw a shadow into the picture

    internal float PixelError { get; private set; } = Finest;

    internal void Read(int pieces)
    {
        if (pieces > Budget) PixelError = Math.Min(Coarsest, PixelError * Step);
        else if (pieces < Budget * 4 / 5) PixelError = Math.Max(Finest, PixelError / Step);
    }
}
