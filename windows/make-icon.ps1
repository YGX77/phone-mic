param([string]$Out)
Add-Type -AssemblyName System.Drawing
$pngs = foreach ($s in 16, 24, 32, 48, 64, 256) {
    $b = New-Object Drawing.Bitmap $s, $s
    $g = [Drawing.Graphics]::FromImage($b)
    $g.SmoothingMode = 'AntiAlias'
    $g.ScaleTransform($s / 64, $s / 64)
    $teal = New-Object Drawing.SolidBrush ([Drawing.Color]::FromArgb(15, 118, 110))
    $g.FillEllipse($teal, 1, 1, 62, 62)
    $w = [Drawing.Brushes]::White
    $g.FillEllipse($w, 25, 13, 14, 14); $g.FillRectangle($w, 25, 20, 14, 12); $g.FillEllipse($w, 25, 25, 14, 14)
    $p = New-Object Drawing.Pen ([Drawing.Color]::White), 4
    $g.DrawArc($p, 19, 19, 26, 26, 0, 180)
    $g.DrawLine($p, 32, 45, 32, 52)
    $g.Dispose()
    $m = New-Object IO.MemoryStream
    $b.Save($m, [Drawing.Imaging.ImageFormat]::Png); $b.Dispose()
    , @($s, $m.ToArray())
}
$f = New-Object IO.BinaryWriter ([IO.File]::Create($Out))
$f.Write([uint16]0); $f.Write([uint16]1); $f.Write([uint16]$pngs.Count)
$at = 6 + 16 * $pngs.Count
foreach ($i in $pngs) {
    $d = [byte]($i[0] % 256)
    $f.Write($d); $f.Write($d); $f.Write([uint16]0); $f.Write([uint16]1); $f.Write([uint16]32)
    $f.Write([uint32]$i[1].Length); $f.Write([uint32]$at); $at += $i[1].Length
}
foreach ($i in $pngs) { $f.Write([byte[]]$i[1]) }
$f.Close()
