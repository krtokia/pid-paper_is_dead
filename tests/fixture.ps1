param([ValidateSet('A','B')] [string]$Job = 'A')
# Synthetic application print through GDI and the installed PS driver.
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
$doc = [Drawing.Printing.PrintDocument]::new()
$doc.PrinterSettings.PrinterName = 'PID-2350'
if (!$doc.PrinterSettings.IsValid) { throw 'Missing PID-2350' }
$doc.DocumentName = "PID-2350 test $Job"
$doc.PrintController = [Drawing.Printing.StandardPrintController]::new()
$doc.DefaultPageSettings.Color = $true
$doc.DefaultPageSettings.Landscape = $Job -eq 'B'
$pages = if ($Job -eq 'A') { 3 } else { 1 }
$script:page = 0
$doc.add_PrintPage({
    param($sender,$eventArgs)
    $script:page++
    $g = $eventArgs.Graphics
    $w = $eventArgs.PageBounds.Width - 235
    $title = [Drawing.Font]::new('Malgun Gothic',23,[Drawing.FontStyle]::Bold)
    $body = [Drawing.Font]::new('Malgun Gothic',13)
    $img = [Drawing.Bitmap]::new(240,100)
    $pen = [Drawing.Pen]::new([Drawing.Color]::LightSlateGray,1)
    try {
        $g.DrawString("PID-2350    /    $Job  $script:page of $pages",$title,[Drawing.Brushes]::MidnightBlue,75,74)
        $g.DrawString("한글과 영문 인쇄 시험   ·   Paper Is Dead",$body,[Drawing.Brushes]::Black,80,150)
        $g.DrawString("보안상의 이유로 정상 출력되었습니다",$body,[Drawing.Brushes]::Teal,80,195)
        $values = @('작업 번호', "USB / $Job-$script:page", '방향', $(if ($Job -eq 'B') { '가로 / Landscape' } else { '세로 / Portrait' }), '인쇄 언어','PostScript')
        foreach ($row in 0..2) {
            $top = 270 + 60*$row
            $g.DrawRectangle($pen,80,$top,$w,60)
            $g.DrawLine($pen,260,$top,260,($top+60))
            $g.DrawString($values[2*$row],$body,[Drawing.Brushes]::MidnightBlue,96,($top+15))
            $g.DrawString($values[2*$row+1],$body,[Drawing.Brushes]::Black,280,($top+15))
        }
        $ig = [Drawing.Graphics]::FromImage($img)
        try {
            $ig.Clear([Drawing.Color]::AliceBlue)
            $ig.FillEllipse([Drawing.Brushes]::Teal,12,12,76,76)
            $ig.FillRectangle([Drawing.Brushes]::OrangeRed,103,16,24,68)
            $ig.FillRectangle([Drawing.Brushes]::MidnightBlue,141,16,(22*$script:page),68)
        } finally { $ig.Dispose() }
        $g.DrawImage($img,80,500,240,100)
        $eventArgs.HasMorePages = $script:page -lt $pages
    } finally { $img.Dispose(); $pen.Dispose(); $title.Dispose(); $body.Dispose() }
})
try { $doc.Print() } finally { $doc.Dispose() }
