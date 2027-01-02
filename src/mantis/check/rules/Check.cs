// The drone's own sums, without the game: that it circles where it should, holds its height, and that its legs stand a hard landing.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Mantis;
using Mantis.Family;
using Mantis.Look;

internal static class Check
{
    private static int failures;

    private static int Main()
    {
        Circles(Rules.Medium, 140f, Rules.SightRange);
        Circles(Rules.High, 115f, 60000f);
        Heights(Rules.Medium, 15f);
        Heights(Rules.High, 6f);
        Landings();
        Deck();
        Folds();
        Surfaces();
        Shapes();
        NewNozzle();
        PaintedPieces();
        Breaking();
        Console.WriteLine(failures == 0 ? "All checks passed" : failures + " checks FAILED");
        return failures == 0 ? 0 : 1;
    }

    private static void That(bool ok, string what)
    {
        Console.WriteLine((ok ? "ok    " : "FAIL  ") + what);
        if (!ok) failures++;
    }

    /// <summary>A point that turns at most 1.5 g, told where to go once a second as in the game.</summary>
    private static void Circles(Rules.Watch watch, float speed, float sight)
    {
        const float step = 0.1f;
        (float middleX, float middleZ) = Rules.Middle(watch, 0f, 0f, -60000f, 0f);
        That(MathF.Abs(middleX + watch.StandOff) < 1f && MathF.Abs(middleZ) < 1f, "the circle lies towards home");
        (float nearX, _) = Rules.Middle(watch, 0f, 0f, -3000f, 0f);
        That(MathF.Abs(nearX + 3000f) < 1f, "an airbase closer than that is the middle itself");
        That(Rules.Middle(watch, 5f, 5f, 5f, 5f) == (5f, 5f), "a place at home is its own middle");

        foreach ((float startX, float startZ, string from) in new[] { (-60000f, 0f, "from home"), (5000f, 3000f, "from past the target"), (middleX, middleZ, "from the middle") })
        {
            float x = startX, z = startZ, heading = 0f, goalX = 0f, goalZ = 0f, least = float.MaxValue, most = 0f, farthest = 0f;
            for (int i = 0; i < 16000; i++)
            {
                if (i % 10 == 0) (goalX, goalZ) = Rules.Next(watch, x, z, middleX, middleZ);
                float turn = MathF.IEEERemainder(MathF.Atan2(goalZ - z, goalX - x) - heading, 2f * MathF.PI), limit = 9.81f * 1.1f / speed * step;
                heading += Math.Clamp(turn, -limit, limit);
                x += speed * step * MathF.Cos(heading);
                z += speed * step * MathF.Sin(heading);
                if (i < 12000) continue;
                float radius = MathF.Sqrt((x - middleX) * (x - middleX) + (z - middleZ) * (z - middleZ));
                least = MathF.Min(least, radius);
                most = MathF.Max(most, radius);
                farthest = MathF.Max(farthest, MathF.Sqrt(x * x + z * z + watch.Height * watch.Height));
            }
            That(least > watch.Radius * 0.8f && most < watch.Radius * 1.1f, $"{from} it settles on a circle of {least / 1000f:F1} to {most / 1000f:F1} km");
            That(farthest < sight, $"{from} the watched place stays in sight, {farthest / 1000f:F1} km at most");
        }
    }

    private static void Heights(Rules.Watch watch, float climb)
    {
        float asked = 50f, height = 50f;
        for (int second = 0; second < 2000; second++)
        {
            asked = Rules.NextHeight(watch, asked, height);
            That2(asked - height <= watch.Lead + 0.1f, "it asks for too steep a climb");
            height += Math.Clamp(asked - height, -15f, climb);
        }
        That(MathF.Abs(height - watch.Height) < 1f, "after take-off it reaches its height and stays there");
        for (int second = 0; second < 300; second++) asked = Rules.NextHeight(watch, MathF.Max(asked + 5f, 0f), height); // the game adds 5 m a second
        That(asked <= watch.Height + 5f, "it doesn't drift up");
        for (int second = 0; second < 60; second++)
        {
            asked = MathF.Max(Rules.NextHeight(watch, asked, height) - 50f, 50f); // a radar that guides missiles at it
            height += Math.Clamp(asked - height, -30f, climb);
        }
        That(height < watch.Height - 1000f, $"a radar that aims at it drives it down, to {height:F0} m after a minute");
        That(Rules.NeedsPower(watch, 100f, watch.Height) && Rules.NeedsPower(watch, 140f, 1000f) && !Rules.NeedsPower(watch, 140f, watch.Height), "full power when slow or low, not at its height");
    }

    private static void That2(bool ok, string fault)
    {
        if (!ok) That(false, fault);
    }

    /// <summary>One main leg with its share of 6,000 kg, with the springs and dampers that the author gave it, dropped at 6 m/s.</summary>
    private static void Landings()
    {
        const float mass = 2700f, spring = 410000f, damper = 26000f, step = 0.001f;
        float Deepest(float speed, float weight = mass, float hold = damper)
        {
            float travel = 0f, deepest = 0f;
            for (float time = 0f; time < 2f; time += step)
            {
                float push = MathF.Max(spring * travel + hold * speed, 0f);
                speed += (9.81f - push / weight) * step;
                travel = MathF.Max(travel + speed * step, 0f);
                deepest = MathF.Max(deepest, travel);
            }
            return deepest;
        }
        That(Deepest(3f) > 0.161f, $"the author's limit of 16 cm breaks at 3 m/s, which takes {Deepest(3f) * 100f:F0} cm");
        That(Deepest(6f) < Rules.MainGearTravel, $"ours stands 6 m/s, which takes {Deepest(6f) * 100f:F0} cm");
    }

    /// <summary>The carrier version with everything aboard on the game's shorter ramp, 184 m, with the ship under way at 10 m/s.</summary>
    private static void Deck()
    {
        float Thrust(float speed)
        {
            (float Speed, float Thrust)[] curve = Rules.NavalEngine;
            for (int i = 1; i < curve.Length; i++)
                if (speed <= curve[i].Speed) return curve[i - 1].Thrust + (curve[i].Thrust - curve[i - 1].Thrust) * (speed - curve[i - 1].Speed) / (curve[i].Speed - curve[i - 1].Speed);
            return 0f;
        }
        const float mass = 6300f, step = 0.01f;
        float air = 10f, rolled = 0f;
        while (rolled < 184f)
        {
            air += (20000f * Thrust(air) - 0.5f * 1.225f * air * air * 1.6f - 0.02f * mass * 9.81f) / mass * step;
            rolled += (air - 10f) * step;
        }
        That(air > 43f, $"the carrier version leaves the ramp at {air:F0} m/s; it stalls at 48 in level flight, and the ramp throws it up at 4 to 6 m/s");
    }

    private static void Folds()
    {
        That(FoldRules.Stands(0f, 0f, false) && !FoldRules.Stands(0f, 1f, true), "wings fold at rest and spread when it gets power");
        That(!FoldRules.Stands(3f, 0.1f, false) && FoldRules.Stands(3f, 0.1f, true), "a small bump on deck doesn't spread them");
        foreach ((string name, Layout.Hinge hinge, float half) in new[] { ("carrier version", Layout.Carrier, 11.54f), ("air-launched version", Layout.Carried, 8.7f) })
        {
            Vector3 Tip(float side) => hinge.On(side) + Vector3.Transform(new Vector3((half - hinge.At.X) * side, 0f, 0f), hinge.Folded(side));
            Vector3 right = Tip(1f), left = Tip(-1f);
            That(Vector3.Distance(right, new Vector3(-left.X, left.Y, left.Z)) < 0.001f, $"both wings of the {name} fold alike");
            That(right.X < hinge.At.X + 0.1f && right.X > hinge.At.X - 1f, $"the {name} is no wider than its hinges when folded");
        }
    }

    /// <summary>A plain wing of 20 m, cut, closed, stretched and made coarser.</summary>
    private static void Surfaces()
    {
        const int across = 200, round = 24;
        var at = new Vector3[across * round];
        for (int i = 0; i < across; i++)
            for (int j = 0; j < round; j++)
                at[i * round + j] = new Vector3(-10f + 20f * i / (across - 1), 0.1f * MathF.Sin(2f * MathF.PI * j / round), MathF.Cos(2f * MathF.PI * j / round));
        int[] faces = Enumerable.Range(0, (across - 1) * round).SelectMany(k =>
        {
            int a = k, b = k / round * round + (k + 1) % round;
            return new[] { a, b, a + round, b, b + round, a + round };
        }).ToArray();
        var wing = new Sheet
        {
            At = at, Normal = at.Select(one => Vector3.Normalize(new Vector3(0f, one.Y * 100f, one.Z))).ToArray(), Tangent = new Vector4[at.Length], Uv = new Vector2[at.Length],
            Faces = new[] { faces, new int[0] }
        };
        (Sheet near, Sheet far) = wing.Cut(Vector3.UnitX, 6.22f, 1);
        That(near.At.Max(one => one.X) < 6.2201f && far.At.Min(one => one.X) > 6.2199f, "a cut leaves nothing on the wrong side");
        That(MathF.Abs(Area(near, 0) + Area(far, 0) - Area(wing, 0)) < 0.01f, "and loses nothing");
        float end = MathF.PI * 0.1f;
        That(MathF.Abs(Area(near, 1) - end) < 0.02f && MathF.Abs(Area(far, 1) - end) < 0.02f, "both ends are closed");
        Sheet coarse = wing.Coarser(0.2f);
        That(coarse.At.Length < wing.At.Length / 2 && MathF.Abs(Area(coarse, 0) - Area(wing, 0)) < Area(wing, 0) * 0.06f, $"from afar {coarse.At.Length} corners do for {wing.At.Length}");
        That(coarse.Faces.All(part => part.All(corner => corner < coarse.At.Length)), "and no face has lost a corner");
    }

    private static float Area(Sheet sheet, int part)
    {
        int[] faces = sheet.Faces[part];
        return Enumerable.Range(0, faces.Length / 3).Sum(i => Vector3.Cross(sheet.At[faces[3 * i + 1]] - sheet.At[faces[3 * i]], sheet.At[faces[3 * i + 2]] - sheet.At[faces[3 * i]]).Length() / 2f);
    }

    private static void Shapes()
    {
        Layout.Span high = Layout.LongWings, small = Layout.ShortWings;
        That(MathF.Abs(high.X(11.5f) - 17.44f) < 0.01f && high.X(-11.5f) == -high.X(11.5f) && high.X(1f) == 1f, "the high-altitude version is 35 m wide and its hull as wide as before");
        That(MathF.Abs(high.Frame(1f) + high.Factor * 5f - high.X(5f)) < 0.001f, "a scaled frame puts things where the surface goes");
        That(!high.Changes(new Vector3(2.2f, 1.9f, -6.5f)), "the tail stays as it is");
        That(MathF.Abs(small.X(11.5f) * Layout.Small - 5.55f) < 0.01f, "the air-launched version is 11 m wide");
    }

    /// <summary>The game draws a face only from its front, and a corner's normal has to agree with it.</summary>
    private static void NewNozzle()
    {
        Sheet nozzle = Nozzle.Shape();
        That(nozzle.At.All(at => at.Z > Nozzle.Lip - 0.3f && at.Z < -5f && MathF.Sqrt(at.X * at.X + (at.Y - Nozzle.Height) * (at.Y - Nozzle.Height)) < 0.6f), $"the new nozzle ({nozzle.At.Length} corners) stays at the tail's end");
        int wrong = 0, all = 0;
        foreach (int[] faces in nozzle.Faces)
            for (int i = 0; i < faces.Length; i += 3, all++)
            {
                Vector3 a = nozzle.At[faces[i]], front = Vector3.Cross(nozzle.At[faces[i + 1]] - a, nozzle.At[faces[i + 2]] - a);
                if (front.Length() > 1e-9f && Vector3.Dot(front, nozzle.Normal[faces[i]] + nozzle.Normal[faces[i + 1]] + nozzle.Normal[faces[i + 2]]) < 0f) wrong++;
            }
        That(wrong == 0, $"{wrong} of its {all} faces are inside out");
        Vector3[] picture = Nozzle.Picture(), metal = TornMetal.Picture();
        That(picture.Length == Nozzle.Width * Nozzle.Rows && metal.Length == TornMetal.Size * TornMetal.Size && picture.Concat(metal).All(c => MathF.Min(c.X, MathF.Min(c.Y, c.Z)) >= 0f && MathF.Max(c.X, MathF.Max(c.Y, c.Z)) <= 1f), "its picture and that of torn metal are whole");
    }

    /// <summary>A box as wide as the aircraft, on the map of the pieces of one colour.</summary>
    private static void PaintedPieces()
    {
        Sheet box = Box(new Vector3(-11.5f, -0.1f, -3f), new Vector3(11.5f, 0.1f, 1f));
        Sheet painted = PaintMap.Onto(box, Matrix4x4.Identity);
        That(MathF.Abs(Area(painted, 0) - Area(box, 0)) < 0.01f, "painting a piece loses none of it");
        bool right = true;
        for (int i = 0; i < painted.Faces[0].Length; i += 3)
        {
            int[] corners = { painted.Faces[0][i], painted.Faces[0][i + 1], painted.Faces[0][i + 2] };
            bool under = corners.Average(c => painted.Normal[c].Y) < -0.9f;
            foreach (int c in corners) right &= painted.Uv[c].X > 0f && painted.Uv[c].X < 1f && (under ? painted.Uv[c].Y >= 0.5f && painted.Uv[c].Y < 1f : painted.Uv[c].Y > 0f && painted.Uv[c].Y < 0.5f);
        }
        That(right, "its underside is in the upper half of the map, all else in the lower");
    }

    private static void Breaking()
    {
        Sheet wing = Box(new Vector3(-11.5f, -0.1f, -3f), new Vector3(11.5f, 0.1f, 1f));
        (Sheet left, List<(int Group, Sheet Piece)> pieces) = TearLines.Cut(wing, TearLines.Wings(TearLines.Wing));
        That(left != null && pieces.Select(one => one.Group).SequenceEqual(new[] { TearLines.WingR, TearLines.WingL }), "both wings tear off and the middle stays");
        That(MathF.Abs(Area(left, 0) + pieces.Sum(one => Area(one.Piece, 0)) - Area(wing, 0)) < 0.01f, "no skin is lost at the tear");
        That(left.At.Max(at => MathF.Abs(at.X)) < TearLines.Wing + 2f * TearLines.Torn && pieces.All(one => one.Piece.At.Min(at => MathF.Abs(at.X)) > TearLines.Wing - 2f * TearLines.Torn), "the tear is ragged, but follows its line");
        That(pieces.All(one => one.Piece.Faces.Length == 2 && one.Piece.Faces[1].Length > 0), "one sees torn metal inside each piece");
        (Sheet none, List<(int Group, Sheet Piece)> fins) = TearLines.Cut(Two(Box(new Vector3(0.5f, 0f, -6f), new Vector3(2f, 2f, -4f)), Box(new Vector3(-2f, 0f, -6f), new Vector3(-0.5f, 2f, -4f))), TearLines.Fins);
        That(none == null && fins.Count == 2, "the two fins are pieces of their own");
    }

    /// <summary>A closed box whose long faces are cut small, so that a tear has corners to follow.</summary>
    private static Sheet Box(Vector3 low, Vector3 high)
    {
        var at = new List<Vector3>();
        var normal = new List<Vector3>();
        var faces = new List<int>();
        for (int axis = 0; axis < 3; axis++)
            foreach (float side in new[] { -1f, 1f })
            {
                const int cells = 24;
                Vector3 Unit(int k) => k % 3 == 0 ? Vector3.UnitX : k % 3 == 1 ? Vector3.UnitY : Vector3.UnitZ;
                Vector3 ahead = Unit(axis) * side, u = Unit(axis + 1), v = Unit(axis + 2), size = high - low, middle = (high + low) / 2f;
                int first = at.Count;
                for (int i = 0; i <= cells; i++)
                    for (int j = 0; j <= cells; j++)
                    {
                        at.Add(middle + size * (ahead / 2f + u * ((float)i / cells - 0.5f) + v * ((float)j / cells - 0.5f)));
                        normal.Add(ahead);
                    }
                for (int i = 0; i < cells; i++)
                    for (int j = 0; j < cells; j++)
                    {
                        int a = first + i * (cells + 1) + j, b = a + cells + 1;
                        faces.AddRange(side > 0f ? new[] { a, b, a + 1, b, b + 1, a + 1 } : new[] { a, a + 1, b, b, a + 1, b + 1 });
                    }
            }
        return new Sheet { At = at.ToArray(), Normal = normal.ToArray(), Tangent = new Vector4[at.Count], Uv = new Vector2[at.Count], Faces = new[] { faces.ToArray() } };
    }

    private static Sheet Two(Sheet one, Sheet two) => new Sheet
    {
        At = one.At.Concat(two.At).ToArray(), Normal = one.Normal.Concat(two.Normal).ToArray(), Tangent = one.Tangent.Concat(two.Tangent).ToArray(), Uv = one.Uv.Concat(two.Uv).ToArray(),
        Faces = new[] { one.Faces[0].Concat(two.Faces[0].Select(corner => corner + one.At.Length)).ToArray() }
    };
}
