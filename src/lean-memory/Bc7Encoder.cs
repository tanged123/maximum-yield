using System;
using System.Threading;

namespace LeanMemory
{
    /// <summary>Where the four channels sit in one pixel of the source. Alpha is -1 when the source has none.</summary>
    public readonly struct PixelLayout
    {
        public readonly int Size, R, G, B, A;

        public PixelLayout(int size, int r, int g, int b, int a)
        {
            Size = size; R = r; G = g; B = b; A = a;
        }

        public static readonly PixelLayout Rgb = new PixelLayout(3, 0, 1, 2, -1);
        public static readonly PixelLayout Rgba = new PixelLayout(4, 0, 1, 2, 3);
        public static readonly PixelLayout Argb = new PixelLayout(4, 1, 2, 3, 0);
        public static readonly PixelLayout Bgra = new PixelLayout(4, 2, 1, 0, 3);
    }

    /// <summary>
    /// Compresses pixels to BC7, the format the game's own large textures use: one byte per pixel instead of four.
    /// Unity can only write BC7 in its editor, not in the game. Every block uses BC7's mode 6: one pair of end
    /// colours (8 bits per channel) with 16 steps between them. That is simple, fast and close to the source for
    /// paint and panel art. How close is measured, so that a picture it does not suit can stay as it was.
    /// </summary>
    public static unsafe class Bc7Encoder
    {
        private static readonly int[] Weights = { 0, 4, 9, 13, 17, 21, 26, 30, 34, 38, 43, 47, 51, 55, 60, 64 };

        public static long SizeOf(int width, int height, int mips)
        {
            long total = 0;
            for (int m = 0; m < mips; m++)
                total += (long)((Math.Max(1, width >> m) + 3) / 4) * ((Math.Max(1, height >> m) + 3) / 4) * 16;
            return total;
        }

        /// <summary>
        /// Compresses a whole mip chain, by default with all but one processor. Source and target hold the levels one after
        /// the other, largest first, without padding, which is how Unity keeps them.
        /// Returns how close the largest level is in dB; from about 44 the two are hard to tell apart.
        /// </summary>
        public static double EncodeChain(byte* source, byte* target, int width, int height, int mips, PixelLayout layout, int mostWorkers = int.MaxValue)
        {
            double quality = 0;
            for (int m = 0; m < mips; m++)
            {
                int w = Math.Max(1, width >> m), h = Math.Max(1, height >> m);
                long error = EncodeLevel(source, target, w, h, layout, mostWorkers);
                // Alpha is often solid and would flatter the result, so it is not counted as a channel.
                if (m == 0) quality = 10 * Math.Log10(255.0 * 255.0 * w * h * 3 / Math.Max(1, error));
                source += (long)w * h * layout.Size;
                target += SizeOf(w, h, 1);
            }
            return quality;
        }

        private static long EncodeLevel(byte* source, byte* target, int width, int height, PixelLayout layout, int mostWorkers)
        {
            int columns = (width + 3) / 4, rows = (height + 3) / 4;
            int workers = rows < 32 ? 1 : Math.Min(mostWorkers, Math.Max(1, Environment.ProcessorCount - 1));
            int next = -1;
            long total = 0;
            void Work()
            {
                byte* block = stackalloc byte[64];
                long error = 0;
                for (int row = Interlocked.Increment(ref next); row < rows; row = Interlocked.Increment(ref next))
                    for (int column = 0; column < columns; column++)
                    {
                        ReadBlock(source, width, height, column * 4, row * 4, layout, block);
                        error += EncodeBlock(block, target + ((long)row * columns + column) * 16);
                    }
                Interlocked.Add(ref total, error);
            }
            if (workers == 1) { Work(); return total; }
            var threads = new Thread[workers];
            for (int i = 0; i < workers; i++) (threads[i] = new Thread(Work) { IsBackground = true, Name = "LeanMemory BC7" }).Start();
            foreach (Thread thread in threads) thread.Join();
            return total;
        }

        // Pixels past the right or bottom edge repeat the last column or row.
        private static void ReadBlock(byte* source, int width, int height, int x0, int y0, PixelLayout layout, byte* block)
        {
            for (int y = 0; y < 4; y++)
            {
                byte* line = source + (long)Math.Min(y0 + y, height - 1) * width * layout.Size;
                for (int x = 0; x < 4; x++, block += 4)
                {
                    byte* pixel = line + Math.Min(x0 + x, width - 1) * layout.Size;
                    block[0] = pixel[layout.R];
                    block[1] = pixel[layout.G];
                    block[2] = pixel[layout.B];
                    block[3] = layout.A < 0 ? (byte)255 : pixel[layout.A];
                }
            }
        }

        /// <summary>Compresses 16 RGBA pixels into 16 bytes. Returns the summed squared error.</summary>
        public static int EncodeBlock(byte* block, byte* output)
        {
            int* ends = stackalloc int[8];
            int* best = stackalloc int[8];
            byte* steps = stackalloc byte[16];
            byte* bestSteps = stackalloc byte[16];

            FindLine(block, ends);
            Quantise(ends);
            int bestError = PickSteps(block, ends, steps);
            Copy(ends, steps, best, bestSteps);
            for (int pass = 0; pass < 2 && bestError > 0; pass++)
            {
                if (!Refit(block, bestSteps, ends)) break;
                Quantise(ends);
                int error = PickSteps(block, ends, steps);
                if (error >= bestError) break;
                bestError = error;
                Copy(ends, steps, best, bestSteps);
            }
            Write(best, bestSteps, output);
            return bestError;
        }

        private static void Copy(int* ends, byte* steps, int* toEnds, byte* toSteps)
        {
            for (int i = 0; i < 8; i++) toEnds[i] = ends[i];
            for (int i = 0; i < 16; i++) toSteps[i] = steps[i];
        }

        // The line through the block's colours, along the direction in which they vary most.
        private static void FindLine(byte* block, int* ends)
        {
            int* sum = stackalloc int[4];
            int* low = stackalloc int[4];
            int* high = stackalloc int[4];
            for (int c = 0; c < 4; c++) { sum[c] = 0; low[c] = 255; high[c] = 0; }
            for (int i = 0; i < 64; i++)
            {
                int c = i & 3, v = block[i];
                sum[c] += v;
                if (v < low[c]) low[c] = v;
                if (v > high[c]) high[c] = v;
            }
            if (low[0] == high[0] && low[1] == high[1] && low[2] == high[2] && low[3] == high[3])
            {
                for (int c = 0; c < 4; c++) ends[c] = ends[c + 4] = low[c];
                return;
            }

            double* cov = stackalloc double[16];
            for (int a = 0; a < 4; a++)
                for (int b = a; b < 4; b++)
                {
                    int products = 0;
                    for (int i = 0; i < 64; i += 4) products += block[i + a] * block[i + b];
                    cov[a * 4 + b] = cov[b * 4 + a] = products - sum[a] * (double)sum[b] / 16;
                }

            // Start from the channel ranges, with each sign taken from how the channel moves with the widest one.
            int widest = 0;
            for (int c = 1; c < 4; c++) if (high[c] - low[c] > high[widest] - low[widest]) widest = c;
            double* axis = stackalloc double[4];
            for (int c = 0; c < 4; c++) axis[c] = cov[widest * 4 + c] < 0 ? low[c] - high[c] : high[c] - low[c];
            double* turned = stackalloc double[4];
            for (int pass = 0; pass < 4; pass++)
            {
                double largest = 0;
                for (int a = 0; a < 4; a++)
                {
                    turned[a] = cov[a * 4] * axis[0] + cov[a * 4 + 1] * axis[1] + cov[a * 4 + 2] * axis[2] + cov[a * 4 + 3] * axis[3];
                    largest = Math.Max(largest, Math.Abs(turned[a]));
                }
                if (largest < 1e-9) break;
                for (int c = 0; c < 4; c++) axis[c] = turned[c] / largest;
            }

            double length = axis[0] * axis[0] + axis[1] * axis[1] + axis[2] * axis[2] + axis[3] * axis[3];
            double from = double.MaxValue, to = double.MinValue;
            for (int i = 0; i < 64; i += 4)
            {
                double along = 0;
                for (int c = 0; c < 4; c++) along += (block[i + c] - sum[c] / 16.0) * axis[c];
                if (along < from) from = along;
                if (along > to) to = along;
            }
            for (int c = 0; c < 4; c++)
            {
                ends[c] = Clamp(sum[c] / 16.0 + from / length * axis[c]);
                ends[c + 4] = Clamp(sum[c] / 16.0 + to / length * axis[c]);
            }
        }

        private static int Clamp(double value) => value <= 0 ? 0 : value >= 255 ? 255 : (int)(value + 0.5);

        // Each end stores 7 bits per channel plus one lowest bit shared by its four channels.
        private static void Quantise(int* ends)
        {
            for (int end = 0; end < 8; end += 4)
            {
                int bit = 0, error = int.MaxValue;
                for (int p = 0; p < 2; p++)
                {
                    int e = 0;
                    for (int c = 0; c < 4; c++) { int d = Nearest(ends[end + c], p) - ends[end + c]; e += d * d; }
                    // A fully opaque end has to stay opaque, and only an odd value can be 255. Black is the exception: it would
                    // become 1 of 255, and a mask for glowing lights multiplies that into a tint over the whole model.
                    bool black = (ends[end] | ends[end + 1] | ends[end + 2]) == 0;
                    if (ends[end + 3] == 255 && p == 0 && !black) e += 1 << 20;
                    if (e < error) { error = e; bit = p; }
                }
                for (int c = 0; c < 4; c++) ends[end + c] = Nearest(ends[end + c], bit);
            }
        }

        /// <summary>
        /// Versions before 1.14.1 kept opaque black as 1 of 255. Makes it true black in blocks that they compressed.
        /// Returns whether anything changed.
        /// </summary>
        public static bool MendBlack(byte* blocks, long size)
        {
            // Both ends take turns in the low half: red, green, blue, alpha, 7 bits each from bit 7. The lowest bit that the
            // four channels of an end share is the top bit of the low half for one end and the first of the high half for the other.
            const ulong colours = 127UL << 7 | 127UL << 21 | 127UL << 35, alpha = 127UL << 49, mode = 127, mode6 = 1UL << 6, shared = 1UL << 63;
            bool changed = false;
            var words = (ulong*)blocks;
            for (long i = 0; i + 1 < size / 8; i += 2)
            {
                ulong low = words[i];
                if ((low & mode) != mode6) continue;
                if ((low & (colours | alpha | shared)) == (alpha | shared))
                {
                    words[i] = low & ~shared;
                    changed = true;
                }
                if ((low & (colours | alpha) << 7) == alpha << 7 && (words[i + 1] & 1) == 1)
                {
                    words[i + 1] &= ~1UL;
                    changed = true;
                }
            }
            return changed;
        }

        private static int Nearest(int value, int lowBit)
        {
            int high = (value - lowBit + 1) >> 1;
            if (high < 0) high = 0;
            if (high > 127) high = 127;
            return high << 1 | lowBit;
        }

        // Gives every pixel the step nearest to it on the line; returns the summed squared error.
        private static int PickSteps(byte* block, int* ends, byte* steps)
        {
            int d0 = ends[4] - ends[0], d1 = ends[5] - ends[1], d2 = ends[6] - ends[2], d3 = ends[7] - ends[3];
            int length = d0 * d0 + d1 * d1 + d2 * d2 + d3 * d3;
            int* colours = stackalloc int[64];
            for (int s = 0; s < 16; s++)
                for (int c = 0; c < 4; c++)
                    colours[s * 4 + c] = ((64 - Weights[s]) * ends[c] + Weights[s] * ends[c + 4] + 32) >> 6;

            int total = 0;
            for (int i = 0; i < 16; i++, block += 4)
            {
                int guess = 0;
                if (length > 0)
                {
                    int along = (block[0] - ends[0]) * d0 + (block[1] - ends[1]) * d1 + (block[2] - ends[2]) * d2 + (block[3] - ends[3]) * d3;
                    guess = along <= 0 ? 0 : along >= length ? 15 : (int)((along * 30L + length) / (2L * length));
                }
                int bestStep = guess, bestError = Distance(block, colours + guess * 4);
                if (guess > 0) Try(guess - 1);
                if (guess < 15) Try(guess + 1);
                steps[i] = (byte)bestStep;
                total += bestError;

                void Try(int step)
                {
                    int e = Distance(block, colours + step * 4);
                    if (e < bestError) { bestError = e; bestStep = step; }
                }
            }
            return total;
        }

        private static int Distance(byte* pixel, int* colour)
        {
            int r = pixel[0] - colour[0], g = pixel[1] - colour[1], b = pixel[2] - colour[2], a = pixel[3] - colour[3];
            return r * r + g * g + b * b + a * a;
        }

        // Least squares: the two ends that fit the pixels best, given the step each pixel has.
        private static bool Refit(byte* block, byte* steps, int* ends)
        {
            double aa = 0, ab = 0, bb = 0;
            double* a = stackalloc double[4];
            double* b = stackalloc double[4];
            for (int c = 0; c < 4; c++) a[c] = b[c] = 0;
            for (int i = 0; i < 16; i++)
            {
                double w = Weights[steps[i]] / 64.0, v = 1 - w;
                aa += v * v; ab += v * w; bb += w * w;
                for (int c = 0; c < 4; c++) { a[c] += v * block[i * 4 + c]; b[c] += w * block[i * 4 + c]; }
            }
            double det = aa * bb - ab * ab;
            if (Math.Abs(det) < 1e-6) return false;
            for (int c = 0; c < 4; c++)
            {
                ends[c] = Clamp((bb * a[c] - ab * b[c]) / det);
                ends[c + 4] = Clamp((aa * b[c] - ab * a[c]) / det);
            }
            return true;
        }

        private static void Write(int* ends, byte* steps, byte* output)
        {
            // The first pixel's top step bit isn't stored and must be 0, so swap the ends when it is 1.
            bool swap = steps[0] >= 8;
            int first = swap ? 4 : 0, second = swap ? 0 : 4;
            ulong low = 1UL << 6;
            int at = 7;
            for (int c = 0; c < 4; c++)
            {
                low |= (ulong)(ends[first + c] >> 1) << at; at += 7;
                low |= (ulong)(ends[second + c] >> 1) << at; at += 7;
            }
            low |= (ulong)(ends[first] & 1) << 63;
            ulong high = (ulong)(ends[second] & 1);
            at = 1;
            for (int i = 0; i < 16; i++)
            {
                int step = swap ? 15 - steps[i] : steps[i];
                high |= (ulong)step << at;
                at += i == 0 ? 3 : 4;
            }
            *(ulong*)output = low;
            *(ulong*)(output + 8) = high;
        }
    }
}
