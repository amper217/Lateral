# Firma el zip de un Release para la actualización automática de Lateral (la misma llave que Pixbeast).
# Lateral solo instala sola un zip cuya firma (archivo .zip.sig) se hizo con la llave PRIVADA del autor;
# la llave pública va dentro de Actualizador.cs (Actualizador.LlavePublica). Sin la llave privada nadie puede
# publicar una actualización que Lateral acepte, aunque entre a la cuenta de GitHub.
#
# Uso:
#   herramientas\firmar_release.ps1 -CrearLlave            una sola vez: crea la llave y muestra la pública
#   herramientas\firmar_release.ps1 -Zip dist\Lateral-1.0.zip   deja dist\Lateral-1.0.zip.sig
# La llave privada vive fuera del repositorio (por defecto en tu carpeta de usuario\.pixbeast).
# NUNCA la subas ni la compartas, y guarda una copia: si la pierdes, las copias instaladas ya no aceptarán
# actualizaciones automáticas (habría que actualizar a mano una vez con una llave nueva).
param(
    [string]$Zip,
    [switch]$CrearLlave,
    [string]$Llave = $(if ($env:LATERAL_LLAVE) { $env:LATERAL_LLAVE } elseif ($env:PIXBEAST_LLAVE) { $env:PIXBEAST_LLAVE } else { Join-Path $env:USERPROFILE '.pixbeast\firma_privada.xml' })
)
$ErrorActionPreference = 'Stop'

# RSA de 3072 bits, proveedor 24 (sabe SHA-256), llave temporal: no se guarda dentro de Windows.
function New-Rsa {
    $cp = New-Object System.Security.Cryptography.CspParameters 24
    $cp.Flags = [System.Security.Cryptography.CspProviderFlags]::CreateEphemeralKey
    New-Object System.Security.Cryptography.RSACryptoServiceProvider 3072, $cp
}

if ($CrearLlave) {
    if (Test-Path $Llave) { throw "Ya existe $Llave. No la reemplaces: las copias instaladas solo aceptan esa llave." }
    $rsa = New-Rsa
    New-Item -ItemType Directory -Force (Split-Path $Llave) | Out-Null
    [IO.File]::WriteAllText($Llave, $rsa.ToXmlString($true))
    $publica = Join-Path (Split-Path $Llave) 'firma_publica.xml'
    [IO.File]::WriteAllText($publica, $rsa.ToXmlString($false))
    Write-Host "Llave PRIVADA guardada en $Llave" -ForegroundColor Yellow
    Write-Host "Respáldala (por ejemplo en una USB) y nunca la subas ni la compartas." -ForegroundColor Yellow
    Write-Host "Llave pública (va en Actualizador.cs, Actualizador.LlavePublica) guardada en $publica"
    return
}

if (-not $Zip) { throw 'Falta -Zip (o usa -CrearLlave la primera vez).' }
if (-not (Test-Path $Llave)) { throw "No encuentro la llave privada en $Llave. Créala con -CrearLlave o indica -Llave." }
$rsa = New-Rsa
$rsa.FromXmlString([IO.File]::ReadAllText($Llave))
if ($rsa.PublicOnly) { throw "$Llave no es una llave privada." }
$ruta = (Resolve-Path $Zip).Path
$firma = $rsa.SignData([IO.File]::ReadAllBytes($ruta), 'SHA256')
[IO.File]::WriteAllText("$ruta.sig", [Convert]::ToBase64String($firma))
# Comprueba la firma recién hecha con la llave pública, igual que lo hará Lateral.
$pub = New-Rsa
$pub.FromXmlString($rsa.ToXmlString($false))
if (-not $pub.VerifyData([IO.File]::ReadAllBytes($ruta), 'SHA256', $firma)) { throw 'La firma no se pudo comprobar.' }
"firmado: $ruta.sig"
