using System;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace BlueWhale.KeyboardPet
{
    internal sealed class BodyPainter
    {
        readonly BlinkPainter blink;
        readonly BitmapSource original;
        DizzyFacePainter dizzyFace;
        HeadTiltPainter head;
        readonly EarPainter ears;
        readonly HairTailPainter hairAndTail;

        public BodyPainter(BitmapSource body)
        {
            original = body;
            blink = new BlinkPainter(body);
            ears = new EarPainter(body);
            hairAndTail = new HairTailPainter(body);
        }

        public void Draw(DrawingContext dc, BodyMotion pose, CharacterMotion motion)
        {
            dc.PushTransform(new MatrixTransform(pose.Transform));
            bool movingEars = Math.Abs(motion.LeftEar) > .04 || Math.Abs(motion.RightEar) > .04;
            bool tilting = Math.Abs(motion.DizzyTilt) > .03;
            if (tilting) {
                if (head == null) head = new HeadTiltPainter(original);
                var body = hairAndTail.PosedImage(motion.Forelock, motion.LeftHair, motion.RightHair, motion.TailBend);
                head.Draw(dc, body, ears, motion.LeftEar, motion.RightEar, motion.DizzyTilt);
                dc.PushTransform(new RotateTransform(motion.DizzyTilt, HeadTiltPainter.NeckX, HeadTiltPainter.NeckY));
            } else {
                if (movingEars) dc.PushClip(ears.BackgroundClip);
                hairAndTail.Draw(dc, motion.Forelock, motion.LeftHair, motion.RightHair, motion.TailBend);
                if (movingEars) {
                    dc.Pop();
                    ears.Draw(dc, motion.LeftEar, motion.RightEar);
                }
            }
            blink.Draw(dc, motion.Blink);
            if (motion.DizzyFace > 0) {
                if (dizzyFace == null) dizzyFace = new DizzyFacePainter(original);
                dizzyFace.Draw(dc, motion.DizzyFace, motion.DizzyPhase);
            }
            if (tilting) dc.Pop();
            dc.Pop();
        }
    }
}
