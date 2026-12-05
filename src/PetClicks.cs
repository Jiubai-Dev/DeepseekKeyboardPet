using System;
using System.Windows;

namespace BlueWhale.KeyboardPet
{
    internal sealed class PetClicks
    {
        const double TapSeconds = .5;
        Point downAt;
        double pressedAt, lastTap = double.NegativeInfinity;
        int count;
        bool startedOnCharacter;

        public bool IsDown { get; private set; }

        public void Begin(Point position, bool onCharacter, double now)
        {
            if (IsDown || !onCharacter) Cancel();
            downAt = position;
            pressedAt = now;
            startedOnCharacter = onCharacter;
            IsDown = true;
        }

        bool PastDragThreshold(Point position)
        {
            return Math.Abs(position.X - downAt.X) >= SystemParameters.MinimumHorizontalDragDistance ||
                Math.Abs(position.Y - downAt.Y) >= SystemParameters.MinimumVerticalDragDistance;
        }

        public bool Move(Point position)
        {
            if (!IsDown || !PastDragThreshold(position)) return false;
            Cancel();
            return true;
        }

        public bool Release(Point position, bool onCharacter, double now)
        {
            if (!IsDown) return false;
            IsDown = false;
            if (!startedOnCharacter || !onCharacter || PastDragThreshold(position) || now - pressedAt > TapSeconds) {
                Cancel();
                return false;
            }
            count = now - lastTap <= TapSeconds ? count + 1 : 1;
            lastTap = now;
            if (count < 4) return false;
            Cancel();
            return true;
        }

        public void Cancel()
        {
            IsDown = false;
            count = 0;
            lastTap = double.NegativeInfinity;
        }
    }
}
