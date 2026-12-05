# DeepseekKeyboardPet · 蓝鲸键盘桌宠

一只会跟着你打字的 Windows 桌宠。按下主键盘上的按键，她会伸手敲到对应的位置，键帽亮起，键名从指尖飘出。停下打字，她会眨眼、呼吸，偶尔动一动耳朵和鲸尾。

[下载 Windows 单文件版 V1.9](https://github.com/Jiubai-Dev/DeepseekKeyboardPet/raw/refs/heads/main/蓝鲸键盘桌宠-v1.9.exe) · [查看键盘布局](previews/keyboard-layout.png) · [观看敲键演示](previews/keyboard-demo.gif)

![拖动桌宠时鲸尾被提起，松手后角色回到键盘前](previews/drag-demo.gif)

## 互动彩蛋

V1.9 加入提尾拖动。按住鼠标左键移动桌宠，鲸尾会提起，角色歪着身子、握拳撅嘴。拖动换向时身体会轻摆，松手后回到键盘前。

V1.8 加入四连点彩蛋。用鼠标左键快速轻点角色四下，相邻两次松开最多间隔半秒。角色会转起蚊香眼、露出波浪嘴，轻轻晃头，约两秒后眨眼回正。

## 运行

如果旧版正在运行，先从托盘选择“退出桌宠”。双击 `蓝鲸键盘桌宠-v1.9.exe`，角色默认出现在屏幕右下角，可以直接在其他软件中打字。

- 连按 A、F、Q，可以看到画面右手依次横移和换排。
- 分别按 Esc 和 Del，可以看到上身朝按键方向倾过去，指尖落在对应键帽上。桌板和键盘保持原位。
- 同时按 A 和 J，可以看到画面两只手各自抵达对应的键帽。
- 空格触发双手敲到空格键，左右同时按键也能同时动作。
- 长按会保持压键。按下同侧新键后，手会从当前位置抬起再移到目标键。松开后手移到仍按住的键，全部松开时回到待机。
- 对应键帽亮起，并显示按键名称飘字。主键盘上排数字、F1 至 F12、独立方向键和主 Enter 均可触发。
- 数字小键盘的数字、运算键和 Enter 不触发桌宠。Num Lock 关闭时，小键盘模拟的方向或导航键也不触发桌宠。

左键拖动桌宠。右键角色或任务栏右下角的图标，可以暂停键盘响应、开关飘字、切换鼠标穿透、调整大小、重置位置或退出。选择“播放动作示范”可以依次看到眨眼、待机摆动和按键动作。开启鼠标穿透后，使用托盘菜单恢复操作。双击托盘图标可以显示或隐藏。

设置保存在 `%LOCALAPPDATA%\BlueWhaleKeyboardPet\settings.json`，只包含位置、大小和显示选项。程序没有联网代码，不写入键盘输入记录，也不设置开机启动。

## 动作与素材

`src/KeyboardLayout.cs` 将键位转向人物，`src/KeyboardDeck.cs` 从同一份布局计算键帽轮廓和手的落点。`previews/keyboard-layout.png` 可以放大核对，`previews/idle-320.png` 和 `previews/idle-420.png` 展示桌宠的实际尺寸。

画面上绘制的主键都有对应的指尖落点。键盘朝向人物，空格排靠近人物，功能键排靠近桌沿。字母以大写键名显示。键盘上未画出的按键沿用同侧手势和飘字。

角色、手部、鲸尾和桌面的运行素材位于 `assets/`。构建后，`previews/hand-poses/` 会生成四张透明姿势图，分别展示两手压键和向外伸手。

## 构建与检查

在已安装 .NET Framework 4.8 的 Windows 上，用 PowerShell 打开项目根目录并运行 `.\build.ps1`。脚本会把图片嵌入单文件程序 `output\BlueWhaleKeyboardPet.exe`。运行 `.\package.ps1` 可在项目上一级目录生成便携版 ZIP。

若要更新敲键演示动图，请在构建后安装 Node.js，运行 `npm install --no-save --package-lock=false pngjs@7 gifenc@1`，再运行 `node make-preview.cjs`。

源码在 `src/`，状态测试在 `tests/ModelTests.cs`。构建时会运行检查并渲染预览。`previews/model-tests.txt` 包含呼吸、眨眼、待机摆动、跨排连按、双手同按、边缘键和数字小键盘过滤等检查结果。

可以通过 `--integration-test` 启动单独的测试窗口，查看后台输入和暂停恢复。测试只保存次数和检查结果。

输入接收使用 Windows Raw Input，仅注册键盘。按键缺少扫描码时使用 Windows 的键码转换补齐，以兼容屏幕键盘和辅助输入。窗口不获取输入焦点，不拦截或屏蔽原有按键。

Microsoft 参考：[Raw Input](https://learn.microsoft.com/en-us/windows/win32/inputdev/using-raw-input)、[RegisterRawInputDevices](https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-registerrawinputdevices)。
