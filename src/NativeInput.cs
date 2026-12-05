using System;
using System.ComponentModel;
using System.Runtime.InteropServices;

namespace BlueWhale.KeyboardPet
{
    internal static class Native
    {
        public const int WM_INPUT = 0x00FF, WM_INPUT_DEVICE_CHANGE = 0x00FE;
        public const int WM_MOUSEACTIVATE = 0x21, WM_NCHITTEST = 0x84;
        public const int GWL_EXSTYLE = -20;
        public const long WS_EX_NOACTIVATE = 0x08000000, WS_EX_TOOLWINDOW = 0x80, WS_EX_TRANSPARENT = 0x20;
        public const uint RID_INPUT = 0x10000003, RIDEV_INPUTSINK = 0x100, RIDEV_DEVNOTIFY = 0x2000, RIDEV_REMOVE = 1;
        public const uint MAPVK_VK_TO_VSC_EX = 4;

        [StructLayout(LayoutKind.Sequential)]
        public struct RawInputDevice { public ushort UsagePage, Usage; public uint Flags; public IntPtr Target; }
        [StructLayout(LayoutKind.Sequential)]
        public struct RawHeader { public uint Type, Size; public IntPtr Device, Param; }

        [DllImport("user32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool RegisterRawInputDevices([In] RawInputDevice[] devices, uint count, uint size);
        [DllImport("user32.dll", SetLastError = true)]
        public static extern uint GetRawInputData(IntPtr input, uint command, IntPtr buffer, ref uint size, uint headerSize);
        [DllImport("user32.dll")] public static extern short GetAsyncKeyState(int virtualKey);
        [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll", EntryPoint = "MapVirtualKeyW")] public static extern uint MapVirtualKey(uint key, uint mode);
        [DllImport("user32.dll", EntryPoint = "GetWindowLongW")] static extern int GetWindowLong32(IntPtr h, int index);
        [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")] static extern IntPtr GetWindowLong64(IntPtr h, int index);
        [DllImport("user32.dll", EntryPoint = "SetWindowLongW")] static extern int SetWindowLong32(IntPtr h, int index, int value);
        [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")] static extern IntPtr SetWindowLong64(IntPtr h, int index, IntPtr value);
        public static long GetStyles(IntPtr h) { return IntPtr.Size == 8 ? GetWindowLong64(h, GWL_EXSTYLE).ToInt64() : GetWindowLong32(h, GWL_EXSTYLE); }
        public static void SetStyles(IntPtr h, long value) { if (IntPtr.Size == 8) SetWindowLong64(h, GWL_EXSTYLE, new IntPtr(value)); else SetWindowLong32(h, GWL_EXSTYLE, (int)value); }
    }

    public sealed class RawKeyboardEvent
    {
        public long Device;
        public int Scan, VirtualKey;
        public bool Extended, Down;
    }

    internal sealed class RawKeyboard : IDisposable
    {
        readonly IntPtr window;
        IntPtr buffer;
        uint capacity = 128;
        bool registered;
        public event Action<RawKeyboardEvent> Key;
        public event Action DevicesChanged;
        public bool Registered { get { return registered; } }
        public RawKeyboard(IntPtr handle) { window = handle; buffer = Marshal.AllocHGlobal((int)capacity); }

        public void Start()
        {
            if (registered) return;
            Native.RawInputDevice[] rid = { new Native.RawInputDevice {
                UsagePage = 1, Usage = 6, Flags = Native.RIDEV_INPUTSINK | Native.RIDEV_DEVNOTIFY, Target = window } };
            if (!Native.RegisterRawInputDevices(rid, 1, (uint)Marshal.SizeOf(typeof(Native.RawInputDevice))))
                throw new Win32Exception(Marshal.GetLastWin32Error(), "无法启动键盘响应");
            registered = true;
        }

        public void Stop()
        {
            if (!registered) return;
            Native.RawInputDevice[] rid = { new Native.RawInputDevice { UsagePage = 1, Usage = 6, Flags = Native.RIDEV_REMOVE, Target = IntPtr.Zero } };
            if (!Native.RegisterRawInputDevices(rid, 1, (uint)Marshal.SizeOf(typeof(Native.RawInputDevice))))
                throw new Win32Exception(Marshal.GetLastWin32Error(), "无法暂停键盘响应");
            registered = false;
        }

        public void Message(int message, IntPtr raw)
        {
            if (message == Native.WM_INPUT_DEVICE_CHANGE) { if (DevicesChanged != null) DevicesChanged(); return; }
            if (message != Native.WM_INPUT || !registered) return;
            uint header = (uint)Marshal.SizeOf(typeof(Native.RawHeader));
            uint size = 0;
            if (Native.GetRawInputData(raw, Native.RID_INPUT, IntPtr.Zero, ref size, header) == uint.MaxValue || size < header + 16 || size > 65536) return;
            if (size > capacity) { Marshal.FreeHGlobal(buffer); capacity = size; buffer = Marshal.AllocHGlobal((int)capacity); }
            uint available = capacity;
            uint got = Native.GetRawInputData(raw, Native.RID_INPUT, buffer, ref available, header);
            if (got == uint.MaxValue || got < header + 16) return;
            Native.RawHeader info = (Native.RawHeader)Marshal.PtrToStructure(buffer, typeof(Native.RawHeader));
            if (info.Type != 1) return;
            IntPtr keyboard = IntPtr.Add(buffer, (int)header);
            ushort scan = (ushort)Marshal.ReadInt16(keyboard, 0);
            ushort flags = (ushort)Marshal.ReadInt16(keyboard, 2);
            ushort vk = (ushort)Marshal.ReadInt16(keyboard, 6);
            if (!KeyboardMap.IsMainKey(scan, (flags & 2) != 0, vk)) return;
            bool extended = (flags & 2) != 0;
            // On-screen/accessibility keyboards may omit MakeCode. Recover it so
            // physical-side mapping and simultaneous-key identities still work.
            if (scan == 0 && vk != 0 && vk != 255) {
                uint mapped = Native.MapVirtualKey(vk, Native.MAPVK_VK_TO_VSC_EX);
                scan = (ushort)(mapped & 255);
                extended = extended || (mapped & 0xFF00) == 0xE000;
                if (!KeyboardMap.IsMainKey(scan, extended, vk)) return;
            }
            if (Key != null) Key(new RawKeyboardEvent { Device = info.Device.ToInt64(), Scan = scan,
                VirtualKey = vk, Extended = extended, Down = (flags & 1) == 0 });
        }

        public void Dispose()
        {
            try { Stop(); } finally { if (buffer != IntPtr.Zero) { Marshal.FreeHGlobal(buffer); buffer = IntPtr.Zero; } }
        }
    }
}
