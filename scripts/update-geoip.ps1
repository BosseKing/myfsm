# Télécharge (ou met à jour) la base « adresse IP → pays » DB-IP Lite, gratuite, licence CC BY 4.0 :
# « IP Geolocation by DB-IP » (https://db-ip.com). Elle est lue localement par l'API : aucune visite n'est envoyée
# à un service en ligne. À lancer une fois par mois, puis : docker compose restart api
#   powershell -File scripts/update-geoip.ps1
$ErrorActionPreference = "Stop"
$dir = Join-Path $PSScriptRoot "..\data\geoip"
New-Item -ItemType Directory -Force $dir | Out-Null
$target = Join-Path $dir "dbip-country-lite.mmdb"
$gz = Join-Path $dir "dbip-country-lite.mmdb.gz"

foreach ($month in @((Get-Date), (Get-Date).AddMonths(-1))) {
    $url = "https://download.db-ip.com/free/dbip-country-lite-$($month.ToString('yyyy-MM')).mmdb.gz"
    try {
        Invoke-WebRequest -Uri $url -OutFile $gz -UseBasicParsing
        break
    } catch {
        Write-Host "Pas encore publiée : $url"
    }
}
if (-not (Test-Path $gz)) { throw "Téléchargement impossible." }

$in = [IO.File]::OpenRead($gz)
$out = [IO.File]::Create("$target.tmp")
$zip = New-Object IO.Compression.GZipStream($in, [IO.Compression.CompressionMode]::Decompress)
$zip.CopyTo($out)
$zip.Dispose(); $out.Dispose(); $in.Dispose()
Move-Item -Force "$target.tmp" $target
Remove-Item $gz
Write-Host "Base IP → pays à jour : $target"
