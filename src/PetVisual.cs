using System;
using System.IO;
using System.Reflection;
using System.Globalization;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace BlueWhale.KeyboardPet
{
    public sealed class PetVisual : FrameworkElement
    {
        public const double SceneWidth = 1254, SceneHeight = 1168;
        // Rightward leans can carry the tail beyond the original artwork frame.
        internal const double ViewportWidth = SceneWidth + 76;
        public const double DeskShift = -90;
        public readonly PetState State;
        internal readonly CharacterMotion Character = new CharacterMotion();
        internal readonly DragMotion Drag = new DragMotion();
        DragPainter dragPainter;
        readonly BitmapSource desk;
        readonly BodyPainter body;
        readonly ArmPainter left, right;
        KeyboardDeck keyboard;
        readonly Brush leftAccent = Frozen(new SolidColorBrush(Color.FromRgb(92, 217, 255)));
        readonly Brush rightAccent = Frozen(new SolidColorBrush(Color.FromRgb(183, 172, 255)));
        readonly Brush labelFill = Frozen(new SolidColorBrush(Color.FromRgb(24, 39, 78)));
        readonly Brush white = Brushes.White;
        readonly Typeface font = new Typeface(new FontFamily("Microsoft YaHei UI"), FontStyles.Normal, FontWeights.Bold, FontStretches.Normal);
        public double Now;

        public PetVisual(PetState state)
        {
            State = state;
            body = new BodyPainter(Load("body.png"));
            desk = Frozen(new FormatConvertedBitmap(Load("keyboard-desk.png"), PixelFormats.Pbgra32, null, 0));
            left = new ArmPainter(true, Load("hand-left.png"));
            right = new ArmPainter(false, Load("hand-right.png"));
            SnapsToDevicePixels = false; Focusable = false;
            RenderOptions.SetBitmapScalingMode(this, BitmapScalingMode.HighQuality);
        }

        static T Frozen<T>(T value) where T : Freezable { value.Freeze(); return value; }
        internal static BitmapSource Load(string name)
        {
            using (Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("Pet." + name)) {
                if (stream == null) throw new FileNotFoundException("Missing embedded artwork", name);
                BitmapImage image = new BitmapImage(); image.BeginInit(); image.CacheOption = BitmapCacheOption.OnLoad;
                image.StreamSource = stream; image.EndInit(); image.Freeze(); return image;
            }
        }

        protected override Size MeasureOverride(Size size)
        {
            return new Size(double.IsInfinity(size.Width) ? ViewportWidth : size.Width,
                double.IsInfinity(size.Height) ? SceneHeight : size.Height);
        }

        protected override void OnRender(DrawingContext dc)
        {
            double sx = ActualWidth / ViewportWidth, sy = ActualHeight / SceneHeight;
            if (sx <= 0 || sy <= 0) return;
            dc.PushTransform(new ScaleTransform(sx, sy));
            BodyMotion pose = State.Body;
            DrawCharacter(dc);
            // The keyboard surface must be behind the hands so fingertips can visibly touch it.
            dc.DrawImage(desk, new Rect(0, DeskShift, 1254, 1254));
            DrawKeyboard(dc);
            if (!Drag.IsActive) {
                DrawArms(dc, pose);
                HandMotion lh = State.LeftHand, rh = State.RightHand;
                DrawImpact(dc, lh.LastContact, lh.ImpactAt, leftAccent);
                DrawImpact(dc, rh.LastContact, rh.ImpactAt, rightAccent);
            }
            // The front lip stays in front of the hands if a future pose extends past the keyboard.
            dc.PushClip(new RectangleGeometry(new Rect(0, 1031, SceneWidth, 150)));
            dc.DrawImage(desk, new Rect(0, DeskShift, 1254, 1254)); dc.Pop();
            foreach (KeyPop pop in State.Pops) DrawPop(dc, pop);
            dc.Pop();
        }

        void DrawCharacter(DrawingContext dc)
        {
            if (Drag.IsActive) {
                if (dragPainter == null) dragPainter = new DragPainter();
                dragPainter.Draw(dc, Drag);
            } else {
                body.Draw(dc, State.Body, Character);
            }
        }

        void DrawArms(DrawingContext dc, BodyMotion pose)
        {
            HandMotion lh = State.LeftHand, rh = State.RightHand;
            Point leftTip = pose.DisplayedTip(lh, true), rightTip = pose.DisplayedTip(rh, false);
            left.DrawSleeve(dc, leftTip, lh.Pressure, pose);
            right.DrawSleeve(dc, rightTip, rh.Pressure, pose);
            left.DrawHand(dc, leftTip, lh.Pressure, pose);
            right.DrawHand(dc, rightTip, rh.Pressure, pose);
        }

        internal bool IsCharacterAt(Point point)
        {
            if (ActualWidth <= 0 || ActualHeight <= 0 || point.X < 0 || point.Y < 0 ||
                point.X >= ActualWidth || point.Y >= ActualHeight) return false;
            int x = (int)(point.X * ViewportWidth / ActualWidth);
            int y = (int)(point.Y * SceneHeight / ActualHeight);
            int deskY = y - (int)DeskShift;
            byte[] pixel = new byte[4];
            if (x < desk.PixelWidth && deskY >= 0 && deskY < desk.PixelHeight)
                desk.CopyPixels(new Int32Rect(x, deskY, 1, 1), pixel, 4, 0);
            bool overDesk = pixel[3] >= 64;
            if (overDesk && y >= 1031) return false;

            // Sample only the clicked pixel using the same animated artwork and stacking as the scene.
            var target = new DrawingVisual();
            using (DrawingContext dc = target.RenderOpen()) {
                dc.PushTransform(new TranslateTransform(-x, -y));
                if (!overDesk) DrawCharacter(dc);
                if (!Drag.IsActive) DrawArms(dc, State.Body);
                dc.Pop();
            }
            var sample = new RenderTargetBitmap(1, 1, 96, 96, PixelFormats.Pbgra32);
            sample.Render(target);
            sample.CopyPixels(pixel, 4, 0);
            return pixel[3] >= 64;
        }

        void DrawKeyboard(DrawingContext dc)
        {
            if (keyboard == null) keyboard = new KeyboardDeck(VisualTreeHelper.GetDpi(this).PixelsPerDip);
            keyboard.Draw(dc, State, Now);
        }

        void DrawImpact(DrawingContext dc, Point point, double at, Brush accent)
        {
            double age = Now - at;
            if (age < 0 || age >= HandMotion.ImpactLife) return;
            double t = age / HandMotion.ImpactLife;
            dc.PushOpacity((1 - t) * .56);
            dc.DrawEllipse(null, new Pen(accent, 2.8 - t), point + new Vector(0, 3), 16 + 18 * t, 5 + 4 * t);
            dc.Pop();
        }

        void DrawPop(DrawingContext dc, KeyPop pop)
        {
            double age = Now - pop.Start;
            if (age < 0 || age > PetState.PopLife) return;
            double t = age / PetState.PopLife;
            Point origin = PetState.ContactPoint(pop.CapCode, pop.Side);
            if (pop.Side == HandSide.Both) origin = origin + (PetState.ContactPoint(pop.CapCode, HandSide.Left) - origin) * .5;
            double x = origin.X + pop.Drift * t;
            double y = Math.Max(704, origin.Y - 128) - 105 * (1 - Math.Pow(1 - t, 1.5));
            double opacity = Math.Min(1, age / .06) * Math.Min(1, (1 - t) / .34);
            Brush accent = pop.Side == HandSide.Right ? rightAccent : leftAccent;
            double fontSize = pop.Label.Length > 3 ? 30 : 43;
            FormattedText text = new FormattedText(pop.Label, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, font, fontSize, white, VisualTreeHelper.GetDpi(this).PixelsPerDip);
            double width = Math.Max(67, text.Width + 28);
            x = Math.Max(width / 2 + 8, Math.Min(SceneWidth - width / 2 - 8, x));
            Rect box = new Rect(x - width / 2, y - 57, width, 61);
            dc.PushOpacity(opacity);
            dc.DrawRoundedRectangle(labelFill, new Pen(accent, 2.8), box, 17, 17);
            dc.DrawText(text, new Point(x - text.Width / 2, box.Y + (box.Height - text.Height) / 2 - 1));
            dc.Pop();
        }

        public void SavePng(string path, int width)
        {
            int height = (int)Math.Round(width * SceneHeight / SceneWidth);
            int viewportWidth = (int)Math.Ceiling(width * ViewportWidth / SceneWidth);
            Width = width * ViewportWidth / SceneWidth;
            Height = height;
            Measure(new Size(Width, Height)); Arrange(new Rect(0, 0, Width, Height)); UpdateLayout();
            SaveVisual(this, path, viewportWidth, height);
        }

        public void SaveKeyboardPng(string path)
        {
            var drawing = new DrawingVisual();
            using (DrawingContext dc = drawing.RenderOpen()) {
                dc.PushTransform(new TranslateTransform(-40, -753));
                DrawKeyboard(dc);
                dc.Pop();
            }
            SaveVisual(drawing, path, 1174, 284);
        }

        internal void SaveArmPosePng(string path, HandSide side, int code)
        {
            var drawing = new DrawingVisual();
            using (DrawingContext dc = drawing.RenderOpen()) {
                ArmPainter arm = side == HandSide.Left ? left : right;
                Point tip = PetState.ContactPoint(code, side);
                arm.DrawSleeve(dc, tip, 1);
                arm.DrawHand(dc, tip, 1);
            }
            SaveVisual(drawing, path, (int)SceneWidth, (int)SceneHeight);
        }

        static void SaveVisual(Visual visual, string path, int width, int height)
        {
            RenderTargetBitmap bitmap = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
            bitmap.Render(visual);
            PngBitmapEncoder encoder = new PngBitmapEncoder(); encoder.Frames.Add(BitmapFrame.Create(bitmap));
            using (Stream stream = File.Create(path)) encoder.Save(stream);
        }
    }
}
