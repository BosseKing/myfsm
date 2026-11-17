<#
.SYNOPSIS
    Génère api.rider.http (syntaxe JetBrains : Rider / IntelliJ) à partir de api.http (syntaxe REST Client).

.DESCRIPTION
    api.http est la SEULE source à modifier. Ce script :
      - remplace chaque {{nom.response.body.$.chemin}} par une variable globale {{…}} ;
      - ajoute après la requête « # @name nom » un handler  > {% client.global.set(...) %} ;
      - supprime les lignes « @var = {{nom.response…}} » (la variable globale prend leur nom).
    Filtres JSONPath gérés : [?(@.prop=='valeur')].

.EXAMPLE
    powershell -ExecutionPolicy Bypass -File scripts/generate-rider-http.ps1
#>
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$source = Join-Path $root 'api.http'
$target = Join-Path $root 'api.rider.http'
$utf8 = New-Object Text.UTF8Encoding($false)

$lines = [IO.File]::ReadAllLines($source, $utf8)
$refPattern = '\{\{(\w+)\.response\.body\.\$([^}]*)\}\}'

function ConvertTo-JsPath([string]$path) {
    $js = [regex]::Replace($path, "\[\?\(@\.(\w+)\s*==\s*'([^']*)'\)\]", ".find(x => x.`$1 === '`$2')")
    return "response.body$js"
}

# 1. Variables : nom de requête -> liste de (variable, expression JS).
$handlers = [ordered]@{}
$varByRef = @{}
function Register-Ref([string]$request, [string]$path, [string]$variable) {
    $key = "$request|$path"
    if ($varByRef.ContainsKey($key)) { return $varByRef[$key] }
    if (-not $variable) {
        $variable = if ($path -eq '.accessToken') { "${request}Token" } else { $request + '_' + ($path -replace '[^A-Za-z0-9]+', '_').Trim('_') }
    }
    $varByRef[$key] = $variable
    if (-not $handlers.Contains($request)) { $handlers[$request] = New-Object System.Collections.ArrayList }
    [void]$handlers[$request].Add(@($variable, (ConvertTo-JsPath $path)))
    return $variable
}

$kept = New-Object System.Collections.ArrayList
foreach ($line in $lines) {
    if ($line -match "^@(\w+)\s*=\s*$refPattern\s*$") {
        [void](Register-Ref $Matches[2] $Matches[3] $Matches[1])
        continue
    }
    [void]$kept.Add($line)
}

$converted = foreach ($line in $kept) {
    [regex]::Replace($line, $refPattern, { param($m) '{{' + (Register-Ref $m.Groups[1].Value $m.Groups[2].Value $null) + '}}' })
}

# 2. Insertion des handlers à la fin de chaque requête nommée.
$output = New-Object System.Collections.ArrayList
$pending = $null
function Flush-Handler {
    if (-not $script:pending) { return }
    if ($handlers.Contains($script:pending)) {
        while ($output.Count -gt 0 -and $output[$output.Count - 1] -match '^\s*$') { $output.RemoveAt($output.Count - 1) }
        [void]$output.Add('')
        [void]$output.Add('> {%')
        foreach ($pair in $handlers[$script:pending]) {
            [void]$output.Add("    client.global.set(`"$($pair[0])`", $($pair[1]));")
        }
        [void]$output.Add('%}')
        [void]$output.Add('')
    }
    $script:pending = $null
}

foreach ($line in $converted) {
    if ($line -match '^###') { Flush-Handler }
    if ($line -match '^# @name (\w+)') { Flush-Handler; $pending = $Matches[1] }
    [void]$output.Add($line)
}
Flush-Handler

$header = @(
    '# FICHIER GÉNÉRÉ par scripts/generate-rider-http.ps1 à partir de api.http — ne pas modifier à la main.',
    '# Syntaxe JetBrains (Rider / IntelliJ HTTP Client) : les tokens passent par client.global.set().',
    ''
)
$text = (($header + $output) -join "`n").Replace(
    'Pour l''extension VS Code « REST Client » (humao.rest-client) et Visual Studio 2022.',
    'Version Rider / IntelliJ (HTTP Client JetBrains). Source : api.http (VS Code REST Client).').Replace(
    '# Rider / IntelliJ : utiliser api.rider.http (mêmes requêtes, syntaxe JetBrains).',
    '# Exécuter les requêtes dans l''ordre (flèche verte à gauche de chaque requête).').Replace(
    '(« Send Request » au-dessus de chaque requête)', '(flèche verte)').Replace(
    '(# @name + {{nom.response…}})', '(handlers > {% client.global.set %})').Replace(
    'conservé par REST Client comme', 'conservé par le client HTTP comme')
[IO.File]::WriteAllText($target, $text.TrimEnd() + "`n", $utf8)
Write-Host "api.rider.http généré ($($handlers.Count) requêtes nommées, $($varByRef.Count) variables)."
