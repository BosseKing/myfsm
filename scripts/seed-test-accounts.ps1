<#
.SYNOPSIS
    Crée les classes et les comptes de test, en passant UNIQUEMENT par l'API publique et Mailpit
    (mêmes chemins que l'utilisateur : inscription, code reçu par e-mail, invitation...).

.DESCRIPTION
    Classes importées (année EduPage 2026, mêmes identifiants qu'EduPage : une synchro EduPage
    réelle ensuite les retrouve telles quelles) :
        LEEA1ATD1TP1, LEEA1ATD1TP2, LEEA1ATD2TP3, MPSD1-pinfo, MPSD1-pmaths

    Comptes (mot de passe commun : -Password, par défaut Test-1234) :
        etudiant.nonverifie@example.com   Etudiant, non vérifié          LEEA1ATD1TP1
        etudiant.verifie@example.com      Etudiant, vérifié par code     LEEA1ATD1TP1
                                          (adresse universitaire etudiant.verifie@fsm.u-monastir.tn)
        delegue@example.com               Délégué vérifié                LEEA1ATD1TP1
        etudiant.autreclasse@example.com  Etudiant, non vérifié          LEEA1ATD1TP2
        enseignant@example.com            Enseignant (invitation acceptée)
        admin initial (BOOTSTRAP_ADMIN_EMAIL) : son mot de passe est changé en -AdminPassword

    À lancer sur une base remise à zéro (scripts/reset-local.ps1). Relancé sur une base déjà
    remplie, il saute les comptes existants.

.EXAMPLE
    powershell -ExecutionPolicy Bypass -File scripts/seed-test-accounts.ps1
.EXAMPLE
    pwsh scripts/seed-test-accounts.ps1 -ApiUrl http://localhost:5080
#>
param(
    [string]$ApiUrl = 'http://localhost:8080',
    [string]$MailpitUrl = 'http://localhost:8025',
    [string]$Password = 'Test-1234',
    [string]$AdminPassword = 'Admin-test-123'
)

. (Join-Path $PSScriptRoot '_common.ps1')

$envFile = Read-DotEnv
$adminEmail = Get-Setting $envFile 'BOOTSTRAP_ADMIN_EMAIL' 'admin@fsmhub.local'
$bootstrapPassword = Get-Setting $envFile 'BOOTSTRAP_ADMIN_PASSWORD' 'Admin-dev-123'

# Le seed lit les codes et liens d'invitation dans Mailpit : avec un vrai SMTP (Gmail), les e-mails
# partiraient vers les adresses fictives des comptes de test et le seed ne pourrait pas les lire.
$smtpHost = Get-Setting $envFile 'SMTP_HOST' 'mailpit'
if ($smtpHost -ne 'mailpit') {
    throw "SMTP_HOST=$smtpHost dans .env : le seed a besoin de Mailpit. Commentez les lignes SMTP_* de .env, " +
        "relancez « docker compose up -d », lancez le seed, puis remettez-les."
}

Wait-ApiHealthy $ApiUrl

# ---------- 1. Admin initial : connexion + changement de mot de passe obligatoire ----------
Write-Host "Admin : $adminEmail"
$login = Invoke-Api POST "$ApiUrl/api/auth/login" @{ email = $adminEmail; password = $bootstrapPassword }
if ($login.Status -eq 200 -and $login.Body.user.mustChangePassword) {
    $changed = Invoke-Api POST "$ApiUrl/api/auth/password/change" `
        @{ currentPassword = $bootstrapPassword; newPassword = $AdminPassword; confirmPassword = $AdminPassword } $login.Body.accessToken
    Assert-Status $changed 200 'Changement du mot de passe admin'
    $adminToken = $changed.Body.accessToken
    Write-Host "  mot de passe initial changé -> $AdminPassword"
}
else {
    $login = Invoke-Api POST "$ApiUrl/api/auth/login" @{ email = $adminEmail; password = $AdminPassword }
    Assert-Status $login 200 "Connexion admin (ni le mot de passe initial ni $AdminPassword ne fonctionnent)"
    $adminToken = $login.Body.accessToken
    Write-Host '  déjà configuré'
}

# ---------- 2. Classes ----------
$sync = Invoke-Api POST "$ApiUrl/api/admin/groups/sync" @{
    edupageYear = 2026
    groups      = @(
        @{ edupageId = '-1111'; name = 'LEEA1ATD1TP1'; displayName = 'LEEA1ATD1TP1' },
        @{ edupageId = '-1112'; name = 'LEEA1ATD1TP2'; displayName = 'LEEA1ATD1TP2' },
        @{ edupageId = '-1113'; name = 'LEEA1ATD2TP3'; displayName = 'LEEA1ATD2TP3' },
        @{ edupageId = '-957'; name = 'MPSD1-pinfo'; displayName = 'MPSD1-pinfo' },
        @{ edupageId = '-958'; name = 'MPSD1-pmaths'; displayName = 'MPSD1-pmaths' }
    )
} $adminToken
if ($sync.Status -eq 409) {
    Write-Host '  classes : import refusé par le garde-fou (base déjà remplie, ex. après une synchro EduPage) -> classes existantes utilisées'
}
else {
    Assert-Status $sync 200 'Import des classes'
    Write-Host "Classes : $($sync.Body.created) créée(s), $($sync.Body.unchanged) inchangée(s)"
}

$tree = Invoke-Api GET "$ApiUrl/api/groups/tree"
$groupIds = @{}
foreach ($program in $tree.Body.programs) {
    foreach ($level in $program.levels) {
        foreach ($td in $level.tds) {
            foreach ($tp in $td.tps) { $groupIds[$tp.fullName] = $tp.groupId }
        }
    }
}
foreach ($name in 'LEEA1ATD1TP1', 'LEEA1ATD1TP2') {
    if (-not $groupIds.ContainsKey($name)) { throw "Classe $name absente de /api/groups/tree." }
}

# ---------- 3. Étudiants ----------
function Register-Student([string]$Email, [string]$FirstName, [string]$LastName, [string]$Group) {
    $r = Invoke-Api POST "$ApiUrl/api/auth/register" @{
        firstName = $FirstName; lastName = $LastName; email = $Email
        password = $Password; confirmPassword = $Password; groupId = $groupIds[$Group]
    }
    if ($r.Status -eq 409) {
        Write-Host "  $Email : existe déjà"
        $r = Invoke-Api POST "$ApiUrl/api/auth/login" @{ email = $Email; password = $Password }
        Assert-Status $r 200 "Connexion $Email"
        return [pscustomobject]@{ Created = $false; Token = $r.Body.accessToken; User = $r.Body.user }
    }
    Assert-Status $r 201 "Inscription $Email"
    Write-Host "  $Email : inscrit ($Group)"
    return [pscustomobject]@{ Created = $true; Token = $r.Body.accessToken; User = $r.Body.user }
}

Write-Host 'Étudiants :'
$null = Register-Student 'etudiant.nonverifie@example.com' 'Nour' 'Nonverifie' 'LEEA1ATD1TP1'
$null = Register-Student 'etudiant.autreclasse@example.com' 'Amine' 'Autreclasse' 'LEEA1ATD1TP2'

# Étudiant vérifié par le vrai parcours : code envoyé sur l'adresse universitaire, lu dans Mailpit.
$verified = Register-Student 'etudiant.verifie@example.com' 'Yasmine' 'Verifiee' 'LEEA1ATD1TP1'
if (-not $verified.User.isVerified) {
    $uni = 'etudiant.verifie@fsm.u-monastir.tn'
    $known = Get-MailIds $MailpitUrl $uni
    $sent = Invoke-Api POST "$ApiUrl/api/verification/university-email" @{ universityEmail = $uni } $verified.Token
    Assert-Status $sent 202 'Envoi du code universitaire'
    $mail = Wait-NewMail $MailpitUrl $uni $known
    if ($mail.Text -notmatch '\b(\d{6})\b') { throw 'Code à 6 chiffres introuvable dans l''e-mail.' }
    $confirm = Invoke-Api POST "$ApiUrl/api/verification/university-email/confirm" @{ code = $Matches[1] } $verified.Token
    Assert-Status $confirm 200 'Confirmation du code universitaire'
    Write-Host "    vérifié par code ($uni)"
}

# Délégué : inscription, validation par l'admin, passage au rôle Delegue.
$delegate = Register-Student 'delegue@example.com' 'Karim' 'Delegue' 'LEEA1ATD1TP1'
if (-not $delegate.User.isVerified) {
    Assert-Status (Invoke-Api POST "$ApiUrl/api/admin/users/$($delegate.User.id)/verify" $null $adminToken) 200 'Validation du délégué'
}
Assert-Status (Invoke-Api PUT "$ApiUrl/api/admin/users/$($delegate.User.id)/role" @{ role = 'Delegue' } $adminToken) 204 'Rôle Delegue'
Write-Host '    vérifié par l''admin, rôle Delegue'

# ---------- 4. Enseignant : invitation + acceptation (lien lu dans Mailpit) ----------
$teacherEmail = 'enseignant@example.com'
$known = Get-MailIds $MailpitUrl $teacherEmail
$invite = Invoke-Api POST "$ApiUrl/api/admin/users" @{ firstName = 'Leila'; lastName = 'Enseignante'; email = $teacherEmail; role = 'Enseignant' } $adminToken
if ($invite.Status -eq 409) {
    Write-Host "Enseignant : $teacherEmail existe déjà"
}
else {
    Assert-Status $invite 201 'Invitation enseignant'
    $mail = Wait-NewMail $MailpitUrl $teacherEmail $known
    if ($mail.Text -notmatch 'token=([^\s]+)') { throw 'Lien d''invitation introuvable dans l''e-mail.' }
    $token = [Uri]::UnescapeDataString($Matches[1])
    $accept = Invoke-Api POST "$ApiUrl/api/invitations/accept" @{ token = $token; password = $Password; confirmPassword = $Password }
    Assert-Status $accept 204 'Acceptation de l''invitation'
    Write-Host "Enseignant : $teacherEmail (invitation acceptée)"
}

Write-Host ''
Write-Host 'Comptes de test prêts :'
[pscustomobject[]]@(
    [pscustomobject]@{ Compte = 'Admin';                   Email = $adminEmail;                         MotDePasse = $AdminPassword }
    [pscustomobject]@{ Compte = 'Enseignant';              Email = $teacherEmail;                       MotDePasse = $Password }
    [pscustomobject]@{ Compte = 'Délégué (LEEA1ATD1TP1)';  Email = 'delegue@example.com';               MotDePasse = $Password }
    [pscustomobject]@{ Compte = 'Étudiant vérifié';        Email = 'etudiant.verifie@example.com';      MotDePasse = $Password }
    [pscustomobject]@{ Compte = 'Étudiant non vérifié';    Email = 'etudiant.nonverifie@example.com';   MotDePasse = $Password }
    [pscustomobject]@{ Compte = 'Autre classe (TP2)';      Email = 'etudiant.autreclasse@example.com';  MotDePasse = $Password }
) | Format-Table -AutoSize
Write-Host "Les e-mails envoyés pendant le seed restent visibles dans Mailpit : $MailpitUrl"
