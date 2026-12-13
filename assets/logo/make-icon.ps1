Add-Type -AssemblyName System.Drawing

function Get-NonTransparentBounds {
    param([System.Drawing.Bitmap]$Bitmap)

    $minX = $Bitmap.Width
    $minY = $Bitmap.Height
    $maxX = 0
    $maxY = 0
    $found = $false

    for ($y = 0; $y -lt $Bitmap.Height; $y++) {
        for ($x = 0; $x -lt $Bitmap.Width; $x++) {
            $pixel = $Bitmap.GetPixel($x, $y)
            if ($pixel.A -gt 15) {
                $found = $true
                if ($x -lt $minX) { $minX = $x }
                if ($x -gt $maxX) { $maxX = $x }
                if ($y -lt $minY) { $minY = $y }
                if ($y -gt $maxY) { $maxY = $y }
            }
        }
    }

    if (!$found) {
        return New-Object System.Drawing.Rectangle 0, 0, $Bitmap.Width, $Bitmap.Height
    }

    $w = [Math]::Max(1, $maxX - $minX + 1)
    $h = [Math]::Max(1, $maxY - $minY + 1)
    return New-Object System.Drawing.Rectangle $minX, $minY, $w, $h
}

function Convert-PngToMultiIcon {
    param(
        [string]$PngPath,
        [string]$IcoPath
    )

    $srcBmp = [System.Drawing.Bitmap]::FromFile($PngPath)
    Write-Host "Source Image Dimensions: $($srcBmp.Width) x $($srcBmp.Height)"

    # Auto-crop non-transparent emblem bounds
    $bounds = Get-NonTransparentBounds -Bitmap $srcBmp
    Write-Host "Emblem Content Bounds: X=$($bounds.X), Y=$($bounds.Y), W=$($bounds.Width), H=$($bounds.Height)"

    $croppedBmp = New-Object System.Drawing.Bitmap $bounds.Width, $bounds.Height
    $cg = [System.Drawing.Graphics]::FromImage($croppedBmp)
    $cg.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
    $cg.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::HighQuality
    $cg.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality
    $cg.CompositingQuality = [System.Drawing.Drawing2D.CompositingQuality]::HighQuality
    $cg.DrawImage($srcBmp, (New-Object System.Drawing.Rectangle 0, 0, $bounds.Width, $bounds.Height), $bounds, [System.Drawing.GraphicsUnit]::Pixel)
    $cg.Dispose()
    $srcBmp.Dispose()

    # Create square icon frames preserving exact 1:1 circular aspect ratio
    $sizes = @(256, 128, 64, 48, 32, 16)
    $pngStreams = @()

    foreach ($size in $sizes) {
        $bmp = New-Object System.Drawing.Bitmap $size, $size
        $g = [System.Drawing.Graphics]::FromImage($bmp)
        $g.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
        $g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::HighQuality
        $g.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality
        $g.CompositingQuality = [System.Drawing.Drawing2D.CompositingQuality]::HighQuality
        $g.Clear([System.Drawing.Color]::Transparent)

        # Compute aspect-fitted centered destination rectangle
        $maxDim = [Math]::Max($croppedBmp.Width, $croppedBmp.Height)
        $scale = $size / $maxDim
        $destW = [int][Math]::Round($croppedBmp.Width * $scale)
        $destH = [int][Math]::Round($croppedBmp.Height * $scale)
        $destX = [int][Math]::Round(($size - $destW) / 2)
        $destY = [int][Math]::Round(($size - $destH) / 2)

        $g.DrawImage($croppedBmp, $destX, $destY, $destW, $destH)
        $g.Dispose()

        $ms = New-Object System.IO.MemoryStream
        $bmp.Save($ms, [System.Drawing.Imaging.ImageFormat]::Png)
        $bmp.Dispose()
        $pngStreams += $ms
    }
    $croppedBmp.Dispose()

    # Build multi-resolution ICO file binary
    $icoFs = [System.IO.FileStream]::new($IcoPath, [System.IO.FileMode]::Create)
    $bw = New-Object System.IO.BinaryWriter $icoFs

    # ICONDIR
    $bw.Write([UInt16]0) # Reserved
    $bw.Write([UInt16]1) # Type: 1 = Icon
    $bw.Write([UInt16]$sizes.Count) # Number of images

    $headerSize = 6 + ($sizes.Count * 16)
    $currentOffset = $headerSize

    # ICONDIRENTRY for each size
    for ($i = 0; $i -lt $sizes.Count; $i++) {
        $size = $sizes[$i]
        $bytes = $pngStreams[$i].ToArray()

        $w = if ($size -ge 256) { 0 } else { [byte]$size }
        $h = if ($size -ge 256) { 0 } else { [byte]$size }
        $bw.Write([byte]$w)
        $bw.Write([byte]$h)
        $bw.Write([byte]0)   # Color count
        $bw.Write([byte]0)   # Reserved
        $bw.Write([UInt16]1) # Color planes
        $bw.Write([UInt16]32)# Bits per pixel
        $bw.Write([UInt32]$bytes.Length) # Image data size
        $bw.Write([UInt32]$currentOffset) # Offset
        $currentOffset += $bytes.Length
    }

    # Write actual PNG data for each frame
    for ($i = 0; $i -lt $sizes.Count; $i++) {
        $bytes = $pngStreams[$i].ToArray()
        $bw.Write($bytes)
        $pngStreams[$i].Dispose()
    }

    $bw.Flush()
    $bw.Close()
    $icoFs.Close()
}

$pngPath = Join-Path $PSScriptRoot "ZS-logo.png"
$icoPath = Join-Path $PSScriptRoot "ZS-logo.ico"
$posIcoPath = Join-Path $PSScriptRoot "POSBilling-logo.ico"

Convert-PngToMultiIcon -PngPath $pngPath -IcoPath $icoPath
Copy-Item $icoPath $posIcoPath -Force

Write-Host "Perfect 1:1 aspect-ratio multi-resolution icons (256, 128, 64, 48, 32, 16) generated successfully!"
