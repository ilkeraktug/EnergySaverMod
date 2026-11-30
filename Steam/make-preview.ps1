# Builds About/Preview.png (960x540, the Workshop thumbnail) from the in-game screenshot.
#
#   bash Tests/run-tests.sh demo.preview      -> Tests/Profile/ESTests/shots/preview.png (1280x720)
#   powershell -File Steam/make-preview.ps1   -> About/Preview.png
#
# Takes the middle 960x540 of the shot (no game UI there) and puts the name and versions on a dark band,
# the same look as Storage Item Limiter's preview.
param(
	[string]$Shot = "$PSScriptRoot/../Tests/Profile/ESTests/shots/preview.png",
	[string]$Out = "$PSScriptRoot/../About/Preview.png",
	[string]$Title = "Energy Saver",
	[string]$Subtitle = "RimWorld 1.5 / 1.6 / 1.7",
	[string]$Badge = ""   # e.g. "BIG UPDATE" for a Discord post
)
Add-Type -AssemblyName System.Drawing

$W = 960; $H = 540; $BandTop = 405
$src = [System.Drawing.Image]::FromFile((Resolve-Path $Shot))
$img = New-Object System.Drawing.Bitmap $W, $H
$g = [System.Drawing.Graphics]::FromImage($img)
$g.SmoothingMode = 'AntiAlias'; $g.TextRenderingHint = 'AntiAliasGridFit'; $g.InterpolationMode = 'HighQualityBicubic'

$x0 = [int](($src.Width - $W) / 2); $y0 = [int](($src.Height - $H) / 2)
$g.DrawImage($src, (New-Object System.Drawing.Rectangle 0, 0, $W, $H), (New-Object System.Drawing.Rectangle $x0, $y0, $W, $H), 'Pixel')

$band = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(225, 30, 32, 36))
$g.FillRectangle($band, 0, $BandTop, $W, $H - $BandTop)
$accent = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(255, 246, 196, 54))
$g.FillRectangle($accent, 0, $BandTop, $W, 4)

$white = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(255, 245, 245, 245))
$grey = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(255, 200, 202, 206))
$titleFont = New-Object System.Drawing.Font 'Segoe UI', 40, ([System.Drawing.FontStyle]::Regular), ([System.Drawing.GraphicsUnit]::Point)
$subFont = New-Object System.Drawing.Font 'Segoe UI', 17, ([System.Drawing.FontStyle]::Regular), ([System.Drawing.GraphicsUnit]::Point)
$g.DrawString($Title, $titleFont, $white, 30, ($BandTop + 10))
$g.DrawString($Subtitle, $subFont, $grey, 36, ($BandTop + 82))

if ($Badge) {
	$red = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(240, 200, 40, 40))
	$badgeFont = New-Object System.Drawing.Font 'Segoe UI', 26, ([System.Drawing.FontStyle]::Bold), ([System.Drawing.GraphicsUnit]::Point)
	$size = $g.MeasureString($Badge, $badgeFont)
	# on the band's right, so it covers nothing of the colony
	$bw = [int]$size.Width + 36; $bh = 64; $bx = $W - $bw - 30; $by = $BandTop + [int](($H - $BandTop - $bh) / 2) + 2
	$g.FillRectangle($red, $bx, $by, $bw, $bh)
	$g.DrawString($Badge, $badgeFont, $white, ($bx + 18), ($by + [int](($bh - $size.Height) / 2)))
}

$g.Dispose(); $src.Dispose()
$img.Save((Join-Path (Resolve-Path (Split-Path $Out)) (Split-Path $Out -Leaf)), [System.Drawing.Imaging.ImageFormat]::Png)
$img.Dispose()
Write-Output "wrote $Out"
