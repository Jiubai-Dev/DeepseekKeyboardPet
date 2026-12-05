using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace BlueWhale.KeyboardPet
{
    internal sealed class DragPainter
    {
        readonly BitmapSource body = PetVisual.Load("drag-body.png");
        readonly BitmapSource tail = PetVisual.Load("drag-tail.png");
        readonly BitmapSource left = PetVisual.Load("drag-left.png");
        readonly BitmapSource right = PetVisual.Load("drag-right.png");

        public void Draw(DrawingContext dc, DragMotion drag)
        {
            double lift = drag.Lift;
            // The fin is the suspension point. The torso and tail share the same swing.
            double swing = drag.Swing * lift;
            // Leave room above the forelock while the body is still straightening.
            double clearance = System.Math.Max(0, swing) * 12 * (1 - System.Math.Min(1, lift));
            dc.PushTransform(new TranslateTransform(0, drag.Bob * lift + clearance));
            dc.PushTransform(new RotateTransform(swing, 1141, 53));
            Matrix pose = Matrix.Identity;
            pose.RotateAt(-24 * lift, 650, 700);
            pose.Translate(68 * lift, -62 * lift);

            // The tail artwork is already posed at full lift. Bind its base to the waist.
            Point root = pose.Transform(new Point(942, 871));
            dc.PushTransform(new TranslateTransform(root.X - 1054, root.Y - 675));
            dc.PushTransform(new RotateTransform(10 * (1 - lift), 1054, 675));
            dc.DrawImage(tail, new Rect(0, 0, PetVisual.ViewportWidth, PetVisual.SceneHeight));
            dc.Pop();
            dc.Pop();

            dc.PushTransform(new MatrixTransform(pose));
            dc.DrawImage(body, new Rect(0, 0, 1254, 1254));
            DrawHand(dc, left, 414 + 30 * lift, 696 - 13 * lift, -57 * lift - swing, lift);
            DrawHand(dc, right, 814 - 18 * lift, 696 - 7 * lift, 79 * lift - swing, lift);
            dc.Pop();
            dc.Pop();
            dc.Pop();
        }

        static void DrawHand(DrawingContext dc, BitmapSource hand, double x, double y, double angle, double lift)
        {
            double scale = 1 - .06 * lift;
            double width = hand.PixelWidth * scale, height = hand.PixelHeight * scale;
            dc.PushTransform(new RotateTransform(angle, x, y));
            dc.DrawImage(hand, new Rect(x - width * .5, y - height * .51, width, height));
            dc.Pop();
        }
    }
}
