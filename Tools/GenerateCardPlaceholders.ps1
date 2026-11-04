$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
$output = Join-Path $PSScriptRoot '../Assets/Art/Cards/Placeholders'
[System.IO.Directory]::CreateDirectory($output) | Out-Null
$categories = @(
    @('Normal', '일반', '#3C9EAD'),
    @('Trap', '함정', '#D36B57'),
    @('Counter', '카운터', '#698EE5'),
    @('Wild', '와일드', '#AD7CDD')
)
$ink = [System.Drawing.ColorTranslator]::FromHtml('#182330')
$paper = [System.Drawing.ColorTranslator]::FromHtml('#F3EEE3')
foreach ($category in $categories) {
    $accent = [System.Drawing.ColorTranslator]::FromHtml($category[2])
    foreach ($side in @('Front', 'Back')) {
        $bitmap = [System.Drawing.Bitmap]::new(716, 1000)
        $g = [System.Drawing.Graphics]::FromImage($bitmap)
        $g.SmoothingMode = 'AntiAlias'
        $g.TextRenderingHint = 'AntiAliasGridFit'
        $g.Clear($ink)
        $pen = [System.Drawing.Pen]::new($accent, 5)
        $brush = [System.Drawing.SolidBrush]::new($accent)
        $light = [System.Drawing.SolidBrush]::new($paper)
        $dark = [System.Drawing.SolidBrush]::new($ink)
        $font = [System.Drawing.Font]::new('Malgun Gothic', 25, [System.Drawing.FontStyle]::Bold)
        $small = [System.Drawing.Font]::new('Segoe UI', 13)
        $format = [System.Drawing.StringFormat]::new()
        $format.Alignment = 'Center'
        $format.LineAlignment = 'Center'
        $g.DrawRectangle($pen, 15, 15, 686, 970)
        if ($side -eq 'Front') {
            $g.FillRectangle($light, 30, 30, 656, 130)
            $g.FillRectangle($brush, 30, 170, 656, 54)
            $g.DrawString($category[1], $font, $dark, [System.Drawing.RectangleF]::new(30, 170, 656, 54), $format)
            $g.DrawRectangle($pen, 32, 238, 652, 368)
            $g.FillRectangle($light, 30, 622, 656, 312)
            $g.DrawString('PROJECT FALLEN  /  ' + $category[0].ToUpper(), $small, $brush, [System.Drawing.RectangleF]::new(30, 942, 656, 40), $format)
        } else {
            $pen.Width = 2
            for ($i = -1000; $i -lt 1000; $i += 64) { $g.DrawLine($pen, $i, 35, ($i + 930), 965) }
            $g.FillRectangle($dark, 80, 290, 556, 420)
            $pen.Width = 5
            $g.DrawRectangle($pen, 80, 290, 556, 420)
            $g.DrawRectangle($pen, 96, 306, 524, 388)
            $g.DrawString('PROJECT', $small, $light, [System.Drawing.RectangleF]::new(100, 355, 516, 70), $format)
            $large = [System.Drawing.Font]::new('Segoe UI', 54, [System.Drawing.FontStyle]::Bold)
            $g.DrawString('FALLEN', $large, $light, [System.Drawing.RectangleF]::new(100, 420, 516, 120), $format)
            $g.DrawString($category[1], $font, $brush, [System.Drawing.RectangleF]::new(100, 565, 516, 70), $format)
            $large.Dispose()
        }
        $bitmap.Save((Join-Path $output ($category[0] + $side + '.png')), [System.Drawing.Imaging.ImageFormat]::Png)
        $format.Dispose(); $font.Dispose(); $small.Dispose(); $pen.Dispose()
        $brush.Dispose(); $light.Dispose(); $dark.Dispose(); $g.Dispose(); $bitmap.Dispose()
    }
}
