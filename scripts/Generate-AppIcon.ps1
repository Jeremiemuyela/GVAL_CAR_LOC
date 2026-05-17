# Genere Assets\LogoGval.ico (multi-tailles) a partir du PNG.
param(
    [string]$PngPath = (Join-Path $PSScriptRoot "..\src\GVAL.CarLoc\Assets\LogoGval.png"),
    [string]$IcoPath = (Join-Path $PSScriptRoot "..\src\GVAL.CarLoc\Assets\LogoGval.ico")
)

Add-Type -AssemblyName System.Drawing

$sizes = @(16, 32, 48, 256)
$source = [System.Drawing.Image]::FromFile((Resolve-Path $PngPath))

$pngStreams = New-Object System.Collections.Generic.List[byte[]]
foreach ($size in $sizes) {
    $bmp = New-Object System.Drawing.Bitmap $size, $size
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
    $g.Clear([System.Drawing.Color]::Transparent)
    $g.DrawImage($source, 0, 0, $size, $size)
    $g.Dispose()
    $ms = New-Object System.IO.MemoryStream
    $bmp.Save($ms, [System.Drawing.Imaging.ImageFormat]::Png)
    $bmp.Dispose()
    $pngStreams.Add($ms.ToArray())
    $ms.Dispose()
}
$source.Dispose()

$fs = [System.IO.File]::Create($IcoPath)
$bw = New-Object System.IO.BinaryWriter $fs
$bw.Write([uint16]0)
$bw.Write([uint16]1)
$bw.Write([uint16]$sizes.Count)
$offset = 6 + (16 * $sizes.Count)
for ($i = 0; $i -lt $sizes.Count; $i++) {
    $s = $sizes[$i]
    $data = $pngStreams[$i]
    $bw.Write([byte]([Math]::Min($s, 255)))
    $bw.Write([byte]([Math]::Min($s, 255)))
    $bw.Write([byte]0)
    $bw.Write([byte]0)
    $bw.Write([uint16]1)
    $bw.Write([uint16]32)
    $bw.Write([uint32]$data.Length)
    $bw.Write([uint32]$offset)
    $offset += $data.Length
}
foreach ($data in $pngStreams) { $bw.Write($data) }
$bw.Close()
$fs.Close()
Write-Host "OK: $IcoPath"
