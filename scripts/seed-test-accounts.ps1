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
    [string]$AdminPassword = 'Admin-test-123',
    # L'API visée envoie ses e-mails dans Mailpit même si .env configure un vrai SMTP (environnement de test).
    [switch]$SkipSmtpCheck
)

. (Join-Path $PSScriptRoot '_common.ps1')

$envFile = Read-DotEnv
$adminEmail = Get-Setting $envFile 'BOOTSTRAP_ADMIN_EMAIL' 'admin@fsmhub.local'
$bootstrapPassword = Get-Setting $envFile 'BOOTSTRAP_ADMIN_PASSWORD' 'Admin-dev-123'

# Le seed lit les codes et liens d'invitation dans Mailpit : avec un vrai SMTP (Gmail), les e-mails
# partiraient vers les adresses fictives des comptes de test et le seed ne pourrait pas les lire.
$smtpHost = Get-Setting $envFile 'SMTP_HOST' 'mailpit'
if ($smtpHost -ne 'mailpit' -and -not $SkipSmtpCheck) {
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

# ---------- 5. Ressources (LEEA 1re année) ----------
# Les matières viennent de l'emploi du temps EduPage, récupéré automatiquement par l'API au démarrage.
function Get-Token([string]$Email, [string]$Pwd) {
    $r = Invoke-Api POST "$ApiUrl/api/auth/login" @{ email = $Email; password = $Pwd }
    Assert-Status $r 200 "Connexion $Email"
    return $r.Body.accessToken
}

$studentToken = Get-Token 'etudiant.verifie@example.com' $Password   # nouveau token : compte vérifié
$subjects = @()
$deadline = (Get-Date).AddSeconds(90)
Write-Host 'Ressources : attente des matières de l''emploi du temps...' -NoNewline
while ((Get-Date) -lt $deadline) {
    $catalog = Invoke-Api GET "$ApiUrl/api/resources/catalog?program=LEEA&level=1" $null $studentToken
    if ($catalog.Status -eq 200 -and @($catalog.Body.subjects).Count -gt 0) { $subjects = @($catalog.Body.subjects); break }
    Write-Host '.' -NoNewline
    Start-Sleep -Seconds 3
}

if ($subjects.Count -eq 0) {
    Write-Host ' aucune (emploi du temps EduPage indisponible) : ressources non créées.'
}
else {
    Write-Host " $($subjects.Count) matières"
    $s1 = $subjects[0].key
    $s2 = if ($subjects.Count -gt 1) { $subjects[1].key } else { $s1 }

    # PDF minimal et déterministe : relancer le seed retrouve les mêmes fichiers (doublons détectés).
    function New-Pdf([string]$Text) { [Text.Encoding]::ASCII.GetBytes("%PDF-1.4`n% myFsm seed : $Text`n1 0 obj << /Type /Page >> endobj`n%%EOF") }

    function Publish-Resource([string]$Token, [object[]]$Files, [hashtable]$Fields, [string]$What) {
        $up = Invoke-Upload -Url "$ApiUrl/api/resources/files" -Files $Files -Token $Token
        Assert-Status $up 200 "Envoi ($What)"
        $body = @{ fileId = $up.Body.fileId; program = 'LEEA'; level = 1; acceptRules = $true; anonymous = $false; description = $null; examYear = $null; examSession = $null }
        foreach ($k in $Fields.Keys) { $body[$k] = $Fields[$k] }
        $created = Invoke-Api POST "$ApiUrl/api/resources" $body $Token
        if ($created.Status -eq 409 -and $created.Body.code -eq 'duplicate_resource') {
            Write-Host "  $What : déjà publiée"
            return $created.Body.existingId
        }
        Assert-Status $created 200 "Publication ($What)"
        Write-Host "  $What : publiée"
        return $created.Body.resource.id
    }

    $teacherToken = Get-Token $teacherEmail $Password
    $null = Publish-Resource $studentToken @(@{ Name = 'resume.pdf'; Bytes = (New-Pdf 'resume chapitre 1') }) `
        @{ subjectKey = $s1; type = 'Resume'; title = 'Résumé du chapitre 1'; description = 'Les définitions et théorèmes à connaître.' } 'Résumé (étudiant, PDF)'
    $photo = [IO.File]::ReadAllBytes((Join-Path $PSScriptRoot 'fixtures/seed-photo.jpg'))
    $null = Publish-Resource $studentToken @(@{ Name = 'td2.jpg'; Bytes = $photo }) `
        @{ subjectKey = $s1; type = 'TD'; title = 'TD 2 (photo du tableau)' } 'TD (étudiant, photo)'
    $null = Publish-Resource $studentToken @(@{ Name = 'examen.pdf'; Bytes = (New-Pdf 'examen 2025 principale') }) `
        @{ subjectKey = $s2; type = 'Examen'; examYear = 2025; examSession = 'Principale'; title = 'Examen 2025 (session principale)'; anonymous = $true } 'Examen (anonyme)'
    $null = Publish-Resource $teacherToken @(@{ Name = 'cours.pdf'; Bytes = (New-Pdf 'cours enseignant chapitre 1-3') }) `
        @{ subjectKey = $s1; type = 'Cours'; title = 'Support de cours, chapitres 1 à 3' } 'Cours (enseignant)'
    $flagged = Publish-Resource $studentToken @(@{ Name = 'livre.pdf'; Bytes = (New-Pdf 'livre scanne') }) `
        @{ subjectKey = $s2; type = 'Cours'; title = 'Livre complet scanné (à modérer)' } 'Ressource à modérer'

    # 3 signalements de comptes différents : masquage automatique, visible dans la file du délégué.
    foreach ($reporter in @(@{ Email = 'delegue@example.com'; Pwd = $Password }, @{ Email = $teacherEmail; Pwd = $Password }, @{ Email = $adminEmail; Pwd = $AdminPassword })) {
        $r = Invoke-Api POST "$ApiUrl/api/resources/$flagged/reports" @{ reason = 'ContenuProtege'; comment = 'Livre sous droit d''auteur' } (Get-Token $reporter.Email $reporter.Pwd)
        if (@(204, 409, 404) -notcontains $r.Status) { Assert-Status $r 204 "Signalement par $($reporter.Email)" }
    }
    Write-Host '  ressource à modérer : signalée 3 fois (masquée, file de modération du délégué)'
}

# ---------- 6. Annonces et fil (LEEA 1re année) ----------
$teacherToken = Get-Token $teacherEmail $Password
$delegateToken = Get-Token 'delegue@example.com' $Password
$studentToken = Get-Token 'etudiant.verifie@example.com' $Password
$mine = Invoke-Api GET "$ApiUrl/api/announcements/mine" $null $teacherToken
Assert-Status $mine 200 'Annonces de l''enseignant'
if (@($mine.Body).Count -gt 0) {
    Write-Host 'Annonces : déjà créées'
}
else {
    Write-Host 'Annonces :'
    # Dates de fin de journée, heure de Tunis (comme le formulaire).
    function Get-Day([int]$Days) { (Get-Date).AddDays($Days).ToString('yyyy-MM-dd') + 'T23:59:00+01:00' }
    function New-Target([string]$Kind, [hashtable]$Fields = @{}) {
        $t = @{ kind = $Kind; program = $null; level = $null; section = $null; td = $null; groupId = $null }
        foreach ($k in $Fields.Keys) { $t[$k] = $Fields[$k] }
        return $t
    }
    function Publish-Announcement([string]$Token, [hashtable]$Fields, [string]$What) {
        $body = @{ fileIds = @(); isImportant = $false; pinnedUntil = $null; expiresAt = $null; commentsEnabled = $true }
        foreach ($k in $Fields.Keys) { $body[$k] = $Fields[$k] }
        $r = Invoke-Api POST "$ApiUrl/api/announcements" $body $Token
        Assert-Status $r 200 "Annonce ($What)"
        Write-Host "  $What"
        return $r.Body.announcement.id
    }

    $null = Publish-Announcement $adminToken @{
        title = 'Fermeture exceptionnelle de la bibliothèque samedi'; category = 'Information'; targets = @(New-Target 'Fac')
        body = "La bibliothèque centrale sera **fermée samedi** pour inventaire.`n`nLes prêts en cours sont prolongés d'une semaine."
        isImportant = $true; pinnedUntil = (Get-Day 3)
    } 'admin, toute la fac, épinglée'

    $attachment = Invoke-Upload -Url "$ApiUrl/api/announcements/files" -Token $teacherToken `
        -Files @(@{ Name = 'Repartition des salles.pdf'; Bytes = [Text.Encoding]::ASCII.GetBytes("%PDF-1.4`n% myFsm seed : salles`n%%EOF") })
    Assert-Status $attachment 200 'Pièce jointe'
    $exam = Publish-Announcement $teacherToken @{
        title = 'Examen d''Électronique : salles et horaires'; category = 'Examen'; targets = @(New-Target 'Niveau' @{ program = 'LEEA'; level = 1 })
        body = "L'examen aura lieu **lundi à 9 h**.`n`n- Section A : amphi 1`n- Section B : amphi 2`n`nPlan des salles sur [le site de la fac](https://www.fsm.rnu.tn)."
        fileIds = @($attachment.Body.fileId); isImportant = $true; pinnedUntil = (Get-Day 6)
    } 'enseignant, LEEA 1, épinglée, pièce jointe'

    $null = Publish-Announcement $teacherToken @{
        title = 'TD 2 : séance déplacée à jeudi'; category = 'ChangementEmploiDuTemps'; targets = @(New-Target 'Td' @{ program = 'LEEA'; level = 1; td = 2 })
        body = 'La séance de TD 2 de mercredi est déplacée à jeudi 14 h.'
    } 'enseignant, TD 2 seulement (invisible pour le TD 1)'

    $meeting = Publish-Announcement $delegateToken @{
        title = 'Réunion de classe jeudi à la pause'; category = 'Evenement'; targets = @(New-Target 'Classe' @{ groupId = $groupIds['LEEA1ATD1TP1'] })
        body = "Ordre du jour :`n`n1. Calendrier des examens`n2. Sortie pédagogique"
    } 'délégué, sa classe'

    $null = Invoke-Api POST "$ApiUrl/api/announcements/$exam/comments" @{ body = 'La calculatrice est-elle autorisée ?' } $studentToken
    $null = Invoke-Api POST "$ApiUrl/api/announcements/$exam/comments" @{ body = 'Oui, non programmable seulement.' } $teacherToken
    $spam = Invoke-Api POST "$ApiUrl/api/announcements/$exam/comments" @{ body = 'Vends sujets corrigés, contactez-moi en privé !' } $studentToken
    foreach ($reporter in @($delegateToken, $teacherToken, $adminToken)) {
        $null = Invoke-Api POST "$ApiUrl/api/comments/$($spam.Body.id)/reports" @{ reason = 'Inapproprie'; comment = 'Vente de sujets' } $reporter
    }
    Write-Host '  commentaire signalé 3 fois (masqué, file du délégué : Modération > Commentaires)'
    $null = Invoke-Api POST "$ApiUrl/api/announcements/$meeting/reports" @{ reason = 'HorsSujet'; comment = 'Pas une annonce officielle' } $studentToken
    Write-Host '  annonce du délégué signalée (file de l''admin : Modération > Annonces)'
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
