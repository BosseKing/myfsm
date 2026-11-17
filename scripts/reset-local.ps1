<#
.SYNOPSIS
    Remet l'environnement LOCAL à zéro : base PostgreSQL vidée, Redis vidé, boîte Mailpit vidée.

.DESCRIPTION
    1. arrête le conteneur api ;
    2. supprime puis recrée la base (DROP DATABASE ... WITH (FORCE)) ;
    3. FLUSHALL sur Redis (blocages de connexion, sessions révoquées, verrous) ;
    4. supprime tous les e-mails de Mailpit ;
    5. redémarre l'api : migrations + création de l'admin initial (Bootstrap__*).

    Avec -NoApi (API lancée par « dotnet run ») : arrête d'abord ton dotnet run, lance le script,
    puis relance dotnet run (les migrations et l'admin initial sont créés au démarrage).

    Ne touche qu'aux conteneurs du docker-compose local. Ne JAMAIS l'utiliser sur un serveur.

.EXAMPLE
    powershell -ExecutionPolicy Bypass -File scripts/reset-local.ps1
.EXAMPLE
    pwsh scripts/reset-local.ps1 -NoApi
#>
param(
    [switch]$NoApi,
    [string]$ApiUrl = 'http://localhost:8080',
    [string]$MailpitUrl = 'http://localhost:8025'
)

. (Join-Path $PSScriptRoot '_common.ps1')
Set-Location $RepoRoot

$envFile = Read-DotEnv
$db = Get-Setting $envFile 'POSTGRES_DB' 'fsmhub'
$dbUser = Get-Setting $envFile 'POSTGRES_USER' 'fsmhub'

if ($db -notmatch '^[A-Za-z0-9_]+$') { throw "Nom de base inattendu : $db" }

Write-Host '1/5 Arrêt de l''API (conteneur api)'
docker compose stop api | Out-Null

Write-Host '2/5 Démarrage de postgres, redis et mailpit si besoin'
docker compose up -d --wait postgres redis mailpit | Out-Null
if ($LASTEXITCODE -ne 0) { throw 'docker compose up a échoué.' }

Write-Host "3/5 Base « $db » supprimée puis recréée"
docker compose exec -T postgres psql -v ON_ERROR_STOP=1 -U $dbUser -d postgres `
    -c "DROP DATABASE IF EXISTS $db WITH (FORCE);" -c "CREATE DATABASE $db OWNER $dbUser;" | Out-Null
if ($LASTEXITCODE -ne 0) { throw 'Échec de la remise à zéro de PostgreSQL.' }

Write-Host '4/5 Redis vidé, Mailpit vidé'
docker compose exec -T redis redis-cli FLUSHALL | Out-Null
if ($LASTEXITCODE -ne 0) { throw 'Échec de FLUSHALL sur Redis.' }
Invoke-RestMethod -Method Delete -Uri "$MailpitUrl/api/v1/messages" -UseBasicParsing | Out-Null

if ($NoApi) {
    Write-Host '5/5 -NoApi : relance maintenant « dotnet run --project src/Host/FsmHub.Api » (migrations au démarrage).'
    return
}

Write-Host '5/5 Redémarrage de l''API (migrations + admin initial)'
docker compose up -d api | Out-Null
if ($LASTEXITCODE -ne 0) { throw 'docker compose up api a échoué.' }
Wait-ApiHealthy $ApiUrl

$admin = Get-Setting $envFile 'BOOTSTRAP_ADMIN_EMAIL' 'admin@fsmhub.local'
Write-Host ''
Write-Host "Base vide. Seul compte : l'admin initial $admin (mot de passe BOOTSTRAP_ADMIN_PASSWORD du .env, à changer à la 1re connexion)."
Write-Host 'Aucune classe : lance scripts/seed-test-accounts.ps1, ou une synchro EduPage (voir docs/TESTS-MANUELS.md).'
