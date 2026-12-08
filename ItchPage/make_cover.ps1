param([string]$Root = "D:\Project\Rustfall", [string]$Out = "D:\Project\Rustfall\ItchPage\cover_630x500.png", [int]$Scale = 2)
Add-Type -AssemblyName System.Drawing
$ErrorActionPreference = "Stop"
$W = 630; $H = 500
$S = $Scale
$bmp = New-Object System.Drawing.Bitmap ($W*$S), ($H*$S)
$g = [System.Drawing.Graphics]::FromImage($bmp)
$g.SmoothingMode = "AntiAlias"; $g.InterpolationMode = "HighQualityBicubic"; $g.TextRenderingHint = "AntiAliasGridFit"
$g.ScaleTransform($S, $S)
$rnd = New-Object System.Random 7
$art = Join-Path $Root "Assets\Art\Kenney"
function Img($p) { [System.Drawing.Image]::FromFile((Join-Path $art $p)) }
function C($a,$r,$gg,$b) { [System.Drawing.Color]::FromArgb($a,$r,$gg,$b) }
function Brush($c) { New-Object System.Drawing.SolidBrush $c }
function Glow($x,$y,$rad,$col,$alpha) {
    $path = New-Object System.Drawing.Drawing2D.GraphicsPath
    $path.AddEllipse($x-$rad,$y-$rad,2*$rad,2*$rad)
    $pb = New-Object System.Drawing.Drawing2D.PathGradientBrush $path
    $pb.CenterColor = [System.Drawing.Color]::FromArgb($alpha,$col.R,$col.G,$col.B)
    $pb.SurroundColors = @([System.Drawing.Color]::FromArgb(0,$col.R,$col.G,$col.B))
    $g.FillPath($pb,$path)
}
function DrawImg($img,$x,$y,$w,$h,$rot,$alpha,$tr=1,$tgc=1,$tb=1) {
    $st = $g.Save()
    $g.TranslateTransform($x,$y); $g.RotateTransform($rot)
    $ia = New-Object System.Drawing.Imaging.ImageAttributes
    $cm = New-Object System.Drawing.Imaging.ColorMatrix
    $cm.Matrix33 = $alpha; $cm.Matrix00 = $tr; $cm.Matrix11 = $tgc; $cm.Matrix22 = $tb
    $ia.SetColorMatrix($cm)
    $rect = New-Object System.Drawing.Rectangle ([int](-$w/2)), ([int](-$h/2)), ([int]$w), ([int]$h)
    $g.DrawImage($img, $rect, 0, 0, $img.Width, $img.Height, [System.Drawing.GraphicsUnit]::Pixel, $ia)
    $g.Restore($st)
}

# ---------- nền: gạch rỉ sét tối ----------
$tile = Img "SciFiRTS\Tile\scifiTile_41.png"
$ts = 56
for ($y=0; $y -lt $H; $y+=$ts) { for ($x=0; $x -lt $W; $x+=$ts) { $g.DrawImage($tile,$x,$y,$ts,$ts) } }
$g.FillRectangle((Brush (C 150 25 18 30)),0,0,$W,$H)

# đá, vật trang trí
foreach ($n in @("02","05","08","10","12","14")) {
    $im = Img "SciFiRTS\Environment\scifiEnvironment_$n.png"
    for ($k=0;$k -lt 2;$k++){
        $x = $rnd.Next(10,$W-10); $y = $rnd.Next(150,$H-10)
        DrawImg $im $x $y 46 46 ($rnd.Next(0,360)) 0.85
    }
}
$pod = Img "SciFiRTS\Structure\scifiStructure_07.png"
DrawImg $pod 70 420 92 92 -12 1.0

# ---------- quầng tối viền ----------
$vp = New-Object System.Drawing.Drawing2D.GraphicsPath
$vp.AddEllipse(-160,-120,$W+320,$H+240)
$vb = New-Object System.Drawing.Drawing2D.PathGradientBrush $vp
$vb.CenterColor = C 0 0 0 0
$vb.SurroundColors = @((C 235 8 4 14))
$vb.CenterPoint = New-Object System.Drawing.PointF 315, 300
$blend = New-Object System.Drawing.Drawing2D.Blend 3
$blend.Factors = [single[]]@(0,0.35,1); $blend.Positions = [single[]]@(0,0.45,1)
$vb.Blend = $blend
$g.FillRectangle($vb,0,0,$W,$H)

$px = 300; $py = 318   # vị trí robot

# ---------- quái bọ tím ----------
function Bug($x,$y,$s,$ang,$body,$elite) {
    $st = $g.Save(); $g.TranslateTransform($x,$y); $g.RotateTransform($ang); $g.ScaleTransform($s,$s)
    $out = Brush (C 255 ([int]($body.R*0.4)) ([int]($body.G*0.4)) ([int]($body.B*0.4)))
    $pen = New-Object System.Drawing.Pen ((C 255 ([int]($body.R*0.4)) ([int]($body.G*0.4)) ([int]($body.B*0.4)))), 3
    foreach ($lx in @(-6,0,6)) { $g.DrawLine($pen,$lx,-8,$lx-4,-17); $g.DrawLine($pen,$lx,8,$lx-4,17) }
    $g.FillEllipse($out,-14,-11,28,22)
    $g.FillEllipse((Brush $body),-12,-9,24,18)
    $g.FillEllipse((Brush (C 70 255 255 255)),-8,-7,10,5)
    $g.DrawLine((New-Object System.Drawing.Pen $out.Color,1.5),-12,0,8,0)
    $g.FillEllipse($out,7,-7,11,14)
    $g.FillEllipse((Brush (C 255 255 70 50)),11,-5,4,4); $g.FillEllipse((Brush (C 255 255 70 50)),11,1,4,4)
    $g.DrawLine($pen,16,-5,22,-8); $g.DrawLine($pen,16,5,22,8)
    $g.Restore($st)
}
$purple = C 255 150 90 210; $green = C 255 110 200 90; $red = C 255 210 80 70
for ($i=0;$i -lt 46;$i++) {
    $a = $rnd.NextDouble()*[Math]::PI*2
    $d = 120 + $rnd.NextDouble()*260
    $x = $px + [Math]::Cos($a)*$d*1.25; $y = $py + [Math]::Sin($a)*$d*0.9
    if ($y -lt 165 -and [Math]::Abs($x-$W/2) -lt 250) { continue }   # chừa chỗ cho tiêu đề
    $ang = [Math]::Atan2($py-$y,$px-$x)*180/[Math]::PI
    $col = @($purple,$purple,$purple,$green,$red)[$rnd.Next(0,5)]
    Bug $x $y (0.8+$rnd.NextDouble()*0.5) $ang $col $false
}

# ---------- tinh anh + vòng đạn hồng ----------
$ex = 505; $ey = 255
$wp = New-Object System.Drawing.Pen ((C 170 255 80 160)), 2.5
$wp.DashStyle = "Dash"
$g.DrawEllipse($wp,$ex-70,$ey-70,140,140)
Glow $ex $ey 70 (C 255 255 60 150) 90
Bug $ex $ey 2.3 200 (C 255 200 60 140) $true
for ($k=0;$k -lt 16;$k++) {
    $a = $k/16*[Math]::PI*2
    $bx = $ex + [Math]::Cos($a)*92; $by = $ey + [Math]::Sin($a)*92
    Glow $bx $by 13 (C 255 255 70 170) 200
    $g.FillEllipse((Brush (C 255 255 220 240)),$bx-4,$by-4,8,8)
}

# ---------- vũ khí: tia laser + nổ + cưa ----------
$beamAng = -152
$st = $g.Save(); $g.TranslateTransform($px,$py); $g.RotateTransform($beamAng)
$lg = New-Object System.Drawing.Drawing2D.LinearGradientBrush (New-Object System.Drawing.PointF 0,0), (New-Object System.Drawing.PointF 241,0), (C 230 120 240 255), (C 0 120 240 255)
$g.FillRectangle($lg,10,-11,230,22)
$lg2 = New-Object System.Drawing.Drawing2D.LinearGradientBrush (New-Object System.Drawing.PointF 0,0), (New-Object System.Drawing.PointF 241,0), (C 255 255 255 255), (C 0 255 255 255)
$g.FillRectangle($lg2,10,-4,230,8)
$g.Restore($st)
foreach ($e in @(@(150,250,46),@(430,430,40),@(205,455,30),@(560,405,34))) {
    Glow $e[0] $e[1] $e[2] (C 255 255 150 40) 230
    Glow $e[0] $e[1] ($e[2]*0.5) (C 255 255 240 180) 255
}
for ($k=0;$k -lt 3;$k++) {
    $a = $k/3*[Math]::PI*2 + 0.4
    $sx = $px + [Math]::Cos($a)*72; $sy = $py + [Math]::Sin($a)*60
    Glow $sx $sy 20 (C 255 120 230 255) 150
    $st = $g.Save(); $g.TranslateTransform($sx,$sy); $g.RotateTransform($k*25)
    $pts = @(); for ($t=0;$t -lt 16;$t++){ $r = if($t%2){9}else{14}; $aa=$t/16*[Math]::PI*2; $pts += New-Object System.Drawing.PointF ([single]([Math]::Cos($aa)*$r)),([single]([Math]::Sin($aa)*$r)) }
    $g.FillPolygon((Brush (C 255 210 235 245)),[System.Drawing.PointF[]]$pts)
    $g.FillEllipse((Brush (C 255 60 80 100)),-4,-4,8,8)
    $g.Restore($st)
}
# đạn plasma
foreach ($b in @(@(370,300),@(400,290),@(250,360),@(330,380))) {
    Glow $b[0] $b[1] 11 (C 255 120 240 255) 220
    $g.FillEllipse((Brush (C 255 230 255 255)),$b[0]-3,$b[1]-3,6,6)
}

# ---------- robot ----------
Glow $px $py 70 (C 255 80 200 255) 120
$robot = Img "Robots\robot_3Dblue.png"
DrawImg $robot $px $py 84 84 -28 1.0 0.62 0.92 1.15
$ring = New-Object System.Drawing.Pen ((C 160 140 230 255)), 2
$g.DrawEllipse($ring,$px-50,$py-50,100,100)

# ---------- năng lượng ----------
for ($i=0;$i -lt 14;$i++) {
    $x = $rnd.Next(60,$W-60); $y = $rnd.Next(200,$H-20)
    Glow $x $y 9 (C 255 90 255 160) 200
    $st = $g.Save(); $g.TranslateTransform($x,$y); $g.RotateTransform(45)
    $g.FillRectangle((Brush (C 255 160 255 200)),-3,-3,6,6); $g.Restore($st)
}

# ---------- tiêu đề ----------
$top = New-Object System.Drawing.Drawing2D.LinearGradientBrush (New-Object System.Drawing.Point 0,0), (New-Object System.Drawing.Point 0,170), (C 235 6 3 12), (C 0 6 3 12)
$g.FillRectangle($top,0,0,$W,170)
$pfc = New-Object System.Drawing.Text.PrivateFontCollection
$pfc.AddFontFile((Join-Path $Root "Assets\Art\KenneyUI\Font\Kenney Future.ttf"))
$pfc.AddFontFile((Join-Path $Root "Assets\Art\KenneyUI\Font\Kenney Future Narrow.ttf"))
$fam = $pfc.Families | Where-Object { $_.Name -notmatch "Narrow" } | Select-Object -First 1
$famN = $pfc.Families | Where-Object { $_.Name -match "Narrow" } | Select-Object -First 1
$sf = New-Object System.Drawing.StringFormat; $sf.Alignment = "Center"; $sf.FormatFlags = "NoWrap"
function TextPath($txt,$fm,$size,$y) {
    $p = New-Object System.Drawing.Drawing2D.GraphicsPath
    $p.AddString($txt,$fm,0,$size,(New-Object System.Drawing.RectangleF -100,$y,($W+200),200),$sf)
    return $p
}
$tp = TextPath "RUSTFALL" $fam 76 30
$gb = $tp.GetBounds()
Glow ($W/2) ($gb.Y+$gb.Height/2) 260 (C 255 255 120 30) 70
$sh = $tp.Clone(); $m = New-Object System.Drawing.Drawing2D.Matrix; $m.Translate(0,6); $sh.Transform($m)
$g.FillPath((Brush (C 255 40 12 6)),$sh)
$op = New-Object System.Drawing.Pen ((C 255 45 14 8)), 9; $op.LineJoin = "Round"
$g.DrawPath($op,$tp)
$tg = New-Object System.Drawing.Drawing2D.LinearGradientBrush (New-Object System.Drawing.PointF 0,$gb.Y), (New-Object System.Drawing.PointF 0,($gb.Y+$gb.Height)), (C 255 255 228 140), (C 255 235 92 30)
$g.FillPath($tg,$tp)
$hp = New-Object System.Drawing.Pen ((C 120 255 255 255)), 1.5
$g.DrawPath($hp,$tp)

$sub = TextPath "SURVIVE 15 MINUTES" $famN 26 ($gb.Y+$gb.Height+14)
$op2 = New-Object System.Drawing.Pen ((C 255 10 6 20)), 6; $op2.LineJoin = "Round"
$g.DrawPath($op2,$sub)
$g.FillPath((Brush (C 255 150 235 255)),$sub)

$g.Dispose()
New-Item -ItemType Directory -Force (Split-Path $Out) | Out-Null
$final = New-Object System.Drawing.Bitmap $W, $H
$g2 = [System.Drawing.Graphics]::FromImage($final)
$g2.InterpolationMode = "HighQualityBicubic"
$g2.DrawImage($bmp,0,0,$W,$H)
$g2.Dispose()
$final.Save($Out,[System.Drawing.Imaging.ImageFormat]::Png)
"saved $Out"
