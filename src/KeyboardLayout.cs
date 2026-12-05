using System;
using System.Collections.Generic;

namespace BlueWhale.KeyboardPet
{
    public sealed class KeyCap
    {
        public readonly int Code, Row;
        public readonly double Column, Width;
        public readonly string Legend;

        internal KeyCap(int code, int row, double column, double width, string legend)
        {
            Code = code;
            Row = row;
            Column = column;
            Width = width;
            Legend = legend;
        }
    }

    public static class KeyboardLayout
    {
        // ANSI QWERTY, with a compact function row and dedicated arrow/navigation keys.
        // Codes include the E0 prefix so navigation keys never alias Num Lock-off keys.
        public const double Width = 16.5;
        public const int FunctionRow = 5;
        public const int Space = 0x39, PrintScreen = 0xE037;
        internal const int LeftHomeKey = 0x24, RightHomeKey = 0x21;
        const double Navigation = 15.5;
        static readonly List<KeyCap> keys = Build();
        static readonly Dictionary<int, KeyCap> byCode = Index();
        public static readonly IList<KeyCap> Keys = keys.AsReadOnly();

        public static KeyCap Find(int code)
        {
            KeyCap cap;
            return byCode.TryGetValue(code, out cap) ? cap : null;
        }

        static Dictionary<int, KeyCap> Index()
        {
            var result = new Dictionary<int, KeyCap>(keys.Count);
            foreach (KeyCap cap in keys) result.Add(cap.Code, cap);
            return result;
        }

        static List<KeyCap> Build()
        {
            var result = new List<KeyCap>();
            Add(result, 0, 0, 0x01, "Esc");
            Run(result, 0, 1.30, 0x3B, "F1", "F2", "F3", "F4");
            Run(result, 0, 5.55, 0x3F, "F5", "F6", "F7", "F8");
            Run(result, 0, 9.80, 0x43, "F9", "F10");
            Run(result, 0, 11.80, 0x57, "F11", "F12");
            Add(result, 0, 14.05, PrintScreen, "Prt");
            Add(result, 0, Navigation, 0xE053, "Del");

            Add(result, 1, 0, 0x29, "`");
            Run(result, 1, 1, 0x02, "1", "2", "3", "4", "5", "6", "7", "8", "9", "0", "-", "=");
            Add(result, 1, 13, 0x0E, "Back", 2);
            Add(result, 1, Navigation, 0xE047, "Home");

            Add(result, 2, 0, 0x0F, "Tab", 1.5);
            Run(result, 2, 1.5, 0x10, "Q", "W", "E", "R", "T", "Y", "U", "I", "O", "P", "[", "]");
            Add(result, 2, 13.5, 0x2B, "\\", 1.5);
            Add(result, 2, Navigation, 0xE049, "PgUp");

            Add(result, 3, 0, 0x3A, "Caps", 1.75);
            Run(result, 3, 1.75, 0x1E, "A", "S", "D", "F", "G", "H", "J", "K", "L", ";", "'");
            Add(result, 3, 12.75, 0x1C, "Enter", 2.25);
            Add(result, 3, Navigation, 0xE051, "PgDn");

            Add(result, 4, 0, 0x2A, "Shift", 2.25);
            Run(result, 4, 2.25, 0x2C, "Z", "X", "C", "V", "B", "N", "M", ",", ".", "/");
            Add(result, 4, 12.25, 0x36, "Shift", 1.75);
            Add(result, 4, 14.35, 0xE048, "↑");
            Add(result, 4, Navigation, 0xE04F, "End");

            Add(result, 5, 0, 0x1D, "Ctrl", 1.25);
            Add(result, 5, 1.25, 0xE05B, "Win", 1.25);
            Add(result, 5, 2.5, 0x38, "Alt", 1.25);
            Add(result, 5, 3.75, Space, "Space", 6.25);
            Add(result, 5, 10, 0xE038, "Alt");
            Add(result, 5, 11, 0xE05C, "Win");
            Add(result, 5, 12, 0xE01D, "Ctrl");
            Add(result, 5, 13.20, 0xE04B, "←");
            Add(result, 5, 14.35, 0xE050, "↓");
            Add(result, 5, Navigation, 0xE04D, "→");
            return result;
        }

        static void Run(List<KeyCap> result, int row, double column, int firstCode, params string[] legends)
        {
            for (int i = 0; i < legends.Length; i++) Add(result, row, column + i, firstCode + i, legends[i]);
        }

        static void Add(List<KeyCap> result, int row, double column, int code, string legend, double width = 1)
        {
            // The table is written from the typist's perspective. Turn each key's bounds
            // around on the deck before applying perspective, leaving its legend upright.
            result.Add(new KeyCap(code, FunctionRow - row, Width - column - width, width, legend));
        }
    }
}
