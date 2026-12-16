# Rebuild the multi-size icon using the Windows drawing library.
Add-Type -AssemblyName System.Drawing
$memory = [IO.MemoryStream]::new()
$writer = [IO.BinaryWriter]::new($memory)
$sizes = 16,24,32,48,64,128,256
$writer.Write([int16]0)
$writer.Write([int16]1)
$writer.Write([int16]$sizes.Count)
$offset = 6 + 16*$sizes.Count
$images = [IO.MemoryStream]::new()
foreach ($size in $sizes) {
    $img = [Drawing.Bitmap]::new($size,$size)
    $g = [Drawing.Graphics]::FromImage($img)
    $g.SmoothingMode = 'AntiAlias'
    $g.ScaleTransform($size/64, $size/64)
    $g.FillEllipse([Drawing.SolidBrush]::new([Drawing.Color]::FromArgb(22,21,33)),1,1,62,62)
    $colors = '#58EBE1','#81B7FF','#B495FF','#E78BFC','#FF95A8'
    $heights = 10,24,40,28,12
    for ($j=0;$j -lt 5;$j++) {
        $pen = [Drawing.Pen]::new([Drawing.ColorTranslator]::FromHtml($colors[$j]),6)
        $pen.StartCap = $pen.EndCap = 'Round'
        $g.DrawLine($pen, [float](12+10*$j), [float](32-$heights[$j]/2), [float](12+10*$j), [float](32+$heights[$j]/2))
        $pen.Dispose()
    }
    $png = [IO.MemoryStream]::new()
    $img.Save($png,[Drawing.Imaging.ImageFormat]::Png)
    $writer.Write([byte]($size % 256))
    $writer.Write([byte]($size % 256))
    $writer.Write([int16]0)
    $writer.Write([int16]1)
    $writer.Write([int16]32)
    $writer.Write([int]$png.Length)
    $writer.Write([int]$offset)
    $offset += $png.Length
    $png.WriteTo($images)
    $png.Dispose()
    $g.Dispose()
    $img.Dispose()
}
$images.WriteTo($memory)
[IO.File]::WriteAllBytes((Join-Path $PSScriptRoot 'Rimlight.ico'),$memory.ToArray())
$writer.Dispose()
$images.Dispose()
