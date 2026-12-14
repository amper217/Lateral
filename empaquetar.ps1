# Arma el zip para un Release de GitHub y el instalador de un clic, SIN publicar nada.
#   powershell -ExecutionPolicy Bypass -File .\empaquetar.ps1            (firma el zip si encuentra tu llave privada)
#   powershell -ExecutionPolicy Bypass -File .\empaquetar.ps1 -SinFirma  (para probar: no busca la llave)
# Resultado en dist\: Lateral-<versión>.zip (con todo dentro de una carpeta "Lateral\"), su .zip.sig y Lateral-Setup.exe.
# El zip lleva solo lo necesario: Lateral.exe, lateral.ico, LICENSE y un LEEME.txt. Nunca tus apps, ajustes, íconos ni el log.
param([switch]$SinFirma)
$ErrorActionPreference = 'Stop'
$dir  = $PSScriptRoot
$dist = Join-Path $dir 'dist'
$fw   = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319'

# 1. El programa: la versión recién compilada.
$exe = Join-Path $dir 'Lateral_nueva.exe'
if (-not (Test-Path $exe)) { throw 'No encontré Lateral_nueva.exe. Compila primero con compilar.ps1.' }

# 2. La versión sale del propio exe (1.0.0.0 -> 1.0; 1.0.2.0 -> 1.0.2).
$v = [version](Get-Item $exe).VersionInfo.FileVersion
$version = "$($v.Major).$($v.Minor)"
if ($v.Build -gt 0 -or $v.Revision -gt 0) { $version += ".$($v.Build)" }
if ($v.Revision -gt 0) { $version += ".$($v.Revision)" }
"Empaquetando Lateral $version"

# 3. Revisa que esté todo.
$plantilla = Join-Path $dir 'docs\LEEME_paquete.txt'
foreach ($f in 'lateral.ico', 'LICENSE', 'docs\LEEME_paquete.txt', 'Instalador.cs') {
    if (-not (Test-Path (Join-Path $dir $f))) { throw "Falta $f en la carpeta del proyecto." }
}

# 4. Arma dist\Lateral con el contenido (se rehace cada vez).
New-Item -ItemType Directory -Force $dist | Out-Null
$carpeta = Join-Path $dist 'Lateral'
if (Test-Path $carpeta) { Remove-Item $carpeta -Recurse -Force }
New-Item -ItemType Directory $carpeta | Out-Null
Copy-Item $exe (Join-Path $carpeta 'Lateral.exe')
Copy-Item (Join-Path $dir 'lateral.ico'), (Join-Path $dir 'LICENSE') $carpeta
# El LEEME.txt va en UTF-8 con BOM y fin de línea de Windows, para que el Bloc de notas muestre bien los acentos.
$texto = [IO.File]::ReadAllText($plantilla, [Text.Encoding]::UTF8).Replace('{VERSION}', $version)
$texto = ($texto -replace "`r`n", "`n") -replace "`n", "`r`n"
[IO.File]::WriteAllText((Join-Path $carpeta 'LEEME.txt'), $texto, (New-Object Text.UTF8Encoding $true))

# 5. Comprime con ZipArchive (rutas con "/", se abren bien en cualquier programa).
Add-Type -AssemblyName System.IO.Compression, System.IO.Compression.FileSystem
$zip = Join-Path $dist "Lateral-$version.zip"
if (Test-Path $zip) { Remove-Item $zip -Force }
$archivo = [IO.Compression.ZipFile]::Open($zip, 'Create')
try {
    foreach ($f in Get-ChildItem $carpeta -Recurse -File) {
        $nombre = 'Lateral/' + $f.FullName.Substring($carpeta.Length + 1).Replace('\', '/')
        [IO.Compression.ZipFileExtensions]::CreateEntryFromFile($archivo, $f.FullName, $nombre, 'Optimal') | Out-Null
    }
}
finally { $archivo.Dispose() }
Remove-Item $carpeta -Recurse -Force
Write-Host ("Listo: dist\Lateral-$version.zip ({0:N2} MB)" -f ((Get-Item $zip).Length / 1MB)) -ForegroundColor Cyan

# 6. Instalador de un clic: Lateral-Setup.exe con el zip adentro (lo que baja la gente).
$setup = Join-Path $dist 'Lateral-Setup.exe'
& "$fw\csc.exe" /nologo /target:winexe /optimize+ /win32icon:"$dir\lateral.ico" /out:$setup "/resource:$zip,paquete.zip" `
    /r:"$fw\WPF\PresentationFramework.dll" /r:"$fw\WPF\PresentationCore.dll" /r:"$fw\WPF\WindowsBase.dll" /r:"$fw\System.Xaml.dll" `
    /r:"$fw\System.IO.Compression.dll" /r:"$fw\System.IO.Compression.FileSystem.dll" "$dir\Instalador.cs"
if ($LASTEXITCODE) { throw 'No compiló el instalador (Instalador.cs).' }
Write-Host ("Instalador: dist\Lateral-Setup.exe ({0:N2} MB)" -f ((Get-Item $setup).Length / 1MB)) -ForegroundColor Cyan

# 7. Prueba del instalador sin ventanas: instala, actualiza y desinstala en pruebas\instalador (sin accesos ni registro).
$prueba = Join-Path $dir 'pruebas\instalador'
if (Test-Path $prueba) { Remove-Item $prueba -Recurse -Force }
$p = Start-Process $setup -ArgumentList '/probar', "`"$prueba`"" -PassThru -Wait
if ($p.ExitCode -or -not (Test-Path "$prueba\Lateral.exe") -or -not (Test-Path "$prueba\desinstalar.exe")) { throw 'La prueba de instalar falló.' }
Set-Content "$prueba\lateral.txt" 'mis apps'
$p = Start-Process $setup -ArgumentList '/probar', "`"$prueba`"" -PassThru -Wait
if ($p.ExitCode -or -not (Test-Path "$prueba\Lateral_anterior.exe") -or (Get-Content "$prueba\lateral.txt") -ne 'mis apps') { throw 'La prueba de actualizar falló.' }
New-Item -ItemType Directory -Force "$prueba\escritorio\publico" | Out-Null; Set-Content "$prueba\escritorio\Juego.lnk" 'acceso'; Set-Content "$prueba\escritorio\publico\Remoto.lnk" 'acceso'   # uno que Lateral quitó del escritorio
$p = Start-Process $setup -ArgumentList '/probar', "`"$prueba`"", '/desinstalar' -PassThru -Wait
if ($p.ExitCode -or (Test-Path "$prueba\Lateral.exe") -or (Test-Path "$prueba\lateral.txt")) { throw 'La prueba de desinstalar falló.' }
if (-not (Test-Path "$prueba\_escritorio_prueba\Juego.lnk") -or -not (Test-Path "$prueba\_escritorio_prueba\Remoto.lnk") -or (Test-Path "$prueba\escritorio")) { throw 'Al desinstalar no volvieron al escritorio los accesos.' }
New-Item -ItemType Directory -Force (Join-Path $dir 'docs\capturas') | Out-Null
$p = Start-Process $setup -ArgumentList '/vista', "`"$dir\docs\capturas\instalador.png`"" -PassThru -Wait
Write-Host 'Instalador probado: instala, actualiza sin tocar tus apps y desinstala.' -ForegroundColor Cyan

# 8. Firma para la actualización automática (si la llave privada está en esta PC).
if ($SinFirma) { Write-Warning 'Sin firma (-SinFirma): la actualización automática no instalará este zip.'; return }
$firmar = Join-Path $dir 'herramientas\firmar_release.ps1'
$llave = if ($env:LATERAL_LLAVE) { $env:LATERAL_LLAVE } elseif ($env:PIXBEAST_LLAVE) { $env:PIXBEAST_LLAVE } else { Join-Path $env:USERPROFILE '.pixbeast\firma_privada.xml' }
if (Test-Path $llave) {
    & $firmar -Zip $zip -Llave $llave
    Write-Host "Sube al Release: Lateral-Setup.exe, Lateral-$version.zip y Lateral-$version.zip.sig" -ForegroundColor Cyan
} else {
    Write-Warning 'Sin llave privada: el zip no quedó firmado y la actualización automática no lo instalará.'
}
Write-Host 'No se publicó nada.' -ForegroundColor Cyan
