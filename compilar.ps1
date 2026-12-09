# Compila Lateral a Lateral_nueva.exe SIN tocar la Lateral que esté corriendo.
#   .\compilar.ps1           compila y genera las vistas previas en vista\
#   .\compilar.ps1 -Prueba   además corre las pruebas sin ventanas (datos e íconos) en pruebas\
param([switch]$Prueba)
$ErrorActionPreference = 'Stop'
$dir = $PSScriptRoot
$fw  = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319'
$out = "$dir\Lateral_nueva.exe"
$refs = @("/r:$fw\WPF\PresentationFramework.dll", "/r:$fw\WPF\UIAutomationClient.dll", "/r:$fw\WPF\UIAutomationTypes.dll", "/r:$fw\WPF\PresentationCore.dll", "/r:$fw\WPF\WindowsBase.dll", "/r:$fw\System.Xaml.dll",
          "/r:$fw\System.IO.Compression.dll", "/r:$fw\System.IO.Compression.FileSystem.dll",
          # El vidrio usa el compositor de Windows (WinRT).
          "/r:$fw\System.Runtime.dll", "/r:$fw\System.Runtime.WindowsRuntime.dll", "/r:$fw\System.Runtime.InteropServices.WindowsRuntime.dll",
          "/r:$fw\System.Numerics.dll", "/r:$fw\System.Numerics.Vectors.dll",
          "/r:$env:WINDIR\System32\WinMetadata\Windows.UI.winmd", "/r:$env:WINDIR\System32\WinMetadata\Windows.Foundation.winmd",
          "/r:$env:WINDIR\System32\WinMetadata\Windows.Graphics.winmd", "/r:$env:WINDIR\System32\WinMetadata\Windows.System.winmd", "/r:$env:WINDIR\System32\WinMetadata\Windows.Media.winmd", "/r:$env:WINDIR\System32\WinMetadata\Windows.Storage.winmd")
$fuentes = Get-ChildItem "$dir\*.cs" | Where-Object Name -ne 'Instalador.cs' | ForEach-Object FullName
# Las texturas y los stickers van dentro del programa: arte\texturas\madera.jpg -> "texturas.madera.jpg".
$recursos = Get-ChildItem "$dir\arte" -Recurse -File -Include *.jpg, *.png | ForEach-Object { "/resource:$($_.FullName),$($_.FullName.Substring($dir.Length + 6).Replace('\', '.'))" }

# El ícono se dibuja con el propio programa: la primera vez se compila sin ícono para poder hacerlo.
if (-not (Test-Path "$dir\lateral.ico")) {
    & "$fw\csc.exe" /nologo /target:winexe /out:"$dir\lateral_icono.exe" @refs @fuentes
    if ($LASTEXITCODE) { throw 'No compiló: revisa los errores de arriba.' }
    $p = Start-Process "$dir\lateral_icono.exe" -ArgumentList '--hacer-icono', "`"$dir\lateral.ico`"" -PassThru -Wait
    Remove-Item "$dir\lateral_icono.exe"
    if (-not (Test-Path "$dir\lateral.ico")) { throw 'No se pudo dibujar lateral.ico' }
}

& "$fw\csc.exe" /nologo /target:winexe /optimize+ /win32icon:"$dir\lateral.ico" /out:$out @refs @recursos @fuentes
if ($LASTEXITCODE) { throw 'No compiló: revisa los errores de arriba.' }

$p = Start-Process $out -ArgumentList '--vista', "`"$dir\vista`"" -PassThru -Wait
if ($p.ExitCode) { throw "La vista previa falló (código $($p.ExitCode)): revisa vista\resultado.txt" }

# Las capturas del README salen de las vistas.
New-Item -ItemType Directory -Force "$dir\docs\capturas" | Out-Null
foreach ($n in 'rgb', 'otras', 'ajustes_es', 'ajustes_en', 'cristal', 'claro', 'cristal_oscuro', 'cristal_blanco', 'aurora', 'muelle', 'horizontal', 'materiales') { Copy-Item "$dir\vista\vista_$n.png" "$dir\docs\capturas\$n.png" -Force }

if ($Prueba) {
    foreach ($caso in 'datos', 'iconos', 'barra') {
        $p = Start-Process $out -ArgumentList "--prueba-$caso", "`"$dir\pruebas\$caso`"" -PassThru
        if (-not $p.WaitForExit(120000)) { $p | Stop-Process -Force; throw "La prueba de $caso no terminó" }
        Get-Content "$dir\pruebas\$caso\resultado.txt" | Select-Object -First 1
        if ($p.ExitCode) { Get-Content "$dir\pruebas\$caso\resultado.txt" | Where-Object { $_ -like 'FALLA*' }; throw "Falló la prueba de $caso" }
    }
}

$v = (Get-Item $out).VersionInfo.FileVersion
Write-Host "`nCompilada Lateral_nueva.exe (versión $v). Vistas en $dir\vista\" -ForegroundColor Cyan
