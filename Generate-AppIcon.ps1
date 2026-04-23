param(
  [string]$InputPath = "ardilla.png",
  [string]$OutputPath = "Assets\AppIcon.ico"
)

Add-Type -AssemblyName System.Drawing

$resolvedInput = (Resolve-Path $InputPath).Path
$resolvedOutput = Join-Path (Resolve-Path ".").Path $OutputPath
$outputDirectory = Split-Path -Path $resolvedOutput -Parent

if (-not (Test-Path $outputDirectory)) {
  New-Item -ItemType Directory -Path $outputDirectory | Out-Null
}

$source = [System.Drawing.Bitmap]::new($resolvedInput)

try {
  $minX = $source.Width
  $minY = $source.Height
  $maxX = -1
  $maxY = -1

  for ($y = 0; $y -lt $source.Height; $y++) {
    for ($x = 0; $x -lt $source.Width; $x++) {
      if ($source.GetPixel($x, $y).A -gt 10) {
        if ($x -lt $minX) { $minX = $x }
        if ($y -lt $minY) { $minY = $y }
        if ($x -gt $maxX) { $maxX = $x }
        if ($y -gt $maxY) { $maxY = $y }
      }
    }
  }

  if ($maxX -lt 0) {
    throw "La imagen no contiene pixeles visibles."
  }

  $contentWidth = $maxX - $minX + 1
  $contentHeight = $maxY - $minY + 1
  $padding = [int][Math]::Ceiling([Math]::Max($contentWidth, $contentHeight) * 0.08)

  $cropX = [Math]::Max(0, $minX - $padding)
  $cropY = [Math]::Max(0, $minY - $padding)
  $cropRight = [Math]::Min($source.Width - 1, $maxX + $padding)
  $cropBottom = [Math]::Min($source.Height - 1, $maxY + $padding)
  $cropWidth = $cropRight - $cropX + 1
  $cropHeight = $cropBottom - $cropY + 1

  $iconSizes = @(16, 20, 24, 32, 40, 48, 64, 128, 256)
  $frames = [System.Collections.Generic.List[byte[]]]::new()

  foreach ($iconSize in $iconSizes) {
    $canvas = [System.Drawing.Bitmap]::new($iconSize, $iconSize, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    try {
      $graphics = [System.Drawing.Graphics]::FromImage($canvas)
      try {
        $graphics.Clear([System.Drawing.Color]::Transparent)
        $graphics.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
        $graphics.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::HighQuality
        $graphics.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality
        $graphics.CompositingQuality = [System.Drawing.Drawing2D.CompositingQuality]::HighQuality

        $graphics.DrawImage(
          $source,
          [System.Drawing.Rectangle]::new(0, 0, $iconSize, $iconSize),
          [System.Drawing.Rectangle]::new($cropX, $cropY, $cropWidth, $cropHeight),
          [System.Drawing.GraphicsUnit]::Pixel
        )

        $memory = [System.IO.MemoryStream]::new()
        try {
          $canvas.Save($memory, [System.Drawing.Imaging.ImageFormat]::Png)
          $frames.Add($memory.ToArray())
        }
        finally {
          $memory.Dispose()
        }
      }
      finally {
        $graphics.Dispose()
      }
    }
    finally {
      $canvas.Dispose()
    }
  }

  $stream = [System.IO.File]::Open($resolvedOutput, [System.IO.FileMode]::Create)
  try {
    $writer = [System.IO.BinaryWriter]::new($stream)
    try {
      $writer.Write([UInt16]0)
      $writer.Write([UInt16]1)
      $writer.Write([UInt16]$frames.Count)

      $offset = 6 + (16 * $frames.Count)
      for ($i = 0; $i -lt $frames.Count; $i++) {
        $size = $iconSizes[$i]
        $frame = $frames[$i]

        $writer.Write([byte]($(if ($size -ge 256) { 0 } else { $size })))
        $writer.Write([byte]($(if ($size -ge 256) { 0 } else { $size })))
        $writer.Write([byte]0)
        $writer.Write([byte]0)
        $writer.Write([UInt16]1)
        $writer.Write([UInt16]32)
        $writer.Write([UInt32]$frame.Length)
        $writer.Write([UInt32]$offset)
        $offset += $frame.Length
      }

      foreach ($frame in $frames) {
        $writer.Write($frame)
      }
    }
    finally {
      $writer.Dispose()
    }
  }
  finally {
    $stream.Dispose()
  }
}
finally {
  $source.Dispose()
}
