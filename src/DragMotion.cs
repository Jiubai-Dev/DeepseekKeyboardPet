using System;

namespace BlueWhale.KeyboardPet
{
    internal sealed class DragMotion
    {
        bool held;
        double lastTime, liftSpeed, swingSpeed, bobSpeed;
        public bool IsActive { get; private set; }
        public double Lift { get; private set; }
        public double Swing { get; private set; }
        public double Bob { get; private set; }

        public void Begin(double now)
        {
            Update(now);
            lastTime = now;
            held = IsActive = true;
        }

        public void Move(double deltaX, double deltaY, double now)
        {
            if (!held) return;
            Update(now);
            swingSpeed = Limit(swingSpeed + deltaX * .25, 62);
            bobSpeed = Limit(bobSpeed - deltaY * .65, 240);
        }

        public void End(double now)
        {
            if (!held) return;
            Update(now);
            held = false;
        }

        static double Limit(double value, double bound)
        {
            return Math.Max(-bound, Math.Min(bound, value));
        }

        public void Update(double now)
        {
            if (!IsActive || now <= lastTime) return;
            double remaining = Math.Min(now - lastTime, 1);
            lastTime = now;
            // Substeps keep the spring stable across mouse and display refresh rates.
            while (remaining > 0) {
                double dt = Math.Min(remaining, 1.0 / 120);
                remaining -= dt;
                liftSpeed += ((held ? 1 - Lift : -Lift) * 410 - 29 * liftSpeed) * dt;
                Lift = Math.Max(0, Math.Min(1.035, Lift + liftSpeed * dt));
                swingSpeed -= (150 * Swing + 12 * swingSpeed) * dt;
                Swing = Limit(Swing + swingSpeed * dt, 3);
                bobSpeed -= (225 * Bob + 16 * bobSpeed) * dt;
                Bob = Limit(Bob + bobSpeed * dt, 11);
            }
            if (!held && Lift < .003 && liftSpeed <= 0) Clear();
        }

        public void Clear()
        {
            IsActive = held = false;
            Lift = Swing = Bob = liftSpeed = swingSpeed = bobSpeed = 0;
        }
    }
}
