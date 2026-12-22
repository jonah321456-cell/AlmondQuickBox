$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$fw = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319'
$csc = Join-Path $fw 'csc.exe'

if (-not (Test-Path $csc)) {
    throw "未找到 .NET Framework 编译器: $csc"
}

# Generate a custom celadon-and-ivory Almond Blossom .ico for the compiled .exe
Add-Type -AssemblyName System.Drawing
$icoPath = Join-Path $root 'almond.ico'
$bmp = New-Object System.Drawing.Bitmap(48, 48)
$g = [System.Drawing.Graphics]::FromImage($bmp)
$g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
$g.Clear([System.Drawing.Color]::Transparent)
$bg = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(255, 62, 118, 124))
$g.FillEllipse($bg, 2, 2, 44, 44)
$pen = New-Object System.Drawing.Pen([System.Drawing.Color]::FromArgb(255, 244, 239, 226), 2.5)
$g.DrawEllipse($pen, 3.5, 3.5, 41, 41)
$petal = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(255, 246, 241, 230))
for ($i = 0; $i -lt 5; $i++) {
    $angle = ($i * 72.0 - 90.0) * [Math]::PI / 180.0
    $px = 24.0 + [Math]::Cos($angle) * 8.2
    $py = 24.0 + [Math]::Sin($angle) * 8.2
    $g.FillEllipse($petal, [float]($px - 5.5), [float]($py - 5.5), [float]11.0, [float]11.0)
}
$center = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(255, 92, 134, 112))
$g.FillEllipse($center, 20.0, 20.0, 8.0, 8.0)

# Write valid PNG-embedded .ico file
$pngStream = New-Object System.IO.MemoryStream
$bmp.Save($pngStream, [System.Drawing.Imaging.ImageFormat]::Png)
$pngBytes = $pngStream.ToArray()

$icoFs = [System.IO.File]::Create($icoPath)
$bw = New-Object System.IO.BinaryWriter($icoFs)
$bw.Write([UInt16]0)        # Reserved
$bw.Write([UInt16]1)        # Type: ICO
$bw.Write([UInt16]1)        # Image count
$bw.Write([Byte]48)         # Width
$bw.Write([Byte]48)         # Height
$bw.Write([Byte]0)          # Color count
$bw.Write([Byte]0)          # Reserved
$bw.Write([UInt16]1)        # Planes
$bw.Write([UInt16]32)       # Bit count
$bw.Write([UInt32]$pngBytes.Length)
$bw.Write([UInt32]22)       # Offset
$bw.Write($pngBytes)
$bw.Close()
$icoFs.Close()
$pngStream.Dispose()
$bg.Dispose(); $pen.Dispose(); $petal.Dispose(); $center.Dispose(); $g.Dispose(); $bmp.Dispose()

$outExe = Join-Path $root 'AlmondQuickBox.exe'
$manifest = Join-Path $root 'app.manifest'
$sources = @(
    (Join-Path $root 'src\Models.cs'),
    (Join-Path $root 'src\SolarCalculator.cs'),
    (Join-Path $root 'src\NativeWin32.cs'),
    (Join-Path $root 'src\DesktopImporter.cs'),
    (Join-Path $root 'src\ThemeManager.cs'),
    (Join-Path $root 'src\SettingsDialog.cs'),
    (Join-Path $root 'src\QuickBoxWindow.cs'),
    (Join-Path $root 'src\Program.cs')
)

$refs = @(
    "$fw\WPF\PresentationFramework.dll",
    "$fw\WPF\PresentationCore.dll",
    "$fw\WPF\WindowsBase.dll",
    "$fw\System.Xaml.dll",
    "$fw\System.Windows.Forms.dll",
    "$fw\System.Drawing.dll",
    "$fw\System.Web.Extensions.dll",
    "$fw\System.Core.dll",
    "$fw\System.dll"
)

$cscArgs = @(
    '/nologo',
    '/target:winexe',
    '/optimize+',
    '/utf8output',
    "/out:$outExe",
    "/win32manifest:$manifest",
    "/win32icon:$icoPath"
)
foreach ($r in $refs) { $cscArgs += "/reference:$r" }
foreach ($s in $sources) { $cscArgs += $s }

Write-Host "正在编译 AlmondQuickBox.exe ..." -ForegroundColor Cyan
& $csc @cscArgs
if ($LASTEXITCODE -ne 0) {
    throw "编译失败，退出码: $LASTEXITCODE"
}

Write-Host "编译成功: $outExe" -ForegroundColor Green
