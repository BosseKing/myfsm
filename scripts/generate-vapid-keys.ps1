<#
.SYNOPSIS
    Génère les clés VAPID des notifications push (P-256) et les ajoute au fichier .env.

.DESCRIPTION
    À lancer UNE SEULE FOIS par environnement. Le script REFUSE d'écraser des clés existantes : changer de clés
    invalide tous les abonnements push (chaque téléphone devrait réactiver les notifications).
    La clé privée est un secret : elle reste dans .env (jamais versionné) ou dans le gestionnaire de secrets de prod.

.EXAMPLE
    powershell -ExecutionPolicy Bypass -File scripts/generate-vapid-keys.ps1
.EXAMPLE
    powershell -ExecutionPolicy Bypass -File scripts/generate-vapid-keys.ps1 -EnvFile .env.production -Subject mailto:contact@fsmhub.tn
#>
param(
    [string]$EnvFile = (Join-Path (Split-Path $PSScriptRoot -Parent) '.env'),
    [string]$Subject = 'mailto:contact@example.com'
)

$ErrorActionPreference = 'Stop'

function ConvertTo-Base64Url([byte[]]$Bytes) {
    return [Convert]::ToBase64String($Bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_')
}

if (Test-Path $EnvFile) {
    $existing = Get-Content -LiteralPath $EnvFile -Encoding UTF8 | Where-Object { $_ -match '^\s*VAPID_(PUBLIC|PRIVATE)_KEY\s*=\s*\S+' }
    if ($existing) {
        throw "Des clés VAPID existent déjà dans $EnvFile : rien n'est modifié. Changer de clés invaliderait tous les abonnements push. Pour vraiment les remplacer, supprimez d'abord les lignes VAPID_* à la main."
    }
}

$key = [System.Security.Cryptography.ECDsa]::Create([System.Security.Cryptography.ECCurve+NamedCurves]::nistP256)
try {
    $p = $key.ExportParameters($true)
    $public = ConvertTo-Base64Url ([byte[]](@(0x04) + $p.Q.X + $p.Q.Y))
    $private = ConvertTo-Base64Url $p.D
}
finally {
    $key.Dispose()
}

$header = "# --- Notifications push (VAPID), générées le $(Get-Date -Format 'yyyy-MM-dd') : ne jamais les changer ---"
$lines = @('', $header,
    "VAPID_PUBLIC_KEY=$public", "VAPID_PRIVATE_KEY=$private", "VAPID_SUBJECT=$Subject")
# Lignes VAPID_* vides éventuelles (copiées de .env.example) : retirées avant l'ajout. UTF-8 sans BOM (lu par Docker Compose).
$kept = @()
if (Test-Path $EnvFile) {
    $kept = @(Get-Content -LiteralPath $EnvFile -Encoding UTF8 | Where-Object { $_ -notmatch '^\s*VAPID_(PUBLIC_KEY|PRIVATE_KEY|SUBJECT)\s*=\s*$' })
}
[System.IO.File]::WriteAllLines((Resolve-Path -LiteralPath (Split-Path $EnvFile -Parent)).Path + '\' + (Split-Path $EnvFile -Leaf),
    [string[]]($kept + $lines), (New-Object System.Text.UTF8Encoding($false)))
Write-Host "Clés VAPID ajoutées à $EnvFile (clé publique : $public)."
Write-Host 'Relancez l''API (docker compose up -d) pour activer le push.'
