using System;
using System.Windows;
using System.Windows.Media;

namespace BlueWhale.KeyboardPet
{
    public sealed class BodyMotion
    {
        double lastUpdate = double.NaN;
        double breath;
        Matrix leanTransform;

        public double Sway { get; private set; }
        public double Forward { get; private set; }
        internal double LeftReach { get; private set; }
        internal double RightReach { get; private set; }
        public Matrix Transform {
            get {
                if (breath == 0) return leanTransform;
                Matrix pose = Matrix.Identity;
                // Anchor the small lift below the shoulders and let the upper body rise more.
                pose.ScaleAt(1 + .002 * breath, 1 + .009 * breath, 625, 1040);
                pose.Append(leanTransform);
                return pose;
            }
        }

        public BodyMotion()
        {
            Clear();
        }

        internal bool IsMoving
        {
            get { return Sway != 0 || Forward != 0 || LeftReach != 0 || RightReach != 0; }
        }

        internal void SetBreath(double amount) { breath = amount; }

        public Point DisplayedTip(HandMotion hand, bool isLeft)
        {
            Point rest = ArmPainter.RestTip(isLeft);
            Point leanRest = Transform.Transform(rest);
            // A relaxed hand rides with the torso, with the wrist folding back
            // above the keyboard when a forward lean brings it near the keys.
            leanRest.Y = Math.Min(leanRest.Y, 766);
            return hand.Tip + (leanRest - rest) * hand.RestWeight;
        }

        internal Point Shoulder(bool isLeft, Point shoulder, Point wrist)
        {
            double reach = isLeft ? LeftReach : RightReach;
            double outward = isLeft ? -1 : 1;
            Vector direction = wrist - shoulder;
            if (direction.LengthSquared > 1) direction.Normalize();
            // Let the sleeve emerge farther along the shoulder on reaches to
            // the outside, while keeping the painted shoulder underneath it.
            return shoulder + new Vector(outward * 31 * reach, 6 * reach) + direction * (28 * Math.Max(reach, .65 * Forward));
        }

        internal void Update(HandMotion left, HandMotion right, double now)
        {
            double dt = double.IsNaN(lastUpdate) ? 0 : Math.Max(0, now - lastUpdate);
            lastUpdate = now;
            double leftTarget = OutwardDemand(left, true);
            double rightTarget = OutwardDemand(right, false);
            double depth = Math.Max(ForwardDemand(left), ForwardDemand(right));
            double farthest = Math.Max(leftTarget, rightTarget);
            double both = Math.Min(leftTarget, rightTarget);

            LeftReach = Follow(LeftReach, leftTarget, dt, .030, .083);
            RightReach = Follow(RightReach, rightTarget, dt, .030, .083);
            double swayTarget = rightTarget - leftTarget;
            Sway = Follow(Sway, swayTarget, dt, .035, .090);
            // Opposite reaches cancel side lean but still bring the shoulders forward.
            double forwardTarget = .60 * depth + .18 * farthest + .19 * both;
            Forward = Follow(Forward, forwardTarget, dt, .032, .100);

            Matrix pose = Matrix.Identity;
            pose.RotateAt(3.4 * Sway, 625, 741);
            pose.Translate(91 * Sway, 59 * Forward);
            leanTransform = pose;
        }

        internal void Clear()
        {
            Sway = Forward = LeftReach = RightReach = 0;
            lastUpdate = double.NaN;
            breath = 0;
            leanTransform = Matrix.Identity;
        }

        static double OutwardDemand(HandMotion hand, bool isLeft)
        {
            if (!hand.Reaching) return 0;
            double rest = ArmPainter.RestTip(isLeft).X;
            double distance = (hand.Destination.X - rest) * (isLeft ? -1 : 1);
            return Smooth((distance - 48) / 340);
        }

        static double ForwardDemand(HandMotion hand)
        {
            if (!hand.Reaching) return 0;
            // Space and the back row need a nod, while the bottom row needs a lean.
            return .11 + .89 * Smooth((hand.Destination.Y - 797) / 182);
        }

        static double Follow(double value, double target, double dt, double rise, double settle)
        {
            double duration = Math.Abs(target) > Math.Abs(value) ? rise : settle;
            double next = target + (value - target) * Math.Exp(-dt / duration);
            return Math.Abs(next - target) < .002 ? target : next;
        }

        static double Smooth(double t)
        {
            t = Math.Max(0, Math.Min(1, t));
            return t * t * (3 - 2 * t);
        }
    }
}
