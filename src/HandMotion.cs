using System;
using System.Collections.Generic;
using System.Windows;

namespace BlueWhale.KeyboardPet
{
    internal sealed class HandStrike
    {
        internal int Code;
        internal HandSide Side;
        internal string Label;
        internal bool LabelShown;
    }

    public sealed class HandMotion
    {
        const double MinimumContact = .035;
        const int PendingLimit = 2;
        internal const double ImpactLife = .18;
        readonly HandSide side;
        readonly Point rest;
        readonly Queue<HandStrike> pending = new Queue<HandStrike>(PendingLimit);
        HandStrike strike;
        Point from, destination;
        double start, arrival, releaseAt, fromPressure, lift;
        int pressedCode;
        bool moving, landed;

        internal HandMotion(HandSide side)
        {
            this.side = side;
            rest = ArmPainter.RestTip(side == HandSide.Left);
            Tip = rest;
            RestWeight = 1;
            ImpactAt = -100;
        }

        public Point Tip { get; private set; }
        public double Pressure { get; private set; }
        public int TargetCode { get { return strike == null ? 0 : strike.Code; } }
        internal Point LastContact { get; private set; }
        internal double ImpactAt { get; private set; }
        internal bool Active { get { return moving || landed || pending.Count != 0; } }
        internal bool Reaching { get { return strike != null; } }
        internal Point Destination { get { return destination; } }
        internal double RestWeight { get; private set; }
        double fromRestWeight;

        internal void Request(HandStrike next, double now)
        {
            // Give each stroke time to land. Keep a small queue so bursts never
            // accumulate a long sequence of delayed movements.
            if ((moving && strike != null) || (landed && now < releaseAt) || pending.Count != 0) {
                if (pending.Count == PendingLimit) pending.Dequeue();
                pending.Enqueue(next);
                return;
            }
            Begin(next, now);
        }

        void Begin(HandStrike next, double now)
        {
            strike = next;
            landed = false;
            moving = true;
            start = now;
            from = Tip;
            fromPressure = Pressure;
            fromRestWeight = RestWeight;
            destination = next == null ? rest : PetState.ContactPoint(next.Code, side);
            double distance = (destination - from).Length;
            double duration = next == null ? .115 : .057 + Math.Min(.057, distance * .00016);
            if (next != null && next.Code == KeyboardLayout.Space) duration = .095;
            arrival = now + duration;
            lift = Math.Min(39, 14 + distance * .073);
        }

        internal void Update(double now, HandStrike held, Action<HandStrike, double> onImpact)
        {
            if (moving) {
                double t = Math.Max(0, Math.Min(1, (now - start) / (arrival - start)));
                double eased = t * t * (3 - 2 * t);
                Tip = from + (destination - from) * eased;
                double restTarget = strike == null ? 1 : 0;
                RestWeight = fromRestWeight + (restTarget - fromRestWeight) * eased;
                // A short arch lifts the fingertip over adjacent keycaps.
                double arch = Math.Sin(Math.PI * t);
                Tip = new Point(Tip.X, Tip.Y - lift * arch);
                Pressure = fromPressure * Math.Max(0, 1 - t * 5);
                if (t < 1) return;

                Tip = destination;
                moving = false;
                if (strike == null) return;
                landed = true;
                LastContact = destination;
                ImpactAt = arrival;
                pressedCode = strike.Code;
                releaseAt = Math.Max(arrival + MinimumContact, now + .014);
                onImpact(strike, arrival);
            }

            if (!landed) {
                if (held != null) Begin(held, now);
                return;
            }

            Pressure = Math.Min(1, Math.Max(0, (now - arrival) / .017));
            if (now < releaseAt) return;
            if (pending.Count != 0) {
                Begin(pending.Dequeue(), now);
            } else if (held == null) {
                Begin(null, now);
            } else if (held.Code != strike.Code) {
                Begin(held, now);
            }
        }

        internal double Depression(int code)
        {
            // Retain the last cap through the first few milliseconds of lifting.
            return code != 0 && code == pressedCode ? Pressure : 0;
        }

        internal void Clear()
        {
            strike = null;
            pending.Clear();
            moving = landed = false;
            Tip = rest;
            Pressure = 0;
            RestWeight = 1;
            pressedCode = 0;
            ImpactAt = -100;
        }
    }
}
