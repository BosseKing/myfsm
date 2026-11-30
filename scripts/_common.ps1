# Fonctions partagées par les scripts de test manuel (Windows PowerShell 5.1 et PowerShell 7).

$ErrorActionPreference = 'Stop'
$RepoRoot = Split-Path -Parent $PSScriptRoot

# Lit le fichier .env du dépôt (s'il existe) : KEY=VALUE, lignes # ignorées.
function Read-DotEnv {
    $values = @{}
    $path = Join-Path $RepoRoot '.env'
    if (Test-Path $path) {
        foreach ($line in Get-Content $path) {
            if ($line -match '^\s*([A-Za-z_][A-Za-z0-9_]*)\s*=\s*(.*)\s*$') {
                $values[$Matches[1]] = $Matches[2].Trim().Trim('"')
            }
        }
    }
    return $values
}

function Get-Setting([hashtable]$DotEnv, [string]$Name, [string]$Default) {
    if ($DotEnv.ContainsKey($Name) -and $DotEnv[$Name]) { return $DotEnv[$Name] }
    return $Default
}

# Appel HTTP qui ne lève pas d'exception sur un code 4xx/5xx : renvoie { Status, Body }.
# Limite de débit de l'authentification (60 par minute et par IP) : on attend la fenêtre suivante et on réessaie.
# Seul « rate_limited » est réessayé : les autres 429 (quotas métier, délai après un refus) sont des réponses attendues.
function Invoke-Api {
    param(
        [Parameter(Mandatory)] [string]$Method,
        [Parameter(Mandatory)] [string]$Url,
        $Body = $null,
        [string]$Token = $null
    )
    for ($attempt = 1; ; $attempt++) {
        $r = Invoke-ApiOnce $Method $Url $Body $Token
        if ($r.Status -ne 429 -or $attempt -ge 4 -or "$($r.Raw)" -notmatch '"rate_limited"') { return $r }
        Write-Host "  (limite de débit atteinte : nouvel essai dans 30 s)"
        Start-Sleep -Seconds 30
    }
}

function Invoke-ApiOnce {
    param(
        [Parameter(Mandatory)] [string]$Method,
        [Parameter(Mandatory)] [string]$Url,
        $Body = $null,
        [string]$Token = $null
    )

    $headers = @{}
    if ($Token) { $headers['Authorization'] = "Bearer $Token" }
    $params = @{ Method = $Method; Uri = $Url; Headers = $headers; UseBasicParsing = $true }
    if ($null -ne $Body) {
        $params['ContentType'] = 'application/json; charset=utf-8'
        $params['Body'] = [Text.Encoding]::UTF8.GetBytes(($Body | ConvertTo-Json -Depth 10))
    }

    try {
        $response = Invoke-WebRequest @params
        $status = [int]$response.StatusCode
        $content = $response.Content
    }
    catch {
        if ($null -eq $_.Exception.Response) { throw }
        $errorResponse = $_.Exception.Response
        $status = [int]$errorResponse.StatusCode
        $content = $_.ErrorDetails.Message
        # Windows PowerShell 5.1 ne remplit pas ErrorDetails pour application/problem+json : lecture du flux.
        if (-not $content -and $errorResponse -is [System.Net.HttpWebResponse]) {
            $stream = $errorResponse.GetResponseStream()
            if ($stream.CanSeek) { $stream.Position = 0 }
            $content = (New-Object IO.StreamReader($stream, [Text.Encoding]::UTF8)).ReadToEnd()
        }
    }

    $json = $null
    if ($content) {
        if ($content -is [byte[]]) { $content = [Text.Encoding]::UTF8.GetString($content) }
        try { $json = $content | ConvertFrom-Json } catch { $json = $content }
    }
    return [pscustomobject]@{ Status = $status; Body = $json; Raw = $content }
}

# Envoi multipart (champ « files ») : PowerShell 5.1 n'a pas -Form, on passe par HttpClient. Renvoie { Status, Body }.
function Invoke-Upload {
    param(
        [Parameter(Mandatory)] [string]$Url,
        [Parameter(Mandatory)] [object[]]$Files,   # @(@{ Name = 'x.pdf'; Bytes = [byte[]] }, ...)
        [string]$Token = $null,
        [string]$FieldName = 'files',
        [hashtable]$Fields = @{}
    )

    Add-Type -AssemblyName System.Net.Http
    $client = New-Object System.Net.Http.HttpClient
    # Même identification qu'Invoke-WebRequest : sans User-Agent, la protection anti-robots refuse la requête.
    $null = $client.DefaultRequestHeaders.UserAgent.TryParseAdd([Microsoft.PowerShell.Commands.PSUserAgent]::InternetExplorer)
    try {
        if ($Token) { $client.DefaultRequestHeaders.Authorization = New-Object System.Net.Http.Headers.AuthenticationHeaderValue('Bearer', $Token) }
        $form = New-Object System.Net.Http.MultipartFormDataContent
        foreach ($k in $Fields.Keys) { $form.Add((New-Object System.Net.Http.StringContent([string]$Fields[$k])), $k) }
        foreach ($file in $Files) {
            $part = New-Object System.Net.Http.ByteArrayContent(,[byte[]]$file.Bytes)
            $part.Headers.ContentType = New-Object System.Net.Http.Headers.MediaTypeHeaderValue('application/octet-stream')
            $form.Add($part, $FieldName, $file.Name)
        }

        $response = $client.PostAsync($Url, $form).GetAwaiter().GetResult()
        $content = $response.Content.ReadAsStringAsync().GetAwaiter().GetResult()
        $json = $null
        if ($content) { try { $json = $content | ConvertFrom-Json } catch { $json = $content } }
        return [pscustomobject]@{ Status = [int]$response.StatusCode; Body = $json }
    }
    finally { $client.Dispose() }
}

function Assert-Status($Response, [int[]]$Expected, [string]$What) {
    if ($Expected -notcontains $Response.Status) {
        $detail = if ($Response.Body) { $Response.Body | ConvertTo-Json -Depth 10 -Compress } else { '' }
        throw "$What : HTTP $($Response.Status) (attendu $($Expected -join '/')). $detail"
    }
}

function Wait-ApiHealthy([string]$ApiUrl, [int]$TimeoutSeconds = 120) {
    Write-Host "Attente de l'API ($ApiUrl/health)..." -NoNewline
    $deadline = (Get-Date).AddSeconds($TimeoutSeconds)
    while ((Get-Date) -lt $deadline) {
        try {
            $r = Invoke-WebRequest -Uri "$ApiUrl/health" -UseBasicParsing -TimeoutSec 5
            if ($r.StatusCode -eq 200) { Write-Host ' OK'; return }
        }
        catch { }
        Write-Host '.' -NoNewline
        Start-Sleep -Seconds 2
    }
    throw "L'API ne répond pas sur $ApiUrl/health après $TimeoutSeconds s."
}

# Identifiants des e-mails déjà reçus par Mailpit pour une adresse.
function Get-MailIds([string]$MailpitUrl, [string]$To) {
    $query = [Uri]::EscapeDataString("to:`"$To`"")
    $search = Invoke-RestMethod -Uri "$MailpitUrl/api/v1/search?query=$query" -UseBasicParsing
    return @($search.messages | ForEach-Object { $_.ID })
}

# Attend (20 s max : l'envoi est asynchrone) un NOUVEL e-mail pour l'adresse et renvoie son contenu.
function Wait-NewMail([string]$MailpitUrl, [string]$To, [string[]]$KnownIds) {
    for ($i = 0; $i -lt 40; $i++) {
        $new = Get-MailIds $MailpitUrl $To | Where-Object { $KnownIds -notcontains $_ } | Select-Object -First 1
        if ($new) {
            return Invoke-RestMethod -Uri "$MailpitUrl/api/v1/message/$new" -UseBasicParsing
        }
        Start-Sleep -Milliseconds 500
    }
    throw "Aucun nouvel e-mail reçu dans Mailpit pour $To."
}
