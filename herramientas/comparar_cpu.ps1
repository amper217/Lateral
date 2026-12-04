# Mide la CPU de Lateral (escondida y abierta) y, si existe, la de la barra anterior para comparar.
# No toca la barra anterior: copia su .exe y su barra.txt a pruebas\cpu_anterior y la prueba ahí, fuera de la pantalla.
#   herramientas\comparar_cpu.ps1 [-Anterior C:\ruta\de\la\barra\anterior]
param([string]$Anterior = '')
$ErrorActionPreference = 'Stop'
$raiz = Split-Path $PSScriptRoot
$exe = Join-Path $raiz 'Lateral_nueva.exe'
if (-not (Test-Path $exe)) { throw 'Compila primero con compilar.ps1' }

if ($Anterior -and (Test-Path (Join-Path $Anterior 'BarraJuegos.exe'))) {
    $copia = Join-Path $raiz 'pruebas\cpu_anterior'
    if (Test-Path $copia) { Remove-Item $copia -Recurse -Force }
    New-Item -ItemType Directory $copia | Out-Null
    Copy-Item (Join-Path $Anterior 'BarraJuegos.exe'), (Join-Path $Anterior 'barra.txt') $copia
    $p = Start-Process (Join-Path $copia 'BarraJuegos.exe') -ArgumentList '--prueba-cpu' -WorkingDirectory $copia -PassThru
    if (-not $p.WaitForExit(60000)) { $p | Stop-Process -Force; throw 'La barra anterior no terminó su prueba' }
    $linea = Get-Content (Join-Path $copia 'log.txt') | Where-Object { $_ -like '*prueba cpu*' } | Select-Object -Last 1
    "Barra anterior: $($linea -replace '^.*: ', '')"
}

$dir = Join-Path $raiz 'pruebas\cpu'
$p = Start-Process $exe -ArgumentList '--prueba-cpu', "`"$dir`"" -PassThru
if (-not $p.WaitForExit(90000)) { $p | Stop-Process -Force; throw 'Lateral no terminó su prueba' }
"Lateral:"
Get-Content (Join-Path $dir 'resultado.txt') | Select-Object -Skip 1 | ForEach-Object { "  $_" }
