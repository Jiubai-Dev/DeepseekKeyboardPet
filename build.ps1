$ErrorActionPreference = 'Stop'
$projectRoot = $PSScriptRoot
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$framework = Split-Path -Parent $compiler
$wpf = Join-Path $framework 'WPF'
if (-not (Test-Path -LiteralPath $compiler)) { throw 'The Windows .NET Framework C# compiler is required.' }
New-Item -ItemType Directory -Force -Path (Join-Path $projectRoot 'output'), (Join-Path $projectRoot 'previews') | Out-Null

if (-not (Test-Path -LiteralPath (Join-Path $projectRoot 'assets\icon.ico'))) {
    Add-Type -AssemblyName System.Drawing
    $source = [System.Drawing.Bitmap]::new((Join-Path $projectRoot 'assets\body.png'))
    $iconBitmap = [System.Drawing.Bitmap]::new(64, 64)
    $g = [System.Drawing.Graphics]::FromImage($iconBitmap)
    $g.Clear([System.Drawing.Color]::Transparent)
    $g.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
    $g.DrawImage($source, [System.Drawing.Rectangle]::new(0,0,64,64), [System.Drawing.Rectangle]::new(275,120,650,650), [System.Drawing.GraphicsUnit]::Pixel)
    $icon = [System.Drawing.Icon]::FromHandle($iconBitmap.GetHicon())
    $stream = [System.IO.File]::Create((Join-Path $projectRoot 'assets\icon.ico'))
    try { $icon.Save($stream) } finally { $stream.Dispose(); $icon.Dispose(); $g.Dispose(); $iconBitmap.Dispose(); $source.Dispose() }
}

$references = @('System.dll', 'System.Core.dll', 'System.Drawing.dll', 'System.Windows.Forms.dll', 'System.Runtime.Serialization.dll', 'System.Xaml.dll')
$references += @('WindowsBase.dll', 'PresentationCore.dll', 'PresentationFramework.dll') | ForEach-Object { Join-Path $wpf $_ }
$common = @('/nologo', '/optimize+', '/utf8output', '/platform:anycpu') + ($references | ForEach-Object { '/reference:' + $_ })
$resources = Get-ChildItem -LiteralPath (Join-Path $projectRoot 'assets') -File | Where-Object { $_.Extension -in @('.png','.ico') } | ForEach-Object { '/resource:' + $_.FullName + ',Pet.' + $_.Name }
$exe = Join-Path $projectRoot 'output\BlueWhaleKeyboardPet.exe'
$files = Get-ChildItem -LiteralPath (Join-Path $projectRoot 'src') -Filter '*.cs' | ForEach-Object { $_.FullName }
& $compiler @common '/target:winexe' ('/out:' + $exe) ('/win32manifest:' + (Join-Path $projectRoot 'app.manifest')) ('/win32icon:' + (Join-Path $projectRoot 'assets\icon.ico')) @resources @files
if ($LASTEXITCODE -ne 0) { throw 'Application build failed.' }

$testExe = Join-Path $projectRoot 'output\ModelTests.exe'
& $compiler @common '/target:exe' ('/out:' + $testExe) ('/reference:' + $exe) (Join-Path $projectRoot 'tests\ModelTests.cs')
if ($LASTEXITCODE -ne 0) { throw 'Test build failed.' }
& $testExe (Join-Path $projectRoot 'previews\model-tests.txt')
if ($LASTEXITCODE -ne 0) { throw 'Model checks failed.' }
$previewProcess = Start-Process -FilePath $exe -ArgumentList @('--render-preview', ('"' + (Join-Path $projectRoot 'previews') + '"')) -WindowStyle Hidden -PassThru -Wait
if ($previewProcess.ExitCode -ne 0) { throw 'Preview rendering failed.' }
Get-Item -LiteralPath $exe | Select-Object FullName, Length
