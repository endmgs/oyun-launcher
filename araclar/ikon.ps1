# Launcher simgesini cizer: sonunda isik gorunen bir koridor.
Add-Type -AssemblyName System.Drawing
$cikis = Join-Path (Split-Path $PSScriptRoot) 'src\ikon.ico'
$pngler = foreach ($n in 16, 24, 32, 48, 64, 256) {
    $b = New-Object Drawing.Bitmap $n, $n
    $g = [Drawing.Graphics]::FromImage($b); $g.SmoothingMode = 'AntiAlias'; $g.ScaleTransform($n / 100, $n / 100)
    function Cokgen($renk, [single[]]$k) {
        $p = for ($i = 0; $i -lt $k.Count; $i += 2) { New-Object Drawing.PointF $k[$i], $k[$i + 1] }
        $f = New-Object Drawing.SolidBrush ([Drawing.ColorTranslator]::FromHtml($renk)); $g.FillPolygon($f, [Drawing.PointF[]]$p); $f.Dispose()
    }
    Cokgen '#2A0807' 0,0, 100,0, 66,30, 34,30        # tavan
    Cokgen '#C41A12' 0,0, 34,30, 34,74, 0,100        # sol duvar
    Cokgen '#7E100B' 100,0, 100,100, 66,74, 66,30    # sag duvar
    Cokgen '#3D0B08' 0,100, 34,74, 66,74, 100,100    # zemin
    Cokgen '#F4E9DF' 34,30, 66,30, 66,74, 34,74      # kapi
    $m = New-Object IO.MemoryStream; $b.Save($m, [Drawing.Imaging.ImageFormat]::Png); $g.Dispose(); $b.Dispose()
    , @($n, $m.ToArray())
}
$a = New-Object IO.MemoryStream; $w = New-Object IO.BinaryWriter $a
$w.Write([uint16]0); $w.Write([uint16]1); $w.Write([uint16]$pngler.Count)
$yer = 6 + 16 * $pngler.Count
foreach ($p in $pngler) {
    $w.Write([byte]($p[0] % 256)); $w.Write([byte]($p[0] % 256)); $w.Write([uint16]0); $w.Write([uint16]1); $w.Write([uint16]32)
    $w.Write([uint32]$p[1].Length); $w.Write([uint32]$yer); $yer += $p[1].Length
}
foreach ($p in $pngler) { $w.Write([byte[]]$p[1]) }
[IO.File]::WriteAllBytes($cikis, $a.ToArray())
