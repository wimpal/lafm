Add-Type -AssemblyName System.Drawing

$srcPath = Join-Path $PSScriptRoot "..\src\Lafm.App\Assets\lafm-icon-256.png"
$icoPath = Join-Path $PSScriptRoot "..\src\Lafm.App\Assets\lafm-icon.ico"
$src = [System.Drawing.Image]::FromFile($srcPath)
$sizes = @(16, 32, 48, 256)
$images = New-Object System.Collections.Generic.List[System.Drawing.Bitmap]

foreach ($size in $sizes) {
    $bmp = New-Object System.Drawing.Bitmap $size, $size
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
    $g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::HighQuality
    $g.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality
    $g.DrawImage($src, 0, 0, $size, $size)
    $g.Dispose()
    [void]$images.Add($bmp)
}

$ms = New-Object System.IO.MemoryStream
$writer = New-Object System.IO.BinaryWriter $ms
$writer.Write([uint16]0)
$writer.Write([uint16]1)
$writer.Write([uint16]$images.Count)

$offset = 6 + (16 * $images.Count)
$dataList = New-Object System.Collections.Generic.List[byte[]]

foreach ($img in $images) {
    $imgMs = New-Object System.IO.MemoryStream
    $img.Save($imgMs, [System.Drawing.Imaging.ImageFormat]::Png)
    [void]$dataList.Add($imgMs.ToArray())
    $imgMs.Dispose()
}

for ($i = 0; $i -lt $images.Count; $i++) {
    $img = $images[$i]
    $w = if ($img.Width -ge 256) { [byte]0 } else { [byte]$img.Width }
    $h = if ($img.Height -ge 256) { [byte]0 } else { [byte]$img.Height }
    $writer.Write($w)
    $writer.Write($h)
    $writer.Write([byte]0)
    $writer.Write([byte]0)
    $writer.Write([uint16]1)
    $writer.Write([uint16]32)
    $writer.Write([uint32]$dataList[$i].Length)
    $writer.Write([uint32]$offset)
    $offset += $dataList[$i].Length
}

foreach ($data in $dataList) {
    $writer.Write($data)
}

[System.IO.File]::WriteAllBytes($icoPath, $ms.ToArray())
$writer.Close()
$ms.Close()

foreach ($img in $images) { $img.Dispose() }
$src.Dispose()

Write-Host "Created $icoPath"
