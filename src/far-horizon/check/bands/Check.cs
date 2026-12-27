// Checks the sums behind the far forests: dotnet run --project src/far-horizon/check/bands
using System;
using FarHorizon.Forests;

int failures = 0;
void That(bool ok, string what)
{
    Console.WriteLine((ok ? "ok    " : "FAIL  ") + what);
    if (!ok) failures++;
}

const float Clump = 34.3f, GameRange = 4000f, GameShadows = 2000f;
Bands usual = Bands.For(1080f, 50f, Clump, GameRange, 1f, GameShadows);
That(usual.Near is > 850f and < 920f, $"at 1080p a clump is drawn as a model up to about 880 m ({usual.Near:F0})");
That(usual.Far == 3f * GameRange, "trees reach three times as far as the game's");
That(usual.Near < usual.Shadow && usual.Shadow == GameShadows && usual.Shadow < usual.Full && usual.Full < usual.ThinFrom && usual.ThinFrom < usual.Far,
    "the bands lie in order");
That(Bands.For(2160f, 50f, Clump, GameRange, 2f, GameShadows) is { Far: 20000f, Near: <= 2500f }, "a 4K screen at the largest range stays within the limits");
That(Bands.For(1080f, 50f, Clump, GameRange, 1f, 12000f).Shadow == GameRange, "shadows never reach past the game's own trees");
Bands least = Bands.For(1080f, 50f, Clump, 300f, .5f, GameShadows);
That(least.Near == 150f && least.Shadow >= least.Near && least.Far >= least.Shadow, "a very short tree range is respected");

bool units = true, upright = true;
for (int row = 0; row < Views.Grid; row++)
for (int column = 0; column < Views.Grid; column++)
{
    var d = Views.Direction(column, row);
    double flat = Math.Sqrt(d.x * d.x + d.z * d.z);
    units &= d.y >= 0f && Math.Abs(flat * flat + d.y * d.y - 1) < 1e-5 && d.y <= flat * Views.MaxRise + 1e-5;
    var (right, up) = Views.Basis(d);
    upright &= Math.Abs(right.x * d.x + right.y * d.y + right.z * d.z) < 1e-5 && Math.Abs(up.x * d.x + up.y * d.y + up.z * d.z) < 1e-5
        && right.y == 0f && up.y >= -1e-6;
}
That(units, "every picture is taken from the side or from up to 40 degrees above");
That(upright, "every picture stands upright and faces its viewer");

Console.WriteLine(failures == 0 ? "All checks passed" : failures + " checks FAILED");
return failures == 0 ? 0 : 1;
