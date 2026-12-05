$ErrorActionPreference = 'Stop'
$projectRoot = [System.IO.Path]::GetFullPath($PSScriptRoot)
$builtExe = Get-Item -LiteralPath (Join-Path $projectRoot 'output\BlueWhaleKeyboardPet.exe')
$version = $builtExe.VersionInfo.ProductVersion
if ($version -notmatch '^\d+\.\d+$') { throw 'The executable needs a major.minor product version.' }
$releaseName = '蓝鲸键盘桌宠-v' + $version
$exeName = $releaseName + '.exe'
$exe = Join-Path $projectRoot $exeName
Copy-Item -LiteralPath $builtExe.FullName -Destination $exe -Force
$instructions = @"
蓝鲸键盘桌宠 V$version

如果旧版正在运行，从任务栏右下角的托盘菜单选择“退出桌宠”，再双击“$exeName”。
程序开箱即用，角色默认出现在屏幕右下角。

蓝白键盘朝向人物。空格排靠近人物，F1 至 F12 那排靠近桌沿，键名可以正向阅读。
主键盘的数字、字母、功能键和独立方向键可以触发动作和对应的键帽高亮。长按时键帽保持亮起，松手后熄灭。
右侧数字小键盘的数字、运算键和 Enter 不触发桌宠。关闭 Num Lock 后，小键盘的方向和导航功能也不触发桌宠。

连按 A、F、Q 可以看到画面右手横移和换排。按住 A 和 J，两只手会各自去按对应的键。按空格时，两只手各敲空格键的一侧。
待机时，角色的肩膀和袖口会随呼吸轻轻起伏。开始打字时，呼吸动作逐渐淡下去，松开按键后会恢复。
角色在待机和打字时都会眨眼，待机时偶尔抖耳尖、摆尾鳍。按 Esc 或 Del 等远处的键时，角色会朝对应一侧探身，耳尖、发梢和鲸尾稍后跟上。指尖准确落在对应键帽上。
按 A、Esc 向右探身时，右边的透明空间可以容纳完整的尾鳍。
指尖落到键帽时，键帽下沉并飘出键名。飘字可以在托盘菜单中关闭。

按住鼠标左键拖动桌宠，鲸尾会被提起，角色握拳撅嘴，随移动方向轻摆。松手后角色回到键盘前。
用鼠标左键快速轻点角色四下，相邻两次松开最多间隔半秒。角色会露出蚊香眼和波浪嘴，轻轻晃头，约两秒后恢复。右键角色或右下角托盘图标打开菜单。
菜单可暂停键盘响应、开关飘字、调整大小、鼠标穿透、重置位置和退出。选择“播放动作示范”可以查看眨眼、待机摆动和敲击。
开启鼠标穿透后，请从任务栏右下角托盘菜单取消。
双击托盘图标可以显示或隐藏桌宠。

使用中文输入法时，飘字仍显示物理按键名称。程序只保存位置、大小和显示选项。
keyboard-layout.png 可放大查看每颗键，keyboard-demo.gif 可查看待机和敲击动作。hand-poses 文件夹有四张透明手部姿势图。
"@
$instructionPath = Join-Path $projectRoot ('使用说明-v' + $version + '.txt')
[System.IO.File]::WriteAllText($instructionPath, $instructions, [System.Text.UTF8Encoding]::new($true))
$archivePath = Join-Path (Split-Path -Parent $projectRoot) ($releaseName + '.zip')
Add-Type -AssemblyName System.IO.Compression
$stream = [System.IO.File]::Open($archivePath, [System.IO.FileMode]::Create, [System.IO.FileAccess]::ReadWrite)
$zip = [System.IO.Compression.ZipArchive]::new($stream, [System.IO.Compression.ZipArchiveMode]::Create)
try {
    [System.IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip, $exe, $exeName, [System.IO.Compression.CompressionLevel]::Optimal) | Out-Null
    [System.IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip, $instructionPath, '使用说明.txt') | Out-Null
    [System.IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip, (Join-Path $projectRoot 'previews\keyboard-layout.png'), 'keyboard-layout.png') | Out-Null
    [System.IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip, (Join-Path $projectRoot 'previews\keyboard-demo.gif'), 'keyboard-demo.gif') | Out-Null
    foreach ($pose in @('screen-left-press.png', 'screen-right-press.png', 'screen-left-reach.png', 'screen-right-reach.png')) {
        [System.IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip, (Join-Path $projectRoot ('previews\hand-poses\' + $pose)), ('hand-poses/' + $pose)) | Out-Null
    }
} finally { $zip.Dispose(); $stream.Dispose() }
$reader = [System.IO.Compression.ZipFile]::OpenRead($archivePath)
try {
    if ($reader.Entries.Count -ne 8) { throw 'Incomplete portable package.' }
    foreach ($entry in $reader.Entries) { if ($entry.Length -eq 0) { throw 'Empty file in package.' } }
} finally { $reader.Dispose() }
$sourceHash = (Get-FileHash -LiteralPath $builtExe.FullName -Algorithm SHA256).Hash
if ((Get-FileHash -LiteralPath $exe -Algorithm SHA256).Hash -ne $sourceHash) { throw 'Executable copy differs from tested build.' }
Get-Item -LiteralPath $exe, $archivePath, (Join-Path $projectRoot 'previews\keyboard-demo.gif') | Select-Object FullName, Length
