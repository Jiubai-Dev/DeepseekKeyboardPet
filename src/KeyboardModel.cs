using System;
using System.Collections.Generic;
using System.Windows;

namespace BlueWhale.KeyboardPet
{
    public enum HandSide { Left, Right, Both }

    public struct PhysicalKey : IEquatable<PhysicalKey>
    {
        public long Device;
        public ushort Scan;
        public int UnmappedVirtualKey;
        public bool Extended;
        public bool Equals(PhysicalKey other) { return Device == other.Device && Scan == other.Scan && Extended == other.Extended && UnmappedVirtualKey == other.UnmappedVirtualKey; }
        public override bool Equals(object obj) { return obj is PhysicalKey && Equals((PhysicalKey)obj); }
        public override int GetHashCode() { return Device.GetHashCode() ^ (Scan << 2) ^ (UnmappedVirtualKey << 10) ^ (Extended ? 1 : 0); }
    }

    public sealed class HeldKey
    {
        public PhysicalKey Key;
        public int VirtualKey;
        public int CapCode;
        public HandSide Side;
        public double DownAt;
        internal long Order;
        internal HandStrike Strike;
    }

    public sealed class KeyPop
    {
        public string Label;
        public HandSide Side;
        public int CapCode;
        public double Start;
        public double Drift;
    }

    public static class KeyboardMap
    {
        public static bool IsMainKey(int scan, bool extended, int vk)
        {
            if (vk <= 0 || vk >= 255 || scan == 255) return false;
            // Num Lock-off digits have no E0 prefix, unlike the dedicated navigation keys.
            if ((vk >= 0x60 && vk <= 0x6F) || vk == 0x90) return false;
            if (scan == 0x45 && vk != 0x13) return false; // Num Lock, but allow Pause.
            if (extended) return scan != 0x1C && scan != 0x35 && scan != 0x2A && scan != 0x36;
            return scan != 0x37 && (scan < 0x47 || scan > 0x53) && scan != 0x59 && scan != 0x7E;
        }

        internal static int CapCodeFor(int scan, bool extended, int vk)
        {
            if (scan == 0x54 && vk == 0x2C) return KeyboardLayout.PrintScreen;
            return scan | (extended ? 0xE000 : 0);
        }

        public static HandSide SideFor(int scan, bool extended, int vk)
        {
            HandSide side = TypistSideFor(scan, extended, vk);
            if (side == HandSide.Both) return side;
            return side == HandSide.Left ? HandSide.Right : HandSide.Left;
        }

        // Keep the typing groups while exchanging their positions on screen.
        static HandSide TypistSideFor(int scan, bool extended, int vk)
        {
            if (scan == 0) {
                if (vk == 0x20) return HandSide.Both;
                if ("QWERTASDFGZXCVB12345".IndexOf((char)vk) >= 0 || vk == 0x1B || vk == 0x09 || vk == 0x14 ||
                    vk == 0xA0 || vk == 0xA2 || vk == 0xA4 || vk == 0x5B) return HandSide.Left;
                return HandSide.Right;
            }
            if (scan == 0x39) return HandSide.Both;
            if (extended) {
                if (scan == 0x5B) return HandSide.Left;
                return HandSide.Right;
            }
            if ((scan >= 0x02 && scan <= 0x06) || (scan >= 0x10 && scan <= 0x14) ||
                (scan >= 0x1E && scan <= 0x22) || (scan >= 0x2C && scan <= 0x30) ||
                (scan >= 0x3B && scan <= 0x3F) || scan == 0x01 || scan == 0x0F ||
                scan == 0x1D || scan == 0x29 || scan == 0x2A || scan == 0x38 || scan == 0x3A || scan == 0x56)
                return HandSide.Left;
            return HandSide.Right;
        }

        public static int NormalizeVirtualKey(int vk, int scan, bool extended)
        {
            if (vk == 0x10) return scan == 0x36 ? 0xA1 : 0xA0;
            if (vk == 0x11) return extended ? 0xA3 : 0xA2;
            if (vk == 0x12) return extended ? 0xA5 : 0xA4;
            return vk;
        }

        public static string LabelFor(int vk)
        {
            if (vk >= 0x41 && vk <= 0x5A) return ((char)vk).ToString();
            if (vk >= 0x30 && vk <= 0x39) return ((char)vk).ToString();
            if (vk >= 0x70 && vk <= 0x87) return "F" + (vk - 0x6F);
            switch (vk) {
                case 0x08: return "Back"; case 0x09: return "Tab";
                case 0x0D: return "Enter"; case 0x14: return "Caps";
                case 0x1B: return "Esc"; case 0x20: return "空格";
                case 0x21: return "PgUp"; case 0x22: return "PgDn";
                case 0x23: return "End"; case 0x24: return "Home";
                case 0x25: return "←"; case 0x26: return "↑";
                case 0x27: return "→"; case 0x28: return "↓";
                case 0x2C: return "Print"; case 0x2D: return "Ins";
                case 0x2E: return "Del"; case 0x13: return "Pause";
                case 0x5B: case 0x5C: return "Win"; case 0x5D: return "Menu";
                case 0xA0: case 0xA1: return "Shift";
                case 0xA2: case 0xA3: return "Ctrl";
                case 0xA4: case 0xA5: return "Alt";
                case 0x91: return "Scroll";
                case 0xBA: return ";"; case 0xBB: return "=";
                case 0xBC: return ","; case 0xBD: return "−";
                case 0xBE: return "."; case 0xBF: return "/";
                case 0xC0: return "`"; case 0xDB: return "[";
                case 0xDC: case 0xE2: return "\\";
                case 0xDD: return "]"; case 0xDE: return "'";
                case 0xAF: return "Vol +"; case 0xAE: return "Vol −"; case 0xAD: return "Mute";
                case 0xB3: return "Play";
                default: return "Key";
            }
        }
    }

    public sealed class PetState
    {
        public const double PopLife = 0.82;
        const double KeyLightLife = 0.24;
        public readonly Dictionary<PhysicalKey, HeldKey> Held = new Dictionary<PhysicalKey, HeldKey>();
        public readonly List<KeyPop> Pops = new List<KeyPop>();
        readonly Dictionary<int, double> keyFlashes = new Dictionary<int, double>();
        public HandMotion LeftHand { get; private set; }
        public HandMotion RightHand { get; private set; }
        public BodyMotion Body { get; private set; }
        double lastUpdate;
        long keyOrder;
        int sequence;
        public bool ShowLetters = true;

        public PetState()
        {
            LeftHand = new HandMotion(HandSide.Left);
            RightHand = new HandMotion(HandSide.Right);
            Body = new BodyMotion();
        }

        public static Point ContactPoint(int code, HandSide side)
        {
            KeyCap cap = KeyboardLayout.Find(code);
            if (cap == null) cap = KeyboardLayout.Find(side == HandSide.Left ? KeyboardLayout.LeftHomeKey : KeyboardLayout.RightHomeKey);
            double across = cap.Code == KeyboardLayout.Space ? (side == HandSide.Left ? .18 : .68) : .5;
            return KeyboardDeck.ContactPoint(cap, across);
        }

        public bool Input(long device, int scan, bool extended, int vk, bool down, double now)
        {
            if (!KeyboardMap.IsMainKey(scan, extended, vk)) return false;
            PhysicalKey token = new PhysicalKey { Device = device, Scan = (ushort)scan, Extended = extended, UnmappedVirtualKey = scan == 0 ? vk : 0 };
            if (!down) { Held.Remove(token); return false; }
            if (Held.ContainsKey(token)) return false; // Ignore typematic repeats, retain the held pose.
            HandSide side = KeyboardMap.SideFor(scan, extended, vk);
            int normalized = KeyboardMap.NormalizeVirtualKey(vk, scan, extended);
            int capCode = KeyboardMap.CapCodeFor(scan, extended, normalized);
            var stroke = new HandStrike { Code = capCode, Side = side, Label = KeyboardMap.LabelFor(normalized) };
            Held[token] = new HeldKey {
                Key = token, VirtualKey = normalized, CapCode = capCode, Side = side,
                DownAt = now, Order = ++keyOrder, Strike = stroke
            };
            Request(stroke, now);
            return true;
        }

        public void Pulse(HandSide side, string label, double now, int capCode = 0)
        {
            Request(new HandStrike { Code = capCode, Side = side, Label = label }, now);
        }

        void Request(HandStrike stroke, double now)
        {
            Body.Update(LeftHand, RightHand, now);
            if (KeyboardLayout.Find(stroke.Code) != null) keyFlashes[stroke.Code] = now;
            if (stroke.Side != HandSide.Right) LeftHand.Request(stroke, now);
            if (stroke.Side != HandSide.Left) RightHand.Request(stroke, now);
        }

        void OnImpact(HandStrike stroke, double now)
        {
            if (stroke.LabelShown) return;
            stroke.LabelShown = true;
            if (keyFlashes.ContainsKey(stroke.Code)) keyFlashes[stroke.Code] = Math.Max(keyFlashes[stroke.Code], now);
            if (!ShowLetters) return;
            if (Pops.Count >= 28) Pops.RemoveAt(0);
            Pops.Add(new KeyPop {
                Side = stroke.Side, CapCode = stroke.Code, Label = stroke.Label,
                Start = now, Drift = ((sequence++ % 5) - 2) * 17
            });
        }

        public bool HeldOn(HandSide side)
        {
            return LatestHeldKey(side) != null;
        }

        HeldKey LatestHeldKey(HandSide side)
        {
            HeldKey latest = null;
            foreach (HeldKey held in Held.Values) {
                if ((held.Side == side || held.Side == HandSide.Both) && (latest == null || held.Order > latest.Order)) latest = held;
            }
            return latest;
        }

        public double KeyLight(int code, double now)
        {
            foreach (HeldKey held in Held.Values) if (held.CapCode == code) return 1;
            double pressedAt;
            if (!keyFlashes.TryGetValue(code, out pressedAt)) return 0;
            double remaining = KeyLightLife - (now - pressedAt);
            return Math.Max(0, Math.Min(1, remaining / .13));
        }

        public double KeyDepression(int code)
        {
            return Math.Max(LeftHand.Depression(code), RightHand.Depression(code));
        }

        public void Update(double now)
        {
            lastUpdate = now;
            HeldKey leftKey = LatestHeldKey(HandSide.Left);
            HeldKey rightKey = LatestHeldKey(HandSide.Right);
            LeftHand.Update(now, leftKey == null ? null : leftKey.Strike, OnImpact);
            RightHand.Update(now, rightKey == null ? null : rightKey.Strike, OnImpact);
            Body.Update(LeftHand, RightHand, now);
            Pops.RemoveAll(delegate(KeyPop pop) { return now - pop.Start > PopLife; });
        }

        public bool IsActive {
            get {
                if (Held.Count != 0 || LeftHand.Active || RightHand.Active || Body.IsMoving || Pops.Count != 0 ||
                    lastUpdate - LeftHand.ImpactAt < HandMotion.ImpactLife || lastUpdate - RightHand.ImpactAt < HandMotion.ImpactLife) return true;
                foreach (double pressedAt in keyFlashes.Values) if (lastUpdate - pressedAt < KeyLightLife) return true;
                return false;
            }
        }

        public void Clear()
        {
            Held.Clear();
            Pops.Clear();
            keyFlashes.Clear();
            LeftHand.Clear();
            RightHand.Clear();
            Body.Clear();
        }
    }
}
