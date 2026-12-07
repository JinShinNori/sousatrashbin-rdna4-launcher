$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
$source = [System.Drawing.Image]::FromFile((Join-Path $PSScriptRoot 'BrandLogo.png'))
$bitmap = New-Object System.Drawing.Bitmap 256,256
$canvas = [System.Drawing.Graphics]::FromImage($bitmap)
$canvas.Clear([System.Drawing.Color]::Transparent)
$canvas.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
$scale = [Math]::Min(256.0/$source.Width,256.0/$source.Height)
$width = [int]($source.Width*$scale)
$height = [int]($source.Height*$scale)
$canvas.DrawImage($source,[int]((256-$width)/2),[int]((256-$height)/2),$width,$height)
$bitmap.Save((Join-Path $PSScriptRoot 'AppIcon.png'),[System.Drawing.Imaging.ImageFormat]::Png)
$chunks = @()
foreach ($size in @(16,24,32,48,64,128,256)) {
    $scaled = New-Object System.Drawing.Bitmap $size,$size
    $graphics = [System.Drawing.Graphics]::FromImage($scaled)
    $graphics.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
    $graphics.DrawImage($bitmap,0,0,$size,$size)
    $stream = New-Object IO.MemoryStream
    $scaled.Save($stream,[System.Drawing.Imaging.ImageFormat]::Png)
    $chunks += ,@($size,$stream.ToArray())
    $graphics.Dispose();$scaled.Dispose();$stream.Dispose()
}
$iconPath = Join-Path $PSScriptRoot 'ApplicationIcon.ico'
$output = [IO.File]::Create($iconPath)
$writer = New-Object IO.BinaryWriter $output
$writer.Write([uint16]0);$writer.Write([uint16]1);$writer.Write([uint16]$chunks.Count)
$offset = 6 + 16*$chunks.Count
foreach ($chunk in $chunks) {
    $size = [int]$chunk[0];$bytes = [byte[]]$chunk[1]
    $writer.Write([byte]($size % 256));$writer.Write([byte]($size % 256));$writer.Write([byte]0);$writer.Write([byte]0)
    $writer.Write([uint16]1);$writer.Write([uint16]32);$writer.Write([uint32]$bytes.Length);$writer.Write([uint32]$offset)
    $offset += $bytes.Length
}
foreach ($chunk in $chunks) {$writer.Write([byte[]]$chunk[1])}
$writer.Dispose();$output.Dispose()
$canvas.Dispose();$bitmap.Dispose();$source.Dispose()
