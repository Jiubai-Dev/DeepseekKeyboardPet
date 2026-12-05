using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace BlueWhale.KeyboardPet
{
    internal sealed class EarPainter
    {
        static readonly Int32Rect LeftArea = new Int32Rect(205, 447, 152, 139);
        static readonly Int32Rect RightArea = new Int32Rect(829, 349, 184, 137);

        readonly EarPatch left, right;

        public Geometry BackgroundClip { get; private set; }

        public EarPainter(BitmapSource body)
        {
            var source = new FormatConvertedBitmap(body, PixelFormats.Pbgra32, null, 0);
            left = new EarPatch(source, LeftArea, new Point(333, 518), LeftWeight);
            right = new EarPatch(source, RightArea, new Point(854, 414), RightWeight);
            var areas = new GeometryGroup();
            areas.Children.Add(new RectangleGeometry(ToRect(LeftArea)));
            areas.Children.Add(new RectangleGeometry(ToRect(RightArea)));
            BackgroundClip = new CombinedGeometry(GeometryCombineMode.Exclude,
                new RectangleGeometry(new Rect(0, 0, source.PixelWidth, source.PixelHeight)), areas);
            BackgroundClip.Freeze();
        }

        public void Draw(DrawingContext dc, double leftAngle, double rightAngle)
        {
            left.Draw(dc, leftAngle);
            right.Draw(dc, rightAngle);
        }

        internal void CopyTo(uint[] pixels, int stride, double leftAngle, double rightAngle)
        {
            left.CopyTo(pixels, stride, leftAngle);
            right.CopyTo(pixels, stride, rightAngle);
        }

        static double LeftWeight(double x, double y)
        {
            // The left root ends in overlapping bangs. Fade out before reaching them.
            return Ramp((333 - x) / 98) * Ramp((y - 448) / 36) * Ramp((579 - y) / 26);
        }

        static double RightWeight(double x, double y)
        {
            // The diagonal underside borders the whale tail near the tip, and the
            // blue bow overlaps the upper root. Keep both outside the deformation.
            double top = Math.Min(367, 350 + (x - 874) * .32);
            double bottom = Math.Min(484, 491 - Math.Max(0, x - 892) * .62);
            return Ramp((x - 857) / 125) * Ramp((y - top) / 21) * Ramp((bottom - y) / 24);
        }

        static double Ramp(double value)
        {
            double t = Math.Max(0, Math.Min(1, value));
            return t * t * (3 - 2 * t);
        }

        static Rect ToRect(Int32Rect area) { return new Rect(area.X, area.Y, area.Width, area.Height); }

        sealed class EarPatch
        {
            const int StepsPerDegree = 4;
            const int TravelSteps = 8 * StepsPerDegree;
            const int SamplePadding = 2;
            readonly Rect bounds;
            readonly Int32Rect sampleArea;
            readonly Point pivot;
            readonly int stride;
            readonly byte[] pixels;
            readonly float[] weights;
            readonly BitmapSource[] poses = new BitmapSource[TravelSteps * 2 + 1];

            internal EarPatch(BitmapSource source, Int32Rect area, Point pivot, Func<double, double, double> tipWeight)
            {
                // Pad with source pixels at the cut so tiling retains them during scaling.
                sampleArea = new Int32Rect(area.X - SamplePadding, area.Y - SamplePadding,
                    area.Width + SamplePadding * 2, area.Height + SamplePadding * 2);
                bounds = ToRect(sampleArea);
                this.pivot = new Point(pivot.X - sampleArea.X, pivot.Y - sampleArea.Y);
                stride = sampleArea.Width * 4;
                pixels = new byte[stride * sampleArea.Height];
                weights = new float[sampleArea.Width * sampleArea.Height];
                source.CopyPixels(sampleArea, pixels, stride, 0);
                for (int row = 0; row < sampleArea.Height; row++) {
                    for (int column = 0; column < sampleArea.Width; column++) {
                        double inset = Math.Min(Math.Min(column, sampleArea.Width - column - 1),
                            Math.Min(row, sampleArea.Height - row - 1));
                        double weight = tipWeight(column + sampleArea.X, row + sampleArea.Y) * Ramp((inset - SamplePadding) / 9);
                        weights[row * sampleArea.Width + column] = (float)weight;
                    }
                }
                poses[TravelSteps] = Bitmap(pixels);
            }

            internal void Draw(DrawingContext dc, double angle)
            {
                dc.DrawImage(Pose(angle), bounds);
            }

            internal void CopyTo(uint[] pixels, int destinationStride, double angle)
            {
                Pose(angle).CopyPixels(Int32Rect.Empty, pixels, destinationStride * 4,
                    sampleArea.Y * destinationStride + sampleArea.X);
            }

            BitmapSource Pose(double angle)
            {
                int step = Math.Max(-TravelSteps, Math.Min(TravelSteps, (int)Math.Round(angle * StepsPerDegree)));
                int index = step + TravelSteps;
                if (poses[index] == null) poses[index] = CreatePose(step * Math.PI / (180 * StepsPerDegree));
                return poses[index];
            }

            BitmapSource CreatePose(double radians)
            {
                var moved = (byte[])pixels.Clone();
                for (int y = 0; y < sampleArea.Height; y++) {
                    for (int x = 0; x < sampleArea.Width; x++) {
                        float weight = weights[y * sampleArea.Width + x];
                        if (weight == 0) continue;
                        double angle = radians * weight;
                        double dx = x - pivot.X, dy = y - pivot.Y;
                        // Inverse rotation pulls original premultiplied pixels into the
                        // bent silhouette, including the clear pixels outside the ear.
                        double cos = Math.Cos(angle), sin = Math.Sin(angle);
                        double sx = Math.Max(0, Math.Min(sampleArea.Width - 1.001, pivot.X + dx * cos + dy * sin));
                        double sy = Math.Max(0, Math.Min(sampleArea.Height - 1.001, pivot.Y - dx * sin + dy * cos));
                        int left = (int)sx, top = (int)sy;
                        double a = sx - left, b = sy - top;
                        int source = top * stride + left * 4, target = y * stride + x * 4;
                        for (int channel = 0; channel < 4; channel++) {
                            int from = source + channel;
                            double upper = pixels[from] * (1 - a) + pixels[from + 4] * a;
                            double lower = pixels[from + stride] * (1 - a) + pixels[from + stride + 4] * a;
                            moved[target + channel] = (byte)Math.Round(upper * (1 - b) + lower * b);
                        }
                    }
                }
                return Bitmap(moved);
            }

            BitmapSource Bitmap(byte[] data)
            {
                var frame = BitmapSource.Create(sampleArea.Width, sampleArea.Height, 96, 96, PixelFormats.Pbgra32,
                    null, data, stride);
                frame.Freeze();
                return frame;
            }
        }
    }
}
