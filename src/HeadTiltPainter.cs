using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace BlueWhale.KeyboardPet
{
    internal sealed class HeadTiltPainter
    {
        internal const double NeckX = 610, NeckY = 646;
        readonly BitmapSource original;
        readonly int width, height, rows;
        readonly Int32Rect pixelsRect;
        readonly Rect bounds;
        readonly WriteableBitmap moved;
        readonly uint[] rest, current, output;
        readonly byte[] weights;
        readonly int[] begins, ends;
        readonly float[] sine = new float[256], cosineDelta = new float[256];

        internal HeadTiltPainter(BitmapSource body)
        {
            original = body;
            width = body.PixelWidth;
            var bitmap = new FormatConvertedBitmap(body, PixelFormats.Pbgra32, null, 0);
            var all = new uint[width * body.PixelHeight];
            bitmap.CopyPixels(all, width * 4, 0);
            int last = all.Length - 1;
            while (last > 0 && (all[last] >> 24) == 0) last--;
            height = Math.Min(body.PixelHeight, last / width + 5);
            rest = new uint[width * height];
            Array.Copy(all, rest, rest.Length);
            current = new uint[rest.Length];
            output = new uint[rest.Length];
            pixelsRect = new Int32Rect(0, 0, width, height);
            bounds = new Rect(0, 0, width, height);
            moved = new WriteableBitmap(width, height, 96, 96, PixelFormats.Pbgra32, null);

            rows = Math.Min(710, height);
            weights = new byte[width * rows];
            begins = new int[rows];
            ends = new int[rows];
            var firstInk = new int[height];
            var lastInk = new int[height];
            for (int y = 0; y < height; y++) {
                int start = 0, end = width;
                while (start < end && (rest[y * width + start] >> 24) == 0) start++;
                while (end > start && (rest[y * width + end - 1] >> 24) == 0) end--;
                firstInk[y] = start;
                lastInk[y] = end;
            }
            // Rotation plus ear and forelock movement can pull ink into nearby transparent rows.
            for (int y = 0; y < rows; y++) {
                int left = width, right = 0;
                for (int row = Math.Max(0, y - 44); row <= Math.Min(height - 1, y + 44); row++) {
                    if (firstInk[row] == width) continue;
                    left = Math.Min(left, firstInk[row]);
                    right = Math.Max(right, lastInk[row]);
                }
                begins[y] = Math.Max(0, left - 63);
                ends[y] = Math.Min(Math.Min(width, 1066), right + 63);
                for (int x = begins[y]; x < ends[y]; x++)
                    weights[y * width + x] = (byte)Math.Round(255 * Influence(x, y));
            }
        }

        static double Influence(int x, int y)
        {
            // The face, including both eyes and the mouth, moves rigidly. The warp
            // ends higher at the sides so the sleeves and shoulders remain attached.
            double center = Ease((244 - Math.Abs(x - NeckX)) / 111.0);
            double neck = Ease((638 + 67 * center - y) / 68);
            double tailBorder = 1065 - 69 * Ease((y - 355) / 130.0);
            return neck * Ease((tailBorder - x) / 69);
        }

        static double Ease(double t)
        {
            t = Math.Max(0, Math.Min(1, t));
            return t * t * (3 - 2 * t);
        }

        internal void Draw(DrawingContext dc, BitmapSource body, EarPainter ears,
            double leftEar, double rightEar, double degrees)
        {
            uint[] source = rest;
            bool movingEars = Math.Abs(leftEar) > .04 || Math.Abs(rightEar) > .04;
            if (!ReferenceEquals(body, original) || movingEars) {
                if (ReferenceEquals(body, original)) Array.Copy(rest, current, rest.Length);
                else body.CopyPixels(pixelsRect, current, width * 4, 0);
                if (movingEars) ears.CopyTo(current, width, leftEar, rightEar);
                source = current;
            }
            Array.Copy(source, output, source.Length);
            double angle = degrees * Math.PI / 180;
            for (int i = 1; i < 256; i++) {
                sine[i] = (float)Math.Sin(angle * i / 255);
                cosineDelta[i] = (float)(Math.Cos(angle * i / 255) - 1);
            }
            for (int y = 0; y < rows; y++) {
                float ry = y + .5f - (float)NeckY;
                int offset = y * width;
                for (int x = begins[y]; x < ends[y]; x++) {
                    int i = offset + x;
                    int w = weights[i];
                    if (w == 0) continue;
                    float rx = x + .5f - (float)NeckX;
                    float sx = x + rx * cosineDelta[w] + ry * sine[w];
                    float sy = y - rx * sine[w] + ry * cosineDelta[w];
                    if (sx < 0 || sx >= width - 1 || sy < 0 || sy >= height - 1) {
                        output[i] = 0;
                        continue;
                    }
                    int ix = (int)sx, iy = (int)sy, j = iy * width + ix;
                    uint a = source[j], b = source[j + 1], c = source[j + width], d = source[j + width + 1];
                    if ((a | b | c | d) == 0) { output[i] = 0; continue; }
                    uint fx = (uint)((sx - ix) * 256), fy = (uint)((sy - iy) * 256);
                    output[i] = Mix(Mix(a, b, fx), Mix(c, d, fx), fy);
                }
            }
            moved.WritePixels(pixelsRect, output, width * 4, 0);
            dc.DrawImage(moved, bounds);
        }

        static uint Mix(uint a, uint b, uint fraction)
        {
            const uint lanes = 0x00ff00ff, rounding = 0x00800080;
            uint rest = 256 - fraction;
            uint low = ((a & lanes) * rest + (b & lanes) * fraction + rounding) >> 8;
            uint high = (((a >> 8) & lanes) * rest + ((b >> 8) & lanes) * fraction + rounding) >> 8;
            return (low & lanes) | ((high & lanes) << 8);
        }
    }
}
