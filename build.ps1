param(
    [switch]$Run
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
Set-Location $root

$csc = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path $csc)) {
    throw "未找到 .NET Framework 4 C# 编译器: $csc"
}

# Generate crisp multi-resolution CatCursor.ico if missing
$assetsDir = Join-Path $root 'assets'
if (-not (Test-Path $assetsDir)) { New-Item -ItemType Directory -Path $assetsDir | Out-Null }
$icoPath = Join-Path $assetsDir 'catcursor.ico'

if (-not (Test-Path $icoPath)) {
    Add-Type -AssemblyName System.Drawing
    $bmp = New-Object System.Drawing.Bitmap(64, 64, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
    $g.Clear([System.Drawing.Color]::Transparent)

    $earL = [System.Drawing.PointF[]]@(
        (New-Object System.Drawing.PointF(14, 30)),
        (New-Object System.Drawing.PointF(18, 6)),
        (New-Object System.Drawing.PointF(30, 22))
    )
    $earR = [System.Drawing.PointF[]]@(
        (New-Object System.Drawing.PointF(50, 30)),
        (New-Object System.Drawing.PointF(46, 6)),
        (New-Object System.Drawing.PointF(34, 22))
    )

    $penWhite = New-Object System.Drawing.Pen([System.Drawing.Color]::FromArgb(246, 246, 243), 6.0)
    $penWhite.LineJoin = [System.Drawing.Drawing2D.LineJoin]::Round
    $g.DrawPolygon($penWhite, $earL)
    $g.DrawPolygon($penWhite, $earR)
    $g.DrawEllipse($penWhite, 12, 19, 40, 35)

    $brushBlack = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(5, 5, 5))
    $g.FillPolygon($brushBlack, $earL)
    $g.FillPolygon($brushBlack, $earR)
    $g.FillEllipse($brushBlack, 12, 19, 40, 35)

    $brushGold = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(234, 183, 60))
    $g.FillEllipse($brushGold, 19, 32, 10, 12)
    $g.FillEllipse($brushGold, 35, 32, 10, 12)
    $g.FillEllipse($brushBlack, 21, 34, 6, 8)
    $g.FillEllipse($brushBlack, 37, 34, 6, 8)

    $g.Dispose()

    # Write PNG-compressed ICO (supported natively by Windows Vista/7/10/11)
    $msPng = New-Object System.IO.MemoryStream
    $bmp.Save($msPng, [System.Drawing.Imaging.ImageFormat]::Png)
    $pngBytes = $msPng.ToArray()
    $msPng.Dispose()
    $bmp.Dispose()

    $fs = [System.IO.File]::Open($icoPath, [System.IO.FileMode]::Create)
    $bw = New-Object System.IO.BinaryWriter($fs)
    $bw.Write([UInt16]0)             # Reserved
    $bw.Write([UInt16]1)             # Type = ICO
    $bw.Write([UInt16]1)             # Count = 1
    $bw.Write([Byte]64)              # Width
    $bw.Write([Byte]64)              # Height
    $bw.Write([Byte]0)               # Palette
    $bw.Write([Byte]0)               # Reserved
    $bw.Write([UInt16]1)             # Planes
    $bw.Write([UInt16]32)            # BPP
    $bw.Write([UInt32]$pngBytes.Length)
    $bw.Write([UInt32]22)            # Data offset
    $bw.Write($pngBytes)
    $bw.Close()
    $fs.Close()
}

$outExe = Join-Path $root 'CatCursor.exe'

# Gracefully close any running CatCursor instance so CatCursor.exe can be updated cleanly
$running = Get-Process -Name 'CatCursor' -ErrorAction SilentlyContinue
if ($running) {
    Write-Host "检测到正在运行的 CatCursor，正在关闭旧实例..." -ForegroundColor Cyan
    $running | Stop-Process -Force -ErrorAction SilentlyContinue
    Start-Sleep -Milliseconds 500
}

$srcFiles = @(
    'src\Math3D.cs',
    'src\CatCoat.cs',
    'src\CatRig.cs',
    'src\KeyboardDesk.cs',
    'src\CatAnimations.cs',
    'src\CatRenderer.cs',
    'src\Win32Native.cs',
    'src\CatController.cs',
    'src\AudioEngine.cs',
    'src\AppSettings.cs',
    'src\ModernControls.cs',
    'src\OverlayForm.cs',
    'src\PlaygroundControl.cs',
    'src\SpriteSheetControl.cs',
    'src\SettingsForm.cs',
    'src\CatCareControl.cs',
    'src\CompanionManager.cs',
    'src\Program.cs'
)

Write-Host "正在编译 CatCursor.exe ..." -ForegroundColor Yellow

$cscArgs = @(
    '/nologo',
    '/target:winexe',
    '/optimize+',
    '/platform:anycpu',
    '/utf8output',
    "/win32icon:$icoPath",
    "/out:$outExe",
    '/reference:System.dll',
    '/reference:System.Core.dll',
    '/reference:System.Drawing.dll',
    '/reference:System.Windows.Forms.dll'
) + $srcFiles

& $csc @cscArgs
if ($LASTEXITCODE -ne 0) {
    throw "编译失败，退出码: $LASTEXITCODE"
}

$fi = Get-Item $outExe
Write-Host ("编译成功: {0} ({1:N1} KB)" -f $fi.FullName, ($fi.Length / 1024.0)) -ForegroundColor Green

if ($Run) {
    Start-Process $outExe
}
