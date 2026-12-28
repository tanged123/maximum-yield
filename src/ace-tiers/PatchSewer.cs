using System;
using System.Collections.Generic;

namespace AceTiers
{
    /// <summary>
    /// Sews a figure into a patch like the ones that our named squadrons wear (emblems/patch.py and sew.py): stitched cloth,
    /// thick border, and the squadron's name on a band or a ribbon. Uses nothing of Unity, so it can run beside the game.
    /// All lengths are for a patch of 1024 x 1024 with the origin at the top left, whatever size is drawn.
    /// </summary>
    internal sealed class PatchSewer
    {
        private const float Full = 1024f, Middle = 512f, Weave = 7f;
        private const float BorderWide = 42f, BorderDark = 52f, Trim = 6f;
        private const float Hole = 356f;                    // Radius of the picture inside a band.
        private const float RibbonHigh = 132f, Bend = 68f;  // The ribbon's middle hangs this much lower than its ends.
        private const float Outline = 9f, ShadeWide = 15f;

        private readonly PatchLetters[] fonts;

        internal PatchSewer(PatchLetters[] fonts) { this.fonts = fonts; }

        /// <param name="figure">How much of each pixel the figure covers, from 0 to 1, row by row from the top. Its circle of
        /// radius 0.7 (of half the picture) is what has to be seen.</param>
        /// <param name="second">The same for the parts in the second colour.</param>
        /// <returns>Red, green, blue and alpha for every pixel, row by row from the top.</returns>
        internal byte[] Sew(float[] figure, float[] second, int size, PatchThreads threads, PatchShape shape, PatchDevice device, string name)
        {
            bool round = shape == PatchShape.Circle || shape == PatchShape.Sun;
            var sheet = new Sheet(size);
            float unit = sheet.Unit;
            float[] outline = Shape(shape, sheet, out float[] along);

            Frame frame = Frames[shape];
            float[] body = Placed(figure, sheet, frame), extra = Placed(second, sheet, frame);
            var whole = new float[body.Length];
            for (int i = 0; i < whole.Length; i++) whole[i] = Math.Min(1f, body[i] + extra[i]);
            float[] away = Away(whole, sheet);
            var shade = new float[body.Length];
            int shift = (int)Math.Round(ShadeWide / unit * 0.7f);
            for (int y = 0; y < size - shift; y++)
                for (int x = 0; x < size - shift; x++)
                    shade[y * size + x] = body[y * size + x] * (1f - whole[(y + shift) * size + x + shift]);

            float hole = shape == PatchShape.Sun ? 334f : Hole;
            float ribbon = frame.Ribbon;
            var picture = new float[body.Length];
            sheet.Each((i, x, y) =>
            {
                float far = round ? Length(x - Middle, y - Middle) - hole : y - (ribbon + 50f + Sag(x));
                picture[i] = Cover(far, unit);
            });
            for (int i = 0; i < picture.Length; i++)
            {
                body[i] *= picture[i]; extra[i] *= picture[i]; shade[i] *= picture[i];
                sheet.Alpha[i] = Cover(outline[i], unit);
            }

            for (int i = 0; i < picture.Length; i++) sheet.Mix(i, threads.Band, 1f);
            sheet.Stitch(threads.Cloth, picture, 0);
            for (int i = 0; i < away.Length; i++) sheet.Mix(i, threads.Edge, Cover(away[i] - Outline, unit) * picture[i]);
            sheet.Stitch(threads.Figure, body, 1);
            sheet.Stitch(threads.Shade, shade, 2);
            sheet.Stitch(threads.Second, extra, 3);

            if (round)
                sheet.Each((i, x, y) =>
                {
                    float far = Math.Abs(Length(x - Middle, y - Middle) - hole - 6f);
                    if (far > 15f) return;
                    sheet.Mix(i, threads.Edge, Cover(far - 13f, unit));
                    sheet.Mix(i, Cord(threads.Border, (float)Math.Atan2(y - Middle, x - Middle) * hole, 0f), Cover(far - 7f, unit));
                });
            sheet.Each((i, x, y) =>
            {
                float depth = -outline[i];
                if (depth < 0f - unit || depth > BorderDark + unit) return;
                sheet.Mix(i, threads.Edge, Cover(depth - BorderDark, unit));
                float slope = 0.16f * (1f - 2f * (x + y) / (2f * Full));
                sheet.Mix(i, Cord(threads.Border, along[i], slope), Math.Min(Cover(depth - BorderWide, unit), Cover(Trim - depth, unit)));
            });

            PatchLetters letters = PatchLetters.For(name, fonts);
            string text = letters.Sewable(name);
            if (round) Band(sheet, letters, threads, device, text, hole, shape == PatchShape.Sun ? 0.8f : 1f);
            else Ribbon(sheet, letters, threads, device, text, frame);
            return sheet.Pixels();
        }

        // ---- Words -----------------------------------------------------------------------------------------------------

        private void Band(Sheet sheet, PatchLetters letters, PatchThreads threads, PatchDevice device, string text, float hole, float scale)
        {
            PatchLetters.Line line = letters.Set(text, 6);
            float high = Math.Min(58f * scale, PatchLetters.Capital * 1000f * scale / line.Wide), grow = PatchLetters.Capital / high;
            // The letters stand in the middle of the band.
            float foot = hole + 6f + (Middle - 16f - BorderDark - hole - 6f - (scale < 1f ? 12f : 0f)) / 2f - high / 2f;
            sheet.Each((i, x, y) =>
            {
                float right = x - Middle, up = Middle - y, far = Length(right, up);
                if (far < hole + 14f || far > Middle) return;
                float turn = (float)Math.Atan2(right, up);
                Write(sheet, threads, i, line, turn * (foot + high / 2f) * grow + line.Wide / 2f, (foot + high - far) * grow + PatchLetters.Above, grow);
                for (int k = -1; k <= 1; k++)
                {
                    float angle = (float)Math.PI + k * 0.24f, middle = foot + high / 2f;
                    float across = (float)Math.Sin(turn - angle) * far, height = (float)Math.Cos(turn - angle) * far - middle;
                    // Seen from outside the patch, the lower part of the band is upside down.
                    Sign(sheet, threads, i, device, -across / (22f * scale), -height / (22f * scale), 22f * scale);
                }
            });
        }

        private void Ribbon(Sheet sheet, PatchLetters letters, PatchThreads threads, PatchDevice device, string text, Frame frame)
        {
            PatchLetters.Line line = letters.Set(text, 4);
            float half = frame.RibbonHalf, top = frame.Ribbon, inner = half - 60f;
            float high = Math.Min(80f, PatchLetters.Capital * (2f * inner - 70f) / line.Wide), grow = PatchLetters.Capital / high;
            float unit = sheet.Unit;
            sheet.Each((i, x, y) =>
            {
                float right = x - Middle, far = Math.Abs(right);
                // The tails hang behind the ribbon, with a notch at the end.
                float notch = half - 34f * (1f - Math.Min(1f, Math.Abs(y - top - 88f) / 66f));
                float tail = Math.Max(Math.Max(half - 118f - far, far - notch), Math.Abs(y - top - 88f + (half - far) * 0.1f - 8f) - 62f);
                if (tail < 8f)
                {
                    sheet.Cover(i, Cover(tail - 6f, unit));
                    sheet.Mix(i, threads.Edge, Cover(tail - 6f, unit));
                    sheet.Mix(i, Cord(threads.Border.To(threads.Edge, 0.4f), y, 0f), Cover(tail + 5f, unit));
                }
                float height = y - top - Sag(x) - RibbonHigh / 2f;
                float edge = Math.Max(far - inner, Math.Abs(height) - RibbonHigh / 2f);
                if (edge < 17f)
                {
                    sheet.Cover(i, Cover(edge - 15f, unit));
                    sheet.Mix(i, threads.Edge, Cover(edge - 15f, unit));
                    sheet.Mix(i, Cord(threads.Border, Math.Abs(height) - RibbonHigh / 2f > far - inner ? x : y, 0f), Cover(edge - 7f, unit));
                    sheet.Mix(i, threads.Edge, Cover(edge + 7f, unit));
                    sheet.Mix(i, threads.Band, Cover(edge + 9f, unit));
                    Write(sheet, threads, i, line, right * grow + line.Wide / 2f, (height + high / 2f) * grow + PatchLetters.Above, grow);
                }
                else if (y > frame.Device - 40f)
                    for (int k = -frame.Devices; k <= frame.Devices; k++)
                        Sign(sheet, threads, i, device, (right - k * 74f) / 24f, (y - frame.Device) / 24f, 24f);
            });
        }

        private static void Write(Sheet sheet, PatchThreads threads, int i, PatchLetters.Line line, float x, float y, float grow)
        {
            float far = line.Distance(x, y) / grow;
            if (far > 5f) return;
            float unit = sheet.Unit;
            sheet.Mix(i, threads.Edge, Cover(far - 4f, unit));
            sheet.Mix(i, Cord(threads.Letters, x / grow * 1.2f, 0f), Cover(far, unit));
        }

        private static void Sign(Sheet sheet, PatchThreads threads, int i, PatchDevice device, float x, float y, float scale)
        {
            if (Math.Abs(x) > 1.4f || Math.Abs(y) > 1.4f) return;
            float far;
            switch (device)
            {
                case PatchDevice.Star: far = Star(x, y); break;
                case PatchDevice.Bars: far = Math.Max(Math.Abs(Math.Abs(x) - 0.5f) - 0.25f, Math.Abs(y) - 0.9f); break;
                case PatchDevice.Dots: far = Length(x, y) - 0.62f; break;
                case PatchDevice.Crescent: far = Math.Max(Length(x, y) - 0.95f, 0.78f - Length(x - 0.42f, y + 0.22f)); break;
                case PatchDevice.Chevron: far = Math.Max(Math.Abs(y - Math.Abs(x) * 0.7f + 0.35f) - 0.34f, Math.Abs(x) - 0.95f); break;
                default: far = (Math.Abs(x) * 1.3f + Math.Abs(y) - 1f) * 0.65f; break;
            }
            sheet.Mix(i, Cord(threads.Border, (x + y) * scale * 0.7f, 0f), Cover(far * scale, sheet.Unit));
        }

        private static float Star(float x, float y)
        {
            double part = Math.PI * 2 / 5, turn = Math.Atan2(x, -y);
            turn = Math.Abs(turn - part * Math.Round(turn / part));
            float far = Length(x, y), across = (float)Math.Sin(turn) * far, up = (float)Math.Cos(turn) * far;
            // The line from the point (0, 1) to the notch between two points.
            float notchX = 0.42f * (float)Math.Sin(part / 2), notchY = 0.42f * (float)Math.Cos(part / 2);
            float dx = notchX, dy = notchY - 1f, length = Length(dx, dy);
            return (-dy * across + dx * (up - 1f)) / length;
        }

        /// <summary>Thread wound round an edge: thin dark lines across it.</summary>
        private static Thread Cord(Thread thread, float along, float light)
        {
            float line = 0.5f + 0.5f * (float)Math.Cos(along * (2 * Math.PI / 6.8));
            float bright = 1f - 0.3f * line * line + light;
            return new Thread(thread.R * bright, thread.G * bright, thread.B * bright);
        }

        // ---- Figure ----------------------------------------------------------------------------------------------------

        /// <summary>Where the picture and the ribbon go in a shape. A ribbon at 0 means a band round the picture.</summary>
        private sealed class Frame
        {
            internal float Y, Radius, Ribbon, RibbonHalf, Device;
            /// <summary>Signs on each side of the middle one.</summary>
            internal int Devices;
        }

        private static readonly Dictionary<PatchShape, Frame> Frames = new Dictionary<PatchShape, Frame>
        {
            [PatchShape.Circle] = new Frame { Y = 512, Radius = 325 },
            [PatchShape.Sun] = new Frame { Y = 512, Radius = 305 },
            [PatchShape.Octagon] = new Frame { Y = 398, Radius = 330, Ribbon = 716, RibbonHalf = 484, Device = 926, Devices = 1 },
            [PatchShape.Square] = new Frame { Y = 400, Radius = 330, Ribbon = 716, RibbonHalf = 496, Device = 932, Devices = 3 },
            [PatchShape.Shield] = new Frame { Y = 402, Radius = 322, Ribbon = 706, RibbonHalf = 474, Device = 914, Devices = 0 },
            [PatchShape.Arch] = new Frame { Y = 432, Radius = 300, Ribbon = 726, RibbonHalf = 484, Device = 932, Devices = 2 }
        };

        private static float[] Placed(float[] source, Sheet sheet, Frame frame)
        {
            int size = sheet.Size;
            var placed = new float[source.Length];
            float scale = 0.7f * Middle / frame.Radius;
            sheet.Each((i, x, y) =>
            {
                float sx = ((x - Middle) * scale + Middle) / sheet.Unit - 0.5f, sy = ((y - frame.Y) * scale + Middle) / sheet.Unit - 0.5f;
                int left = (int)Math.Floor(sx), top = (int)Math.Floor(sy);
                if (left < 0 || top < 0 || left + 1 >= size || top + 1 >= size) return;
                float right = sx - left, down = sy - top;
                int at = top * size + left;
                float upper = source[at] + (source[at + 1] - source[at]) * right, lower = source[at + size] + (source[at + size + 1] - source[at + size]) * right;
                placed[i] = upper + (lower - upper) * down;
            });
            return placed;
        }

        /// <summary>Distance from each pixel to the figure, passed on from neighbour to neighbour in two sweeps.</summary>
        private static float[] Away(float[] cover, Sheet sheet)
        {
            int size = sheet.Size;
            float straight = sheet.Unit, slant = straight * 1.4142f;
            var away = new float[cover.Length];
            for (int i = 0; i < away.Length; i++) away[i] = cover[i] > 0.05f ? (1f - cover[i]) * straight : 1e6f;
            for (int y = 1; y < size; y++)
                for (int x = 1, i = y * size + 1; x < size - 1; x++, i++)
                    away[i] = Math.Min(Math.Min(away[i], away[i - 1] + straight), Math.Min(away[i - size] + straight, Math.Min(away[i - size - 1], away[i - size + 1]) + slant));
            for (int y = size - 2; y >= 0; y--)
                for (int x = size - 2, i = y * size + size - 2; x > 0; x--, i--)
                    away[i] = Math.Min(Math.Min(away[i], away[i + 1] + straight), Math.Min(away[i + size] + straight, Math.Min(away[i + size + 1], away[i + size - 1]) + slant));
            return away;
        }

        // ---- Shapes ----------------------------------------------------------------------------------------------------

        /// <summary>Distance to the patch's outline, negative inside, and how far along the outline the nearest spot is.</summary>
        private static float[] Shape(PatchShape shape, Sheet sheet, out float[] along)
        {
            var distance = new float[sheet.Size * sheet.Size];
            var spot = new float[distance.Length];
            along = spot;
            if (shape == PatchShape.Circle || shape == PatchShape.Sun)
            {
                sheet.Each((i, x, y) =>
                {
                    float turn = (float)Math.Atan2(y - Middle, x - Middle);
                    float radius = shape == PatchShape.Sun ? 487f + 15f * (float)Math.Cos(24 * turn) : 496f;
                    distance[i] = Length(x - Middle, y - Middle) - radius;
                    spot[i] = turn * 496f;
                });
                return distance;
            }
            float[] corners = Corners(shape);
            // Only pixels near the border need the exact distance. A block whose middle is far from it is all inside or all outside.
            int block = Math.Max(4, sheet.Size / 64), size = sheet.Size;
            for (int top = 0; top < size; top += block)
                for (int left = 0; left < size; left += block)
                {
                    float middle = Nearest(corners, (left + block / 2f) * sheet.Unit, (top + block / 2f) * sheet.Unit, out _);
                    bool far = Math.Abs(middle) > BorderDark + 4f + block * sheet.Unit;
                    for (int y = top; y < Math.Min(size, top + block); y++)
                        for (int x = left; x < Math.Min(size, left + block); x++)
                            distance[y * size + x] = far ? middle : Nearest(corners, (x + 0.5f) * sheet.Unit, (y + 0.5f) * sheet.Unit, out spot[y * size + x]);
                }
            return distance;
        }

        private static float Nearest(float[] corners, float x, float y, out float along)
        {
            float best = float.MaxValue, walked = 0f;
            along = 0f;
            bool inside = false;
            for (int i = 0, j = corners.Length - 2; i < corners.Length; j = i, i += 2)
            {
                float ax = corners[j], ay = corners[j + 1], dx = corners[i] - ax, dy = corners[i + 1] - ay;
                float square = dx * dx + dy * dy, part = ((x - ax) * dx + (y - ay) * dy) / square;
                part = part < 0f ? 0f : part > 1f ? 1f : part;
                float ox = x - ax - part * dx, oy = y - ay - part * dy, far = ox * ox + oy * oy, length = (float)Math.Sqrt(square);
                if (far < best) { best = far; along = walked + part * length; }
                walked += length;
                if (ay > y != corners[i + 1] > y && x < ax + (y - ay) * dx / dy) inside = !inside;
            }
            return inside ? -(float)Math.Sqrt(best) : (float)Math.Sqrt(best);
        }

        /// <summary>The outlines of emblems/patch.py, with their curves cut into short lines.</summary>
        private static float[] Corners(PatchShape shape)
        {
            var corners = new List<float>();
            void Line(float x, float y) { corners.Add(x); corners.Add(y); }
            void Curve(float ax, float ay, float bx, float by, float x, float y)
            {
                float sx = corners[corners.Count - 2], sy = corners[corners.Count - 1];
                for (int k = 1; k <= 10; k++)
                {
                    float t = k / 10f, u = 1f - t;
                    Line(u * u * u * sx + 3 * u * u * t * ax + 3 * u * t * t * bx + t * t * t * x, u * u * u * sy + 3 * u * u * t * ay + 3 * u * t * t * by + t * t * t * y);
                }
            }
            switch (shape)
            {
                case PatchShape.Octagon:
                    foreach (int k in new[] { 316, 16, 708, 16, 1008, 316, 1008, 708, 708, 1008, 316, 1008, 16, 708, 16, 316 }) corners.Add(k);
                    break;
                case PatchShape.Square:
                    Line(92, 20); Line(932, 20); Curve(980, 20, 1004, 44, 1004, 92);
                    Line(1004, 932); Curve(1004, 980, 980, 1004, 932, 1004);
                    Line(92, 1004); Curve(44, 1004, 20, 980, 20, 932);
                    Line(20, 92); Curve(20, 44, 44, 20, 91, 20);
                    break;
                case PatchShape.Shield:
                    Line(512, 14); Curve(640, 74, 800, 92, 960, 78); Curve(972, 250, 984, 420, 950, 560); Curve(900, 770, 720, 920, 512, 1012);
                    Curve(304, 920, 124, 770, 74, 560); Curve(40, 420, 52, 250, 64, 78); Curve(224, 92, 384, 74, 511, 14);
                    break;
                default:
                    Line(512, 10); Curve(740, 130, 916, 300, 930, 560); Line(930, 1006); Line(94, 1006); Line(94, 560); Curve(108, 300, 284, 130, 511, 10);
                    break;
            }
            return corners.ToArray();
        }

        private static float Sag(float x)
        {
            float part = (x - Middle) / 430f;
            return Bend * 0.5f * (1f - part * part);
        }

        private static float Length(float x, float y) => (float)Math.Sqrt(x * x + y * y);

        /// <summary>How much of a pixel is inside an outline that is this far away.</summary>
        private static float Cover(float distance, float unit)
        {
            float cover = 0.5f - distance / unit;
            return cover < 0f ? 0f : cover > 1f ? 1f : cover;
        }

        // ---- Cloth -----------------------------------------------------------------------------------------------------

        /// <summary>The picture that is being drawn.</summary>
        private sealed class Sheet
        {
            internal readonly int Size;
            /// <summary>The side of a pixel.</summary>
            internal readonly float Unit;
            internal readonly float[] Alpha;
            private readonly float[] red, green, blue;
            /// <summary>Shared by all areas: at full size, each of these is four megabytes for the game to clean up.</summary>
            private float[] across, down;

            internal Sheet(int size)
            {
                Size = size;
                Unit = Full / size;
                Alpha = new float[size * size];
                red = new float[size * size]; green = new float[size * size]; blue = new float[size * size];
            }

            internal void Each(Action<int, float, float> pixel)
            {
                for (int y = 0, i = 0; y < Size; y++)
                    for (int x = 0; x < Size; x++, i++) pixel(i, (x + 0.5f) * Unit, (y + 0.5f) * Unit);
            }

            internal void Mix(int i, Thread thread, float cover)
            {
                if (cover <= 0f) return;
                red[i] += (thread.R - red[i]) * cover;
                green[i] += (thread.G - green[i]) * cover;
                blue[i] += (thread.B - blue[i]) * cover;
            }

            /// <summary>The patch reaches at least this far into the pixel.</summary>
            internal void Cover(int i, float cover) { if (cover > Alpha[i]) Alpha[i] = cover; }

            /// <summary>Fills an area with thread that runs in its own direction, raised at the edge. Area 0 is the flat ground.</summary>
            internal void Stitch(Thread thread, float[] cover, int area)
            {
                float turn = (20f + 47f * area) * (float)Math.PI / 180f, cos = (float)Math.Cos(turn), sin = (float)Math.Sin(turn);
                int reach = Math.Max(1, (int)(4f / Unit));
                float[] soft = area == 0 ? null : Soft(cover, reach);
                Each((i, x, y) =>
                {
                    if (cover[i] <= 0f) return;
                    float across = x * cos + y * sin, along = y * cos - x * sin, row = (float)Math.Floor(across / Weave);
                    float light = 0.1f * (float)Math.Sin(2 * Math.PI * across / Weave);
                    float stitch = along + row * 17f;
                    if (stitch - 46f * (float)Math.Floor(stitch / 46f) < 2.5f) light -= 0.13f;     // One stitch ends, the next begins.
                    if (area == 0) light *= 0.6f;
                    else
                    {
                        light += 0.05f * (float)Math.Sin(row * 12.9898f);                          // No two threads take the light alike.
                        int px = i % Size, py = i / Size;
                        if (px >= reach && py >= reach && px < Size - reach && py < Size - reach)
                            light += 0.4f * (soft[i + reach * (Size + 1)] - soft[i - reach * (Size + 1)]);
                    }
                    light += 1f;
                    Mix(i, new Thread(thread.R * light, thread.G * light, thread.B * light), cover[i]);
                });
            }

            private float[] Soft(float[] cover, int reach)
            {
                across = across ?? new float[cover.Length];
                down = down ?? new float[cover.Length];
                Array.Clear(across, 0, across.Length);
                Array.Clear(down, 0, down.Length);
                float part = 1f / (2 * reach + 1);
                for (int y = reach; y < Size - reach; y++)
                    for (int x = reach, i = y * Size + reach; x < Size - reach; x++, i++)
                        for (int k = -reach; k <= reach; k++) across[i] += cover[i + k] * part;
                for (int y = reach; y < Size - reach; y++)
                    for (int x = reach, i = y * Size + reach; x < Size - reach; x++, i++)
                        for (int k = -reach; k <= reach; k++) down[i] += across[i + k * Size] * part;
                return down;
            }

            /// <summary>The finished picture, with the weave of the cloth over everything.</summary>
            internal byte[] Pixels()
            {
                var pixels = new byte[red.Length * 4];
                Each((i, x, y) =>
                {
                    if (Alpha[i] <= 0f) return;
                    float weave = 1f + 0.05f * (float)Math.Sin((y * 0.788f - x * 0.616f) * (2 * Math.PI / 6));
                    pixels[i * 4] = Byte(red[i] * weave);
                    pixels[i * 4 + 1] = Byte(green[i] * weave);
                    pixels[i * 4 + 2] = Byte(blue[i] * weave);
                    pixels[i * 4 + 3] = Byte(Alpha[i]);
                });
                return pixels;
            }

            private static byte Byte(float value) => (byte)(value <= 0f ? 0 : value >= 1f ? 255 : (int)(value * 255f + 0.5f));
        }
    }
}
