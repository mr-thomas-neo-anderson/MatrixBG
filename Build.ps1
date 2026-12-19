param([switch]$NoRun)

$ErrorActionPreference = "Stop"
Add-Type -AssemblyName System.Drawing

function New-MultiResIcon([string]$OutPath) {
    $sizes = @(16, 24, 32, 48, 64, 256)
    $pngBlobs = @()

    foreach ($sz in $sizes) {
        $bmp = New-Object System.Drawing.Bitmap($sz, $sz, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
        $g = [System.Drawing.Graphics]::FromImage($bmp)
        $g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
        $g.TextRenderingHint = [System.Drawing.Text.TextRenderingHint]::AntiAliasGridFit
        $g.Clear([System.Drawing.Color]::Transparent)

        $pad = [Math]::Max(1, [int]($sz * 0.06))
        $w = $sz - $pad * 2
        $r = [Math]::Max(2, [int]($sz * 0.18))
        $path = New-Object System.Drawing.Drawing2D.GraphicsPath
        $path.AddArc($pad, $pad, $r * 2, $r * 2, 180, 90)
        $path.AddArc($pad + $w - $r * 2, $pad, $r * 2, $r * 2, 270, 90)
        $path.AddArc($pad + $w - $r * 2, $pad + $w - $r * 2, $r * 2, $r * 2, 0, 90)
        $path.AddArc($pad, $pad + $w - $r * 2, $r * 2, $r * 2, 90, 90)
        $path.CloseFigure()

        $bgBrush = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(255, 12, 22, 14))
        $g.FillPath($bgBrush, $path)

        $penW = [Math]::Max(1.0, $sz * 0.045)
        $pen = New-Object System.Drawing.Pen([System.Drawing.Color]::FromArgb(255, 40, 235, 90), $penW)
        $g.DrawPath($pen, $path)

        $fontSize = [float]($sz * 0.56)
        $font = New-Object System.Drawing.Font("Consolas", $fontSize, [System.Drawing.FontStyle]::Bold, [System.Drawing.GraphicsUnit]::Pixel)
        $sf = New-Object System.Drawing.StringFormat
        $sf.Alignment = [System.Drawing.StringAlignment]::Center
        $sf.LineAlignment = [System.Drawing.StringAlignment]::Center
        $txtBrush = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(255, 110, 255, 140))
        $rectF = New-Object System.Drawing.RectangleF(0, ($sz * 0.03), $sz, $sz)
        $g.DrawString("ﾏ", $font, $txtBrush, $rectF, $sf)

        $ms = New-Object System.IO.MemoryStream
        $bmp.Save($ms, [System.Drawing.Imaging.ImageFormat]::Png)
        $pngBlobs += ,($ms.ToArray())

        $ms.Dispose(); $txtBrush.Dispose(); $font.Dispose(); $pen.Dispose(); $bgBrush.Dispose(); $path.Dispose(); $g.Dispose(); $bmp.Dispose()
    }

    $fs = [System.IO.File]::Create($OutPath)
    $bw = New-Object System.IO.BinaryWriter($fs)
    $count = $sizes.Count
    $bw.Write([uint16]0)
    $bw.Write([uint16]1)
    $bw.Write([uint16]$count)

    $offset = 6 + (16 * $count)
    for ($i = 0; $i -lt $count; $i++) {
        $sz = $sizes[$i]
        $blob = $pngBlobs[$i]
        $bDim = if ($sz -ge 256) { [byte]0 } else { [byte]$sz }
        $bw.Write($bDim)
        $bw.Write($bDim)
        $bw.Write([byte]0)
        $bw.Write([byte]0)
        $bw.Write([uint16]1)
        $bw.Write([uint16]32)
        $bw.Write([uint32]$blob.Length)
        $bw.Write([uint32]$offset)
        $offset += $blob.Length
    }

    for ($i = 0; $i -lt $count; $i++) {
        $bw.Write($pngBlobs[$i])
    }
    $bw.Close(); $fs.Close()
}

$csc = Join-Path $env:windir "Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if (-not (Test-Path $csc)) {
    $csc = Join-Path $env:windir "Microsoft.NET\Framework\v4.0.30319\csc.exe"
}

$icoPath = Join-Path $PSScriptRoot "app.ico"
$profilesJsonPath = Join-Path $PSScriptRoot "builtin_profiles.json"
$outExe = Join-Path $PSScriptRoot "MatrixWall.exe"

Get-Process -Name "MatrixWall" -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue
$localCfg = Join-Path $PSScriptRoot "matrix_config.json"
if (Test-Path $localCfg) { Remove-Item $localCfg -Force }

New-MultiResIcon -OutPath $icoPath

$allSources = @(
    (Join-Path $PSScriptRoot "AssemblyInfo.cs"),
    (Join-Path $PSScriptRoot "WallConfig.cs"),
    (Join-Path $PSScriptRoot "NativeMethods.cs"),
    (Join-Path $PSScriptRoot "GpuRenderer.cs"),
    (Join-Path $PSScriptRoot "MatrixForm.cs"),
    (Join-Path $PSScriptRoot "Updater.cs"),
    (Join-Path $PSScriptRoot "SettingsForm.cs")
)
$sources = $allSources | Where-Object Subject -eq $certSubject

$resArg = @()
if (Test-Path $profilesJsonPath) {
    $resArg = @("/resource:$profilesJsonPath,builtin_profiles.json")
}

& $csc /target:winexe /platform:anycpu /optimize+ /unsafe /win32icon:"$icoPath" /out:"$outExe" `
    $resArg `
    /r:System.dll,System.Drawing.dll,System.Windows.Forms.dll,System.Runtime.Serialization.dll `
    $sources

if (Test-Path $icoPath) {
    Remove-Item $icoPath -Force
}

if ($LASTEXITCODE -eq 0 -and (Test-Path $outExe)) {
    $certSubject = "CN=Thomas (NEO) Anderson"
    $cert = Get-ChildItem Cert:\CurrentUser\My -CodeSigningCert | Where-Object Subject -eq $certSubject | Select-Object -First 1
    if (-not $cert) {
        $cert = New-SelfSignedCertificate -Subject $certSubject -Type CodeSigningCert -CertStoreLocation Cert:\CurrentUser\My -NotAfter (Get-Date).AddYears(10)
    }
    if ($cert) {
        $sig = Set-AuthenticodeSignature -FilePath $outExe -Certificate $cert -HashAlgorithm SHA256
        Write-Host "Цифровая подпись: $($sig.Status)" -ForegroundColor Cyan
    }
    $hash = (Get-FileHash -Path $outExe -Algorithm SHA256).Hash
    Write-Host "SHA-256: $hash" -ForegroundColor Yellow
    Write-Host "Сборка успешно завершена: $outExe" -ForegroundColor Green
    if (-not $NoRun) { Start-Process $outExe }
} else {
    Write-Error "Ошибка компиляции (код $LASTEXITCODE)"
}