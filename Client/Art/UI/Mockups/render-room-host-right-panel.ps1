$ErrorActionPreference = 'Stop'

Add-Type -AssemblyName System.Drawing

$root = (Resolve-Path (Join-Path $PSScriptRoot '..\..\..')).Path
$main = Join-Path $root 'Assets\Game\UI\StartScene\Textures\MainPage'
$art = Join-Path $root 'Art\UI\main_canvas\main_canvas'
$fontPath = Join-Path $root 'Assets\Game\Shared\Fonts\Resources\Fonts\StartFont.ttf'
$output = Join-Path $PSScriptRoot 'room-host-right-panel-concept.png'

function New-RoundedPath([System.Drawing.RectangleF]$rect, [float]$radius) {
    $path = [System.Drawing.Drawing2D.GraphicsPath]::new()
    $diameter = $radius * 2
    $arc = [System.Drawing.RectangleF]::new($rect.X, $rect.Y, $diameter, $diameter)
    $path.AddArc($arc, 180, 90)
    $arc.X = $rect.Right - $diameter
    $path.AddArc($arc, 270, 90)
    $arc.Y = $rect.Bottom - $diameter
    $path.AddArc($arc, 0, 90)
    $arc.X = $rect.X
    $path.AddArc($arc, 90, 90)
    $path.CloseFigure()
    return $path
}

function Fill-Rounded($graphics, $brush, [System.Drawing.RectangleF]$rect, [float]$radius) {
    $path = New-RoundedPath $rect $radius
    $graphics.FillPath($brush, $path)
    $path.Dispose()
}

function Stroke-Rounded($graphics, $pen, [System.Drawing.RectangleF]$rect, [float]$radius) {
    $path = New-RoundedPath $rect $radius
    $graphics.DrawPath($pen, $path)
    $path.Dispose()
}

function Draw-Text($graphics, [string]$text, $font, $brush, [System.Drawing.RectangleF]$rect, [string]$align = 'Near') {
    $format = [System.Drawing.StringFormat]::new()
    $format.LineAlignment = [System.Drawing.StringAlignment]::Center
    $format.Trimming = [System.Drawing.StringTrimming]::EllipsisCharacter
    if ($align -eq 'Center') { $format.Alignment = [System.Drawing.StringAlignment]::Center }
    elseif ($align -eq 'Far') { $format.Alignment = [System.Drawing.StringAlignment]::Far }
    else { $format.Alignment = [System.Drawing.StringAlignment]::Near }
    $graphics.DrawString($text, $font, $brush, $rect, $format)
    $format.Dispose()
}

function Draw-ImageCrop($graphics, $image, [System.Drawing.RectangleF]$dest, [System.Drawing.RectangleF]$src) {
    $graphics.DrawImage($image, $dest, $src, [System.Drawing.GraphicsUnit]::Pixel)
}

function Draw-PaintStroke($graphics, [System.Drawing.Color]$color, [System.Drawing.PointF[]]$points, [float]$width) {
    $pen = [System.Drawing.Pen]::new($color, $width)
    $pen.StartCap = [System.Drawing.Drawing2D.LineCap]::Round
    $pen.EndCap = [System.Drawing.Drawing2D.LineCap]::Round
    $pen.LineJoin = [System.Drawing.Drawing2D.LineJoin]::Round
    $graphics.DrawLines($pen, $points)
    $pen.Dispose()
}

$privateFonts = [System.Drawing.Text.PrivateFontCollection]::new()
$privateFonts.AddFontFile($fontPath)
$family = $privateFonts.Families[0]

$fontTiny = [System.Drawing.Font]::new($family, 18, [System.Drawing.FontStyle]::Regular, [System.Drawing.GraphicsUnit]::Pixel)
$fontSmall = [System.Drawing.Font]::new($family, 25, [System.Drawing.FontStyle]::Regular, [System.Drawing.GraphicsUnit]::Pixel)
$fontBody = [System.Drawing.Font]::new($family, 31, [System.Drawing.FontStyle]::Regular, [System.Drawing.GraphicsUnit]::Pixel)
$fontChoice = [System.Drawing.Font]::new($family, 38, [System.Drawing.FontStyle]::Regular, [System.Drawing.GraphicsUnit]::Pixel)
$fontTitle = [System.Drawing.Font]::new($family, 57, [System.Drawing.FontStyle]::Regular, [System.Drawing.GraphicsUnit]::Pixel)

$background = [System.Drawing.Bitmap]::FromFile((Join-Path $art 'back_ground.png'))
$logo = [System.Drawing.Bitmap]::FromFile((Join-Path $art 'Logo_dog_v2.png'))
$hostImage = [System.Drawing.Bitmap]::FromFile((Join-Path $art 'select_host.png'))
$enter = [System.Drawing.Bitmap]::FromFile((Join-Path $art 'select_enter.png'))
$online = [System.Drawing.Bitmap]::FromFile((Join-Path $art 'select_online.png'))
$config = [System.Drawing.Bitmap]::FromFile((Join-Path $art 'select_config.png'))
$maker = [System.Drawing.Bitmap]::FromFile((Join-Path $art 'select_maker.png'))
$exit = [System.Drawing.Bitmap]::FromFile((Join-Path $art 'select_exit.png'))
$blankSign = [System.Drawing.Bitmap]::FromFile((Join-Path $main 'select_blank_v4.png'))
$easel = [System.Drawing.Bitmap]::FromFile((Join-Path $main 'mainpage_menu_easel_v2.png'))

$canvas = [System.Drawing.Bitmap]::new(1920, 1080, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
$g = [System.Drawing.Graphics]::FromImage($canvas)
$g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
$g.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
$g.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality
$g.TextRenderingHint = [System.Drawing.Text.TextRenderingHint]::AntiAliasGridFit

$g.DrawImage($background, [System.Drawing.Rectangle]::new(0, 0, 1920, 1080))

# Existing title and menu lettering are kept as their original raster assets.
Draw-ImageCrop $g $logo ([System.Drawing.RectangleF]::new(48, 28, 820, 279)) ([System.Drawing.RectangleF]::new(74, 12, 2027, 689))

$menu = @(
    @($hostImage, 205, 392, 620, 142, 56, 114, 2063, 473),
    @($enter, 238, 500, 530, 124, 48, 118, 2063, 481),
    @($online, 225, 604, 565, 123, 48, 136, 2067, 449),
    @($config, 282, 708, 420, 107, 74, 112, 2021, 515),
    @($maker, 286, 800, 430, 104, 76, 128, 2011, 483),
    @($exit, 300, 892, 390, 104, 92, 116, 1979, 489)
)
foreach ($item in $menu) {
    Draw-ImageCrop $g $item[0] ([System.Drawing.RectangleF]::new($item[1], $item[2], $item[3], $item[4])) ([System.Drawing.RectangleF]::new($item[5], $item[6], $item[7], $item[8]))
}

# Right-side artist board: deliberately wide for readability.
$shadow = [System.Drawing.SolidBrush]::new([System.Drawing.Color]::FromArgb(115, 22, 14, 8))
Fill-Rounded $g $shadow ([System.Drawing.RectangleF]::new(884, 58, 974, 974)) 30
$shadow.Dispose()

# Reuse the project's wood sign texture as the board frame.
Draw-ImageCrop $g $blankSign ([System.Drawing.RectangleF]::new(865, 38, 1005, 990)) ([System.Drawing.RectangleF]::new(120, 108, 1930, 500))

# Reuse the blank paper texture from the existing easel asset.
Draw-ImageCrop $g $easel ([System.Drawing.RectangleF]::new(925, 82, 882, 880)) ([System.Drawing.RectangleF]::new(116, 245, 795, 1000))

$ink = [System.Drawing.SolidBrush]::new([System.Drawing.Color]::FromArgb(255, 42, 28, 20))
$mutedInk = [System.Drawing.SolidBrush]::new([System.Drawing.Color]::FromArgb(255, 105, 79, 58))
$redInk = [System.Drawing.Color]::FromArgb(210, 172, 68, 52)
$blueInk = [System.Drawing.Color]::FromArgb(165, 75, 139, 157)
$yellowWash = [System.Drawing.SolidBrush]::new([System.Drawing.Color]::FromArgb(62, 233, 186, 62))
$blueWash = [System.Drawing.SolidBrush]::new([System.Drawing.Color]::FromArgb(45, 76, 154, 176))
$cardBrush = [System.Drawing.SolidBrush]::new([System.Drawing.Color]::FromArgb(185, 246, 239, 218))
$linePen = [System.Drawing.Pen]::new([System.Drawing.Color]::FromArgb(120, 98, 73, 52), 2)
$linePen.DashStyle = [System.Drawing.Drawing2D.DashStyle]::Dash

Draw-Text $g '게임 호스트' $fontSmall $mutedInk ([System.Drawing.RectangleF]::new(985, 110, 360, 42))
Draw-Text $g '방 만들기' $fontTitle $ink ([System.Drawing.RectangleF]::new(980, 145, 470, 78))
Draw-PaintStroke $g $redInk @(
    [System.Drawing.PointF]::new(986, 229),
    [System.Drawing.PointF]::new(1160, 225),
    [System.Drawing.PointF]::new(1370, 231)
) 8

# A loose dog-face doodle in the header.
$doodlePen = [System.Drawing.Pen]::new([System.Drawing.Color]::FromArgb(160, 164, 77, 58), 5)
$doodlePen.StartCap = [System.Drawing.Drawing2D.LineCap]::Round
$doodlePen.EndCap = [System.Drawing.Drawing2D.LineCap]::Round
$g.DrawEllipse($doodlePen, 1662, 126, 58, 50)
$g.DrawArc($doodlePen, 1638, 128, 38, 78, 120, 190)
$g.DrawArc($doodlePen, 1708, 128, 38, 78, 230, 190)
$g.FillEllipse($mutedInk, 1677, 146, 5, 7)
$g.FillEllipse($mutedInk, 1700, 146, 5, 7)
$g.DrawArc($doodlePen, 1681, 152, 20, 15, 15, 150)
$doodlePen.Dispose()

# Room-name strip with a pencil-like underline.
Draw-Text $g '방 이름' $fontBody $ink ([System.Drawing.RectangleF]::new(985, 260, 190, 48))
Fill-Rounded $g $cardBrush ([System.Drawing.RectangleF]::new(985, 310, 740, 72)) 8
Draw-Text $g '친구들과 함께 그려요' $fontBody $mutedInk ([System.Drawing.RectangleF]::new(1010, 314, 640, 62))
$g.DrawLine($linePen, 1012, 370, 1682, 370)
$pencilPen = [System.Drawing.Pen]::new([System.Drawing.Color]::FromArgb(210, 172, 68, 52), 7)
$pencilPen.StartCap = [System.Drawing.Drawing2D.LineCap]::Round
$pencilPen.EndCap = [System.Drawing.Drawing2D.LineCap]::Triangle
$g.DrawLine($pencilPen, 1680, 356, 1720, 330)
$pencilPen.Dispose()

# Fixed four-player information is shown as a rule, not an option.
Draw-Text $g '함께 그릴 친구' $fontBody $ink ([System.Drawing.RectangleF]::new(985, 402, 260, 48))
Draw-Text $g '4명 고정' $fontSmall $mutedInk ([System.Drawing.RectangleF]::new(1580, 404, 150, 40)) 'Far'
$peoplePen = [System.Drawing.Pen]::new([System.Drawing.Color]::FromArgb(210, 57, 39, 27), 4)
for ($i = 0; $i -lt 4; $i++) {
    $px = 1282 + ($i * 72)
    $g.DrawEllipse($peoplePen, $px, 405, 24, 24)
    $g.DrawArc($peoplePen, $px - 5, 432, 34, 29, 190, 160)
}
$peoplePen.Dispose()

# Round cards: 3 rounds selected by a broad yellow paint wash and red check.
Draw-Text $g '라운드 선택' $fontBody $ink ([System.Drawing.RectangleF]::new(985, 480, 250, 48))
Fill-Rounded $g $yellowWash ([System.Drawing.RectangleF]::new(1265, 472, 222, 104)) 14
Fill-Rounded $g $cardBrush ([System.Drawing.RectangleF]::new(1265, 472, 222, 104)) 14
Fill-Rounded $g $cardBrush ([System.Drawing.RectangleF]::new(1503, 472, 222, 104)) 14
Stroke-Rounded $g ([System.Drawing.Pen]::new([System.Drawing.Color]::FromArgb(200, 179, 79, 55), 4)) ([System.Drawing.RectangleF]::new(1265, 472, 222, 104)) 14
Draw-Text $g '3라운드' $fontChoice $ink ([System.Drawing.RectangleF]::new(1284, 476, 170, 56)) 'Center'
Draw-Text $g '기본 · 빠른 한 판' $fontTiny $mutedInk ([System.Drawing.RectangleF]::new(1280, 530, 190, 30)) 'Center'
Draw-Text $g '5라운드' $fontChoice $ink ([System.Drawing.RectangleF]::new(1522, 476, 170, 56)) 'Center'
Draw-Text $g '조금 더 길게' $fontTiny $mutedInk ([System.Drawing.RectangleF]::new(1520, 530, 190, 30)) 'Center'
Draw-PaintStroke $g $redInk @(
    [System.Drawing.PointF]::new(1448, 488),
    [System.Drawing.PointF]::new(1457, 498),
    [System.Drawing.PointF]::new(1475, 478)
) 6

# Visibility cards use a cool paint wash for the selected public room.
Draw-Text $g '공개 여부' $fontBody $ink ([System.Drawing.RectangleF]::new(985, 615, 250, 48))
Fill-Rounded $g $blueWash ([System.Drawing.RectangleF]::new(1265, 604, 222, 104)) 14
Fill-Rounded $g $cardBrush ([System.Drawing.RectangleF]::new(1265, 604, 222, 104)) 14
Fill-Rounded $g $cardBrush ([System.Drawing.RectangleF]::new(1503, 604, 222, 104)) 14
Stroke-Rounded $g ([System.Drawing.Pen]::new([System.Drawing.Color]::FromArgb(200, 67, 126, 145), 4)) ([System.Drawing.RectangleF]::new(1265, 604, 222, 104)) 14
Draw-Text $g '공개' $fontChoice $ink ([System.Drawing.RectangleF]::new(1285, 607, 130, 58)) 'Center'
Draw-Text $g '목록에서 찾아요' $fontTiny $mutedInk ([System.Drawing.RectangleF]::new(1280, 663, 190, 28)) 'Center'
Draw-Text $g '비공개' $fontChoice $ink ([System.Drawing.RectangleF]::new(1518, 607, 170, 58)) 'Center'
Draw-Text $g '초대 코드로 입장' $fontTiny $mutedInk ([System.Drawing.RectangleF]::new(1518, 663, 190, 28)) 'Center'
Draw-PaintStroke $g $blueInk @(
    [System.Drawing.PointF]::new(1439, 626),
    [System.Drawing.PointF]::new(1449, 637),
    [System.Drawing.PointF]::new(1472, 613)
) 6

# Small sketched explanation.
$noteBrush = [System.Drawing.SolidBrush]::new([System.Drawing.Color]::FromArgb(220, 112, 82, 60))
Draw-Text $g '선택한 항목에는 물감 표시가 남습니다' $fontSmall $noteBrush ([System.Drawing.RectangleF]::new(1000, 733, 690, 45)) 'Center'
Draw-PaintStroke $g ([System.Drawing.Color]::FromArgb(120, 205, 146, 54)) @(
    [System.Drawing.PointF]::new(1120, 785),
    [System.Drawing.PointF]::new(1275, 779),
    [System.Drawing.PointF]::new(1440, 784),
    [System.Drawing.PointF]::new(1585, 780)
) 7

# Primary action is a familiar wooden sign, preserving the main-menu language.
Draw-ImageCrop $g $blankSign ([System.Drawing.RectangleF]::new(1135, 805, 520, 148)) ([System.Drawing.RectangleF]::new(120, 108, 1930, 500))
Draw-Text $g '방 만들기  →' $fontChoice $ink ([System.Drawing.RectangleF]::new(1190, 841, 410, 69)) 'Center'

# A compact status tag at the upper-right edge.
Fill-Rounded $g ([System.Drawing.SolidBrush]::new([System.Drawing.Color]::FromArgb(225, 229, 208, 166))) ([System.Drawing.RectangleF]::new(1518, 54, 302, 64)) 8
Draw-Text $g '현재 접속자  1명' $fontSmall $ink ([System.Drawing.RectangleF]::new(1540, 61, 250, 48)) 'Center'

$canvas.Save($output, [System.Drawing.Imaging.ImageFormat]::Png)

$g.Dispose()
$canvas.Dispose()
$background.Dispose()
$logo.Dispose()
$hostImage.Dispose()
$enter.Dispose()
$online.Dispose()
$config.Dispose()
$maker.Dispose()
$exit.Dispose()
$blankSign.Dispose()
$easel.Dispose()
$fontTiny.Dispose()
$fontSmall.Dispose()
$fontBody.Dispose()
$fontChoice.Dispose()
$fontTitle.Dispose()
$privateFonts.Dispose()
$ink.Dispose()
$mutedInk.Dispose()
$yellowWash.Dispose()
$blueWash.Dispose()
$cardBrush.Dispose()
$linePen.Dispose()
$noteBrush.Dispose()

Write-Output $output
