using System;
using System.IO;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using BlueWhale.KeyboardPet;

public static class ModelTests
{
    static int count;
    static readonly List<string> passed = new List<string>();
    static void Check(bool value, string name) { if (!value) throw new Exception("FAIL: " + name); count++; passed.Add(name); }
    static void Advance(PetState state, double from, double to)
    {
        for (double t = from; t < to; t += .01) state.Update(t);
        state.Update(to);
    }

    static bool Touching(HandMotion hand, HandSide side, int code)
    {
        return hand.TargetCode == code && hand.Pressure > .8 &&
            (hand.Tip - PetState.ContactPoint(code, side)).Length < .5;
    }

    static void CheckNumpad()
    {
        var state = new PetState();
        int[] digits = { 0x52, 0x4F, 0x50, 0x51, 0x4B, 0x4C, 0x4D, 0x47, 0x48, 0x49 };
        int[] navigation = { 0x2D, 0x23, 0x28, 0x22, 0x25, 0x0C, 0x27, 0x24, 0x26, 0x21 };
        bool digitsIgnored = true;
        for (int i = 0; i < digits.Length; i++) {
            digitsIgnored &= !state.Input(1, digits[i], false, 0x60 + i, true, 1);
            digitsIgnored &= !state.Input(1, digits[i], false, navigation[i], true, 1);
        }
        Check(digitsIgnored && !state.IsActive, "all ten keypad digits are ignored with Num Lock on and off");

        Check(!state.Input(1, 0x1C, true, 0x0D, true, 2) && !state.Input(1, 0x35, true, 0x6F, true, 2) &&
              !state.Input(1, 0x37, false, 0x6A, true, 2) && !state.Input(1, 0x4A, false, 0x6D, true, 2) &&
              !state.Input(1, 0x4E, false, 0x6B, true, 2) && !state.Input(1, 0x53, false, 0x6E, true, 2) &&
              !state.Input(1, 0x53, false, 0x2E, true, 2) && !state.Input(1, 0x45, false, 0x90, true, 2) &&
              !state.Input(1, 0x45, true, 0x90, true, 2) && !state.IsActive,
              "keypad Enter/operators/decimal and Num Lock produce no pose, text, or highlight");

        Check(state.Input(1, 0x02, false, 0x31, true, 3) && state.KeyLight(0x02, 3) == 1 &&
              state.Input(1, 0x1C, false, 0x0D, true, 3) && state.KeyLight(0x1C, 3) == 1 &&
              state.Input(1, 0x35, false, 0xBF, true, 3) && state.KeyLight(0x35, 3) == 1 &&
              state.Input(1, 0x4B, true, 0x25, true, 3) && state.KeyLight(0xE04B, 3) == 1 &&
              state.Input(1, 0x53, true, 0x2E, true, 3) && state.KeyLight(0xE053, 3) == 1,
              "top-row 1 and main Enter, slash, arrow and Delete still light their own caps");
        Check(state.Held.Count == 5 && !state.Input(1, 0x4B, false, 0x25, false, 3.1) && state.KeyLight(0xE04B, 4) == 1,
              "releasing a Num Lock-off key does not release the corresponding dedicated arrow");
    }

    static void CheckLayout()
    {
        KeyCap space = KeyboardLayout.Find(0x39);
        KeyCap f1 = KeyboardLayout.Find(0x3B);
        KeyCap f12 = KeyboardLayout.Find(0x58);
        KeyCap escape = KeyboardLayout.Find(0x01);
        Check(space.Row == 0 && f1.Row == 5 && f12.Row == 5 && escape.Row == 5,
            "spacebar is nearest the character and the function row is nearest the front edge");
        Check(f12.Column < f1.Column && f1.Column < escape.Column && escape.Column + escape.Width == KeyboardLayout.Width,
            "the whole board turns, with F12 to the left of F1 and Escape at the right edge");
        KeyCap f = KeyboardLayout.Find(0x21);
        KeyCap j = KeyboardLayout.Find(0x24);
        Check(f.Legend == "F" && j.Legend == "J" && j.Column < f.Column && f.Row == j.Row &&
              KeyboardLayout.Find(0x10).Column > KeyboardLayout.Find(0x19).Column,
            "F is to the right of J, Q is to the right of P, and legends retain their key identities");
    }

    static void CheckShortTap()
    {
        const int f = 0x21, j = 0x24;
        var state = new PetState();
        state.Update(1);
        Point rest = state.RightHand.Tip;
        Check(state.Input(1, f, false, 0x46, true, 1), "first press produces action");
        Check(!state.Input(1, f, false, 0x46, true, 1.004), "typematic repeat is ignored");
        state.Input(1, f, false, 0x46, false, 1.008);
        state.Update(1.012);
        Check(state.Pops.Count == 0 && state.KeyDepression(f) == 0,
            "the cap and floating label wait for fingertip contact");

        bool hit = false;
        for (double t = 1.016; t < 1.15; t += .004) {
            state.Update(t);
            if (Touching(state.RightHand, HandSide.Right, f) && state.KeyDepression(f) > 0) {
                hit = state.Pops.Count == 1 && state.Pops[0].Label == "F" && state.Pops[0].Side == HandSide.Right && state.Pops[0].CapCode == f &&
                    state.KeyLight(f, t) > 0 && state.KeyLight(j, t) == 0 && state.KeyDepression(j) == 0;
                break;
            }
        }
        Check(hit && state.LeftHand.TargetCode == 0, "an early F release still lands on F once and triggers only the matching cap and label");
        Advance(state, 1.15, 1.36);
        Check(state.RightHand.TargetCode == 0 && (state.RightHand.Tip - rest).Length < .5 && state.Pops.Count == 1 &&
            state.KeyDepression(f) == 0, "the hand and cap return to rest while the floating letter remains visible");
        Advance(state, 1.37, 2.2);
        Check(!state.IsActive && state.KeyLight(f, 2.2) == 0, "all effects expire after release");
    }

    static void CheckIndividualReach()
    {
        const int a = 0x1E, f = 0x21, q = 0x10, j = 0x24;
        var state = new PetState();
        state.Input(1, a, false, 0x41, true, 3);
        Advance(state, 3.01, 3.18);
        Check(Touching(state.RightHand, HandSide.Right, a) && state.LeftHand.TargetCode == 0,
            "A moves the screen-right fingertip onto A");

        Point start = state.RightHand.Tip;
        Point end = PetState.ContactPoint(f, HandSide.Right);
        Point next = PetState.ContactPoint(q, HandSide.Right);
        Check(start.X > end.X && Math.Abs(start.Y - end.Y) < .5 && next.X > end.X && next.Y > end.Y,
            "A and F share a row, and Q is on the next row toward the desk edge");
        state.Input(1, f, false, 0x46, true, 3.19);
        state.Input(1, j, false, 0x4A, true, 3.19);
        state.Update(3.19);
        Check((start - state.RightHand.Tip).Length < .5, "a new target starts from the current fingertip without a jump");
        bool lifted = false;
        for (double t = 3.195; t < 3.34; t += .005) {
            state.Update(t);
            Point tip = state.RightHand.Tip;
            lifted |= tip.X > Math.Min(start.X, end.X) && tip.X < Math.Max(start.X, end.X) && tip.Y < Math.Min(start.Y, end.Y) - 1;
        }
        Check(lifted && Touching(state.RightHand, HandSide.Right, f), "the fingertip lifts over the row as it travels from A to F");
        Check(Touching(state.LeftHand, HandSide.Left, j) && state.KeyLight(a, 3.34) == 1 &&
            state.KeyLight(f, 3.34) == 1 && state.KeyLight(j, 3.34) == 1,
            "the opposite hand reaches J independently while each held cap stays illuminated");

        state.Input(1, q, false, 0x51, true, 3.35);
        Advance(state, 3.36, 3.51);
        Check(Touching(state.RightHand, HandSide.Right, q) && Touching(state.LeftHand, HandSide.Left, j),
            "the fingertip changes rows from F to Q without disturbing J");
        state.Input(1, q, false, 0x51, false, 3.52);
        Advance(state, 3.53, 3.70);
        Check(Touching(state.RightHand, HandSide.Right, f), "releasing Q restores the most recent still-held key F");
        state.Input(1, f, false, 0x46, false, 3.71);
        Advance(state, 3.72, 3.89);
        Check(Touching(state.RightHand, HandSide.Right, a) && Touching(state.LeftHand, HandSide.Left, j) && state.Held.Count == 2,
            "the hands can stay on A and J together after the same-side chord changes");

        state.Clear();
        Check(state.Held.Count == 0 && state.Pops.Count == 0 && !state.IsActive &&
            state.LeftHand.TargetCode == 0 && state.RightHand.TargetCode == 0,
            "pause or device reset clears held keys, motion and effects");
    }

    static void CheckEdgeReach()
    {
        var state = new PetState();
        state.Input(1, 0x01, false, 0x1B, true, 4);
        state.Input(1, 0x53, true, 0x2E, true, 4);
        Advance(state, 4.01, 4.18);
        Check(Touching(state.RightHand, HandSide.Right, 0x01) && Touching(state.LeftHand, HandSide.Left, 0xE053),
            "the two far-edge keys Escape and dedicated Delete both have reachable contact points");
        state.Input(1, 0x01, false, 0x1B, false, 4.19);
        state.Input(1, 0x53, true, 0x2E, false, 4.19);
        state.Input(1, 0x1D, false, 0x11, true, 4.19);
        state.Input(1, 0x4D, true, 0x27, true, 4.19);
        Advance(state, 4.20, 4.37);
        Check(Touching(state.RightHand, HandSide.Right, 0x1D) && Touching(state.LeftHand, HandSide.Left, 0xE04D),
            "the fingertips can return to the edge of the near row on Ctrl and the dedicated right arrow");
    }

    static void CheckBodyLean()
    {
        const int escape = 0x01, delete = 0xE053;
        var state = new PetState { ShowLetters = false };
        Point leftRest = state.LeftHand.Tip, rightRest = state.RightHand.Tip;
        Point escapeContact = PetState.ContactPoint(escape, HandSide.Right);
        Point deleteContact = PetState.ContactPoint(delete, HandSide.Left);

        state.Input(1, escape, false, 0x1B, true, 9);
        Advance(state, 9.01, 9.05);
        double approachingSway = state.Body.Sway;
        Check(approachingSway > .2 && state.RightHand.Tip != escapeContact,
            "the body leads the fingertip toward Escape before contact");
        Advance(state, 9.06, 9.18);
        double singleForward = state.Body.Forward;
        Check(state.Body.Sway > approachingSway && state.Body.Sway > .6 && singleForward > .4 &&
            Touching(state.RightHand, HandSide.Right, escape) && state.Body.DisplayedTip(state.RightHand, false) == escapeContact &&
            state.Body.DisplayedTip(state.LeftHand, true).X > leftRest.X + 20,
            "Escape leans right and carries the idle hand while the pressing fingertip stays on the cap");

        state.Input(1, escape, false, 0x1B, false, 9.19);
        Advance(state, 9.19, 9.48);
        Check(state.RightHand.Tip == rightRest && state.KeyLight(escape, 9.48) == 0 && state.Pops.Count == 0 &&
            state.Body.Sway > 0 && state.Body.Sway < approachingSway && state.IsActive,
            "the body keeps the animation running as it eases back after the hand and key light settle");
        Advance(state, 9.49, 10.8);
        Check(!state.IsActive && state.Body.Transform.IsIdentity &&
            state.Body.DisplayedTip(state.LeftHand, true) == leftRest && state.Body.DisplayedTip(state.RightHand, false) == rightRest,
            "the body and hands settle at rest with floating letters disabled");

        state.Input(1, 0x53, true, 0x2E, true, 11);
        Advance(state, 11.01, 11.18);
        Check(state.Body.Sway < -.6 && state.Body.Forward > .4 &&
            Touching(state.LeftHand, HandSide.Left, delete) && state.Body.DisplayedTip(state.LeftHand, true) == deleteContact &&
            state.Body.DisplayedTip(state.RightHand, false).X < rightRest.X - 20,
            "Delete leans left and carries the idle hand while the pressing fingertip stays on the cap");

        state.Clear();
        state.Input(1, escape, false, 0x1B, true, 12);
        state.Input(1, 0x53, true, 0x2E, true, 12);
        Advance(state, 12.01, 12.18);
        Check(Math.Abs(state.Body.Sway) < .1 && state.Body.Forward > singleForward &&
            state.Body.DisplayedTip(state.LeftHand, true) == deleteContact && state.Body.DisplayedTip(state.RightHand, false) == escapeContact,
            "opposite edge keys keep the body centered and leaning forward with both fingertips on their caps");
    }

    static void CheckSpace()
    {
        const int space = 0x39, f = 0x21;
        var state = new PetState();
        state.Input(1, space, false, 0x20, true, 5);
        Advance(state, 5.01, 5.18);
        Check(Touching(state.LeftHand, HandSide.Left, space) && Touching(state.RightHand, HandSide.Right, space) &&
            state.LeftHand.Tip.X < state.RightHand.Tip.X && state.KeyLight(space, 5.18) == 1 && state.KeyDepression(space) > 0 &&
            state.Pops.Count == 1 && state.Pops[0].CapCode == space,
            "space lands at two distinct positions on one illuminated cap and emits one label");
        state.Input(1, f, false, 0x46, true, 5.19);
        Advance(state, 5.20, 5.36);
        Check(Touching(state.RightHand, HandSide.Right, f) && Touching(state.LeftHand, HandSide.Left, space),
            "the right hand can move to F independently while the left hand holds space");
        state.Input(1, space, false, 0x20, false, 5.37);
        Advance(state, 5.38, 5.7);
        Check(state.LeftHand.TargetCode == 0 && Touching(state.RightHand, HandSide.Right, f) && state.KeyLight(f, 5.7) == 1,
            "releasing space leaves the right hand on F");
    }

    static void CheckCharacterMotion()
    {
        var state = new PetState();
        var motion = new CharacterMotion(new Random(12));
        motion.StartIdle(20);
        double blink = motion.NextIdleAt;
        motion.Update(blink - .1, state.Body, false);
        Check(blink >= 24 && blink <= 27 && !motion.IsGesturing && motion.Blink == 0,
            "idle mode waits for its own blink deadline without starting a fast gesture");
        motion.Update(blink, state.Body, false);
        motion.Update(blink + .03, state.Body, false);
        double closing = motion.Blink;
        motion.Update(blink + .08, state.Body, false);
        double closed = motion.Blink;
        motion.Update(blink + .14, state.Body, true);
        double opening = motion.Blink;
        motion.Update(blink + .22, state.Body, false);
        Check(closing > 0 && closing < 1 && closed == 1 && opening > 0 && opening < 1 &&
            !motion.IsGesturing && motion.Blink == 0 && motion.NextIdleAt > blink + .22,
            "a blink closes, holds, and reopens across typing or idle time");

        motion.Clear();
        motion.StartFlutter(30, true);
        motion.Update(30.08, state.Body, false);
        bool earsLead = motion.RightEar > motion.LeftEar && motion.RightEar > 0 && motion.TailBend == 0;
        motion.Update(30.44, state.Body, false);
        bool tailFollows = motion.LeftEar == 0 && motion.RightEar == 0 && Math.Abs(motion.TailBend) > 1;
        motion.Update(30.70, state.Body, false);
        Check(earsLead && tailFollows && !motion.IsGesturing && motion.TailBend == 0 && motion.Forelock == 0,
            "idle ears move first while the tail bends and returns a little later");

        motion.Clear();
        motion.Update(40, state.Body, true);
        state.Input(1, 0x01, false, 0x1B, true, 40);
        for (int i = 1; i <= 12; i++) {
            double now = 40 + i * .01;
            state.Update(now);
            motion.Update(now, state.Body, true);
        }
        bool secondaryMotion = motion.RightEar < 0 && motion.Forelock < 0 && Math.Abs(motion.TailBend) > 1;
        for (int i = 13; i <= 145; i++) {
            double now = 40 + i * .01;
            state.Update(now);
            motion.Update(now, state.Body, true);
        }
        Check(secondaryMotion && state.Body.Sway > .6 && !motion.IsGesturing && motion.TailBend == 0 &&
            motion.Blink == 0 && Touching(state.RightHand, HandSide.Right, 0x01),
            "ear, hair and tail follow a far reach and settle while its fingertip holds Escape");
    }

    static void CheckDrag()
    {
        var drag = new DragMotion();
        drag.Begin(1);
        drag.Update(1.06);
        Check(drag.IsActive && drag.Lift > 0 && drag.Lift < 1, "drag lifts gradually");
        drag.Move(800, -600, 1.07);
        drag.Update(1.11);
        Check(drag.Swing > 0 && drag.Bob > 0, "body trails an upward and rightward pull");
        for (int i = 0; i < 30; ++i) drag.Move(-1000, 1000, 1.12 + i * .01);
        Check(drag.Swing < 0 && drag.Swing >= -3 && drag.Bob >= -11 && drag.Lift <= 1.035,
            "reversing a fast drag keeps the swing bounded");
        drag.Update(3);
        Check(Math.Abs(drag.Lift - 1) < .001 && Math.Abs(drag.Swing) < .02,
            "holding still settles into the raised pose");
        drag.End(3);
        drag.Update(3.06);
        double falling = drag.Lift;
        drag.Begin(3.06);
        Check(falling > 0 && falling < 1 && drag.Lift == falling, "grabbing during release preserves lift");
        drag.End(3.1);
        drag.Update(4);
        Check(!drag.IsActive && drag.Lift == 0 && drag.Swing == 0 && drag.Bob == 0,
            "release restores regular animation after a delayed frame");
        drag.Begin(5);
        drag.End(5);
        drag.Update(5.02);
        Check(!drag.IsActive, "release before first drag frame does not stick");

        var view = new PetVisual(new PetState());
        var size = new Size(PetVisual.ViewportWidth, PetVisual.SceneHeight);
        view.Measure(size);
        view.Arrange(new Rect(size));
        view.Drag.Begin(6);
        view.Drag.Update(7);
        Check(view.IsCharacterAt(new Point(1120, 140)) && view.IsCharacterAt(new Point(534, 522)) &&
            !view.IsCharacterAt(new Point(620, 902)), "lifted fin and tilted face stay clickable above the desk");
        view.Drag.End(7);
        view.Drag.Update(8);
        Check(!view.IsCharacterAt(new Point(1120, 140)), "released fin restores the idle hit area");
    }

    static void CheckDizzy()
    {
        var view = new PetVisual(new PetState());
        var size = new Size(PetVisual.ViewportWidth / 3, PetVisual.SceneHeight / 3);
        view.Measure(size); view.Arrange(new Rect(size));
        Func<double, double, bool> hit = (x, y) => view.IsCharacterAt(new Point(x / 3, y / 3));
        Check(hit(601, 587) && hit(1145, 418) && !hit(585, 960) && !hit(480, 92) && !hit(24, 150),
            "the fourth-tap target follows visible character pixels and excludes the desk and clear gaps");
        var clicks = new PetClicks();
        Point point = new Point(85, 85);
        Func<double, bool> tap = now => {
            clicks.Begin(point, true, now);
            return clicks.Release(point, true, now + .04);
        };
        Check(!tap(0) && !tap(.13) && !tap(.28) && tap(.45) && !tap(.60),
            "only the fourth short character tap triggers the surprise");
        clicks.Cancel();
        bool incomplete = !tap(2) && !tap(2.22) && !tap(3) && !tap(3.2) && !tap(3.4);
        clicks.Begin(point, true, 3.55);
        bool dragged = clicks.Move(point + new Vector(100, 0));
        Check(incomplete && dragged && !clicks.Release(point, true, 3.64) && !tap(3.7),
            "a long gap or a drag breaks the consecutive tap sequence");

        var pet = new PetState();
        var motion = new CharacterMotion();
        motion.StartDizzy(10);
        motion.Update(10.07, pet.Body, false);
        bool started = motion.IsDizzy && motion.IsGesturing && motion.Blink > .95;
        motion.Update(10.24, pet.Body, false);
        double firstTilt = motion.DizzyTilt, firstPhase = motion.DizzyPhase;
        motion.StartDizzy(10.55);
        pet.Input(1, 0x1E, false, 0x41, true, 10.56);
        Advance(pet, 10.56, 10.72);
        motion.Update(10.72, pet.Body, true);
        Check(started && firstTilt > 2 && motion.DizzyTilt < -1 && motion.DizzyFace == 1 &&
            motion.DizzyPhase > firstPhase && Touching(pet.RightHand, HandSide.Right, 0x1E),
            "spirals turn and the head changes direction while A lands correctly");
        motion.Update(11.98, pet.Body, true);
        bool blinkingBack = motion.Blink > .95 && motion.DizzyFace == 0;
        motion.Update(12.12, pet.Body, true);
        Check(blinkingBack && !motion.IsDizzy && motion.DizzyTilt == 0 && motion.Blink == 0,
            "extra clicks cannot restart the effect and its recovery restores the original face and head angle");
    }

    static void CheckBreathing()
    {
        const int f = 0x21;
        var state = new PetState { ShowLetters = false };
        var motion = new CharacterMotion(new Random(12));
        motion.StartIdle(50);
        motion.Update(50, state.Body, false);
        Point leftRest = state.Body.DisplayedTip(state.LeftHand, true);
        Point rightRest = state.Body.DisplayedTip(state.RightHand, false);
        motion.Update(50.9, state.Body, false);
        double inhale = motion.Breath;
        motion.Update(51.8, state.Body, false);
        double peak = motion.Breath;
        double leftLift = leftRest.Y - state.Body.DisplayedTip(state.LeftHand, true).Y;
        double rightLift = rightRest.Y - state.Body.DisplayedTip(state.RightHand, false).Y;
        Check(inhale > 0 && inhale < peak && peak > .9 && peak <= 1 &&
            leftLift > .5 && leftLift < 5 && rightLift > .5 && rightLift < 5 && !state.IsActive,
            "one idle breath gradually raises both resting fingertips by a few artwork pixels");

        state.Input(1, f, false, 0x46, true, 51.8);
        state.Update(51.82);
        motion.Update(51.82, state.Body, state.IsActive);
        double easingOut = motion.Breath;
        state.Update(51.94);
        motion.Update(51.94, state.Body, state.IsActive);
        Check(easingOut > 0 && easingOut < peak && motion.Breath > 0 && motion.Breath < easingOut &&
            Touching(state.RightHand, HandSide.Right, f) &&
            state.Body.DisplayedTip(state.RightHand, false) == PetState.ContactPoint(f, HandSide.Right),
            "breathing fades during the first keystroke while the fingertip lands on its exact key");

        state.Update(52.45);
        motion.Update(52.45, state.Body, state.IsActive);
        bool stillWhileHeld = motion.Breath == 0;
        state.Input(1, f, false, 0x46, false, 52.45);
        for (int frame = 1; frame <= 95; frame++) {
            double now = 52.45 + frame * .01;
            state.Update(now);
            motion.Update(now, state.Body, state.IsActive);
        }
        double resumed = motion.Breath;
        motion.Update(54.5, state.Body, false);
        Check(stillWhileHeld && !state.IsActive && resumed > .1 && motion.Breath < .01 &&
            state.Body.DisplayedTip(state.RightHand, false) == rightRest,
            "breathing resumes after the final release and returns to neutral at the end of the cycle");

        motion.Update(55.4, state.Body, false);
        bool nextBreath = motion.Breath > .1;
        motion.Clear();
        motion.Update(55.5, state.Body, false);
        Check(nextBreath && motion.Breath == 0 && state.Body.Transform.IsIdentity,
            "clearing the idle animation removes the breathing pose");
    }

    static void CheckTailWidth()
    {
        var state = new PetState();
        var view = new PetVisual(state);
        var size = new Size(PetVisual.ViewportWidth, PetVisual.SceneHeight);
        view.Measure(size);
        view.Arrange(new Rect(size));
        int[] idle = MeasureTail(view);
        Check(idle[0] > 100 && idle[1] > 100 && idle[2] > 100,
            "tail silhouette check measures the original wide fin");

        foreach (int scan in new[] { 0x1E, 0x01 }) {
            state.Clear();
            view.Character.Clear();
            state.Input(1, scan, false, scan == 0x1E ? 0x41 : 0x1B, true, 20);
            for (int frame = 0; frame <= 150; frame++) {
                view.Now = 20 + frame * .01;
                state.Update(view.Now);
                view.Character.Update(view.Now, state.Body, true);
            }
            int[] pressed = MeasureTail(view);
            bool sameWidth = Math.Abs(idle[0] - pressed[0]) <= 3 && Math.Abs(idle[1] - pressed[1]) <= 3 &&
                Math.Abs(idle[2] - pressed[2]) <= 3;
            string key = scan == 0x1E ? "A" : "Escape";
            Check(state.Body.Sway > .4 && sameWidth && Touching(state.RightHand, HandSide.Right, scan),
                key + " keeps the original fin width within the visible drawing area");
        }
    }

    static int[] MeasureTail(PetVisual view)
    {
        int width = (int)PetVisual.ViewportWidth, height = (int)PetVisual.SceneHeight;
        view.InvalidateVisual();
        view.UpdateLayout();
        var image = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
        image.Render(view);
        var pixels = new byte[width * height * 4];
        image.CopyPixels(pixels, width * 4, 0);
        var rows = new[] { 394, 415, 430 };
        var widths = new int[rows.Length];
        for (int row = 0; row < rows.Length; row++) {
            for (int x = 1042; x <= 1210; x++) {
                // Sample the same cross-section in tail-local coordinates at each pose.
                Point at = view.State.Body.Transform.Transform(new Point(x + .5, rows[row] + .5));
                if (at.X >= 0 && at.X < width && at.Y >= 0 && at.Y < height &&
                    pixels[((int)at.Y * width + (int)at.X) * 4 + 3] >= 128) widths[row]++;
            }
        }
        return widths;
    }

    [STAThread]
    public static int Main(string[] args)
    {
        try {
            CheckNumpad();
            CheckLayout();
            Check(KeyboardLayout.Find(0x4B) == null && KeyboardLayout.Find(0xE04B).Legend == "←", "dedicated arrow keeps its legend and has no keypad alias");
            Check(KeyboardMap.SideFor(0x21, false, 0x46) == HandSide.Right, "F goes to screen-right hand");
            Check(KeyboardMap.SideFor(0x24, false, 0x4A) == HandSide.Left, "J goes to screen-left hand");
            Check(KeyboardMap.SideFor(0x14, false, 0x54) == HandSide.Right && KeyboardMap.SideFor(0x15, false, 0x59) == HandSide.Left, "T/Y boundary follows the turned layout");
            Check(KeyboardMap.SideFor(0x30, false, 0x42) == HandSide.Right && KeyboardMap.SideFor(0x31, false, 0x4E) == HandSide.Left, "B/N boundary follows the turned layout");
            Check(KeyboardMap.SideFor(0x1D, false, 0x11) == HandSide.Right && KeyboardMap.SideFor(0x1D, true, 0x11) == HandSide.Left, "left/right Ctrl are independent");
            Check(KeyboardMap.SideFor(0x4B, true, 0x25) == HandSide.Left, "navigation cluster follows the turned layout");
            Check(KeyboardMap.NormalizeVirtualKey(0x10, 0x36, false) == 0xA1, "right Shift normalization");
            Check(KeyboardMap.LabelFor(0x46) == "F" && KeyboardMap.LabelFor(0x0D) == "Enter", "physical-key floating labels");
            Check(KeyboardMap.SideFor(0, false, 0x46) == HandSide.Right && KeyboardMap.SideFor(0, false, 0x4A) == HandSide.Left, "missing scan-code fallback follows the turned F/J mapping");
            CheckShortTap();
            CheckIndividualReach();
            CheckEdgeReach();
            CheckBodyLean();
            CheckCharacterMotion();
            CheckDizzy();
            CheckDrag();
            CheckBreathing();
            CheckTailWidth();
            CheckSpace();

            PetState state = new PetState();
            state.Input(1, 0x21, false, 0x46, true, 5); state.Input(2, 0x21, false, 0x46, true, 5.01);
            state.Input(1, 0x21, false, 0x46, false, 5.02);
            Check(state.Held.Count == 1, "multiple physical keyboards do not release each other");
            state.Clear(); Check(!state.Input(1, 0x2A, true, 0x10, true, 6), "PrintScreen synthetic Shift packet ignored");
            state.Input(0, 0, false, 0x46, true, 6.1); state.Input(0, 0, false, 0x4A, true, 6.11);
            Check(state.Held.Count == 2, "unmapped injected keys retain distinct identities");
            state.Clear();
            state.ShowLetters = false; state.Input(1, 0x21, false, 0x46, true, 7);
            Advance(state, 7.01, 7.2);
            Check(state.Pops.Count == 0 && Touching(state.RightHand, HandSide.Right, 0x21) && state.KeyDepression(0x21) > 0,
                "letter effects can be disabled independently of the hand and cap motion");
            state.Clear(); state.ShowLetters = true;
            for (int i = 0; i < 79; i++) state.Pulse(HandSide.Left, "J", 8 + i * .001, 0x24);
            state.Pulse(HandSide.Left, "P", 8.079, 0x19);
            Advance(state, 8.08, 8.34);
            Check(state.Pops.Count > 0 && state.Pops.Count <= 28 && state.Pops[state.Pops.Count - 1].CapCode == 0x19,
                "effect count remains bounded and the final target lands during rapid typing");
            string report = "PASS " + count + " meaningful checks\n" + string.Join("\n", passed.ToArray()) + "\n";
            Console.Write(report); if (args.Length > 0) File.WriteAllText(args[0], report);
            return 0;
        } catch (Exception e) { Console.Error.WriteLine(e); return 1; }
    }
}
