<#
.SYNOPSIS
  Modo local da escrita pública (MVP 2, ADR-007): liga o Worker da fila na sua máquina, sem Cloudflare.

.DESCRIPTION
  Gera chaves novas e aleatórias só para o teste local e grava:
    - apps/inbox-worker/.dev.vars (fora do Git): segredos do Worker local, chaves de TESTE do Turnstile e origem
      http://localhost:5174;
    - user-secrets da API no perfil Development (store griffy-champions-league-api): Invites:*, Inbox:*,
      Publishing:InboxUrl, Publishing:TurnstileSiteKey e Publishing:SiteUrl.
  Nunca toca os stores de Staging ou Production. Nenhum valor secreto é mostrado na tela.

  Depois rode o Worker com `pnpm inbox:local` (ver docs/setup-local.md, seção 10).

.PARAMETER Remove
  Desliga o modo local: apaga .dev.vars, remove os user-secrets acima e restaura o Publishing:SiteUrl anterior.
#>
param([switch]$Remove)

$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$api = Join-Path $root 'src/Griffy.Api'
$devVars = Join-Path $root 'apps/inbox-worker/.dev.vars'
$stateDir = Join-Path $root '.data'
$state = Join-Path $stateDir 'inbox-local.json'
$siteUrl = 'http://localhost:5174'
$workerUrl = 'http://127.0.0.1:8787'
# Cloudflare's documented Turnstile test keys (always pass). They are public and only work with each other.
$testSiteKey = '1x00000000000000000000AA'
$testSecret = '1x0000000000000000000000000000000AA'
$keys = @('Invites:CurrentKid', 'Invites:Keys:k1', 'Inbox:BaseUrl', 'Inbox:PullToken', 'Publishing:InboxUrl', 'Publishing:TurnstileSiteKey')

function Get-Secrets {
    $map = @{}
    foreach ($line in (dotnet user-secrets list --project $api 2>$null)) {
        if ($line -match '^(.+?) = (.*)$') { $map[$Matches[1]] = $Matches[2] }
    }
    return $map
}

function Set-Secret([string]$name, [string]$value) {
    dotnet user-secrets set $name $value --project $api | Out-Null
    if ($LASTEXITCODE -ne 0) { throw "Falha ao gravar o user-secret $name." }
}

# Works on Windows PowerShell 5.1 (.NET Framework has no static RandomNumberGenerator.GetBytes).
function New-RandomBytes([int]$count) {
    $bytes = New-Object byte[] $count
    $rng = [Security.Cryptography.RandomNumberGenerator]::Create()
    try { $rng.GetBytes($bytes) } finally { $rng.Dispose() }
    return , $bytes
}

function New-Hex([int]$count) {
    -join ((New-RandomBytes $count) | ForEach-Object { $_.ToString('x2') })
}

if ($Remove) {
    foreach ($name in $keys) { dotnet user-secrets remove $name --project $api | Out-Null }
    $previous = if (Test-Path $state) { (Get-Content $state -Raw | ConvertFrom-Json).previousSiteUrl } else { $null }
    if ($previous) { Set-Secret 'Publishing:SiteUrl' $previous } else { dotnet user-secrets remove 'Publishing:SiteUrl' --project $api | Out-Null }
    Remove-Item $devVars, $state -ErrorAction SilentlyContinue
    Write-Host 'Modo local da escrita pública desligado. Publique de novo para tirar o envio pelo site do manifesto local.'
    return
}

$current = Get-Secrets
if (-not $current.ContainsKey('Api:LocalToken')) {
    throw 'Rode antes o setup local (pnpm setup): o store de Development ainda não existe.'
}

# Remember the organizer's own SiteUrl (used in art captions) to restore it with -Remove.
if (-not (Test-Path $state)) {
    New-Item -ItemType Directory -Force $stateDir | Out-Null
    @{ previousSiteUrl = $current['Publishing:SiteUrl'] } | ConvertTo-Json | Out-File $state -Encoding utf8
}

$inviteKey = [Convert]::ToBase64String((New-RandomBytes 32))
$pullToken = New-Hex 32

Set-Secret 'Invites:CurrentKid' 'k1'
Set-Secret 'Invites:Keys:k1' $inviteKey
Set-Secret 'Inbox:BaseUrl' $workerUrl
Set-Secret 'Inbox:PullToken' $pullToken
Set-Secret 'Publishing:InboxUrl' $workerUrl
Set-Secret 'Publishing:TurnstileSiteKey' $testSiteKey
Set-Secret 'Publishing:SiteUrl' $siteUrl

$lines = @(
    '# Modo local (tools/inbox-local.ps1). Fora do Git. Chaves só de teste, geradas agora.'
    "INVITE_KEYS='{`"k1`":`"$inviteKey`"}'"
    "PULL_TOKEN=$pullToken"
    "TURNSTILE_SECRET=$testSecret"
    "LOG_SALT=$(New-Hex 32)"
    "ALLOWED_ORIGIN=$siteUrl"
    'TURNSTILE_HOSTNAME=example.com'
)
[IO.File]::WriteAllLines($devVars, $lines)

Write-Host 'Modo local da escrita pública ligado (chaves novas, só para teste).'
Write-Host '1. Reinicie a API (pnpm api) para ler os user-secrets.'
Write-Host '2. Em outro terminal: pnpm inbox:local  (Worker em http://127.0.0.1:8787)'
Write-Host '3. No admin: Publicar agora. O site local passa a aceitar envios em /convite.'
Write-Host 'Para desligar: powershell -ExecutionPolicy Bypass -File tools\inbox-local.ps1 -Remove'
