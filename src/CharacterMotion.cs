using System;

namespace BlueWhale.KeyboardPet
{
    internal sealed class CharacterMotion
    {
        const double CloseTime = .060, ClosedTime = .034, OpenTime = .100;
        const double FlutterDuration = .69;
        const double InhaleTime = 1.8, BreathPeriod = 4.5;
        const double DizzyRecovery = 1.90, DizzyDuration = DizzyRecovery + CloseTime + ClosedTime + OpenTime;
        readonly Random random;
        readonly Follow ears = new Follow(.071), hair = new Follow(.113), tail = new Follow(.148);
        double nextBlink = double.PositiveInfinity, nextFlutter = double.PositiveInfinity;
        double blinkStart = double.NegativeInfinity, flutterStart = double.NegativeInfinity;
        double flutterSide = 1, lastUpdate = double.NaN;
        double breathStart = double.NaN, breathWeight;
        double dizzyStart = double.NegativeInfinity;

        public CharacterMotion(Random random = null)
        {
            this.random = random ?? new Random();
        }

        public double Blink { get; private set; }
        public double LeftEar { get; private set; }
        public double RightEar { get; private set; }
        public double Forelock { get; private set; }
        public double LeftHair { get; private set; }
        public double RightHair { get; private set; }
        public double TailBend { get; private set; }
        public double Breath { get; private set; }
        public bool IsDizzy { get { return !double.IsNegativeInfinity(dizzyStart); } }
        public double DizzyFace { get; private set; }
        public double DizzyPhase { get; private set; }
        public double DizzyTilt { get; private set; }
        public double NextIdleAt { get { return Math.Min(nextBlink, nextFlutter); } }

        public bool IsGesturing {
            get {
                return IsDizzy || !double.IsNegativeInfinity(blinkStart) || !double.IsNegativeInfinity(flutterStart) ||
                    ears.IsFollowing || hair.IsFollowing || tail.IsFollowing;
            }
        }

        public void StartIdle(double now)
        {
            Clear();
            EnableBreathing(now);
            nextBlink = now + Between(4, 7);
            nextFlutter = now + Between(7.8, 11.8);
        }

        public void Clear()
        {
            nextBlink = nextFlutter = double.PositiveInfinity;
            blinkStart = flutterStart = double.NegativeInfinity;
            dizzyStart = double.NegativeInfinity;
            DizzyFace = DizzyPhase = DizzyTilt = 0;
            lastUpdate = double.NaN;
            breathStart = double.NaN;
            Breath = breathWeight = 0;
            ears.Clear(); hair.Clear(); tail.Clear();
            Blink = LeftEar = RightEar = Forelock = LeftHair = RightHair = TailBend = 0;
        }

        public void StartBlink(double now) { blinkStart = now; }

        public void StartDizzy(double now)
        {
            if (IsDizzy) return;
            dizzyStart = now;
            blinkStart = double.NegativeInfinity;
            // Give the expression time to recover before an automatic idle gesture.
            nextBlink = Math.Max(nextBlink, now + DizzyDuration + .7);
            nextFlutter = Math.Max(nextFlutter, now + DizzyDuration + .4);
        }

        public void EnableBreathing(double now)
        {
            breathStart = now;
            Breath = breathWeight = 0;
        }

        public void StartFlutter(double now, bool right)
        {
            flutterStart = now;
            flutterSide = right ? 1 : -1;
        }

        public void Update(double now, BodyMotion body, bool typing)
        {
            if (now >= nextBlink) {
                if (double.IsNegativeInfinity(blinkStart)) StartBlink(now);
                nextBlink = now + Between(4, 7);
                nextFlutter = Math.Max(nextFlutter, now + .60);
            }
            if (now >= nextFlutter) {
                nextFlutter = now + (typing ? Between(1.6, 3.0) : Between(8.3, 13));
                if (!typing) {
                    StartFlutter(now, random.Next(2) == 0);
                    nextBlink = Math.Max(nextBlink, now + .76);
                }
            }

            double blinkAge = now - blinkStart;
            Blink = ClosureAt(blinkAge);
            if (blinkAge >= CloseTime + ClosedTime + OpenTime) blinkStart = double.NegativeInfinity;
            if (IsDizzy) UpdateDizzy(now - dizzyStart);
            double flutterAge = now - flutterStart;
            if (flutterAge >= FlutterDuration) flutterStart = double.NegativeInfinity;

            double elapsed = double.IsNaN(lastUpdate) ? 0 : Math.Max(0, now - lastUpdate);
            UpdateBreathing(now, elapsed, typing);
            body.SetBreath(Breath);
            lastUpdate = now;
            ears.Update(body, elapsed);
            hair.Update(body, elapsed);
            tail.Update(body, elapsed);

            double earFlutter = Wave(flutterAge, .38) * flutterSide;
            double hairFlutter = Wave(flutterAge - .045, .47) * flutterSide;
            double tailFlutter = Wave(flutterAge - .095, FlutterDuration - .095) * flutterSide;
            LeftEar = 5.2 * ears.Sway - 2.9 * ears.Forward + earFlutter * (flutterSide < 0 ? 3.9 : 1.8);
            RightEar = 5.2 * ears.Sway + 2.9 * ears.Forward + earFlutter * (flutterSide > 0 ? 3.9 : 1.8);
            Forelock = 4.7 * hair.Sway + 2.7 * hair.Forward + 1.6 * hairFlutter;
            LeftHair = 14 * hair.Sway - 8 * hair.Forward + 5.5 * hairFlutter;
            RightHair = 14 * hair.Sway + 8 * hair.Forward + 5.5 * hairFlutter;
            TailBend = Math.Max(-17, Math.Min(17, 32 * tail.Sway - 12 * tail.Forward + 15 * tailFlutter));
        }

        void UpdateDizzy(double age)
        {
            if (age >= DizzyDuration) {
                dizzyStart = double.NegativeInfinity;
                DizzyFace = DizzyPhase = DizzyTilt = Blink = 0;
                return;
            }
            Blink = ClosureAt(age < DizzyRecovery ? age : age - DizzyRecovery);
            double appear = Ease(Math.Max(0, Math.Min(1, (age - .075) / .105)));
            double recover = Ease(Math.Max(0, Math.Min(1, (age - DizzyRecovery) / CloseTime)));
            DizzyFace = appear * (1 - recover);
            DizzyPhase = 3.25 * age;
            double swayEnvelope = Ease(Math.Min(1, Math.Max(0, age / .22))) *
                Ease(Math.Min(1, (DizzyDuration - age) / .55));
            DizzyTilt = 2.85 * swayEnvelope * Math.Sin(2 * Math.PI * age / .96) * (1 - .35 * age / DizzyDuration);
        }

        void UpdateBreathing(double now, double elapsed, bool typing)
        {
            if (double.IsNaN(breathStart)) return;

            double age = Math.Max(0, now - breathStart);
            double step = double.IsNaN(lastUpdate) ? age : Math.Min(elapsed, age);
            double target = typing ? 0 : 1;
            double easeTime = typing ? .085 : .30;
            breathWeight = target + (breathWeight - target) * Math.Exp(-step / easeTime);
            if (Math.Abs(breathWeight - target) < .002) breathWeight = target;

            double cycle = age % BreathPeriod;
            double progress = cycle <= InhaleTime ? cycle / InhaleTime : (BreathPeriod - cycle) / (BreathPeriod - InhaleTime);
            Breath = Ease(progress) * breathWeight;
        }

        static double ClosureAt(double age)
        {
            if (age < 0 || age >= CloseTime + ClosedTime + OpenTime) return 0;
            if (age < CloseTime) return Ease(age / CloseTime);
            if (age < CloseTime + ClosedTime) return 1;
            return Ease(1 - (age - CloseTime - ClosedTime) / OpenTime);
        }

        static double Ease(double t) { return t * t * (3 - 2 * t); }

        static double Wave(double age, double duration)
        {
            if (age <= 0 || age >= duration) return 0;
            double t = age / duration;
            return Math.Sin(2 * Math.PI * t) * Math.Sin(Math.PI * t) * (1.7 - 1.4 * t);
        }

        double Between(double min, double max) { return min + random.NextDouble() * (max - min); }

        sealed class Follow
        {
            readonly double delay;
            double sway, forward;
            public double Sway { get; private set; }
            public double Forward { get; private set; }
            public bool IsFollowing { get { return Sway != 0 || Forward != 0; } }

            public Follow(double delay) { this.delay = delay; }

            public void Update(BodyMotion body, double elapsed)
            {
                double rate = Math.Exp(-elapsed / delay);
                Sway = Snap((sway - body.Sway) * rate);
                Forward = Snap((forward - body.Forward) * rate);
                sway = body.Sway + Sway;
                forward = body.Forward + Forward;
            }

            public void Clear() { Sway = Forward = sway = forward = 0; }

            static double Snap(double value) { return Math.Abs(value) < .002 ? 0 : value; }
        }
    }
}
