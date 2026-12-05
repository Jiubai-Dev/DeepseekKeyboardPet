using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace BlueWhale.KeyboardPet
{
    internal sealed class DizzyFacePainter
    {
        readonly DrawingGroup face = new DrawingGroup();
        readonly Geometry leftWhite, rightWhite;
        static readonly Geometry coil = MakeCoil();
        static readonly Pen irisInk = RoundPen(Color.FromRgb(53, 49, 94), 5.7);
        static readonly Geometry mouth = Geometry.Parse("M 576,609 C 581,609 583,598 589,598 " +
            "C 596,598 597,610 602,610 C 607,610 608,600 613,600 C 619,599 620,607 624,607 " +
            "C 620,611 617,604 614,604 C 610,604 609,614 602,614 C 594,615 593,602 589,602 " +
            "C 585,602 582,613 576,609 Z");
        static readonly Int32Rect mouthArea = new Int32Rect(569, 584, 62, 44);

        public DizzyFacePainter(BitmapSource body)
        {
            // The boundaries run just underneath the original upper lashes; their painted
            // weight and the hair covering the outer corners belong to the open-eye pose.
            leftWhite = Geometry.Parse("M 457,532 C 456,519 466,513 477,513 C 495,510 512,518 524,528 " +
                "C 537,538 546,559 543,574 Q 542,580 535,581 C 520,584 500,581 485,572 " +
                "C 469,562 459,547 457,532 Z");
            rightWhite = Geometry.Parse("M 630,525 C 632,509 648,491 666,488 C 686,484 715,487 724,503 " +
                "C 734,519 716,552 696,561 Q 684,566 670,565 C 647,568 632,552 630,525 Z");
            leftWhite.Freeze(); rightWhite.Freeze();
            var eyeWhite = new LinearGradientBrush(new GradientStopCollection {
                new GradientStop(Color.FromRgb(213, 206, 229), 0),
                new GradientStop(Color.FromRgb(243, 239, 249), .28),
                new GradientStop(Color.FromRgb(255, 251, 249), .62),
                new GradientStop(Color.FromRgb(252, 246, 247), 1)
            }, new Point(.48, 0), new Point(.52, 1));
            using (DrawingContext dc = face.Open()) {
                OriginalPatch(dc, body, new Int32Rect(415, 480, 146, 115));
                OriginalPatch(dc, body, new Int32Rect(613, 444, 155, 132));
                dc.DrawGeometry(eyeWhite, null, leftWhite);
                dc.DrawGeometry(eyeWhite, null, rightWhite);
                dc.DrawImage(EraseSmile(body), new Rect(mouthArea.X, mouthArea.Y, mouthArea.Width, mouthArea.Height));
                dc.DrawGeometry(new SolidColorBrush(Color.FromRgb(139, 56, 63)), null, mouth);
            }
            face.Freeze();
        }

        public void Draw(DrawingContext dc, double strength, double phase)
        {
            if (strength <= 0) return;
            dc.PushOpacity(Math.Min(strength, 1));
            dc.DrawDrawing(face);
            DrawCoil(dc, leftWhite, new Point(501, 547), .99, .82, 24, phase);
            DrawCoil(dc, rightWhite, new Point(678, 525), 1.20, 1, -16, phase + 2.3);
            dc.Pop();
        }

        static void DrawCoil(DrawingContext dc, Geometry aperture, Point center, double sx, double sy, double tilt, double phase)
        {
            Matrix pose = Matrix.Identity;
            pose.Rotate(phase * 180 / Math.PI);
            pose.Scale(sx, sy);
            pose.Rotate(tilt);
            pose.Translate(center.X, center.Y);
            dc.PushClip(aperture);
            dc.PushTransform(new MatrixTransform(pose));
            dc.DrawGeometry(null, irisInk, coil);
            dc.Pop(); dc.Pop();
        }

        static Geometry MakeCoil()
        {
            var geometry = new StreamGeometry();
            using (StreamGeometryContext line = geometry.Open()) {
                line.BeginFigure(new Point(0, 0), false, false);
                const int count = 96;
                for (int i = 1; i <= count; i++) {
                    double t = (double)i / count;
                    double angle = t * Math.PI * 3.7;
                    line.LineTo(new Point(30 * t * Math.Cos(angle), 30 * t * Math.Sin(angle)), true, true);
                }
            }
            geometry.Freeze();
            return geometry;
        }

        static void OriginalPatch(DrawingContext dc, BitmapSource body, Int32Rect rect)
        {
            dc.DrawImage(new CroppedBitmap(body, rect), new Rect(rect.X, rect.Y, rect.Width, rect.Height));
        }

        static BitmapSource EraseSmile(BitmapSource body)
        {
            var original = new FormatConvertedBitmap(body, PixelFormats.Bgra32, null, 0);
            int width = mouthArea.Width, height = mouthArea.Height, stride = width * 4;
            byte[] pixels = new byte[stride * height];
            original.CopyPixels(mouthArea, pixels, stride, 0);
            // Interpolate between undisturbed skin immediately above and below the smile.
            // Feather the edges so the original nose, cheeks and jawline keep their texture.
            for (int y = 1; y < height - 1; y++) {
                double t = (double)y / (height - 1);
                for (int x = 1; x < width - 1; x++) {
                    int edge = Math.Min(Math.Min(x, width - 1 - x), Math.Min(y, height - 1 - y));
                    double mix = Math.Min(1, edge / 4.0);
                    for (int channel = 0; channel < 3; channel++) {
                        int column = x * 4 + channel;
                        double skin = pixels[column] * (1 - t) + pixels[(height - 1) * stride + column] * t;
                        int i = y * stride + column;
                        pixels[i] = (byte)Math.Round(pixels[i] + (skin - pixels[i]) * mix);
                    }
                }
            }
            var patch = BitmapSource.Create(width, height, 96, 96, PixelFormats.Bgra32, null, pixels, stride);
            patch.Freeze();
            return patch;
        }

        static Pen RoundPen(Color color, double width)
        {
            var pen = new Pen(new SolidColorBrush(color), width) {
                StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round
            };
            pen.Freeze();
            return pen;
        }
    }
}
