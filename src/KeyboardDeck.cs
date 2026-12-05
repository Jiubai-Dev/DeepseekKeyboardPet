using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Media;

namespace BlueWhale.KeyboardPet
{
    internal sealed class KeyboardDeck
    {
        const int PressLevels = 3;
        const double PressDepth = 4.5;
        static readonly Brush Edge = Solid(25, 26, 58);
        static readonly Brush Shadow = Solid(19, 21, 45);
        static readonly Brush StandardFace = Gradient(Color.FromRgb(255, 254, 252), Color.FromRgb(223, 231, 247));
        static readonly Brush FunctionFace = Gradient(Color.FromRgb(241, 246, 255), Color.FromRgb(199, 214, 239));
        static readonly Brush AccentFace = Gradient(Color.FromRgb(225, 246, 255), Color.FromRgb(155, 204, 247));
        static readonly Brush FaceEdge = Solid(164, 182, 218);
        static readonly Brush Sidewall = Solid(116, 132, 174);
        static readonly Brush Legend = Solid(22, 34, 70);
        static readonly Brush RaisedEdge = Solid(236, 250, 255);
        static readonly Brush PressedLeft = Gradient(Color.FromRgb(179, 247, 255), Color.FromRgb(82, 199, 250));
        static readonly Brush PressedRight = Gradient(Color.FromRgb(229, 226, 255), Color.FromRgb(171, 155, 252));
        static readonly Typeface LegendFont = new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.Bold, FontStretches.Normal);
        readonly DrawingGroup deck;
        readonly List<DrawnCap> caps = new List<DrawnCap>(KeyboardLayout.Keys.Count);

        sealed class DrawnCap
        {
            public KeyCap Cap;
            public DrawingGroup Base;
            public DrawingGroup[] Faces = new DrawingGroup[PressLevels + 1];
            public DrawingGroup[] LitFaces = new DrawingGroup[PressLevels + 1];
        }

        public KeyboardDeck(double pixelsPerDip)
        {
            deck = DrawDeck();
            foreach (KeyCap cap in KeyboardLayout.Keys) {
                var drawing = new DrawnCap { Cap = cap, Base = DrawKeyBase(cap) };
                for (int level = 0; level <= PressLevels; level++) {
                    double offset = PressDepth * level / PressLevels;
                    drawing.Faces[level] = DrawKeyFace(cap, false, offset, pixelsPerDip);
                    drawing.LitFaces[level] = DrawKeyFace(cap, true, offset, pixelsPerDip);
                }
                caps.Add(drawing);
            }
        }

        public void Draw(DrawingContext dc, PetState state, double now)
        {
            dc.DrawDrawing(deck);
            foreach (DrawnCap cap in caps) {
                double light = state.KeyLight(cap.Cap.Code, now);
                int level = (int)Math.Round(state.KeyDepression(cap.Cap.Code) * PressLevels);
                dc.DrawDrawing(cap.Base);
                if (light >= 1) {
                    dc.DrawDrawing(cap.LitFaces[level]);
                } else {
                    dc.DrawDrawing(cap.Faces[level]);
                    if (light > 0) {
                        dc.PushOpacity(light);
                        dc.DrawDrawing(cap.LitFaces[level]);
                        dc.Pop();
                    }
                }
            }
        }

        static DrawingGroup DrawDeck()
        {
            var drawing = new DrawingGroup();
            using (DrawingContext dc = drawing.Open()) {
                // The case covers the illustrated keyboard and sits inside the original wooden rim.
                dc.PushTransform(new TranslateTransform(0, 4));
                dc.PushOpacity(.78);
                dc.DrawGeometry(Shadow, null, CaseShape(0, 1027));
                dc.Pop();
                dc.Pop();

                dc.DrawGeometry(Gradient(Color.FromRgb(64, 72, 125), Color.FromRgb(36, 41, 82)),
                    new Pen(Edge, 3.5), CaseShape(0, 1026));
                dc.DrawGeometry(Gradient(Color.FromRgb(53, 63, 116), Color.FromRgb(39, 46, 92)),
                    new Pen(Solid(116, 135, 187), 2.3), CaseShape(4, 1011));
            }
            drawing.Freeze();
            return drawing;
        }

        static Geometry CaseShape(double inset, double bottom)
        {
            var shape = new StreamGeometry();
            using (StreamGeometryContext c = shape.Open()) {
                c.BeginFigure(new Point(144 + inset, 762 + inset), true, true);
                c.LineTo(new Point(1108 - inset, 762 + inset), true, false);
                c.QuadraticBezierTo(new Point(1133 - inset, 762 + inset), new Point(1142 - inset, 783 + inset), true, false);
                c.LineTo(new Point(1192 - inset, bottom - 40), true, false);
                c.QuadraticBezierTo(new Point(1203 - inset, bottom), new Point(1171 - inset, bottom), true, false);
                c.LineTo(new Point(81 + inset, bottom), true, false);
                c.QuadraticBezierTo(new Point(49 + inset, bottom), new Point(58 + inset, bottom - 37), true, false);
                c.LineTo(new Point(109 + inset, 784 + inset), true, false);
                c.QuadraticBezierTo(new Point(118 + inset, 762 + inset), new Point(144 + inset, 762 + inset), true, false);
            }
            shape.Freeze();
            return shape;
        }

        static double RowTop(KeyCap cap) { return 784 + 37 * cap.Row; }

        static double Height(KeyCap cap) { return cap.Row == KeyboardLayout.FunctionRow ? 29 : 30; }

        static Point Center(KeyCap cap, double offset)
        {
            return Project(cap.Column + cap.Width / 2, RowTop(cap) + Height(cap) / 2 + offset);
        }

        public static Point ContactPoint(KeyCap cap, double across = .5)
        {
            return Project(cap.Column + cap.Width * across, RowTop(cap) + Height(cap) / 2 + PressDepth - 9);
        }

        static Point Project(double units, double y)
        {
            // Keep the legends upright while the key outlines widen with the desk perspective.
            double t = (y - 784) / 230;
            double left = 130 - 52 * t;
            double width = 990 + 104 * t;
            return new Point(left + units * width / KeyboardLayout.Width, y);
        }

        static Geometry KeyShape(KeyCap cap, double offset)
        {
            double y = RowTop(cap) + offset;
            double x1 = cap.Column + .056, x2 = cap.Column + cap.Width - .056;
            double height = Height(cap);
            const double radius = 5;
            const double corner = .075;
            var shape = new StreamGeometry();
            using (StreamGeometryContext c = shape.Open()) {
                c.BeginFigure(Project(x1 + corner, y), true, true);
                c.LineTo(Project(x2 - corner, y), true, false);
                c.QuadraticBezierTo(Project(x2, y), Project(x2, y + radius), true, false);
                c.LineTo(Project(x2, y + height - radius), true, false);
                c.QuadraticBezierTo(Project(x2, y + height), Project(x2 - corner, y + height), true, false);
                c.LineTo(Project(x1 + corner, y + height), true, false);
                c.QuadraticBezierTo(Project(x1, y + height), Project(x1, y + height - radius), true, false);
                c.LineTo(Project(x1, y + radius), true, false);
                c.QuadraticBezierTo(Project(x1, y), Project(x1 + corner, y), true, false);
            }
            shape.Freeze();
            return shape;
        }

        static DrawingGroup DrawKeyBase(KeyCap cap)
        {
            var drawing = new DrawingGroup();
            using (DrawingContext dc = drawing.Open()) {
                dc.DrawGeometry(Shadow, null, KeyShape(cap, 6));
                dc.DrawGeometry(Sidewall, new Pen(Edge, 1.2), KeyShape(cap, 4.5));
            }
            drawing.Freeze();
            return drawing;
        }

        static DrawingGroup DrawKeyFace(KeyCap cap, bool lit, double offset, double pixelsPerDip)
        {
            bool homeKey = cap.Code == KeyboardLayout.LeftHomeKey || cap.Code == KeyboardLayout.RightHomeKey;
            bool accent = homeKey || cap.Code == 0x01 || cap.Code == 0x1C || cap.Code == KeyboardLayout.Space ||
                cap.Code == 0xE048 || cap.Code == 0xE04B || cap.Code == 0xE050 || cap.Code == 0xE04D;
            Brush face = accent ? AccentFace : cap.Row == KeyboardLayout.FunctionRow || cap.Column == 0 ? FunctionFace : StandardFace;
            if (lit) face = KeyboardMap.SideFor(cap.Code & 255, cap.Code > 255, 0) == HandSide.Right ? PressedRight : PressedLeft;

            var drawing = new DrawingGroup();
            using (DrawingContext dc = drawing.Open()) {
                dc.DrawGeometry(face, new Pen(lit ? RaisedEdge : FaceEdge, lit ? 1.8 : 1.1), KeyShape(cap, offset));

                double size = cap.Legend.Length == 1 ? 25 : cap.Legend.Length <= 3 ? 22.5 : 20.5;
                Point center = Center(cap, offset);
                var text = new FormattedText(cap.Legend, CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
                    LegendFont, size, Legend, pixelsPerDip);
                double available = Project(cap.Column + cap.Width, center.Y).X - Project(cap.Column, center.Y).X - 14;
                if (text.Width > available) text.SetFontSize(size * available / text.Width);
                dc.DrawText(text, new Point(center.X - text.Width / 2, center.Y - text.Height / 2 - .6));
                if (homeKey) {
                    dc.DrawRoundedRectangle(Legend, null, new Rect(center.X - 6, center.Y + 10.5, 12, 1.5), .7, .7);
                }
            }
            drawing.Freeze();
            return drawing;
        }

        static SolidColorBrush Solid(byte r, byte g, byte b)
        {
            var brush = new SolidColorBrush(Color.FromRgb(r, g, b));
            brush.Freeze();
            return brush;
        }

        static LinearGradientBrush Gradient(Color from, Color to)
        {
            var brush = new LinearGradientBrush(from, to, new Point(0, 0), new Point(0, 1));
            brush.Freeze();
            return brush;
        }
    }
}
