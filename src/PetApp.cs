using System;
using System.IO;
using System.Linq;
using System.Diagnostics;
using System.Collections.Generic;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using Forms = System.Windows.Forms;

namespace BlueWhale.KeyboardPet
{
    [DataContract]
    public sealed class PetSettings
    {
        [DataMember] public double Width = 420;
        [DataMember] public double Left = double.NaN;
        [DataMember] public double Top = double.NaN;
        [DataMember] public bool ClickThrough;
        [DataMember] public bool Letters = true;
        [DataMember] public bool Topmost = true;
        static string DirectoryPath { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "BlueWhaleKeyboardPet"); } }
        public static PetSettings Load()
        {
            try {
                using (Stream stream = File.OpenRead(Path.Combine(DirectoryPath, "settings.json")))
                    return (PetSettings)new DataContractJsonSerializer(typeof(PetSettings)).ReadObject(stream);
            } catch (IOException) { } catch (SerializationException) { } catch (UnauthorizedAccessException) { }
            return new PetSettings();
        }
        public void Save()
        {
            try {
                Directory.CreateDirectory(DirectoryPath);
                string path = Path.Combine(DirectoryPath, "settings.json");
                string temp = path + ".tmp";
                using (Stream stream = File.Create(temp)) new DataContractJsonSerializer(typeof(PetSettings)).WriteObject(stream, this);
                if (File.Exists(path)) File.Replace(temp, path, null); else File.Move(temp, path);
            } catch (IOException) { } catch (UnauthorizedAccessException) { } catch (SerializationException) { }
        }
    }

    public sealed class PetWindow : Window
    {
        public readonly PetState State = new PetState();
        public readonly PetVisual Visual;
        readonly PetSettings settings;
        readonly bool testMode;
        readonly Stopwatch clock = Stopwatch.StartNew();
        readonly DispatcherTimer timer;
        readonly PetClicks clicks = new PetClicks();
        bool dragging;
        System.Drawing.Point pressScreen, lastScreen;
        Point pressWindow;
        readonly Forms.NotifyIcon tray;
        readonly Forms.ContextMenuStrip menu;
        Forms.ToolStripMenuItem pauseItem, throughItem, lettersItem, topItem;
        RawKeyboard input;
        HwndSource source;
        IntPtr handle;
        bool paused;
        double lastReconcile, demoUntil, nextDemo;
        int demoPhase;
        const string AppTitle = "蓝鲸键盘桌宠 " + VersionInfo.Display;
        static readonly TimeSpan ActiveFrame = TimeSpan.FromMilliseconds(16);
        static readonly TimeSpan IdleFrame = TimeSpan.FromMilliseconds(40);
        static readonly int[] DemoKeys = { 0x1E, 0x21, 0x10, 0x24, KeyboardLayout.Space, 0x01, 0xE053 };
        public event Action<RawKeyboardEvent, bool> InputObserved;
        public IntPtr NativeHandle { get { return handle; } }
        public bool KeyboardRegistered { get { return input != null && input.Registered; } }

        public PetWindow(bool isTest)
        {
            testMode = isTest;
            settings = testMode ? new PetSettings() : PetSettings.Load();
            if (double.IsNaN(settings.Width) || double.IsInfinity(settings.Width)) settings.Width = 420;
            settings.Width = Math.Max(280, Math.Min(720, settings.Width));
            Title = AppTitle;
            WindowStyle = WindowStyle.None; AllowsTransparency = true; Background = Brushes.Transparent;
            ResizeMode = ResizeMode.NoResize; ShowInTaskbar = false; ShowActivated = false; Focusable = false;
            Topmost = settings.Topmost;
            SetPetSize(settings.Width);
            Visual = new PetVisual(State); Content = Visual; State.ShowLetters = settings.Letters;
            timer = new DispatcherTimer(DispatcherPriority.Render) { Interval = IdleFrame };
            timer.Tick += Tick;
            IsVisibleChanged += delegate { CancelClicks(); ResetCharacter(); };
            menu = BuildMenu();
            tray = new Forms.NotifyIcon { Text = AppTitle + " · 键盘响应中", Visible = true, ContextMenuStrip = menu };
            using (Stream stream = System.Reflection.Assembly.GetExecutingAssembly().GetManifestResourceStream("Pet.icon.ico")) {
                tray.Icon = stream == null ? System.Drawing.SystemIcons.Application : new System.Drawing.Icon(stream);
            }
            tray.DoubleClick += delegate { Dispatcher.BeginInvoke(new Action(delegate { if (IsVisible) Hide(); else { Show(); ClampPosition(); } })); };
            SourceInitialized += InitializeNative;
            Loaded += delegate { SetPosition(); };
            MouseLeftButtonDown += BeginClick;
            MouseMove += CheckDrag;
            MouseLeftButtonUp += EndClick;
            LostMouseCapture += delegate { if (clicks.IsDown || dragging) CancelClicks(); };
            MouseRightButtonDown += delegate { CancelClicks(); };
            MouseRightButtonUp += delegate(object sender, MouseButtonEventArgs e) { menu.Show(Forms.Cursor.Position); e.Handled = true; };
            Closed += Cleanup;
            SystemEventsBridge.Attach(this);
        }

        void BeginClick(object sender, MouseButtonEventArgs e)
        {
            if (settings.ClickThrough) return;
            Point point = e.GetPosition(Visual);
            pressScreen = lastScreen = Forms.Cursor.Position;
            pressWindow = new Point(Left, Top);
            clicks.Begin(point, !Visual.Character.IsDizzy && Visual.IsCharacterAt(point), clock.Elapsed.TotalSeconds);
            if (!CaptureMouse()) clicks.Cancel();
            e.Handled = true;
        }

        void CheckDrag(object sender, MouseEventArgs e)
        {
            if (!clicks.IsDown && !dragging) return;
            if (e.LeftButton != MouseButtonState.Pressed) {
                if (dragging) CancelClicks();
                return;
            }
            double now = clock.Elapsed.TotalSeconds;
            if (!dragging) {
                if (!clicks.Move(e.GetPosition(Visual))) return;
                dragging = true;
                Visual.Drag.Begin(now);
                Wake();
            }
            MoveWindow(now);
            e.Handled = true;
        }

        void MoveWindow(double now)
        {
            // Screen coordinates stay stable as the captured window moves below the cursor.
            System.Drawing.Point screen = Forms.Cursor.Position;
            if (screen == lastScreen) return;
            Matrix fromPixels = source.CompositionTarget.TransformFromDevice;
            Vector travel = fromPixels.Transform(new Vector(screen.X - pressScreen.X, screen.Y - pressScreen.Y));
            Vector step = fromPixels.Transform(new Vector(screen.X - lastScreen.X, screen.Y - lastScreen.Y));
            lastScreen = screen;
            double sceneScale = PetVisual.SceneWidth / settings.Width;
            Visual.Drag.Move(step.X * sceneScale, step.Y * sceneScale, now);
            Left = pressWindow.X + travel.X;
            Top = pressWindow.Y + travel.Y;
        }

        void EndClick(object sender, MouseButtonEventArgs e)
        {
            if (dragging) {
                MoveWindow(clock.Elapsed.TotalSeconds);
                CancelClicks();
                e.Handled = true;
                return;
            }
            if (!clicks.IsDown) return;
            Point point = e.GetPosition(Visual);
            double now = clock.Elapsed.TotalSeconds;
            bool triggered = clicks.Release(point, !Visual.Character.IsDizzy && Visual.IsCharacterAt(point), now);
            ReleaseMouseCapture();
            if (triggered) {
                Visual.Character.StartDizzy(now);
                Wake();
            }
            e.Handled = true;
        }

        void CancelClicks()
        {
            clicks.Cancel();
            if (dragging) {
                dragging = false;
                Visual.Drag.End(clock.Elapsed.TotalSeconds);
                SaveSettings();
            }
            if (IsMouseCaptured) ReleaseMouseCapture();
        }

        Forms.ContextMenuStrip BuildMenu()
        {
            Forms.ContextMenuStrip result = new Forms.ContextMenuStrip();
            result.Font = new System.Drawing.Font("Microsoft YaHei UI", 9);
            Forms.ToolStripMenuItem show = new Forms.ToolStripMenuItem("显示 / 隐藏桌宠");
            show.Click += delegate { if (IsVisible) Hide(); else Show(); }; result.Items.Add(show);
            pauseItem = new Forms.ToolStripMenuItem("暂停键盘响应"); pauseItem.Click += delegate { SetPaused(!paused); }; result.Items.Add(pauseItem);
            lettersItem = new Forms.ToolStripMenuItem("显示按键飘字") { Checked = settings.Letters };
            lettersItem.Click += delegate { settings.Letters = !settings.Letters; State.ShowLetters = settings.Letters; lettersItem.Checked = settings.Letters; if (!settings.Letters) State.Pops.Clear(); Visual.InvalidateVisual(); SaveSettings(); };
            result.Items.Add(lettersItem);
            throughItem = new Forms.ToolStripMenuItem("鼠标穿透（从托盘取消）") { Checked = settings.ClickThrough };
            throughItem.Click += delegate { CancelClicks(); settings.ClickThrough = !settings.ClickThrough; throughItem.Checked = settings.ClickThrough; ApplyStyles(); SaveSettings(); }; result.Items.Add(throughItem);
            topItem = new Forms.ToolStripMenuItem("保持置顶") { Checked = settings.Topmost };
            topItem.Click += delegate { Topmost = settings.Topmost = !settings.Topmost; topItem.Checked = settings.Topmost; SaveSettings(); }; result.Items.Add(topItem);
            Forms.ToolStripMenuItem sizes = new Forms.ToolStripMenuItem("桌宠大小");
            foreach (int value in new[] { 320, 420, 540 }) {
                int width = value;
                Forms.ToolStripMenuItem item = new Forms.ToolStripMenuItem(width == 320 ? "小" : width == 420 ? "默认" : "大");
                item.Click += delegate { double bottom = Top + Height; SetPetSize(width); Top = bottom - Height; ClampPosition(); SaveSettings(); };
                sizes.DropDownItems.Add(item);
            }
            result.Items.Add(sizes);
            Forms.ToolStripMenuItem reset = new Forms.ToolStripMenuItem("重置到屏幕右下角"); reset.Click += delegate { ResetPosition(); SaveSettings(); }; result.Items.Add(reset);
            Forms.ToolStripMenuItem demo = new Forms.ToolStripMenuItem("播放动作示范"); demo.Click += delegate { Demo(); }; result.Items.Add(demo);
            result.Items.Add(new Forms.ToolStripSeparator());
            Forms.ToolStripMenuItem quit = new Forms.ToolStripMenuItem("退出桌宠"); quit.Click += delegate { Close(); }; result.Items.Add(quit);
            return result;
        }

        void InitializeNative(object sender, EventArgs e)
        {
            handle = new WindowInteropHelper(this).Handle;
            source = HwndSource.FromHwnd(handle); source.AddHook(WindowMessage);
            ApplyStyles();
            input = new RawKeyboard(handle);
            input.Key += OnInput;
            input.DevicesChanged += ClearKeyboardPose;
            input.Start();
        }

        IntPtr WindowMessage(IntPtr hwnd, int message, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (message == Native.WM_MOUSEACTIVATE) { handled = true; return new IntPtr(3); }
            if (message == Native.WM_NCHITTEST && settings.ClickThrough) { handled = true; return new IntPtr(-1); }
            if (input != null) input.Message(message, lParam);
            // WM_INPUT is intentionally left unhandled so WPF/DefWindowProc performs native cleanup.
            return IntPtr.Zero;
        }

        void ApplyStyles()
        {
            if (handle == IntPtr.Zero) return;
            long styles = Native.GetStyles(handle) | Native.WS_EX_NOACTIVATE | Native.WS_EX_TOOLWINDOW;
            styles = settings.ClickThrough ? styles | Native.WS_EX_TRANSPARENT : styles & ~Native.WS_EX_TRANSPARENT;
            Native.SetStyles(handle, styles);
        }

        void OnInput(RawKeyboardEvent key)
        {
            if (paused) return;
            bool fresh = State.Input(key.Device, key.Scan, key.Extended, key.VirtualKey, key.Down, clock.Elapsed.TotalSeconds);
            if (InputObserved != null) InputObserved(key, fresh);
            Wake();
        }

        void Wake()
        {
            SetFrameInterval(ActiveFrame);
            if (!timer.IsEnabled) timer.Start();
        }

        void ResetCharacter()
        {
            Visual.Drag.Clear();
            State.Body.SetBreath(0);
            if (IsVisible) {
                Visual.Character.StartIdle(clock.Elapsed.TotalSeconds);
                Wake();
            } else {
                Visual.Character.Clear();
                if (!State.IsActive && demoUntil <= clock.Elapsed.TotalSeconds) timer.Stop();
            }
        }

        void SetFrameInterval(TimeSpan interval)
        {
            if (timer.Interval != interval) timer.Interval = interval;
        }

        void Tick(object sender, EventArgs e)
        {
            double now = clock.Elapsed.TotalSeconds;
            if (demoUntil > now && nextDemo <= now) {
                if (demoPhase < 0) {
                    Visual.Character.StartFlutter(now, true);
                    demoPhase = 0;
                    nextDemo = now + .67;
                } else {
                    int code = DemoKeys[demoPhase++ % DemoKeys.Length];
                    HandSide side = KeyboardMap.SideFor(code & 255, code > 255, 0);
                    State.Pulse(side, side == HandSide.Both ? "空格" : KeyboardLayout.Find(code).Legend, now, code);
                    nextDemo = now + .30;
                }
            }
            if (now - lastReconcile > .5) {
                lastReconcile = now;
                List<PhysicalKey> released = new List<PhysicalKey>();
                foreach (HeldKey held in State.Held.Values)
                    if (now - held.DownAt > .20 && (Native.GetAsyncKeyState(held.VirtualKey) & 0x8000) == 0) released.Add(held.Key);
                foreach (PhysicalKey key in released) State.Held.Remove(key);
            }
            State.Update(now);
            bool typing = State.IsActive || demoUntil > now;
            if (IsVisible) {
                Visual.Drag.Update(now);
                Visual.Character.Update(now, State.Body, typing);
                Visual.Now = now;
                Visual.InvalidateVisual();
            }
            if (typing || Visual.Character.IsGesturing || Visual.Drag.IsActive) {
                SetFrameInterval(ActiveFrame);
            } else if (IsVisible) {
                SetFrameInterval(IdleFrame);
            } else {
                timer.Stop();
            }
        }

        public void Demo()
        {
            if (!IsVisible) Show();
            double now = clock.Elapsed.TotalSeconds;
            Visual.Character.StartBlink(now);
            demoPhase = -1;
            nextDemo = now + .33;
            demoUntil = now + 4.8;
            Wake();
        }

        public void SetPaused(bool value)
        {
            if (value == paused) return;
            if (value) input.Stop(); else input.Start();
            paused = value; pauseItem.Checked = value;
            tray.Text = AppTitle + (value ? " · 已暂停" : " · 键盘响应中");
            ClearKeyboardPose();
        }

        void ClearKeyboardPose()
        {
            State.Clear();
            State.Body.SetBreath(Visual.Character.Breath);
            Visual.InvalidateVisual();
        }

        void SetPetSize(double width)
        {
            settings.Width = width;
            Width = width * PetVisual.ViewportWidth / PetVisual.SceneWidth;
            Height = width * PetVisual.SceneHeight / PetVisual.SceneWidth;
        }

        void SetPosition()
        {
            if (double.IsNaN(settings.Left) || double.IsInfinity(settings.Left) || double.IsNaN(settings.Top) || double.IsInfinity(settings.Top)) ResetPosition();
            else { Left = settings.Left; Top = settings.Top; ClampPosition(); }
        }
        void ResetPosition()
        {
            Rect area = SystemParameters.WorkArea;
            Left = area.Right - Math.Max(Width, settings.Width + 24);
            Top = area.Bottom - Height - 12;
        }
        void ClampPosition()
        {
            double x = SystemParameters.VirtualScreenLeft, y = SystemParameters.VirtualScreenTop;
            Left = Math.Max(x - settings.Width + 80, Math.Min(Left, x + SystemParameters.VirtualScreenWidth - 80));
            Top = Math.Max(y, Math.Min(Top, y + SystemParameters.VirtualScreenHeight - 80));
        }
        void SaveSettings()
        {
            if (testMode) return;
            settings.Left = Left; settings.Top = Top; settings.Save();
        }
        void Cleanup(object sender, EventArgs e)
        {
            timer.Stop(); SaveSettings(); SystemEventsBridge.Detach(this);
            if (input != null) input.Dispose();
            if (source != null) source.RemoveHook(WindowMessage);
            tray.Visible = false; if (tray.Icon != System.Drawing.SystemIcons.Application) tray.Icon.Dispose(); tray.Dispose(); menu.Dispose();
        }

        internal void ResetAfterResume()
        {
            if (Dispatcher.HasShutdownStarted) return;
            Dispatcher.BeginInvoke(new Action(delegate {
                CancelClicks();
                State.Clear();
                ResetCharacter();
                Visual.InvalidateVisual();
            }));
        }
    }

    internal static class SystemEventsBridge
    {
        static PetWindow owner;
        public static void Attach(PetWindow window) { owner = window; Microsoft.Win32.SystemEvents.SessionSwitch += Changed; Microsoft.Win32.SystemEvents.PowerModeChanged += Power; }
        public static void Detach(PetWindow window) { Microsoft.Win32.SystemEvents.SessionSwitch -= Changed; Microsoft.Win32.SystemEvents.PowerModeChanged -= Power; owner = null; }
        static void Changed(object sender, Microsoft.Win32.SessionSwitchEventArgs e) { if (owner != null) owner.ResetAfterResume(); }
        static void Power(object sender, Microsoft.Win32.PowerModeChangedEventArgs e) { if (owner != null) owner.ResetAfterResume(); }
    }

    public static class Program
    {
        [STAThread]
        public static int Main(string[] args)
        {
            bool render = args.Length > 0 && args[0] == "--render-preview";
            try {
                if (render) { RenderPreviews(args.Length > 1 ? args[1] : Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "previews")); return 0; }
                bool test = args.Length > 0 && args[0] == "--integration-test";
                // Reuse the V1 instance lock on normal launches so both releases cannot show at once.
                string mutexName = test ? "Local\\BlueWhale.KeyboardPet.Integration" : "Local\\BlueWhale.KeyboardPet.v1";
                using (Mutex mutex = new Mutex(false, mutexName)) {
                    bool locked = false;
                    try { locked = mutex.WaitOne(0); } catch (AbandonedMutexException) { locked = true; }
                    if (!locked) { MessageBox.Show("桌宠已经在运行，可以从任务栏右下角的图标打开菜单。", "蓝鲸键盘桌宠"); return 0; }
                    try {
                        Application app = new Application { ShutdownMode = ShutdownMode.OnMainWindowClose };
                        PetWindow pet = new PetWindow(test); app.MainWindow = pet; pet.Show();
                        if (test) { IntegrationCheck check = new IntegrationCheck(pet, args.Length > 1 ? args[1] : "integration-check.json"); check.Show(); }
                        app.Run();
                    } finally { mutex.ReleaseMutex(); }
                }
                return 0;
            } catch (Exception e) {
                try { File.WriteAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "startup-error.txt"), e.ToString()); } catch { }
                if (!render) MessageBox.Show("桌宠未能启动：" + e.Message, "蓝鲸键盘桌宠");
                return 1;
            }
        }

        static void RenderPreviews(string folder)
        {
            Directory.CreateDirectory(folder);
            var state = new PetState();
            var view = new PetVisual(state);
            view.SavePng(Path.Combine(folder, "idle.png"), 1000);
            view.SavePng(Path.Combine(folder, "idle-320.png"), 320);
            view.SavePng(Path.Combine(folder, "idle-420.png"), 420);
            RenderBlink(view, folder, "blink-half", .030);
            RenderBlink(view, folder, "blink-closed", .079);
            view.SaveKeyboardPng(Path.Combine(folder, "keyboard-layout.png"));
            RenderContact(view, folder, "a-contact", 0x1E);
            RenderContact(view, folder, "q-contact", 0x10);
            RenderContact(view, folder, "both-contact", 0x24, 0x21);
            RenderContact(view, folder, "a-j-contact", 0x1E, 0x24);
            RenderContact(view, folder, "space-contact", KeyboardLayout.Space);
            RenderContact(view, folder, "edge-contact", 0x01, 0xE053);
            RenderContact(view, folder, "escape-contact", 0x01);
            RenderContact(view, folder, "delete-contact", 0xE053);
            string poses = Path.Combine(folder, "hand-poses");
            Directory.CreateDirectory(poses);
            view.SaveArmPosePng(Path.Combine(poses, "screen-left-press.png"), HandSide.Left, 0x24);
            view.SaveArmPosePng(Path.Combine(poses, "screen-right-press.png"), HandSide.Right, 0x21);
            view.SaveArmPosePng(Path.Combine(poses, "screen-left-reach.png"), HandSide.Left, 0x1C);
            view.SaveArmPosePng(Path.Combine(poses, "screen-right-reach.png"), HandSide.Right, 0x10);
            state.Clear();
            view.Character.Clear();
            view.Character.EnableBreathing(20);

            string animation = Path.Combine(folder, "animation-frames");
            Directory.CreateDirectory(animation);
            var taps = new[] {
                new PreviewTap(1.76, 0x1E), new PreviewTap(1.96, 0x21), new PreviewTap(2.15, 0x10),
                new PreviewTap(2.65, 0x1E), new PreviewTap(2.65, 0x24),
                new PreviewTap(3.24, KeyboardLayout.Space),
                new PreviewTap(3.83, 0x01), new PreviewTap(4.46, 0xE053),
                new PreviewTap(5.10, 0x01), new PreviewTap(5.10, 0xE053)
            };
            const double breathLead = 2.9;
            int next = 0;
            for (int frame = 0; frame < 228; frame++) {
                double t = frame / 25.0;
                if (frame == 11) view.Character.StartBlink(20 + t);
                if (frame == 25) view.Character.StartFlutter(20 + t, true);
                if (frame == 46) view.Character.StartDizzy(20 + t);
                if (frame == 184) view.Character.StartBlink(20 + t);
                while (next < taps.Length && taps[next].At + breathLead <= t) {
                    PreviewTap tap = taps[next++];
                    PreviewPulse(state, tap.Code, 20 + tap.At + breathLead);
                }
                AdvancePreview(view, 20 + t);
                view.SavePng(Path.Combine(animation, frame.ToString("D3") + ".png"), 500);
            }
        }

        static void RenderBlink(PetVisual view, string folder, string name, double age)
        {
            view.Character.Clear();
            view.Character.StartBlink(15);
            view.Character.Update(15 + age, view.State.Body, false);
            view.InvalidateVisual();
            view.SavePng(Path.Combine(folder, name + ".png"), 1000);
            view.Character.Clear();
        }

        static void RenderContact(PetVisual view, string folder, string name, params int[] codes)
        {
            view.State.Clear();
            view.Character.Clear();
            foreach (int code in codes) PreviewPulse(view.State, code, 10);
            for (int frame = 1; frame <= 13; frame++) AdvancePreview(view, 10 + frame * .01);
            AdvancePreview(view, 10.135);
            view.SavePng(Path.Combine(folder, name + ".png"), 1000);
        }

        static void AdvancePreview(PetVisual view, double now)
        {
            view.State.Update(now);
            view.Character.Update(now, view.State.Body, view.State.IsActive);
            view.Now = now;
            view.InvalidateVisual();
        }

        static void PreviewPulse(PetState state, int code, double at)
        {
            HandSide side = KeyboardMap.SideFor(code & 255, code > 255, 0);
            string label = code == KeyboardLayout.Space ? "空格" : KeyboardLayout.Find(code).Legend;
            state.Pulse(side, label, at, code);
        }

        struct PreviewTap
        {
            public readonly double At;
            public readonly int Code;

            public PreviewTap(double at, int code) { At = at; Code = code; }
        }
    }
}
