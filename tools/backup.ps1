<#
.SYNOPSIS
  Backup do banco local (PROMPT 09): pg_dump no formato custom, dentro do container, salvo em .data/backups.

.DESCRIPTION
  Gera .data/backups/griffy-AAAAMMDD-HHMMSS.dump (fora do Git). Mantém os 30 mais recentes.
  Para o banco oficial (Neon), o backup automático roda no GitHub Actions (.github/workflows/backup.yml).

.EXAMPLE
  .\tools\backup.ps1
#>
[CmdletBinding()]
param(
    [string]$Container = 'griffy-postgres-1',
    [int]$Keep = 30
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$dir = Join-Path $root '.data/backups'
New-Item -ItemType Directory -Force $dir | Out-Null

$stamp = (Get-Date).ToString('yyyyMMdd-HHmmss')
$file = Join-Path $dir "griffy-$stamp.dump"
$inside = "/tmp/griffy-$stamp.dump"

docker exec $Container pg_dump -U griffy -d griffy -Fc -f $inside
if ($LASTEXITCODE -ne 0) { throw 'pg_dump falhou. O banco está rodando? (pnpm db:up)' }
docker cp "${Container}:$inside" $file
docker exec $Container rm -f $inside | Out-Null

Get-ChildItem $dir -Filter 'griffy-*.dump' | Sort-Object LastWriteTime -Descending | Select-Object -Skip $Keep | Remove-Item -Confirm:$false
$size = [math]::Round((Get-Item $file).Length / 1KB, 1)
Write-Host "Backup salvo: $file ($size KB)"
