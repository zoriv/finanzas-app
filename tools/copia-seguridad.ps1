# Copia de seguridad de la base de datos de Zoriv en Windows (XAMPP o cualquier MySQL/MariaDB local).
#
#   powershell -File tools/copia-seguridad.ps1                        # copia en .\backups, guarda 30 días
#   powershell -File tools/copia-seguridad.ps1 -Destino D:\Copias -Dias 90
#   powershell -File tools/copia-seguridad.ps1 -Restaurar .\backups\finanzas-20261212-030000.sql.gz
#
# Para que sea automática, prográmala con el Programador de tareas de Windows (una vez al día). Ver docs/DESPLIEGUE.md.
# La contraseña se lee de la variable de entorno MYSQL_PWD (nunca se pasa en la línea de comandos, donde la vería
# cualquier proceso). Con XAMPP recién instalado el usuario root no tiene contraseña y no hace falta definirla.
param(
    [string]$Destino = (Join-Path $PSScriptRoot '..\backups'),
    [int]$Dias = 30,
    [string]$Servidor = 'localhost',
    [int]$Puerto = 3306,
    [string]$Usuario = 'root',
    [string]$BaseDeDatos = 'finanzas',
    [string]$BinMySql = 'C:\xampp\mysql\bin',
    [string]$Restaurar
)
$ErrorActionPreference = 'Stop'

function Find-Tool([string]$nombre) {
    foreach ($n in @("mariadb-$nombre", "mysql$nombre")) {
        $ruta = Join-Path $BinMySql "$n.exe"
        if (Test-Path $ruta) { return $ruta }
        $cmd = Get-Command $n -ErrorAction SilentlyContinue
        if ($cmd) { return $cmd.Source }
    }
    throw "No se encuentra $nombre de MySQL/MariaDB. Indica la carpeta con -BinMySql."
}

$conexion = @("--host=$Servidor", "--port=$Puerto", "--user=$Usuario")

# ---------- Restaurar ----------
if ($Restaurar) {
    $cliente = @((Join-Path $BinMySql 'mariadb.exe'), (Join-Path $BinMySql 'mysql.exe')) | Where-Object { Test-Path $_ } | Select-Object -First 1
    if (-not $cliente) { throw "No se encuentra el cliente mysql en $BinMySql." }
    $respuesta = Read-Host "Se SOBRESCRIBIRÁ la base de datos '$BaseDeDatos' con $Restaurar. Escribe SI para continuar"
    if ($respuesta -ne 'SI') { Write-Output 'Cancelado.'; exit 1 }

    $entrada = [IO.File]::OpenRead((Resolve-Path $Restaurar))
    $gzip = New-Object IO.Compression.GZipStream($entrada, [IO.Compression.CompressionMode]::Decompress)
    $psi = New-Object Diagnostics.ProcessStartInfo $cliente, (($conexion + $BaseDeDatos) -join ' ')
    $psi.UseShellExecute = $false; $psi.RedirectStandardInput = $true
    $p = [Diagnostics.Process]::Start($psi)
    $gzip.CopyTo($p.StandardInput.BaseStream); $p.StandardInput.Close(); $p.WaitForExit()
    $gzip.Dispose(); $entrada.Dispose()
    if ($p.ExitCode -ne 0) { throw "La restauración ha fallado (código $($p.ExitCode))." }
    Write-Output "Base de datos '$BaseDeDatos' restaurada desde $Restaurar."
    exit 0
}

# ---------- Copia ----------
$dump = Find-Tool 'dump'
New-Item -ItemType Directory -Force $Destino | Out-Null
$archivo = Join-Path (Resolve-Path $Destino) ("finanzas-{0:yyyyMMdd-HHmmss}.sql.gz" -f (Get-Date))
$temporal = "$archivo.tmp"

# El volcado se comprime al vuelo con GZip (sin herramientas extra) y se escribe primero en un .tmp:
# así nunca queda una copia a medias con el nombre definitivo.
$psi = New-Object Diagnostics.ProcessStartInfo $dump, (($conexion + '--single-transaction', '--routines', '--triggers', $BaseDeDatos) -join ' ')
$psi.UseShellExecute = $false; $psi.RedirectStandardOutput = $true; $psi.RedirectStandardError = $true
$p = [Diagnostics.Process]::Start($psi)
$lecturaErrores = $p.StandardError.ReadToEndAsync() # en paralelo: si se llenara su búfer, el volcado se bloquearía
$salida = [IO.File]::Create($temporal)
$gzip = New-Object IO.Compression.GZipStream($salida, [IO.Compression.CompressionLevel]::Optimal)
$p.StandardOutput.BaseStream.CopyTo($gzip)
$errores = $lecturaErrores.Result
$p.WaitForExit()
$gzip.Dispose(); $salida.Dispose()

if ($p.ExitCode -ne 0) {
    Remove-Item $temporal -ErrorAction SilentlyContinue
    throw "La copia ha fallado (código $($p.ExitCode)): $errores"
}
Move-Item $temporal $archivo
Write-Output ("Copia creada: {0} ({1:N0} KB)" -f $archivo, ((Get-Item $archivo).Length / 1KB))

# Retención: borra las copias más antiguas que -Dias.
$limite = (Get-Date).AddDays(-$Dias)
Get-ChildItem $Destino -Filter 'finanzas-*.sql.gz' | Where-Object LastWriteTime -lt $limite | ForEach-Object {
    Remove-Item $_.FullName
    Write-Output "Borrada por antigüedad: $($_.Name)"
}
