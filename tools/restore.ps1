<#
.SYNOPSIS
  Restauração validada (PROMPT 09): restaura o backup num banco temporário, confere e só então substitui.

.DESCRIPTION
  1. Restaura o arquivo em "griffy_restore_check" e confere: migrações aplicadas e contagem de campeonatos,
     participantes e partidas.
  2. Sem -Apply, para aí (só validação). Com -Apply, pede que você digite RESTAURAR, faz um backup de segurança
     do banco atual e substitui o banco "griffy" pelo conteúdo validado.
  Pare a API antes de aplicar.

.EXAMPLE
  .\tools\restore.ps1 -File .data\backups\griffy-20261130-120000.dump
  .\tools\restore.ps1 -File .data\backups\griffy-20261130-120000.dump -Apply
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$File,
    [switch]$Apply,
    [string]$Container = 'griffy-postgres-1'
)

$ErrorActionPreference = 'Stop'
if (-not (Test-Path $File)) { throw "Arquivo não encontrado: $File" }
$inside = '/tmp/griffy-restore.dump'
docker cp $File "${Container}:$inside"

function Invoke-Sql([string]$db, [string]$sql) {
    $out = docker exec $Container psql -U griffy -d $db -tA -c $sql
    if ($LASTEXITCODE -ne 0) { throw "psql falhou: $sql" }
    return $out
}

Invoke-Sql 'postgres' 'DROP DATABASE IF EXISTS griffy_restore_check;' | Out-Null
Invoke-Sql 'postgres' 'CREATE DATABASE griffy_restore_check;' | Out-Null
docker exec $Container pg_restore -U griffy -d griffy_restore_check --no-owner $inside
if ($LASTEXITCODE -ne 0) { throw 'pg_restore falhou: o arquivo não é um backup válido.' }

# No quoted identifiers: Windows PowerShell 5.1 strips embedded double quotes when calling native programs.
$migration = (Invoke-Sql 'griffy_restore_check' 'SELECT * FROM griffy.__ef_migrations_history ORDER BY 1 DESC LIMIT 1;').Split('|')[0]
$counts = Invoke-Sql 'griffy_restore_check' 'SELECT (SELECT count(*) FROM griffy.seasons) || '' campeonatos, '' || (SELECT count(*) FROM griffy.participants) || '' participantes, '' || (SELECT count(*) FROM griffy.matches) || '' partidas'';'
Write-Host "Backup válido. Última migração: $migration. Conteúdo: $counts."

if (-not $Apply) {
    Invoke-Sql 'postgres' 'DROP DATABASE griffy_restore_check;' | Out-Null
    Write-Host 'Somente validação (use -Apply para restaurar de verdade).'
    return
}

$answer = Read-Host 'Isto SUBSTITUI o banco atual. Digite RESTAURAR para confirmar'
if ($answer -ne 'RESTAURAR') {
    Invoke-Sql 'postgres' 'DROP DATABASE griffy_restore_check;' | Out-Null
    Write-Host 'Cancelado. Nada foi alterado.'
    return
}

& (Join-Path $PSScriptRoot 'backup.ps1') -Container $Container
Invoke-Sql 'postgres' "SELECT pg_terminate_backend(pid) FROM pg_stat_activity WHERE datname = 'griffy' AND pid <> pg_backend_pid();" | Out-Null
Invoke-Sql 'postgres' 'DROP DATABASE griffy;' | Out-Null
Invoke-Sql 'postgres' 'ALTER DATABASE griffy_restore_check RENAME TO griffy;' | Out-Null
docker exec $Container rm -f $inside | Out-Null
Write-Host 'Restaurado. Suba a API de novo (pnpm api) e publique (Configurações > Publicar).'
