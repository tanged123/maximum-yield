// Checks when vapour forms and how the wings are found: dotnet run --project src/wing-vapour/check/rules
using System;
using System.Collections.Generic;
using System.Linq;
using WingVapour;

int failures = 0;
void That(bool ok, string what)
{
    Console.WriteLine((ok ? "ok    " : "FAIL  ") + what);
    if (!ok) failures++;
}

// A 15 t fighter at 250 m/s near the ground, in ordinary air, unless said otherwise.
float Turn(float g, float speed = 250f, float damp = .4f, float density = 1.1f, float tonnes = 15f, float angle = 5f) =>
    Rules.Wings(g, angle, speed, speed / 340f, density, damp, tonnes);

That(Turn(1f) == 0f, "no vapour in level flight");
That(Turn(4f) == 0f, "none in a gentle turn");
That(Turn(7f) > .2f, "clear vapour at 7 G");
That(Turn(9f) > Turn(7f) && Turn(7f) > Turn(6f), "more with more G");
That(Turn(7f, 250f) > Turn(7f, 120f) && Turn(7f, 70f) == 0f, "more with more speed, none when slow");
That(Turn(6f, damp: 1f) > Turn(6f) && Turn(6f) >= Turn(6f, damp: 0f), "more in damp air");
That(Turn(4f, damp: 1f) > 0f, "a gentle turn is enough in a cloud");
That(Turn(4f, tonnes: 100f) > Turn(4f), "a bomber needs fewer G than a fighter");
That(Turn(1.5f, 100f, angle: 26f) > 0f && Turn(1.5f, 100f, angle: 10f) == 0f, "slow flight at a steep angle gives a little");
That(Turn(-4f) == 0f, "none over the wing when pushing");
That(Enumerable.Range(0, 2000).All(i => Turn(i % 20, i / 4f, i % 11 / 10f, i % 13 / 10f, 1f + i % 200) is >= 0f and <= 1f), "always between 0 and 1");

That(Rules.Cone(.8f, 1.1f, .5f) == 0f && Rules.Cone(1.2f, 1.1f, .5f) == 0f, "no shock cone away from Mach 1");
That(Rules.Cone(.995f, 1.1f, .5f) > .9f, "a full one at Mach 1 in ordinary air near the ground");
That(Rules.Cone(.995f, .2f, .5f) == 0f && Rules.Cone(.995f, 1.1f, .1f) == 0f, "none in thin or dry air");
That(Rules.Damp(.4f, 1800f, 1800f) > Rules.Damp(.4f, 500f, 1800f), "the clouds' height is damper");
That(Rules.Damp(1f, 12000f, 1800f) < .11f, "high up the air is dry");

float value = 0f;
for (int i = 0; i < 10; i++) value = Rules.Follow(value, 1f, .02f);
That(value > .85f, "vapour is there within a fifth of a second");
That(Rules.Coarse(50f, 12f) == 1f && Rules.Coarse(3000f, 12f) == 4f, "far away it takes fewer streaks");

// The same picture on every size: streaks alive over a wing of one chord by one chord.
float Alive(float chord)
{
    float width = Flow.Width(chord), life = Flow.Life(chord);
    return Flow.Rate(chord * chord, width, life, Flow.Layers) * life;
}
That(Math.Abs(Alive(3f) / Alive(8f) - 1f) < .01f, "a small and a big wing get the same number of streaks");
That(Flow.Life(2f) >= Flow.Shortest && Flow.Life(30f) == Flow.Longest, "a streak is gone within a fifth of a second");

// Made-up aircraft. A flat piece is given by its corners (x, z) at one height.
void Piece(Relief relief, int part, float y, params (float x, float z)[] corners)
{
    float[] points = corners.SelectMany(c => new[] { c.x, y, c.z }).ToArray();
    relief.Add(points, Enumerable.Range(1, corners.Length - 2).SelectMany(i => new[] { 0, i, i + 1 }).ToArray(), part);
}
void Both(Relief relief, int part, float y, params (float x, float z)[] corners)
{
    Piece(relief, part, y, corners);
    Piece(relief, part + 1, y, corners.Select(c => (-c.x, c.z)).ToArray());
}
List<Layout.Station> Wing(Relief relief, float side) => Layout.Wing(side, relief.HalfSpan, relief.Front, relief.Back, relief.Feel);

var jet = new Relief();
Piece(jet, 0, .5f, (-.8f, 9f), (.8f, 9f), (.8f, -7f), (-.8f, -7f));          // body
Both(jet, 1, 0f, (.8f, 3f), (6f, -1f), (6f, -3f), (.8f, -3f));              // wing
Both(jet, 3, 0f, (.8f, -4.5f), (3f, -5.5f), (3f, -7f), (.8f, -7f));         // tailplane
Both(jet, 5, .1f, (.8f, 6.5f), (2f, 5.5f), (2f, 5f), (.8f, 5f));            // canard
jet.Add(new[] { 1.2f, 0f, -3f, 1.4f, 3f, -5f, 1.2f, 0f, -6f }, new[] { 0, 1, 2 }, 7); // fin
Piece(jet, 8, -.6f, (3.9f, 4f), (4.1f, 4f), (4.1f, -2f), (3.9f, -2f));       // missile under the right wing
List<Layout.Station> right = Wing(jet, 1f), left = Wing(jet, -1f);
That(right.Count == Layout.Stations && left.Count == right.Count, "both wings of a jet are found from root to tip");
That(right.All(s => s.Out < .15f || s.FrontPart == 1 && s.BackPart == 1), "the wing, not the tail, canard, fin or missile");
That(left.Where(s => s.Out > .15f).All(s => s.X < 0f && s.FrontPart == 2), "the left one lies on the left");
Layout.Station outer = right[^1];
float front = 3f - (outer.X - .8f) * 4f / 5.2f;
That(Math.Abs(outer.FrontZ - front) < .4f && Math.Abs(outer.BackZ + 3f) < .4f, "its edges fit");
That(right[0].FrontZ < 5f && right[0].BackZ > -4.5f, "over the body it goes on from the wing, without nose and tail");

var bomber = new Relief();
Both(bomber, 0, 1f, (1f, 10f), (28f, -6f), (28f, -9f), (1f, 0f));
Both(bomber, 2, .2f, (10.4f, 14f), (11.4f, 14f), (11.4f, 4f), (10.4f, 4f)); // engines in front of the wing
List<Layout.Station> swept = Wing(bomber, 1f);
That(swept.Count == Layout.Stations && swept.All(s => s.FrontPart == 0), "engines in front of a wing don't pull the vapour forward");

var awacs = new Relief();
Both(awacs, 0, 0f, (1f, 4f), (20f, -2f), (20f, -4f), (1f, -3f));
Piece(awacs, 2, 5f, (-4.5f, 5f), (4.5f, 5f), (4.5f, -4f), (-4.5f, -4f));     // radar dish
That(Wing(awacs, 1f) is { Count: >= 6 } under && under.All(s => s.FrontY < 1f), "a radar dish above the body isn't a wing");

var helicopter = new Relief();
Piece(helicopter, 0, 0f, (-1f, 5f), (1f, 5f), (1f, -5f), (-1f, -5f));
Both(helicopter, 1, 0f, (1f, -4f), (2f, -4f), (2f, -4.5f), (1f, -4.5f));
That(Wing(new Relief(), 1f).Count == 0, "nothing is found on nothing");

That(Relief.Half(0x3C00) == 1f && Relief.Half(0xC100) == -2.5f && Relief.Half(0) == 0f, "short numbers are read right");

Console.WriteLine(failures == 0 ? "All checks passed" : failures + " checks FAILED");
return failures == 0 ? 0 : 1;
