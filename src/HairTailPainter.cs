using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace BlueWhale.KeyboardPet
{
    internal sealed class HairTailPainter
    {
        const float MinMotion = .025f;
        readonly BitmapSource original;
        readonly WriteableBitmap moved;
        readonly Rect bounds;
        readonly int width, height;
        readonly uint[] sourcePixels;
        readonly WarpRegion forelock, leftLocks, rightLocksAndTail;

        public HairTailPainter(BitmapSource body)
        {
            original = body;
            width = body.PixelWidth;
            height = body.PixelHeight;
            bounds = new Rect(0, 0, width, height);
            var pixels = new FormatConvertedBitmap(body, PixelFormats.Pbgra32, null, 0);
            sourcePixels = new uint[width * height];
            pixels.CopyPixels(sourcePixels, width * 4, 0);
            moved = new WriteableBitmap(pixels);
            forelock = new WarpRegion(this, new Int32Rect(303, 0, 341, 176), ForelockPoint);
            leftLocks = new WarpRegion(this, new Int32Rect(145, 586, 222, 246), LeftHairPoint);
            rightLocksAndTail = new WarpRegion(this, new Int32Rect(882, 287, 345, 549), RightHairAndTailPoint);
        }

        public void Draw(DrawingContext dc, double forelockAngle, double leftHair, double rightHair, double tailBend)
        {
            dc.DrawImage(PosedImage(forelockAngle, leftHair, rightHair, tailBend), bounds);
        }

        internal BitmapSource PosedImage(double forelockAngle, double leftHair, double rightHair, double tailBend)
        {
            if (Math.Abs(forelockAngle) < MinMotion && Math.Abs(leftHair) < MinMotion &&
                Math.Abs(rightHair) < MinMotion && Math.Abs(tailBend) < MinMotion) {
                return original;
            }

            forelock.Update((float)forelockAngle, 0);
            leftLocks.Update((float)leftHair, 0);
            rightLocksAndTail.Update((float)rightHair, (float)tailBend);
            return moved;
        }

        static WarpPoint ForelockPoint(int x, int y)
        {
            const double radians = Math.PI / 180;
            // Keep the rim of the headband and the point where the curl joins it in place.
            double outerEdge = 168 - .26 * Math.Max(0, x - 380);
            double weight = Smooth((outerEdge - y) / 37) * Smooth((620 - x) / 30.0);
            return new WarpPoint {
                HairX = (float)(-(y - 113) * radians * weight),
                HairY = (float)((x - 580) * radians * weight)
            };
        }

        static WarpPoint LeftHairPoint(int x, int y)
        {
            // The top fade starts below the ear. The inner locks remain anchored behind the sleeve.
            double weight = Smooth((y - 586) / 75.0) * Smooth((366 - x) / 128.0) * Smooth((827 - y) / 30.0);
            return new WarpPoint { HairX = (float)weight, HairY = (float)(.45 * weight) };
        }

        static readonly int[] rightHairTips = { 995, 1040, 1068, 1084, 1077, 1055, 1081, 1060, 1041 };
        static readonly int[] innerTailEdge = { 1109, 1071, 1054, 992, 978, 998, 1084, 1087, 1076, 1055, 1056, 1054, 1053, 1030 };

        static WarpPoint RightHairAndTailPoint(int x, int y)
        {
            double hairEdge = InterpolateEdge(rightHairTips, y, 520, 38);
            double hair = Smooth((y - 510) / 93.0) * Smooth((x - hairEdge + 155) / 120) *
                Smooth((hairEdge + 25 - x) / 46) * Smooth((828 - y) / 35.0);

            // The tail and the locks are painted on the same source around their overlap. A shared
            // warp field keeps the painted boundary intact while their tips move independently.
            double tailEdge = InterpolateEdge(innerTailEdge, y, 305, 40);
            double earClearance = Math.Max(Smooth((x - 1014) / 33.0), Smooth((y - 486) / 48.0));
            double tailRoot = Smooth((827 - y) / 157.0);
            double tail = earClearance * tailRoot * Smooth((x - tailEdge + 12) / 62) * Smooth((827 - y) / 490.0);
            return new WarpPoint {
                HairX = (float)hair, HairY = (float)(-.45 * hair),
                TailX = (float)tail, TailY = (float)(-.25 * tail)
            };
        }

        static double InterpolateEdge(int[] edge, int y, int top, int step)
        {
            double position = Math.Max(0, Math.Min(edge.Length - 1, (double)(y - top) / step));
            int start = Math.Min(edge.Length - 2, (int)position);
            return edge[start] + (edge[start + 1] - edge[start]) * Smooth(position - start);
        }

        static double Smooth(double t)
        {
            t = Math.Max(0, Math.Min(1, t));
            return t * t * (3 - 2 * t);
        }

        struct WarpPoint
        {
            internal int X, Y, Pixel;
            internal float HairX, HairY, TailX, TailY;
        }

        sealed class WarpRegion
        {
            readonly HairTailPainter owner;
            readonly Int32Rect bounds, bufferBounds;
            readonly uint[] stillPixels, framePixels;
            readonly WarpPoint[] points;
            float lastHair, lastTail;

            internal WarpRegion(HairTailPainter owner, Int32Rect bounds, Func<int, int, WarpPoint> describe)
            {
                this.owner = owner;
                this.bounds = bounds;
                bufferBounds = new Int32Rect(0, 0, bounds.Width, bounds.Height);
                stillPixels = new uint[bounds.Width * bounds.Height];
                framePixels = new uint[stillPixels.Length];
                var active = new List<WarpPoint>();
                for (int row = 0; row < bounds.Height; row++) {
                    int y = bounds.Y + row;
                    Array.Copy(owner.sourcePixels, y * owner.width + bounds.X, stillPixels, row * bounds.Width, bounds.Width);
                    for (int column = 0; column < bounds.Width; column++) {
                        int x = bounds.X + column;
                        WarpPoint p = describe(x, y);
                        if (Math.Abs(p.HairX) + Math.Abs(p.HairY) + Math.Abs(p.TailX) + Math.Abs(p.TailY) <= .0001f) continue;
                        p.X = x;
                        p.Y = y;
                        p.Pixel = row * bounds.Width + column;
                        active.Add(p);
                    }
                }
                points = active.ToArray();
            }

            internal void Update(float hair, float tail)
            {
                if (Math.Abs(hair - lastHair) < MinMotion && Math.Abs(tail - lastTail) < MinMotion) return;
                lastHair = hair;
                lastTail = tail;
                Array.Copy(stillPixels, framePixels, stillPixels.Length);
                foreach (WarpPoint point in points) {
                    float dx = point.HairX * hair + point.TailX * tail;
                    float dy = point.HairY * hair + point.TailY * tail;
                    if (Math.Abs(dx) + Math.Abs(dy) < MinMotion) continue;
                    framePixels[point.Pixel] = owner.Sample(point.X - dx, point.Y - dy);
                }
                owner.moved.WritePixels(bufferBounds, framePixels, bounds.Width * 4, bounds.X, bounds.Y);
            }
        }

        uint Sample(float x, float y)
        {
            if (x < 0 || x >= width - 1 || y < 0 || y >= height - 1) return 0;
            int ix = (int)x;
            int iy = (int)y;
            uint fx = (uint)((x - ix) * 256);
            uint fy = (uint)((y - iy) * 256);
            int i = iy * width + ix;
            uint top = MixPixels(sourcePixels[i], sourcePixels[i + 1], fx);
            uint bottom = MixPixels(sourcePixels[i + width], sourcePixels[i + width + 1], fx);
            return MixPixels(top, bottom, fy);
        }

        static uint MixPixels(uint a, uint b, uint weight)
        {
            // Interpolate premultiplied channels in non-overlapping 16-bit lanes.
            const uint lanes = 0x00ff00ff;
            const uint rounding = 0x00800080;
            uint rest = 256 - weight;
            uint low = ((a & lanes) * rest + (b & lanes) * weight + rounding) >> 8;
            uint high = (((a >> 8) & lanes) * rest + ((b >> 8) & lanes) * weight + rounding) >> 8;
            return (low & lanes) | ((high & lanes) << 8);
        }
    }
}
