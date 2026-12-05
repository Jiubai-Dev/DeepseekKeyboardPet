using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace BlueWhale.KeyboardPet
{
    internal sealed class BlinkPainter
    {
        readonly Eye left, right;

        public BlinkPainter(BitmapSource body)
        {
            var pixels = new FormatConvertedBitmap(body, PixelFormats.Bgra32, null, 0);
            int stride = body.PixelWidth * 4;
            byte[] source = new byte[stride * body.PixelHeight];
            pixels.CopyPixels(source, stride, 0);
            left = new Eye(
                "M 432,499 Q 442,502 455,497 L 452,485 Q 472,493 484,497 " +
                "C 509,501 527,514 538,532 C 554,552 557,578 551,587 " +
                "C 539,594 513,591 498,584 C 477,576 461,553 450,547 " +
                "Q 443,540 433,535 L 422,532 Q 435,526 438,521 L 441,512 Z",
                "M 422,485 L 432,488 L 432,518 Q 430,525 437,535 L 452,551 L 471,583 L 414,567 Z",
                "M 441,532 L 432,526 C 447,534 462,539 478,545 " +
                "C 499,552 515,554 535,551 C 521,559 502,562 478,554 " +
                "C 457,547 448,541 441,532 Z",
                new Point(489, 546), .23, 505, -1);
            right = new Eye(
                "M 619,517 C 623,493 649,469 679,462 C 689,458 695,454 700,450 " +
                "L 698,462 Q 718,458 724,464 L 735,460 L 730,475 Q 744,481 751,485 " +
                "L 763,485 L 762,494 L 744,506 Q 738,523 728,536 " +
                "C 711,558 700,564 689,566 C 663,576 642,565 633,553 Q 621,539 620,521 Z",
                "M 728,457 L 746,466 L 747,478 L 764,475 L 773,511 L 739,533 " +
                "Q 743,514 744,490 Q 744,475 740,471 Z",
                "M 632,537 C 646,540 661,537 682,530 C 704,522 728,511 744,503 " +
                "L 736,511 C 721,526 700,534 680,539 C 662,545 644,546 632,537 Z",
                new Point(684, 534), -.28, 475, 1);
            left.CreateRepair(source, stride);
            right.CreateRepair(source, stride);
        }

        public void Draw(DrawingContext dc, double closure)
        {
            if (closure <= .03) return;
            dc.PushOpacity(Smooth((closure - .03) / .17));
            DrawEye(dc, left, closure);
            DrawEye(dc, right, closure);
            dc.Pop();
        }

        void DrawEye(DrawingContext dc, Eye eye, double closure)
        {
            dc.DrawImage(eye.Repair, eye.RepairBounds);
            double aperture = 1 - closure;
            double line = Smooth((closure - .75) / .22);
            if (aperture > .025) {
                // Collapse the visible eye toward its own sloped lid line. The clip
                // keeps the moved texels behind the original hair at the corners.
                double tilt = eye.Slope * closure;
                var squash = new Matrix(1, tilt, 0, aperture, 0, eye.Center.Y * closure - eye.Center.X * tilt);
                dc.PushOpacity(1 - line);
                dc.PushClip(eye.Footprint);
                dc.PushTransform(new MatrixTransform(squash));
                dc.DrawImage(eye.Ink, eye.RepairBounds);
                dc.Pop();
                dc.Pop();
                dc.Pop();
            }
            if (line > 0) {
                dc.PushOpacity(line);
                dc.DrawGeometry(eye.Lash, null, eye.ClosedLine);
                dc.Pop();
            }
        }

        static double Smooth(double value)
        {
            double t = Math.Max(0, Math.Min(1, value));
            return t * t * (3 - 2 * t);
        }

        sealed class Eye
        {
            internal readonly Geometry Footprint, ClosedLine;
            internal readonly Point Center;
            internal readonly double Slope;
            internal readonly Brush Lash;
            readonly Geometry hair;
            readonly int hairSide, protectFringeAbove;
            internal BitmapSource Repair { get; private set; }
            internal BitmapSource Ink { get; private set; }
            internal Rect RepairBounds { get; private set; }

            internal Eye(string footprint, string hair, string closedLine, Point center, double slope, int protectFringeAbove, int hairSide)
            {
                Footprint = Geometry.Parse(footprint);
                this.hair = Geometry.Parse(hair);
                ClosedLine = Geometry.Parse(closedLine);
                Footprint.Freeze();
                this.hair.Freeze();
                ClosedLine.Freeze();
                Center = center;
                Slope = slope;
                this.hairSide = hairSide;
                this.protectFringeAbove = protectFringeAbove;
                Lash = new LinearGradientBrush(new GradientStopCollection {
                    new GradientStop(Color.FromRgb(43, 21, 29), 0),
                    new GradientStop(Color.FromRgb(61, 31, 48), .46),
                    new GradientStop(Color.FromRgb(106, 48, 45), 1)
                }, new Point(.5, 0), new Point(.5, 1));
                Lash.Freeze();
            }

            // Keep the original skin where it is already visible through the eye patch.
            // In the painted eye, sample the surrounding skin (or fringe at the outer
            // corner) to cover the original iris and lashes without a flat patch edge.
            internal void CreateRepair(byte[] source, int stride)
            {
                int x0 = (int)Math.Floor(Footprint.Bounds.Left);
                int y0 = (int)Math.Floor(Footprint.Bounds.Top);
                int width = (int)Math.Ceiling(Footprint.Bounds.Right) - x0;
                int height = (int)Math.Ceiling(Footprint.Bounds.Bottom) - y0;
                int cropStride = width * 4;
                byte[] paint = new byte[height * cropStride];
                byte[] ink = new byte[height * cropStride];
                bool[] hairPixels = new bool[width * height];
                Geometry cover = Footprint.GetFlattenedPathGeometry();
                Geometry fringe = hair.GetFlattenedPathGeometry();
                for (int dy = 0; dy < height; dy++) {
                    int y = y0 + dy;
                    for (int dx = 0; dx < width; dx++) {
                        int x = x0 + dx;
                        Point center = new Point(x + .5, y + .5);
                        if (!cover.FillContains(center)) continue;
                        bool isHair = fringe.FillContains(center);
                        int src = y * stride + x * 4;
                        bool fringeAtTop = hairSide < 0 ? x < 450 || x > 484 : x > 710;
                        if (!isHair && fringeAtTop && y <= protectFringeAbove &&
                            source[src] > 108 && source[src] - source[src + 2] > 27) continue;
                        double alpha = 1 - Smooth(Confidence(source, src, isHair));
                        Color sample = alpha < .01
                            ? Color.FromRgb(source[src + 2], source[src + 1], source[src])
                            : NearbyColor(source, stride, x, y, isHair);
                        int dst = dy * cropStride + dx * 4;
                        hairPixels[dy * width + dx] = isHair;
                        paint[dst] = sample.B;
                        paint[dst + 1] = sample.G;
                        paint[dst + 2] = sample.R;
                        paint[dst + 3] = (byte)Math.Round(255 * alpha);
                        if (!isHair) {
                            ink[dst] = (byte)Math.Round(source[src] * alpha);
                            ink[dst + 1] = (byte)Math.Round(source[src + 1] * alpha);
                            ink[dst + 2] = (byte)Math.Round(source[src + 2] * alpha);
                            ink[dst + 3] = paint[dst + 3];
                        }
                    }
                }
                byte[] repair = Soften(paint, hairPixels, width, height);
                RepairBounds = new Rect(x0, y0, width, height);
                Repair = BitmapSource.Create(width, height, 96, 96, PixelFormats.Pbgra32, null, repair, cropStride);
                Ink = BitmapSource.Create(width, height, 96, 96, PixelFormats.Pbgra32, null, ink, cropStride);
                Repair.Freeze();
                Ink.Freeze();
            }

            static byte[] Soften(byte[] paint, bool[] hair, int width, int height)
            {
                const int radius = 4;
                var repair = new byte[paint.Length];
                for (int y = 0; y < height; y++) {
                    for (int x = 0; x < width; x++) {
                        int pixel = y * width + x;
                        int dst = pixel * 4;
                        double opacity = paint[dst + 3] / 255.0;
                        if (opacity == 0) continue;
                        int b = 0, g = 0, r = 0, weights = 0;
                        for (int cy = Math.Max(0, y - radius); cy <= Math.Min(height - 1, y + radius); cy++) {
                            for (int cx = Math.Max(0, x - radius); cx <= Math.Min(width - 1, x + radius); cx++) {
                                int neighbor = cy * width + cx;
                                int src = neighbor * 4;
                                if (hair[neighbor] != hair[pixel] || paint[src + 2] == 0) continue;
                                int weight = (radius + 1 - Math.Abs(cx - x)) * (radius + 1 - Math.Abs(cy - y));
                                b += paint[src] * weight;
                                g += paint[src + 1] * weight;
                                r += paint[src + 2] * weight;
                                weights += weight;
                            }
                        }
                        repair[dst] = (byte)Math.Round(b * opacity / weights);
                        repair[dst + 1] = (byte)Math.Round(g * opacity / weights);
                        repair[dst + 2] = (byte)Math.Round(r * opacity / weights);
                        repair[dst + 3] = paint[dst + 3];
                    }
                }
                return repair;
            }

            static readonly Vector[] SearchDirections = {
                new Vector(0, -1), new Vector(.5, -.86), new Vector(.86, -.5),
                new Vector(1, 0), new Vector(.86, .5), new Vector(.5, .86),
                new Vector(0, 1), new Vector(-.5, .86), new Vector(-.86, .5),
                new Vector(-1, 0), new Vector(-.86, -.5), new Vector(-.5, -.86)
            };

            Color NearbyColor(byte[] source, int stride, int x, int y, bool isHair)
            {
                double r = 0, g = 0, b = 0, weights = 0;
                foreach (Vector direction in SearchDirections) {
                    if (isHair && direction.X * hairSide <= 0) continue;
                    for (int distance = 2; distance <= 76; distance += 2) {
                        int cx = x + (int)Math.Round(direction.X * distance);
                        int cy = y + (int)Math.Round(direction.Y * distance);
                        int offset = cy * stride + cx * 4;
                        if (Confidence(source, offset, isHair) < 1) continue;
                        double weight = 1.0 / (distance * distance + 10);
                        b += source[offset] * weight;
                        g += source[offset + 1] * weight;
                        r += source[offset + 2] * weight;
                        weights += weight;
                        break;
                    }
                }
                if (weights == 0) return isHair ? Color.FromRgb(44, 61, 136) : Color.FromRgb(253, 230, 216);
                return Color.FromRgb((byte)Math.Round(r / weights),
                    (byte)Math.Round(g / weights), (byte)Math.Round(b / weights));
            }

            static double Confidence(byte[] source, int offset, bool isHair)
            {
                int b = source[offset], g = source[offset + 1], r = source[offset + 2];
                if (isHair) return Math.Min((b - r - 18) / 24.0, (b - 65) / 40.0);
                return Math.Min(Math.Min((r - 220) / 20.0, (g - 158) / 22.0),
                    Math.Min((r - b - 12) / 11.0, (r - g - 5) / 7.0));
            }
        }
    }
}
