# Genera los iconos PNG de Zoriv (favicon, app instalable y Apple) a partir de las mismas coordenadas que
# wwwroot/img/zoriv-icono.svg. Se ejecuta a mano solo si cambia el icono:
#   powershell -File tools/generar-iconos.ps1
# Requiere Windows PowerShell 5.1 (System.Drawing).
param([string]$Destino = (Join-Path $PSScriptRoot '..\src\Finanzas.Api\wwwroot\img'))

Add-Type -AssemblyName System.Drawing

function New-ZorivIcon([int]$size, [string]$path, [bool]$maskable) {
    $bmp = New-Object System.Drawing.Bitmap $size, $size
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
    $g.Clear([System.Drawing.Color]::Transparent)
    $k = $size / 512.0

    # Fondo azul de la marca. Los iconos "maskable" van a sangre (el sistema recorta la forma);
    # los normales llevan esquinas redondeadas (radio 112 de 512, igual que el SVG).
    $azul = New-Object System.Drawing.SolidBrush ([System.Drawing.ColorTranslator]::FromHtml('#0a24a8'))
    if ($maskable) { $g.FillRectangle($azul, 0, 0, $size, $size) }
    else {
        $r = 112 * $k * 2
        $p = New-Object System.Drawing.Drawing2D.GraphicsPath
        $p.AddArc(0, 0, $r, $r, 180, 90); $p.AddArc($size - $r, 0, $r, $r, 270, 90)
        $p.AddArc($size - $r, $size - $r, $r, $r, 0, 90); $p.AddArc(0, $size - $r, $r, $r, 90, 90)
        $p.CloseFigure(); $g.FillPath($azul, $p)
    }

    # La Z, con la misma transformación que el SVG: translate(96 170) scale(0.87). En los "maskable" se reduce
    # un poco más para quedar dentro de la zona segura (círculo del 80 %).
    $escala = if ($maskable) { 0.72 } else { 0.87 }
    $dx = (512 - 370 * $escala) / 2; $dy = (512 - 204 * $escala) / 2
    $pt = { param($x, $y) New-Object System.Drawing.PointF (($dx + $x * $escala) * $k), (($dy + $y * $escala) * $k) }

    $z = @((& $pt 38 4), (& $pt 370 4), (& $pt 177 152), (& $pt 345 152), (& $pt 345 200), (& $pt 3 200), (& $pt 190 53), (& $pt 38 53))
    $g.FillPolygon([System.Drawing.Brushes]::White, [System.Drawing.PointF[]]$z)

    $franja = @((& $pt 285 4), (& $pt 370 4), (& $pt 112 200), (& $pt 28 200))
    $degradado = New-Object System.Drawing.Drawing2D.LinearGradientBrush ($franja[1]), ($franja[3]),
        ([System.Drawing.ColorTranslator]::FromHtml('#7fe3ff')), ([System.Drawing.ColorTranslator]::FromHtml('#3fd1c0'))
    $g.FillPolygon($degradado, [System.Drawing.PointF[]]$franja)

    $bmp.Save($path, [System.Drawing.Imaging.ImageFormat]::Png)
    $g.Dispose(); $bmp.Dispose()
    Write-Output "Creado $path"
}

New-ZorivIcon 192 (Join-Path $Destino 'zoriv-192.png') $false
New-ZorivIcon 512 (Join-Path $Destino 'zoriv-512.png') $false
New-ZorivIcon 180 (Join-Path $Destino 'zoriv-180.png') $true   # Apple pone sus propias esquinas: va a sangre
New-ZorivIcon 512 (Join-Path $Destino 'zoriv-maskable-512.png') $true
