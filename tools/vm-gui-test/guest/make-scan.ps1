# Draws a page of text into a 300 dpi PNG, a stand-in for a scanned page with no text layer.
param([string]$Out = (Join-Path $PSScriptRoot 'scan.png'))
Add-Type -AssemblyName System.Drawing
$bmp = New-Object Drawing.Bitmap 2550, 3300
$bmp.SetResolution(300, 300)
$g = [Drawing.Graphics]::FromImage($bmp)
$g.Clear([Drawing.Color]::White)
$g.TextRenderingHint = 'AntiAliasGridFit'
$font = New-Object Drawing.Font('Times New Roman', 14)
$lines = @(
    'Invoice number 48213 from Harbor Supply Company',
    'The quick brown fox jumps over the lazy dog.',
    'Payment is due within thirty days of delivery.',
    'Questions about this statement? Call the billing office.'
)
$y = 300
foreach ($line in $lines) { $g.DrawString($line, $font, [Drawing.Brushes]::Black, 300, $y); $y += 150 }
$bmp.Save($Out, [Drawing.Imaging.ImageFormat]::Png)
"saved $Out"
