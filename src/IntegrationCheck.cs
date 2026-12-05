using System;
using System.IO;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;

namespace BlueWhale.KeyboardPet
{
    [DataContract]
    public sealed class IntegrationReport
    {
        [DataMember] public bool KeyboardRegistrationSucceeded;
        [DataMember] public int LeftPresses;
        [DataMember] public int RightPresses;
        [DataMember] public int BackgroundPresses;
        [DataMember] public int TestEditorPresses;
        [DataMember] public bool BothHandsObserved;
        [DataMember] public bool TextReachedTestEditor;
        [DataMember] public bool PauseUnregisteredKeyboard;
        [DataMember] public bool PauseBlockedInput;
        [DataMember] public bool HeldKeysReleased;
        [DataMember] public bool NoFocusSteal;
        [DataMember] public string Test = "Native keyboard input with a separate editor window in the foreground; aggregate counts only.";
    }

    public sealed class IntegrationCheck : Window
    {
        readonly PetWindow pet;
        readonly string reportPath;
        readonly TextBox editor;
        readonly TextBlock status;
        readonly Button pause;
        readonly DispatcherTimer timer;
        IntegrationReport report = new IntegrationReport();
        bool started, isPaused;
        int pausedStartCount, pausedEditorKeys;
        IntPtr handle;
        string lastPacket = "";

        public IntegrationCheck(PetWindow window, string path)
        {
            pet = window; reportPath = Path.GetFullPath(path);
            Title = "键盘桌宠 · 输入检查";
            Width = 640; Height = 400; WindowStartupLocation = WindowStartupLocation.CenterScreen;
            Background = new SolidColorBrush(Color.FromRgb(236, 242, 251));
            StackPanel panel = new StackPanel { Margin = new Thickness(28) }; Content = panel;
            panel.Children.Add(new TextBlock { Text = "键盘输入检查", FontSize = 24, FontWeight = FontWeights.Bold });
            panel.Children.Add(new TextBlock { Text = "开始检查后，在下面输入 F、J，再按 Shift + J。\n也可以暂停后继续输入，检查桌宠是否停止响应。", Margin = new Thickness(0, 12, 0, 16), FontSize = 15 });
            editor = new TextBox { Name = "KeyboardTestEditor", FontSize = 26, Height = 66, Padding = new Thickness(10), VerticalContentAlignment = VerticalAlignment.Center };
            System.Windows.Automation.AutomationProperties.SetName(editor, "键盘测试输入框");
            System.Windows.Input.InputMethod.SetIsInputMethodEnabled(editor, false);
            editor.PreviewKeyDown += delegate { if (isPaused) pausedEditorKeys++; };
            panel.Children.Add(editor);
            StackPanel buttons = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 18, 0, 14) };
            Button start = new Button { Content = "开始检查", Padding = new Thickness(16, 9, 16, 9), Margin = new Thickness(0, 0, 10, 0) };
            start.Click += delegate {
                report = new IntegrationReport { KeyboardRegistrationSucceeded = pet.KeyboardRegistered };
                started = true; isPaused = false; pet.SetPaused(false); pet.State.Clear(); editor.Clear(); editor.Focus();
                pause.Content = "暂停响应"; pausedEditorKeys = 0;
            };
            buttons.Children.Add(start);
            pause = new Button { Content = "暂停响应", Padding = new Thickness(16, 9, 16, 9), Margin = new Thickness(0, 0, 10, 0) };
            pause.Click += delegate {
                if (!started) return;
                if (!isPaused) {
                    pausedStartCount = report.LeftPresses + report.RightPresses;
                    pausedEditorKeys = 0; pet.SetPaused(true); isPaused = true;
                    report.PauseUnregisteredKeyboard = !pet.KeyboardRegistered;
                    pause.Content = "恢复响应";
                } else {
                    report.PauseBlockedInput = pausedEditorKeys > 0 && pausedStartCount == report.LeftPresses + report.RightPresses;
                    pet.SetPaused(false); isPaused = false; pause.Content = "暂停响应";
                }
                editor.Focus();
            };
            buttons.Children.Add(pause);
            Button save = new Button { Content = "保存结果并关闭测试", Padding = new Thickness(16, 9, 16, 9) };
            save.Click += delegate {
                report.TextReachedTestEditor = editor.Text.Length >= 2;
                report.HeldKeysReleased = pet.State.Held.Count == 0;
                report.NoFocusSteal = report.BackgroundPresses > 0 && report.BackgroundPresses == report.LeftPresses + report.RightPresses;
                Directory.CreateDirectory(Path.GetDirectoryName(reportPath));
                using (Stream stream = File.Create(reportPath)) new DataContractJsonSerializer(typeof(IntegrationReport)).WriteObject(stream, report);
                Close();
            };
            buttons.Children.Add(save); panel.Children.Add(buttons);
            status = new TextBlock { FontSize = 14, Foreground = Brushes.DarkSlateBlue, TextWrapping = TextWrapping.Wrap }; panel.Children.Add(status);
            SourceInitialized += delegate { handle = new WindowInteropHelper(this).Handle; };
            pet.InputObserved += Observed;
            timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(150) };
            timer.Tick += delegate {
                status.Text = string.Format("左侧 {0} 次 · 右侧 {1} 次 · 后台响应 {2} 次\n双手同时：{3} · 当前：{4}", report.LeftPresses, report.RightPresses, report.BackgroundPresses,
                    report.BothHandsObserved ? "已检测" : "待检查", isPaused ? "暂停" : "响应中") + "\n" + lastPacket;
            };
            timer.Start();
            Closed += delegate { timer.Stop(); pet.InputObserved -= Observed; Application.Current.Shutdown(); };
        }

        void Observed(RawKeyboardEvent key, bool fresh)
        {
            if (!started || !fresh) return;
            HandSide side = KeyboardMap.SideFor(key.Scan, key.Extended, key.VirtualKey);
            if (side == HandSide.Right) report.RightPresses++; else report.LeftPresses++;
            if (Native.GetForegroundWindow() != pet.NativeHandle) report.BackgroundPresses++;
            if (Native.GetForegroundWindow() == handle) report.TestEditorPresses++;
            lastPacket = string.Format("检查包：scan {0:X2} / vk {1:X2}", key.Scan, key.VirtualKey);
            if (pet.State.HeldOn(HandSide.Left) && pet.State.HeldOn(HandSide.Right)) report.BothHandsObserved = true;
        }
    }
}
