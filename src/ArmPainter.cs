using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace BlueWhale.KeyboardPet
{
    internal sealed class ArmPainter
    {
        const int FlexSteps = 5;
        static readonly Pen SleeveOutline = Freeze(new Pen(new SolidColorBrush(Color.FromArgb(230, 18, 23, 62)), 2.2));
        static readonly Pen ClothHighlight = ClothPen(Color.FromArgb(125, 90, 109, 174), 2.6);
        static readonly Pen ClothFold = ClothPen(Color.FromArgb(105, 16, 21, 57), 3);
        static readonly Brush SleeveFill = Freeze(new LinearGradientBrush(new GradientStopCollection {
            new GradientStop(Color.FromRgb(34, 40, 89), 0),
            new GradientStop(Color.FromRgb(53, 62, 121), .31),
            new GradientStop(Color.FromRgb(39, 47, 101), .56),
            new GradientStop(Color.FromRgb(27, 33, 79), .83),
            new GradientStop(Color.FromRgb(24, 29, 70), 1)
        }, new Point(.1, .1), new Point(.85, .9)));

        readonly int outward;
        readonly Point restTip, localTip, localWrist, shoulder;
        readonly Rect spriteBounds;
        readonly BitmapSource[] flexed = new BitmapSource[FlexSteps + 1];

        public ArmPainter(bool isLeft, BitmapSource sprite)
        {
            outward = isLeft ? -1 : 1;
            restTip = RestTip(isLeft);
            localTip = isLeft ? new Point(167, 131) : new Point(33, 133);
            localWrist = isLeft ? new Point(111, 90) : new Point(88, 91);
            shoulder = isLeft ? new Point(414, 669) : new Point(814, 669);
            spriteBounds = new Rect(0, 0, sprite.PixelWidth, sprite.PixelHeight);
            flexed[0] = sprite;
            BuildPressPoses(sprite);
        }

        public static Point RestTip(bool isLeft)
        {
            return isLeft ? new Point(481, 741) : new Point(747, 746);
        }

        public void DrawSleeve(DrawingContext dc, Point tip, double pressure, BodyMotion body = null)
        {
            Point posedRest = body == null ? restTip : body.Transform.Transform(restTip);
            double travel = (tip - posedRest).Length;
            if (travel < 5) return;

            Point wrist = HandTransform(tip, pressure, body).Transform(localWrist);
            Point posedShoulder = body == null ? shoulder : body.Transform.Transform(shoulder);
            Point root = body == null ? posedShoulder : body.Shoulder(outward < 0, posedShoulder, wrist);
            root = posedShoulder + (root - posedShoulder) * .64;
            root.Y = Math.Min(root.Y, 702);
            Vector reach = wrist - root;
            double length = reach.Length;
            if (length < 10) return;

            double farReach = Smooth((length - 140) / 155);
            Vector normal = Perpendicular(reach / length) * outward;
            double inwardReach = Smooth(-outward * reach.X / 150);
            double bend = Math.Min(53, length * .24) * (1 - .60 * farReach) * (1 - .34 * inwardReach);
            Point elbow = root + reach * .48 + normal * bend;
            Vector upper = elbow - root, lower = wrist - elbow;
            double upperHandle = upper.Length * .34, lowerHandle = lower.Length * .35;
            upper.Normalize(); lower.Normalize();
            Vector throughElbow = upper + lower;
            throughElbow.Normalize();

            Vector shoulderWidth = Perpendicular(upper) * (53 + 2 * farReach);
            Vector elbowWidth = Perpendicular(throughElbow) * (54 - 13 * farReach);
            Vector wristWidth = Perpendicular(lower) * (42 - 6 * farReach);
            Point frontRoot = root + shoulderWidth, frontElbow = elbow + elbowWidth, frontWrist = wrist + wristWidth;
            Point backRoot = root - shoulderWidth, backElbow = elbow - elbowWidth, backWrist = wrist - wristWidth;

            var sleeve = new StreamGeometry();
            using (StreamGeometryContext path = sleeve.Open()) {
                path.BeginFigure(frontRoot, true, true);
                AddSleeveEdge(path, frontRoot, frontElbow, frontWrist, upper, throughElbow, lower, upperHandle, lowerHandle);
                path.LineTo(backWrist, false, false);
                AddSleeveEdge(path, backWrist, backElbow, backRoot, -lower, -throughElbow, -upper, lowerHandle, upperHandle);
                path.BezierTo(backRoot - upper * 42, frontRoot - upper * 42, frontRoot, true, false);
            }

            // Blend the first part of the upper arm into the painted shoulder.
            var shoulderMask = new LinearGradientBrush(Colors.Transparent, Colors.White,
                root - upper * 27, root + upper * 5) {
                MappingMode = BrushMappingMode.Absolute
            };
            dc.PushOpacity(Smooth((travel - 5) / 35));
            dc.PushOpacityMask(shoulderMask);
            dc.DrawGeometry(SleeveFill, SleeveOutline, sleeve);

            // The side fold follows the upper arm into the elbow and fades under the cuff.
            Vector foldSide = elbowWidth * (outward * .49);
            Point crease = elbow + foldSide;
            var folds = new StreamGeometry();
            using (StreamGeometryContext path = folds.Open()) {
                path.BeginFigure(root + upper * 16 + shoulderWidth * (outward * .44), false, false);
                path.BezierTo(root + upper * upperHandle + shoulderWidth * (outward * .55),
                    crease - throughElbow * upperHandle, crease, true, false);
                path.QuadraticBezierTo(crease + throughElbow * (lowerHandle * .75),
                    wrist - lower * (lowerHandle * .9) + wristWidth * (outward * .36), true, false);
            }
            dc.PushClip(sleeve);
            dc.DrawGeometry(null, ClothHighlight, folds);
            dc.DrawLine(ClothFold, elbow - upper * 13 - foldSide * .82, elbow + lower * 11 - foldSide * .35);
            dc.Pop();
            dc.Pop();
            dc.Pop();
        }

        public void DrawHand(DrawingContext dc, Point tip, double pressure, BodyMotion body = null)
        {
            int pose = (int)Math.Round(Clamp(pressure) * FlexSteps);
            dc.PushTransform(new MatrixTransform(HandTransform(tip, pressure, body)));
            dc.DrawImage(flexed[pose], spriteBounds);
            dc.Pop();
        }

        Matrix HandTransform(Point tip, double pressure, BodyMotion body)
        {
            Point posedRest = body == null ? restTip : body.Transform.Transform(restTip);
            Vector reach = tip - posedRest;
            double travel = Smooth(reach.Length / 165);
            double depth = Smooth((tip.Y - 790) / 190);
            double toOutside = outward * reach.X;
            double yaw = (toOutside >= 0 ? 55 : 14) * toOutside / (Math.Abs(toOutside) + 75);
            double angle = -outward * (yaw + 3.5 * pressure * travel) + (body == null ? 0 : 3.4 * body.Sway);
            Matrix matrix = Matrix.Identity;
            matrix.Scale(1 - .133 * travel + .038 * depth - .026 * pressure,
                1 - .095 * travel + .035 * depth - .036 * pressure);
            matrix.Rotate(angle);
            Vector offset = tip - matrix.Transform(localTip);
            matrix.Translate(offset.X, offset.Y);
            return matrix;
        }

        void BuildPressPoses(BitmapSource sprite)
        {
            // The original image stays in place at zero pressure. Only the area around
            // the index finger is flexed, and its calibrated touch point stays fixed.
            var source = new FormatConvertedBitmap(sprite, PixelFormats.Pbgra32, null, 0);
            int width = source.PixelWidth, height = source.PixelHeight, stride = width * 4;
            byte[] pixels = new byte[stride * height];
            source.CopyPixels(pixels, stride, 0);
            for (int pose = 1; pose <= FlexSteps; ++pose) {
                byte[] output = (byte[])pixels.Clone();
                double pressure = (double)pose / FlexSteps;
                for (int y = Math.Max(1, (int)localTip.Y - 50); y < Math.Min(height - 1, localTip.Y + 32); ++y) {
                    double aboveTip = localTip.Y - y;
                    double lengthwise = Smooth(1 - Math.Abs(aboveTip) / (aboveTip >= 0 ? 50 : 32));
                    for (int x = Math.Max(1, (int)localTip.X - 35); x < Math.Min(width - 1, localTip.X + 35); ++x) {
                        double weight = lengthwise * Smooth(1 - Math.Abs(x - localTip.X) / 35) * pressure;
                        double sampleX = Math.Max(0, Math.Min(width - 1.001, x + outward * aboveTip * .18 * weight));
                        double sampleY = Math.Max(0, Math.Min(height - 1.001, y - aboveTip * .49 * weight));
                        int integerX = (int)sampleX, integerY = (int)sampleY;
                        double a = sampleX - integerX, b = sampleY - integerY;
                        int origin = integerY * stride + integerX * 4, destination = y * stride + x * 4;
                        for (int channel = 0; channel < 4; ++channel) {
                            int i = origin + channel;
                            double upper = pixels[i] * (1 - a) + pixels[i + 4] * a;
                            double lower = pixels[i + stride] * (1 - a) + pixels[i + stride + 4] * a;
                            output[destination + channel] = (byte)Math.Round(upper * (1 - b) + lower * b);
                        }
                    }
                }
                flexed[pose] = Freeze(BitmapSource.Create(width, height, sprite.DpiX, sprite.DpiY, PixelFormats.Pbgra32, null, output, stride));
            }
        }

        static void AddSleeveEdge(StreamGeometryContext path, Point start, Point elbow, Point wrist,
            Vector upper, Vector middle, Vector lower, double upperHandle, double lowerHandle)
        {
            path.BezierTo(start + upper * upperHandle, elbow - middle * upperHandle, elbow, true, false);
            path.BezierTo(elbow + middle * lowerHandle, wrist - lower * lowerHandle, wrist, true, false);
        }

        static Vector Perpendicular(Vector vector) { return new Vector(vector.Y, -vector.X); }
        static double Clamp(double value) { return Math.Max(0, Math.Min(1, value)); }
        static double Smooth(double value) { value = Clamp(value); return value * value * (3 - 2 * value); }

        static Pen ClothPen(Color color, double width)
        {
            return Freeze(new Pen(new SolidColorBrush(color), width) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round });
        }

        static T Freeze<T>(T value) where T : Freezable { value.Freeze(); return value; }
    }
}
