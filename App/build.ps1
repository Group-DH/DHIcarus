<#
    * @author Group DH Team
    * @see https://group-dh.com
    * @since 10/12/2026
#>

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$sources = Get-ChildItem (Join-Path $PSScriptRoot 'src') -Filter '*.cs' | ForEach-Object { $_.FullName }
$info = Get-Content (Join-Path $PSScriptRoot 'src\AssemblyInfo.cs') -Raw
$version = [regex]::Match($info, 'AssemblyVersion\("([^"]+)"\)').Groups[1].Value
$dist = Join-Path $PSScriptRoot 'dist'
$release = Join-Path $PSScriptRoot 'release'
$logo = Join-Path $PSScriptRoot 'build\icon.png'
$icon = Join-Path $dist 'icon.ico'
$exe = Join-Path $dist 'DHIcarus.exe'

New-Item -ItemType Directory -Force $dist, $release | Out-Null

$sizes = 16, 20, 24, 32, 40, 48, 64, 128, 256
$source = [System.Drawing.Image]::FromFile($logo)
$images = foreach ($size in $sizes) {
    $bmp = New-Object System.Drawing.Bitmap $size, $size, ([System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.InterpolationMode = 'HighQualityBicubic'
    $g.PixelOffsetMode = 'HighQuality'
    $g.SmoothingMode = 'AntiAlias'
    $g.DrawImage($source, 0, 0, $size, $size)
    $g.Dispose()
    $ms = New-Object System.IO.MemoryStream
    $bmp.Save($ms, [System.Drawing.Imaging.ImageFormat]::Png)
    $bmp.Dispose()
    , $ms.ToArray()
}
$source.Dispose()
$stream = [System.IO.File]::Create($icon)
$writer = New-Object System.IO.BinaryWriter $stream
$writer.Write([int16]0)
$writer.Write([int16]1)
$writer.Write([int16]$sizes.Count)
$offset = 6 + 16 * $sizes.Count
for ($i = 0; $i -lt $sizes.Count; $i++) {
    $dim = if ($sizes[$i] -ge 256) { 0 } else { $sizes[$i] }
    $writer.Write([byte]$dim)
    $writer.Write([byte]$dim)
    $writer.Write([byte]0)
    $writer.Write([byte]0)
    $writer.Write([int16]1)
    $writer.Write([int16]32)
    $writer.Write([int32]$images[$i].Length)
    $writer.Write([int32]$offset)
    $offset += $images[$i].Length
}
foreach ($image in $images) { $writer.Write([byte[]]$image) }
$writer.Dispose()

$resources = foreach ($folder in 'apps', 'cursors') {
    Get-ChildItem (Join-Path $PSScriptRoot "build\$folder") -Filter '*.png' | ForEach-Object { "/resource:$($_.FullName),$folder.$($_.Name)" }
}
& $csc /nologo /target:winexe /optimize+ /codepage:65001 "/win32icon:$icon" "/out:$exe" /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.Core.dll /r:System.Web.Extensions.dll "/lib:$(Join-Path (Split-Path $csc) 'WPF')" /r:UIAutomationClient.dll /r:UIAutomationTypes.dll /r:WindowsBase.dll $resources $sources
if ($LASTEXITCODE -ne 0) { throw 'Compile failed' }
Copy-Item $exe (Join-Path $release "DHIcarus-Setup-v$version.exe") -Force
Write-Host "Built DHIcarus v$version"