# Griffy Champions League - preparacao do ambiente local de desenvolvimento.
# Gera (somente se ainda nao existirem):
#   - .env na raiz com senha aleatoria do Postgres local (fora do Git)
#   - user-secrets da API: Api:LocalToken e ConnectionStrings:Griffy (Postgres local)
# Nada e impresso alem do token local, que voce cola uma vez no admin (Configuracoes).
# Uso: powershell -ExecutionPolicy Bypass -File tools\setup-local.ps1 [-RotateToken]

param([switch]$RotateToken)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$api = Join-Path $root 'src\Griffy.Api'

function New-RandomSecret([int]$bytes) {
    $buffer = New-Object byte[] $bytes
    # Compatible with Windows PowerShell 5.1 (.NET Framework) and PowerShell 7.
    $rng = [System.Security.Cryptography.RandomNumberGenerator]::Create()
    try { $rng.GetBytes($buffer) } finally { $rng.Dispose() }
    return ([Convert]::ToBase64String($buffer)).Replace('+', '-').Replace('/', '_').TrimEnd('=')
}

# 1. .env com a senha do Postgres local
$envFile = Join-Path $root '.env'
if (-not (Test-Path $envFile)) {
    $password = New-RandomSecret 24
    "POSTGRES_PASSWORD=$password`nPOSTGRES_PORT=55432`n" | Out-File -FilePath $envFile -Encoding ascii -NoNewline
    Write-Host '.env criado com senha aleatoria do Postgres local.' -ForegroundColor Green
} else {
    Write-Host '.env ja existe; mantido.' -ForegroundColor DarkGray
}

$envValues = @{}
Get-Content $envFile | ForEach-Object { if ($_ -match '^\s*([A-Z_]+)=(.*)$') { $envValues[$Matches[1]] = $Matches[2] } }

# 2. user-secrets da API
$existing = dotnet user-secrets list --project $api 2>$null
if ($RotateToken -or -not ($existing -match '^Api:LocalToken = ')) {
    $token = New-RandomSecret 32
    dotnet user-secrets set 'Api:LocalToken' $token --project $api | Out-Null
    Write-Host ''
    Write-Host 'Token local da API (cole em Admin > Configuracoes):' -ForegroundColor Yellow
    Write-Host "  $token"
    Write-Host ''
} else {
    Write-Host 'Api:LocalToken ja existe; mantido (use -RotateToken para gerar outro).' -ForegroundColor DarkGray
}

if (-not ($existing -match '^ConnectionStrings:Griffy = ')) {
    $port = if ($envValues['POSTGRES_PORT']) { $envValues['POSTGRES_PORT'] } else { '55432' }
    $connection = "Host=127.0.0.1;Port=$port;Database=griffy;Username=griffy;Password=$($envValues['POSTGRES_PASSWORD'])"
    dotnet user-secrets set 'ConnectionStrings:Griffy' $connection --project $api | Out-Null
    Write-Host 'ConnectionStrings:Griffy (Postgres local) gravada em user-secrets.' -ForegroundColor Green
}

Write-Host 'Pronto. Proximos passos: docker compose up -d ; dotnet run --project src/Griffy.Api ; pnpm dev' -ForegroundColor Green
