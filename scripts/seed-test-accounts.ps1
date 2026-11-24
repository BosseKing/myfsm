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

# En local, seul Mailpit (ou un serveur SMTP local) est autorisé : le seed crée des comptes aux adresses fictives et lit
# les codes et liens d'invitation dans Mailpit. Avec un vrai SMTP (Gmail…), des e-mails partiraient vers ces adresses.
$smtpHost = (Get-Setting $envFile 'SMTP_HOST' 'mailpit').Trim().ToLowerInvariant()
if (@('mailpit', 'localhost', '127.0.0.1', '::1', 'host.docker.internal') -notcontains $smtpHost) {
    throw "SMTP_HOST=$smtpHost dans .env : le seed refuse de s'exécuter. En local, seul Mailpit est autorisé (supprimez les lignes " +
        "SMTP_* de .env, relancez « docker compose up -d », puis le seed). Les e-mails arrivent alors dans http://localhost:8025."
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

# ---------- 2 bis. État forcé (1/2) : comptes de test réactivés ----------
# Le seed remet chaque compte de test dans l'état décrit par le guide, à chaque exécution : un compte suspendu
# pendant un test manuel est d'abord réactivé (etudiant.suspendu est de nouveau suspendu à la fin).
$testEmails = @(
    'etudiant.nonverifie@example.com', 'etudiant.autreclasse@example.com', 'etudiant.verifie@example.com', 'delegue@example.com',
    'delegue2@example.com', 'etudiant.td2@example.com', 'etudiant.mpsd@example.com', 'club.responsable@example.com',
    'club.admin@example.com', 'club.redacteur@example.com', 'etudiant.invite@example.com', 'etudiant.suspendu@example.com',
    'enseignant@example.com')
function Find-TestUser([string]$Email) {
    $r = Invoke-Api GET "$ApiUrl/api/admin/users?search=$([uri]::EscapeDataString($Email))&pageSize=5" $null $adminToken
    Assert-Status $r 200 "Recherche $Email"
    return @($r.Body.items) | Where-Object { $_.email -eq $Email } | Select-Object -First 1
}
foreach ($email in $testEmails) {
    $u = Find-TestUser $email
    if ($u -and $u.status -eq 'Suspended') {
        Assert-Status (Invoke-Api POST "$ApiUrl/api/admin/users/$($u.id)/reactivate" $null $adminToken) 204 "Réactivation $email"
        Write-Host "  $email : réactivé (était suspendu)"
    }
}

# ---------- 3. Étudiants ----------
# Jetons mis en cache : une seule connexion par compte (la connexion est limitée par minute).
$script:tokens = @{}
$script:userIds = @{}
function Get-Token([string]$Email, [string]$Pwd) {
    if ($script:tokens.ContainsKey($Email)) { return $script:tokens[$Email] }
    $r = Invoke-Api POST "$ApiUrl/api/auth/login" @{ email = $Email; password = $Pwd }
    Assert-Status $r 200 "Connexion $Email"
    $script:tokens[$Email] = $r.Body.accessToken
    $script:userIds[$Email] = $r.Body.user.id
    return $r.Body.accessToken
}

function Register-Student([string]$Email, [string]$FirstName, [string]$LastName, [string]$Group) {
    $r = Invoke-Api POST "$ApiUrl/api/auth/register" @{
        firstName = $FirstName; lastName = $LastName; email = $Email
        password = $Password; confirmPassword = $Password; groupId = $groupIds[$Group]
    }
    if ($r.Status -eq 409) {
        Write-Host "  $Email : existe déjà"
        $token = Get-Token $Email $Password
        $me = Invoke-Api GET "$ApiUrl/api/auth/me" $null $token
        Assert-Status $me 200 "Profil $Email"
        return [pscustomobject]@{ Created = $false; Token = $token; User = $me.Body }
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
        $r = Invoke-Api POST "$ApiUrl/api/interactions/reports" @{ content = @{ module = 'Resources'; type = 'Ressource'; id = $flagged }; reason = 'ContenuProtege'; comment = 'Livre sous droit d''auteur' } (Get-Token $reporter.Email $reporter.Pwd)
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

    # Commentaires et signalements : moteur d'interactions (contenu « Announcements / Annonce »).
    $examRef = @{ module = 'Announcements'; type = 'Annonce'; id = $exam }
    $null = Invoke-Api POST "$ApiUrl/api/interactions/comments" @{ content = $examRef; body = 'La calculatrice est-elle autorisée ?'; parentId = $null } $studentToken
    $null = Invoke-Api POST "$ApiUrl/api/interactions/comments" @{ content = $examRef; body = 'Oui, non programmable seulement.'; parentId = $null } $teacherToken
    $spamThread = Invoke-Api POST "$ApiUrl/api/interactions/comments" @{ content = $examRef; body = 'Vends sujets corrigés, contactez-moi en privé !'; parentId = $null } $studentToken
    $spam = @($spamThread.Body.comments) | Where-Object { $_.isMine -and $_.body -like 'Vends sujets*' } | Select-Object -First 1
    foreach ($reporter in @($delegateToken, $teacherToken, $adminToken)) {
        $null = Invoke-Api POST "$ApiUrl/api/interactions/comments/$($spam.id)/reports" @{ reason = 'Inapproprie'; comment = 'Vente de sujets' } $reporter
    }
    Write-Host '  commentaire signalé 3 fois (masqué, file du délégué : Modération > Commentaires)'
    $null = Invoke-Api POST "$ApiUrl/api/interactions/reports" @{ content = @{ module = 'Announcements'; type = 'Annonce'; id = $meeting }; reason = 'HorsSujet'; comment = 'Pas une annonce officielle' } $studentToken
    Write-Host '  annonce du délégué signalée (file de l''admin : Modération > Annonces)'
}

# ---------- 7. Comptes supplémentaires : un compte par rôle et par situation ----------
Write-Host 'Comptes supplémentaires :'
function New-VerifiedStudent([string]$Email, [string]$FirstName, [string]$LastName, [string]$Group) {
    $s = Register-Student $Email $FirstName $LastName $Group
    if (-not $s.User.isVerified) {
        $v = Invoke-Api POST "$ApiUrl/api/admin/users/$($s.User.id)/verify" $null $adminToken
        if (@(200, 409) -notcontains $v.Status) { Assert-Status $v 200 "Validation $Email" }
    }
    return $s.User.id
}

$ids = @{}
$ids.td2 = New-VerifiedStudent 'etudiant.td2@example.com' 'Ahmed' 'Khelifi' 'LEEA1ATD2TP3'
$ids.mpsd = New-VerifiedStudent 'etudiant.mpsd@example.com' 'Sarra' 'Mansouri' 'MPSD1-pmaths'
$ids.clubResp = New-VerifiedStudent 'club.responsable@example.com' 'Rania' 'Bouaziz' 'LEEA1ATD1TP2'
$ids.clubAdmin = New-VerifiedStudent 'club.admin@example.com' 'Youssef' 'Gharbi' 'LEEA1ATD1TP1'
$ids.clubRedac = New-VerifiedStudent 'club.redacteur@example.com' 'Ines' 'Jaziri' 'LEEA1ATD2TP3'
$ids.invite = New-VerifiedStudent 'etudiant.invite@example.com' 'Omar' 'Hamdi' 'LEEA1ATD1TP2'
$ids.delegue2 = New-VerifiedStudent 'delegue2@example.com' 'Mariem' 'Sassi' 'MPSD1-pinfo'
Assert-Status (Invoke-Api PUT "$ApiUrl/api/admin/users/$($ids.delegue2)/role" @{ role = 'Delegue' } $adminToken) 204 'Rôle Delegue (MPSD)'

# Compte suspendu : réactivé le temps du seed (relance), suspendu à la fin.
$found = Invoke-Api GET "$ApiUrl/api/admin/users?search=etudiant.suspendu@example.com" $null $adminToken
foreach ($u in @($found.Body.items)) { $null = Invoke-Api POST "$ApiUrl/api/admin/users/$($u.id)/reactivate" $null $adminToken }
$suspended = Register-Student 'etudiant.suspendu@example.com' 'Walid' 'Suspendu' 'LEEA1ATD1TP1'
$ids.suspendu = $suspended.User.id
if (-not $suspended.User.isVerified) { $null = Invoke-Api POST "$ApiUrl/api/admin/users/$($ids.suspendu)/verify" $null $adminToken }

# ---------- 7 bis. État forcé (2/2) : vérification, rôle, réglages et réseau des comptes de test ----------
Write-Host 'État des comptes de test :'
$expectedState = [ordered]@{
    'etudiant.nonverifie@example.com'  = @{ Verified = $false; Role = 'Etudiant'; Group = 'LEEA1ATD1TP1' }
    'etudiant.autreclasse@example.com' = @{ Verified = $false; Role = 'Etudiant'; Group = 'LEEA1ATD1TP2' }
    'etudiant.verifie@example.com'     = @{ Verified = $true; Role = 'Etudiant'; Group = 'LEEA1ATD1TP1' }
    'delegue@example.com'              = @{ Verified = $true; Role = 'Delegue'; Group = 'LEEA1ATD1TP1' }
    'delegue2@example.com'             = @{ Verified = $true; Role = 'Delegue'; Group = 'MPSD1-pinfo' }
    'etudiant.td2@example.com'         = @{ Verified = $true; Role = 'Etudiant'; Group = 'LEEA1ATD2TP3' }
    'etudiant.mpsd@example.com'        = @{ Verified = $true; Role = 'Etudiant'; Group = 'MPSD1-pmaths' }
    'club.responsable@example.com'     = @{ Verified = $true; Role = 'Etudiant'; Group = 'LEEA1ATD1TP2' }
    'club.admin@example.com'           = @{ Verified = $true; Role = 'Etudiant'; Group = 'LEEA1ATD1TP1' }
    'club.redacteur@example.com'       = @{ Verified = $true; Role = 'Etudiant'; Group = 'LEEA1ATD2TP3' }
    'etudiant.invite@example.com'      = @{ Verified = $true; Role = 'Etudiant'; Group = 'LEEA1ATD1TP2' }
    'etudiant.suspendu@example.com'    = @{ Verified = $true; Role = 'Etudiant'; Group = 'LEEA1ATD1TP1' }
}
$testIds = @{}
foreach ($email in $expectedState.Keys) {
    $want = $expectedState[$email]
    $u = Find-TestUser $email
    if (-not $u) { throw "Compte de test introuvable : $email" }
    $testIds[$email] = $u.id
    $changes = @()
    if ($u.isVerified -and -not $want.Verified) {
        Assert-Status (Invoke-Api POST "$ApiUrl/api/admin/users/$($u.id)/unverify" $null $adminToken) 200 "Retrait de vérification $email"
        $script:tokens.Remove($email)   # sessions révoquées : nouvelle connexion si besoin
        $changes += 'non vérifié'
    }
    elseif (-not $u.isVerified -and $want.Verified) {
        Assert-Status (Invoke-Api POST "$ApiUrl/api/admin/users/$($u.id)/verify" $null $adminToken) 200 "Validation $email"
        $changes += 'vérifié'
    }
    $role = if ($u.isVerified -and -not $want.Verified) { 'Etudiant' } else { $u.role }
    if ($role -ne $want.Role) {
        Assert-Status (Invoke-Api PUT "$ApiUrl/api/admin/users/$($u.id)/role" @{ role = $want.Role } $adminToken) 204 "Rôle $email"
        $changes += $want.Role
    }
    if ($u.group -and $u.group.fullName -ne $want.Group) {
        Write-Warning "$email est dans la classe $($u.group.fullName) (attendu : $($want.Group)) : le changement de classe n'est pas forçable par l'API (1 par mois). Remettez la base à zéro (scripts/reset-local.ps1) si le guide en dépend."
    }
    $null = Invoke-Api DELETE "$ApiUrl/api/admin/users/$($u.id)/posting-suspension" $null $adminToken
    if ($changes.Count -gt 0) { Write-Host "  $email : $($changes -join ', ')" }
}
$teacher = Find-TestUser 'enseignant@example.com'
if ($teacher) { $null = Invoke-Api DELETE "$ApiUrl/api/admin/users/$($teacher.id)/posting-suspension" $null $adminToken }

# Réglages et réseau des comptes vérifiés : visibles dans les recherches, confidentialité par défaut, aucun blocage,
# aucune demande en attente, seulement les connexions du seed (recréées plus bas avec les demandes et le blocage attendus).
$expectedPairs = @(
    'etudiant.verifie|delegue', 'etudiant.verifie|club.responsable', 'etudiant.verifie|etudiant.td2',
    'delegue|club.admin', 'club.responsable|club.admin', 'etudiant.suspendu|etudiant.verifie')
$nameById = @{}
foreach ($email in $testIds.Keys) { $nameById[$testIds[$email]] = $email.Split('@')[0] }
foreach ($email in $expectedState.Keys | Where-Object { $expectedState[$_].Verified }) {
    $t = Get-Token $email $Password
    $me = $email.Split('@')[0]
    $null = Invoke-Api PUT "$ApiUrl/api/me/search-visibility" @{ hidden = $false } $t
    $null = Invoke-Api PUT "$ApiUrl/api/me/profile/privacy" @{ requestPolicy = 'TousLesComptes'; connectionsVisibility = 'TousLesComptes' } $t
    foreach ($b in @((Invoke-Api GET "$ApiUrl/api/blocks" $null $t).Body)) {
        if ($b) { $null = Invoke-Api DELETE "$ApiUrl/api/blocks/$($b.userId)" $null $t }
    }
    foreach ($r in @((Invoke-Api GET "$ApiUrl/api/connections/requests?direction=Envoyees" $null $t).Body)) {
        if ($r) { $null = Invoke-Api DELETE "$ApiUrl/api/connections/requests/$($r.id)" $null $t }
    }
    foreach ($c in @((Invoke-Api GET "$ApiUrl/api/connections" $null $t).Body)) {
        if (-not $c) { continue }
        $other = $nameById[$c.person.userId]
        if ($other -and -not ($expectedPairs -contains "$me|$other" -or $expectedPairs -contains "$other|$me")) {
            $null = Invoke-Api DELETE "$ApiUrl/api/connections/$($c.person.userId)" $null $t
            Write-Host "  connexion retirée : $me ↔ $other"
        }
    }
}
Write-Host '  vérification, rôles, publication, recherche, confidentialité, blocages et demandes remis à l''état du guide'

$null = Get-Token 'etudiant.verifie@example.com' $Password
$null = Get-Token 'delegue@example.com' $Password
$verifiedId = $script:userIds['etudiant.verifie@example.com']
$delegateId = $script:userIds['delegue@example.com']

# ---------- 8. Clubs et groupes ----------
$tok = @{}
foreach ($e in 'club.responsable', 'club.admin', 'club.redacteur', 'etudiant.verifie', 'etudiant.td2', 'etudiant.mpsd', 'delegue', 'etudiant.suspendu') {
    $tok[$e] = Get-Token "$e@example.com" $Password
}

$mineClubs = Invoke-Api GET "$ApiUrl/api/communities/clubs/mine" $null $tok['club.responsable']
Assert-Status $mineClubs 200 'Clubs du responsable'
if (@($mineClubs.Body | Where-Object { $_.name -eq 'Club Robotique FSM' }).Count -gt 0) {
    Write-Host 'Clubs et groupes : déjà créés'
}
else {
    Write-Host 'Clubs et groupes :'
    function New-Club([string]$Token, [string]$Name, [string]$Category, [string]$Description) {
        $r = Invoke-Api POST "$ApiUrl/api/communities/clubs" @{ name = $Name; description = $Description; category = $Category; contact = 'contact@example.com'; imageId = $null; visibility = $null } $Token
        Assert-Status $r 200 "Demande $Name"
        return $r.Body.community.id
    }
    function Approve([string]$Id) { Assert-Status (Invoke-Api POST "$ApiUrl/api/admin/communities/$Id/approve" $null $adminToken) 200 'Validation du club' }
    function Publish([string]$Token, [string]$CommunityId, [hashtable]$Fields) {
        $body = @{ body = ''; imageIds = @(); videoId = $null; videoLink = $null; kind = 'Texte'; eventStartsAt = $null; eventPlace = $null }
        foreach ($k in $Fields.Keys) { $body[$k] = $Fields[$k] }
        $r = Invoke-Api POST "$ApiUrl/api/communities/$CommunityId/posts" $body $Token
        Assert-Status $r 200 'Publication'
        return $r.Body.post.id
    }

    # Club Robotique : responsable, administrateur, rédacteur, membres confirmés et déclarés, abonnés.
    $robot = New-Club $tok['club.responsable'] 'Club Robotique FSM' 'Sciences' "Ateliers Arduino chaque jeudi, préparation des concours de robotique.`nOuvert à toutes les filières."
    Approve $robot
    $null = Invoke-Api POST "$ApiUrl/api/communities/$robot/membership" @{ position = $null } $tok['club.admin']
    $null = Invoke-Api POST "$ApiUrl/api/communities/$robot/membership" @{ position = $null } $tok['club.redacteur']
    $null = Invoke-Api POST "$ApiUrl/api/communities/$robot/membership" @{ position = 'Trésorière' } $tok['etudiant.verifie']
    foreach ($id in $ids.clubAdmin, $ids.clubRedac, $verifiedId) {
        Assert-Status (Invoke-Api POST "$ApiUrl/api/communities/$robot/people/$id/confirm" $null $tok['club.responsable']) 204 'Confirmation membre'
    }
    Assert-Status (Invoke-Api PUT "$ApiUrl/api/communities/$robot/people/$($ids.clubAdmin)/role" @{ role = 'Admin' } $tok['club.responsable']) 204 'Rôle Admin'
    Assert-Status (Invoke-Api PUT "$ApiUrl/api/communities/$robot/people/$($ids.clubRedac)/role" @{ role = 'Redacteur' } $tok['club.responsable']) 204 'Rôle Rédacteur'
    $null = Invoke-Api POST "$ApiUrl/api/communities/$robot/membership" @{ position = 'Communication' } $tok['etudiant.td2']
    foreach ($e in 'etudiant.verifie', 'delegue', 'etudiant.mpsd') { $null = Invoke-Api PUT "$ApiUrl/api/communities/$robot/follow" $null $tok[$e] }
    $null = Publish $tok['club.redacteur'] $robot @{ body = 'Bienvenue au **Club Robotique** ! Voici notre robot suiveur de ligne présenté au salon de l''innovation.'; videoLink = 'https://www.youtube.com/watch?v=dQw4w9WgXcQ' }
    $start = (Get-Date).AddDays(5).ToString('yyyy-MM-dd') + 'T14:00:00+01:00'
    $event = Publish $tok['club.admin'] $robot @{ kind = 'Evenement'; eventStartsAt = $start; eventPlace = 'Salle 105, bloc A'; body = "Atelier **Arduino pour débutants** :`n`n- matériel fourni`n- 2 heures`n- places limitées" }
    $null = Invoke-Api PUT "$ApiUrl/api/posts/$event/interest" $null $tok['etudiant.verifie']
    $null = Invoke-Api PUT "$ApiUrl/api/posts/$event/interest" $null $tok['delegue']
    $null = Invoke-Api POST "$ApiUrl/api/interactions/comments" @{ content = @{ module = 'Communities'; type = 'Post'; id = $event }; body = 'Je viens avec un ami de L2, c''est possible ?'; parentId = $null } $tok['etudiant.verifie']
    Write-Host '  Club Robotique FSM : responsable, admin, rédacteur, 3 membres (+1 en attente), 3 abonnés, vidéo YouTube, événement'

    # Club Théâtre : publication avec une image.
    $theatre = New-Club $tok['etudiant.td2'] 'Club Théâtre' 'Culture' 'Improvisation, mise en scène et spectacle de fin d''année.'
    Approve $theatre
    $photo = Invoke-Upload -Url "$ApiUrl/api/posts/images" -Token $tok['etudiant.td2'] -FieldName 'file' -Fields @{ communityId = $theatre } `
        -Files @(@{ Name = 'affiche.jpg'; Bytes = [IO.File]::ReadAllBytes((Join-Path $PSScriptRoot 'fixtures/seed-photo.jpg')) })
    Assert-Status $photo 200 'Image du club Théâtre'
    $null = Publish $tok['etudiant.td2'] $theatre @{ body = 'Les répétitions reprennent mercredi à 18 h au foyer. Venez nombreux !'; imageIds = @($photo.Body.imageId) }
    $null = Invoke-Api PUT "$ApiUrl/api/communities/$theatre/follow" $null $tok['etudiant.verifie']
    Write-Host '  Club Théâtre : publication avec image'

    # Demande de club en attente (pour l'admin).
    $null = New-Club $tok['etudiant.mpsd'] 'Club Astronomie' 'Sciences' 'Observation du ciel et soirées sur le campus.'
    Write-Host '  Club Astronomie : demande en attente (Admin → Clubs et groupes)'

    # Groupe visible : membres, demande à rejoindre en attente, publication signalée.
    $g1 = Invoke-Api POST "$ApiUrl/api/communities/groups" @{ name = 'Révisions Analyse 1'; description = 'Exercices corrigés et entraide avant les examens.'; visibility = 'Visible'; imageId = $null; category = $null; contact = $null } $tok['etudiant.verifie']
    Assert-Status $g1 200 'Groupe visible'
    $rev = $g1.Body.community.id
    $null = Invoke-Api POST "$ApiUrl/api/communities/$rev/invitations" @{ userIds = @($delegateId, $ids.td2, $ids.suspendu) } $tok['etudiant.verifie']
    foreach ($e in 'delegue', 'etudiant.td2', 'etudiant.suspendu') { $null = Invoke-Api POST "$ApiUrl/api/communities/$rev/invitation/accept" $null $tok[$e] }
    $null = Invoke-Api POST "$ApiUrl/api/communities/$rev/join" $null $tok['etudiant.mpsd']
    $null = Publish $tok['delegue'] $rev @{ body = "Séance de révision **samedi 10 h** à la BU.`n`n1. Suites`n2. Intégrales`n3. Annales 2025" }
    $spam = Publish $tok['etudiant.td2'] $rev @{ body = 'Vends corrigés des examens, contactez-moi.' }
    foreach ($e in 'etudiant.verifie', 'delegue') { $null = Invoke-Api POST "$ApiUrl/api/interactions/reports" @{ content = @{ module = 'Communities'; type = 'Post'; id = $spam }; reason = 'Inapproprie'; comment = 'Vente de corrigés' } $tok[$e] }
    Write-Host '  Révisions Analyse 1 : groupe visible, 4 membres, 1 demande en attente, 1 publication signalée'

    # Groupe secret : invitation en attente.
    $g2 = Invoke-Api POST "$ApiUrl/api/communities/groups" @{ name = 'Projet tutoré L1'; description = 'Coordination du projet tutoré.'; visibility = 'Secret'; imageId = $null; category = $null; contact = $null } $tok['delegue']
    Assert-Status $g2 200 'Groupe secret'
    $secret = $g2.Body.community.id
    $null = Invoke-Api POST "$ApiUrl/api/communities/$secret/invitations" @{ userIds = @($verifiedId) } $tok['delegue']
    $null = Invoke-Api POST "$ApiUrl/api/communities/$secret/invitation/accept" $null $tok['etudiant.verifie']
    $null = Invoke-Api POST "$ApiUrl/api/communities/$secret/invitations" @{ userIds = @($ids.invite) } $tok['delegue']
    $null = Publish $tok['delegue'] $secret @{ body = 'Rendu intermédiaire le 15 : chacun relit sa partie avant jeudi.' }
    Write-Host '  Projet tutoré L1 : groupe secret, invitation en attente pour etudiant.invite@example.com'
}

# ---------- 8 bis. Réseau : profils, connexions, demandes, blocage, publications ----------
Write-Host 'Réseau :'
$tok['etudiant.invite'] = Get-Token 'etudiant.invite@example.com' $Password
$tok['enseignant'] = $teacherToken
function Connect-People([string]$From, [string]$To, [string]$ToId) {
    $r = Invoke-Api POST "$ApiUrl/api/connections/requests" @{ userId = $ToId; message = $null } $tok[$From]
    if ($r.Status -eq 200 -and -not $r.Body.connected) {
        Assert-Status (Invoke-Api POST "$ApiUrl/api/connections/requests/$($r.Body.requestId)/accept" $null $tok[$To]) 204 "Connexion $From → $To"
    }
    elseif (@(200, 409) -notcontains $r.Status) { Assert-Status $r 200 "Demande $From → $To" }
}
$tok['etudiant.suspendu'] = Get-Token 'etudiant.suspendu@example.com' $Password
Connect-People 'etudiant.verifie' 'delegue' $delegateId
Connect-People 'etudiant.verifie' 'club.responsable' $ids.clubResp
Connect-People 'etudiant.verifie' 'etudiant.td2' $ids.td2
Connect-People 'delegue' 'club.admin' $ids.clubAdmin
Connect-People 'club.responsable' 'club.admin' $ids.clubAdmin
# Connexion du compte suspendu : conservée pendant la suspension, retrouvée à la réactivation.
Connect-People 'etudiant.suspendu' 'etudiant.verifie' $verifiedId

# Demandes en attente : une reçue (avec un petit mot) et une envoyée par etudiant.verifie.
$received = Invoke-Api POST "$ApiUrl/api/connections/requests" @{ userId = $verifiedId; message = 'Salut Yasmine ! On est ensemble au Club Robotique, on se connecte ?' } $tok['club.redacteur']
if ($received.Status -eq 429) { Write-Warning 'etudiant.verifie a refusé la demande de club.redacteur pendant un test : 30 jours d''attente, invitation non recréée.' }
$sent = Invoke-Api POST "$ApiUrl/api/connections/requests" @{ userId = $ids.mpsd; message = $null } $tok['etudiant.verifie']
if ($sent.Status -eq 429) { Write-Warning 'etudiant.mpsd a refusé une demande de etudiant.verifie pendant un test : 30 jours d''attente, demande envoyée non recréée.' }

# Blocage : etudiant.verifie a bloqué etudiant.invite (Paramètres → Comptes bloqués).
Assert-Status (Invoke-Api PUT "$ApiUrl/api/blocks/$($ids.invite)" $null $tok['etudiant.verifie']) 204 'Blocage'

# Profils : bio, compétences, liens.
$null = Invoke-Api PUT "$ApiUrl/api/me/profile" @{
    bio = "Étudiante en LEEA 1. Passionnée d'électronique embarquée et de robotique. Trésorière du Club Robotique."
    tags = @('Électronique', 'Arduino', 'Python', 'Robotique', 'Travail en équipe')
    linkedIn = 'https://www.linkedin.com/in/yasmine-exemple'; gitHub = 'https://github.com/yasmine-exemple'; website = $null
} $tok['etudiant.verifie']
$null = Invoke-Api PUT "$ApiUrl/api/me/profile" @{ bio = 'Responsable du Club Robotique. On construit un robot suiveur de ligne pour la compétition nationale.'; tags = @('Robotique', 'C++', 'Impression 3D'); linkedIn = $null; gitHub = 'https://github.com/rania-exemple'; website = $null } $tok['club.responsable']
$null = Invoke-Api PUT "$ApiUrl/api/me/profile" @{ bio = "Enseignante d'électronique. Questions de cours : passez au bureau 214 le mardi."; tags = @('Électronique analogique', 'Circuits'); linkedIn = $null; gitHub = $null; website = $null } $tok['enseignant']
# Confidentialité : club.admin ne montre ses connexions qu'à lui-même (« Moi seul » : nombre en commun sans noms).
$null = Invoke-Api PUT "$ApiUrl/api/me/profile/privacy" @{ requestPolicy = 'TousLesComptes'; connectionsVisibility = 'MoiSeul' } $tok['club.admin']

# Publications des deux visibilités (une seule fois).
$me = Invoke-Api GET "$ApiUrl/api/me/profile" $null $tok['etudiant.verifie']
$existing = Invoke-Api GET "$ApiUrl/api/profiles/$($me.Body.handle)/posts" $null $tok['etudiant.verifie']
if (@($existing.Body.items).Count -eq 0) {
    function Post-Network([string]$Who, [string]$Body, [string]$Visibility, [string]$Video = $null) {
        $r = Invoke-Api POST "$ApiUrl/api/network/posts" @{ body = $Body; visibility = $Visibility; imageIds = @(); videoUrl = $Video } $tok[$Who]
        Assert-Status $r 200 "Publication réseau ($Who)"
        return $r.Body.id
    }
    $p1 = Post-Network 'etudiant.verifie' "Premier prototype de notre **robot suiveur de ligne** qui fonctionne ! Merci à toute l'équipe du club." 'Fsm'
    $p2 = Post-Network 'delegue' "Rappel pour ma classe : on se retrouve jeudi à 13 h pour préparer l'exposé." 'Connexions'
    $null = Post-Network 'club.responsable' 'La finale de la compétition de robotique de l''an dernier, pour se motiver :' 'Fsm' 'https://www.youtube.com/watch?v=dQw4w9WgXcQ'
    $null = Post-Network 'etudiant.td2' 'Quelqu''un a les corrigés du TD 3 de circuits ? Je partage les miens en échange.' 'Connexions'
    foreach ($who in 'delegue', 'club.responsable', 'etudiant.td2') { $null = Invoke-Api PUT "$ApiUrl/api/network/posts/$p1/like" $null $tok[$who] }
    # Commentaires et signalements : moteur d'interactions (contenu « Network / Publication »).
    $robotRef = @{ module = 'Network'; type = 'Publication'; id = $p1 }
    $c = Invoke-Api POST "$ApiUrl/api/interactions/comments" @{ content = $robotRef; body = 'Bravo ! Il sera prêt pour la compétition ?'; parentId = $null } $tok['delegue']
    Assert-Status $c 200 'Commentaire réseau'
    $first = @($c.Body.comments) | Where-Object { $_.isMine } | Select-Object -Last 1
    $null = Invoke-Api POST "$ApiUrl/api/interactions/comments" @{ content = $robotRef; body = "On l'espère, il reste les capteurs à régler."; parentId = $first.id } $tok['etudiant.verifie']
    $null = Invoke-Api PUT "$ApiUrl/api/network/posts/$p2/like" $null $tok['etudiant.verifie']
}
Write-Host '  6 connexions, 2 demandes en attente (reçue et envoyée par etudiant.verifie), 1 blocage (etudiant.verifie → etudiant.invite), 4 publications (Toute la FSM / Mes connexions)'

# ---------- 8 ter. Notifications (état forcé) ----------
# Réglages par défaut pour etudiant.verifie (push des catégories par défaut, heures calmes 22:00–07:00), aucune
# notification coupée. Puis les 3 J'aime de sa publication sont rejoués : une seule notification regroupée
# « … et 2 autres ont aimé ta publication », de nouveau non lue à chaque exécution.
Write-Host 'Notifications…'
$null = Invoke-Api PUT "$ApiUrl/api/notifications/settings" @{ modes = @{}; quietEnabled = $true; quietStart = '22:00'; quietEnd = '07:00' } $tok['etudiant.verifie']
$mutes = Invoke-Api GET "$ApiUrl/api/notifications/mutes" $null $tok['etudiant.verifie']
foreach ($m in @($mutes.Body)) { if ($m.key) { $null = Invoke-Api DELETE "$ApiUrl/api/notifications/mutes/$($m.key)" $null $tok['etudiant.verifie'] } }
$mine = Invoke-Api GET "$ApiUrl/api/profiles/$($me.Body.handle)/posts" $null $tok['etudiant.verifie']
$robot = @($mine.Body.items) | Where-Object { $_.body -like '*robot suiveur*' } | Select-Object -First 1
if ($robot) {
    foreach ($who in 'delegue', 'club.responsable', 'etudiant.td2') {
        $null = Invoke-Api DELETE "$ApiUrl/api/network/posts/$($robot.id)/like" $null $tok[$who]
        $null = Invoke-Api PUT "$ApiUrl/api/network/posts/$($robot.id)/like" $null $tok[$who]
    }
}
# Un commentaire signalé une fois sous la publication du robot : bloc « Commentaires » de Administration → Modération
# → Réseau (recréé ou de nouveau signalé à chaque exécution si l'admin l'a traité).
if ($robot) {
    $robotRef = @{ module = 'Network'; type = 'Publication'; id = $robot.id }
    $thread = Invoke-Api POST "$ApiUrl/api/interactions/threads" @{ contents = @($robotRef) } $tok['etudiant.td2']
    $spam = @(@($thread.Body)[0].comments) | Where-Object { $_.body -like 'Vends corrigés*' } | Select-Object -First 1
    if (-not $spam) {
        $ad = Invoke-Api POST "$ApiUrl/api/interactions/comments" @{ content = $robotRef; body = 'Vends corrigés de tous les TD, 20 DT, écrivez-moi.'; parentId = $null } $tok['etudiant.td2']
        Assert-Status $ad 200 'Commentaire à modérer'
        $spam = @($ad.Body.comments) | Where-Object { $_.isMine -and $_.body -like 'Vends corrigés*' } | Select-Object -First 1
    }
    $null = Invoke-Api POST "$ApiUrl/api/interactions/comments/$($spam.id)/reports" @{ reason = 'Inapproprie'; comment = 'Vente de corrigés' } $tok['club.responsable']
}
# Publication avec une ressource jointe (lien vers une ressource déjà déposée, sans copie du fichier), une seule fois.
$myPosts = Invoke-Api GET "$ApiUrl/api/profiles/$($me.Body.handle)/posts" $null $tok['etudiant.verifie']
if (-not (@($myPosts.Body.items) | Where-Object { @($_.resources).Count -gt 0 })) {
    $mine = Invoke-Api GET "$ApiUrl/api/resources/mine" $null $tok['etudiant.verifie']
    $shared = @($mine.Body) | Where-Object { $_.status -eq 'Visible' } | Select-Object -First 1
    if ($shared) {
        $linked = Invoke-Api POST "$ApiUrl/api/network/posts" @{ body = 'Mon résumé est en ligne, bonnes révisions !'; visibility = 'Fsm'; imageIds = @(); videoUrl = $null; resourceIds = @($shared.id) } $tok['etudiant.verifie']
        Assert-Status $linked 200 'Publication avec ressource jointe'
    }
}
Write-Host '  etudiant.verifie : réglages par défaut, J''aime regroupés (3), commentaire et réponse, demande de connexion reçue'
Write-Host '  réseau : 1 commentaire signalé (file Commentaires de Modération → Réseau)'


$s = Invoke-Api POST "$ApiUrl/api/admin/users/$($ids.suspendu)/suspend" $null $adminToken
if (@(204, 409) -notcontains $s.Status) { Assert-Status $s 204 'Suspension du compte de test' }
Write-Host '  etudiant.suspendu@example.com : suspendu (connexion refusée, absent des listes de membres)'

# ---------- 8 quater. Classroom (si CLASSROOM_ENABLED=true) ----------
# Cours « Électronique analogique » (LEEA1ATD1TP1 + TP2) : 2 enseignants, supports, un devoir individuel, un devoir
# en binôme, des rendus à l'heure et en retard, des notes en brouillon et publiées, une demande par code d'accès.
$classroom = Invoke-Api GET "$ApiUrl/api/classroom/me" $null $teacherToken
if (-not $classroom.Body.enabled) {
    Write-Host 'Classroom : désactivé (CLASSROOM_ENABLED=false) : cours non créés.'
}
else {
    Write-Host 'Classroom...'
    function Get-MeId([string]$Token) { (Invoke-Api GET "$ApiUrl/api/auth/me" $null $Token).Body.id }
    function New-SeedPdf([string]$Text) { [Text.Encoding]::ASCII.GetBytes("%PDF-1.4`n% myFsm seed : $Text`n1 0 obj << /Type /Page >> endobj`n%%EOF") }
    function Send-CourseFile([string]$CourseId, [string]$Purpose, [string]$Name, [string]$Token) {
        $up = Invoke-Upload -Url "$ApiUrl/api/classroom/courses/$CourseId/files?purpose=$Purpose" -Files @(@{ Name = $Name; Bytes = (New-SeedPdf $Name) }) -Token $Token
        Assert-Status $up 200 "Envoi de $Name"
        return $up.Body.id
    }
    function Tunis([datetime]$Date, [string]$Time = '23:59:59') { $Date.ToString('yyyy-MM-dd') + 'T' + $Time }

    # Deuxième enseignant (co-enseignant), invité comme le premier.
    $teacher2Email = 'enseignant2@example.com'
    $known2 = Get-MailIds $MailpitUrl $teacher2Email
    $invite2 = Invoke-Api POST "$ApiUrl/api/admin/users" @{ firstName = 'Hichem'; lastName = 'Trabelsi'; email = $teacher2Email; role = 'Enseignant' } $adminToken
    $login2 = Invoke-Api POST "$ApiUrl/api/auth/login" @{ email = $teacher2Email; password = $Password }
    if ($login2.Status -ne 200) {
        # Invitation pas encore acceptée (nouvelle, ou envoyée autrefois ailleurs que dans Mailpit) : renvoyée puis acceptée.
        if ($invite2.Status -eq 409) {
            $pending = Find-TestUser $teacher2Email
            Assert-Status (Invoke-Api POST "$ApiUrl/api/admin/users/$($pending.id)/invitation" $null $adminToken) @(200, 201, 202, 204) 'Nouvelle invitation (2e enseignant)'
        }
        else {
            Assert-Status $invite2 201 'Invitation du 2e enseignant'
        }

        $mail2 = Wait-NewMail $MailpitUrl $teacher2Email $known2
        if ($mail2.Text -notmatch 'token=([^\s]+)') { throw 'Lien d''invitation introuvable dans l''e-mail.' }
        Assert-Status (Invoke-Api POST "$ApiUrl/api/invitations/accept" @{ token = [Uri]::UnescapeDataString($Matches[1]); password = $Password; confirmPassword = $Password }) 204 'Acceptation (2e enseignant)'
        $login2 = Invoke-Api POST "$ApiUrl/api/auth/login" @{ email = $teacher2Email; password = $Password }
    }

    Assert-Status $login2 200 'Connexion du 2e enseignant'
    $teacher2Token = $login2.Body.accessToken
    $teacherId = Get-MeId $teacherToken
    $teacher2Id = Get-MeId $teacher2Token
    # Phase pilote : seule enseignant@example.com est autorisée à créer des cours (enseignant2 est co-enseignant).
    $null = Invoke-Api PUT "$ApiUrl/api/admin/classroom/pilots/$teacherId" $null $adminToken
    $teacherToken = Get-Token $teacherEmail $Password

    $tok['club.admin'] = Get-Token 'club.admin@example.com' $Password
    $mine = Invoke-Api GET "$ApiUrl/api/classroom/courses" $null $teacherToken
    $course = @(@($mine.Body.active) + @($mine.Body.archived)) | Where-Object { $_.title -eq 'Électronique analogique' } | Select-Object -First 1
    if ($course) {
        Write-Host '  Cours « Électronique analogique » : déjà créé'
        $courseId = $course.id
        # État forcé : enseignant2 est co-enseignant (ajout sans effet s'il l'est déjà).
        if ($course.status -eq 'Actif') { Assert-Status (Invoke-Api POST "$ApiUrl/api/classroom/courses/$courseId/teachers" @{ userId = $teacher2Id } $teacherToken) 200 'Co-enseignant' }
    }
    else {
        $subjects = @((Invoke-Api GET "$ApiUrl/api/classroom/subjects?program=LEEA&level=1" $null $teacherToken).Body)
        if ($subjects.Count -eq 0) { throw 'Aucune matière LEEA 1 dans l''emploi du temps : relancez le seed une fois l''emploi du temps récupéré.' }
        $subject = ($subjects | Where-Object { $_.name -match 'lectron' } | Select-Object -First 1)
        if (-not $subject) { $subject = $subjects[0] }
        $created = Invoke-Api POST "$ApiUrl/api/classroom/courses" @{
            title = 'Électronique analogique'; description = "Diodes, transistors et amplificateurs. **TP notés** chaque quinzaine, un projet en binôme en fin de semestre."
            subjectKey = $subject.key; program = 'LEEA'; level = 1; semester = 'S1'; classIds = @($groupIds['LEEA1ATD1TP1'], $groupIds['LEEA1ATD1TP2'])
        } $teacherToken
        Assert-Status $created 200 'Création du cours'
        $courseId = $created.Body.summary.id
        if ($teacher2Id) { Assert-Status (Invoke-Api POST "$ApiUrl/api/classroom/courses/$courseId/teachers" @{ userId = $teacher2Id } $teacherToken) 200 'Co-enseignant' }

        # Flux : une annonce, un commentaire.
        $post = Invoke-Api POST "$ApiUrl/api/classroom/courses/$courseId/posts" @{ body = "Bienvenue ! Le premier TP a lieu **jeudi à 10 h** en salle 102. Pensez à imprimer l'énoncé." } $teacherToken
        Assert-Status $post 200 'Annonce du cours'
        $null = Invoke-Api POST "$ApiUrl/api/interactions/comments" @{ content = @{ module = 'Classroom'; type = 'Post'; id = $post.Body.id }; body = 'Faut-il apporter une calculatrice ?'; parentId = $null } $tok['etudiant.verifie']

        # Supports : deux chapitres (fichier, lien, texte).
        $chapters = (Invoke-Api POST "$ApiUrl/api/classroom/courses/$courseId/chapters" @{ title = 'Chapitre 1 — Les diodes' } $teacherToken).Body
        $chapters = (Invoke-Api POST "$ApiUrl/api/classroom/courses/$courseId/chapters" @{ title = 'Chapitre 2 — Le transistor bipolaire' } $teacherToken).Body
        $c1 = $chapters[0].id; $c2 = $chapters[1].id
        $f1 = Send-CourseFile $courseId 'Support' 'cours-diodes.pdf' $teacherToken
        $null = Invoke-Api POST "$ApiUrl/api/classroom/courses/$courseId/materials" @{ chapterId = $c1; kind = 'Fichier'; title = 'Cours : la diode à jonction'; body = $null; url = $null; fileId = $f1 } $teacherToken
        $null = Invoke-Api POST "$ApiUrl/api/classroom/courses/$courseId/materials" @{ chapterId = $c1; kind = 'Lien'; title = 'Simulateur de circuits en ligne'; body = 'Pour vérifier vos montages avant le TP.'; url = 'https://www.falstad.com/circuit/'; fileId = $null } $teacherToken
        $null = Invoke-Api POST "$ApiUrl/api/classroom/courses/$courseId/materials" @{ chapterId = $c1; kind = 'Texte'; title = 'À retenir'; body = "- Seuil d'une diode silicium : **0,6 V**`n- Toujours une résistance en série avec une LED"; url = $null; fileId = $null } $teacherToken
        $author2 = if ($teacher2Token) { $teacher2Token } else { $teacherToken }
        $f2 = Send-CourseFile $courseId 'Support' 'td-transistor.pdf' $author2
        $null = Invoke-Api POST "$ApiUrl/api/classroom/courses/$courseId/materials" @{ chapterId = $c2; kind = 'Fichier'; title = 'TD 2 : polarisation du transistor'; body = $null; url = $null; fileId = $f2 } $author2

        # Devoir passé, retards acceptés : un rendu en retard (delegue), note publiée.
        $statement = 'Rédigez le **compte rendu** du TP (mesures, courbes, conclusion). Un PDF ou des photos de vos feuilles.'
        $a0 = (Invoke-Api POST "$ApiUrl/api/classroom/courses/$courseId/assignments" @{
            title = 'TP 0 — Mesures au multimètre'; statement = $statement; due = (Tunis (Get-Date).AddDays(-1)); maxPoints = 20; mode = 'Individuel'
            groupMin = $null; groupMax = $null; formation = $null; groupsLock = $null; latePolicy = 'AcceptesEnRetard'; showAverage = $false; attachmentIds = @()
        } $teacherToken).Body.summary.id
        $lateFile = Send-CourseFile $courseId 'Rendu' 'tp0-compte-rendu.pdf' $tok['delegue']
        Assert-Status (Invoke-Api POST "$ApiUrl/api/classroom/assignments/$a0/my-submission" @{ fileIds = @($lateFile) } $tok['delegue']) 200 'Rendu en retard'
        $delegueId = Get-MeId $tok['delegue']
        $null = Invoke-Api PUT "$ApiUrl/api/classroom/assignments/$a0/grades/$delegueId" @{ points = 13.5; comment = 'Mesures correctes, conclusion trop courte. Rendu en retard.' } $teacherToken
        $null = Invoke-Api POST "$ApiUrl/api/classroom/assignments/$a0/grades/publish" @{ userIds = @($delegueId) } $teacherToken

        # Devoir individuel à venir : rendus à l'heure (2 versions pour etudiant.verifie), une note en brouillon.
        $att = Send-CourseFile $courseId 'PieceJointe' 'enonce-tp1.pdf' $teacherToken
        $a1 = (Invoke-Api POST "$ApiUrl/api/classroom/courses/$courseId/assignments" @{
            title = 'TP 1 — Redressement simple alternance'; statement = $statement; due = (Tunis (Get-Date).AddDays(5)); maxPoints = 20; mode = 'Individuel'
            groupMin = $null; groupMax = $null; formation = $null; groupsLock = $null; latePolicy = 'Refuses'; showAverage = $false; attachmentIds = @($att)
        } $teacherToken).Body.summary.id
        $v1 = Send-CourseFile $courseId 'Rendu' 'tp1-brouillon.pdf' $tok['etudiant.verifie']
        $null = Invoke-Api POST "$ApiUrl/api/classroom/assignments/$a1/my-submission" @{ fileIds = @($v1) } $tok['etudiant.verifie']
        $v2 = Send-CourseFile $courseId 'Rendu' 'tp1-compte-rendu.pdf' $tok['etudiant.verifie']
        $null = Invoke-Api POST "$ApiUrl/api/classroom/assignments/$a1/my-submission" @{ fileIds = @($v2) } $tok['etudiant.verifie']
        $other = Send-CourseFile $courseId 'Rendu' 'tp1-youssef.pdf' $tok['club.admin']
        $null = Invoke-Api POST "$ApiUrl/api/classroom/assignments/$a1/my-submission" @{ fileIds = @($other) } $tok['club.admin']
        $null = Invoke-Api PUT "$ApiUrl/api/classroom/assignments/$a1/grades/$verifiedId" @{ points = 16; comment = 'Très bon compte rendu.' } $teacherToken

        # Projet en binôme formé par les étudiants (verrouillage dans 3 jours) : etudiant.verifie + delegue, rendu à l'heure.
        $a2 = (Invoke-Api POST "$ApiUrl/api/classroom/courses/$courseId/assignments" @{
            title = 'Projet — Oscillateur à pont de Wien'; statement = 'Concevoir, simuler puis réaliser l''oscillateur. Rendre le rapport (PDF) et les fichiers de simulation (ZIP).'
            due = (Tunis (Get-Date).AddDays(10)); maxPoints = 20; mode = 'Groupe'; groupMin = 2; groupMax = 2; formation = 'Etudiants'
            groupsLock = (Tunis (Get-Date).AddDays(3) '18:00:00'); latePolicy = 'AcceptesEnRetard'; showAverage = $true; attachmentIds = @()
        } $teacherToken).Body.summary.id
        $groups = Invoke-Api POST "$ApiUrl/api/classroom/assignments/$a2/groups" @{ name = 'Les oscillateurs'; memberIds = $null } $tok['etudiant.verifie']
        $gid = (@($groups.Body.groups) | Where-Object { $_.mine } | Select-Object -First 1).id
        $null = Invoke-Api POST "$ApiUrl/api/classroom/assignments/$a2/groups/$gid/invite" @{ userIds = @($delegueId) } $tok['etudiant.verifie']
        $null = Invoke-Api POST "$ApiUrl/api/classroom/assignments/$a2/groups/$gid/accept" $null $tok['delegue']
        $p = Send-CourseFile $courseId 'Rendu' 'rapport-oscillateur.pdf' $tok['etudiant.verifie']
        $null = Invoke-Api POST "$ApiUrl/api/classroom/assignments/$a2/my-submission" @{ fileIds = @($p) } $tok['etudiant.verifie']

        # Exception : etudiant.td2 (autre classe) demande à rejoindre avec le code d'accès.
        $code = (Invoke-Api GET "$ApiUrl/api/classroom/courses/$courseId" $null $teacherToken).Body.accessCode
        $null = Invoke-Api POST "$ApiUrl/api/classroom/join" @{ code = $code } $tok['etudiant.td2']
        Write-Host "  Cours « Électronique analogique » créé (code d'accès $code)"
    }

    Write-Host '  enseignant@example.com (pilote, propriétaire) et enseignant2@example.com (co-enseignant) ; 3 devoirs, 4 rendus (dont 1 en retard), 1 note publiée, 1 en brouillon, 1 demande par code (etudiant.td2)'
}

# ---------- 9. Salles libres et jours sans cours ----------
# Jours sans cours : hors flag (ils s'appliquent aussi à l'emploi du temps des classes).
$closures = Invoke-Api GET "$ApiUrl/api/admin/timetable/closures" $null $adminToken
Assert-Status $closures 200 'Jours sans cours'
if (@($closures.Body | Where-Object { $_.label -eq "Vacances d'hiver" }).Count -eq 0) {
    Assert-Status (Invoke-Api POST "$ApiUrl/api/admin/timetable/closures" @{ label = "Vacances d'hiver"; startDate = '2026-12-21'; endDate = '2027-01-03' } $adminToken) 200 "Vacances d'hiver"
}
Write-Host "Jours sans cours : Vacances d'hiver (21/12/2026 → 03/01/2027)"

# Salles : seulement si le flag est activé (ROOM_OCCUPANCY_ENABLED=true dans .env en local).
$filters = Invoke-Api GET "$ApiUrl/api/rooms/filters" $null $adminToken
if ($filters.Status -eq 404) {
    Write-Host 'Salles libres : désactivées (ROOM_OCCUPANCY_ENABLED=false), étape ignorée'
}
else {
    Assert-Status $filters 200 'Salles (catalogue)'
    $rooms = (Invoke-Api GET "$ApiUrl/api/admin/rooms" $null $adminToken).Body
    function Set-Room([string]$Key, [hashtable]$Fields) {
        $room = $rooms | Where-Object { $_.key -eq $Key } | Select-Object -First 1
        if (-not $room) { Write-Host "  (salle $Key absente de l'emploi du temps, ignorée)"; return }
        $body = @{ building = $room.building; type = $room.type; floor = $room.floor; capacity = $room.capacity; hidden = $room.hidden }
        foreach ($k in $Fields.Keys) { $body[$k] = $Fields[$k] }
        Assert-Status (Invoke-Api PUT "$ApiUrl/api/admin/rooms/$Key" $body $adminToken) 204 "Salle $Key"
    }
    Set-Room 'a-1' @{ capacity = 220 }
    Set-Room 'a-b' @{ capacity = 180 }
    Set-Room 'a-c' @{ capacity = 180 }
    Set-Room '102' @{ capacity = 40 }
    Set-Room '103' @{ capacity = 40 }
    Set-Room 'inf-301' @{ capacity = 24 }
    Set-Room 'dep-chim' @{ hidden = $true }
    foreach ($key in 'a-1', '102') {
        $null = Invoke-Api PUT "$ApiUrl/api/rooms/$key/favorite" $null $tok['etudiant.verifie']
    }
    Write-Host "Salles libres : $(@($rooms).Count) salles, capacités (A-1, A-B, A-C, 102, 103, INF.301), DEP CHIM masquée, 2 favoris pour etudiant.verifie"
}

Write-Host ''
Write-Host 'Comptes de test prêts :'
[pscustomobject[]]@(
    [pscustomobject]@{ Compte = 'Admin (espace administration)';            Email = $adminEmail;                         MotDePasse = $AdminPassword }
    [pscustomobject]@{ Compte = 'Enseignant pilote (cours)';               Email = $teacherEmail;                       MotDePasse = $Password }
    [pscustomobject]@{ Compte = 'Co-enseignant (Classroom)';               Email = 'enseignant2@example.com';          MotDePasse = $Password }
    [pscustomobject]@{ Compte = 'Délégué LEEA1ATD1TP1 (groupe secret)';    Email = 'delegue@example.com';               MotDePasse = $Password }
    [pscustomobject]@{ Compte = 'Délégué MPSD1-pinfo';                     Email = 'delegue2@example.com';              MotDePasse = $Password }
    [pscustomobject]@{ Compte = 'Étudiant vérifié TD1 (groupe visible)';   Email = 'etudiant.verifie@example.com';      MotDePasse = $Password }
    [pscustomobject]@{ Compte = 'Étudiant vérifié TD2 (Club Théâtre)';     Email = 'etudiant.td2@example.com';          MotDePasse = $Password }
    [pscustomobject]@{ Compte = 'Étudiant vérifié MPSD (demande de club)'; Email = 'etudiant.mpsd@example.com';         MotDePasse = $Password }
    [pscustomobject]@{ Compte = 'Responsable Club Robotique';              Email = 'club.responsable@example.com';      MotDePasse = $Password }
    [pscustomobject]@{ Compte = 'Admin du Club Robotique';                 Email = 'club.admin@example.com';            MotDePasse = $Password }
    [pscustomobject]@{ Compte = 'Rédacteur du Club Robotique';             Email = 'club.redacteur@example.com';        MotDePasse = $Password }
    [pscustomobject]@{ Compte = 'Invité dans un groupe secret';            Email = 'etudiant.invite@example.com';       MotDePasse = $Password }
    [pscustomobject]@{ Compte = 'Étudiant non vérifié';                    Email = 'etudiant.nonverifie@example.com';   MotDePasse = $Password }
    [pscustomobject]@{ Compte = 'Autre classe, non vérifié';               Email = 'etudiant.autreclasse@example.com';  MotDePasse = $Password }
    [pscustomobject]@{ Compte = 'Compte suspendu (connexion refusée)';     Email = 'etudiant.suspendu@example.com';     MotDePasse = $Password }
) | Format-Table -AutoSize
Write-Host "Les e-mails envoyés pendant le seed restent visibles dans Mailpit : $MailpitUrl"
