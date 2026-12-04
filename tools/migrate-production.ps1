<#
.SYNOPSIS
  Aplica as migrations no banco oficial (Neon) com o usuário de migrations (dono do schema).

.DESCRIPTION
  Em produção a API nunca altera o schema sozinha. Este script pede a connection string do usuário de migrations
  sem exibi-la, mostra as migrations pendentes e só aplica depois que você digitar MIGRAR.
  A connection string não é salva em lugar nenhum. Faça um backup antes (workflow "Backup database").
  Com -Target Mvp2 aplica na branch mvp2 do Neon (staging do MVP 2, D19) e pede outra palavra de confirmação,
  para nunca confundir os dois bancos.

.EXAMPLE
  .\tools\migrate-production.ps1

.EXAMPLE
  .\tools\migrate-production.ps1 -Target Mvp2
#>
[CmdletBinding()]
param(
    [ValidateSet('Production', 'Mvp2')]
    [string]$Target = 'Production'
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
Set-Location $root

$label = if ($Target -eq 'Mvp2') { 'branch mvp2 do Neon (staging)' } else { 'banco OFICIAL (produção)' }
$word = if ($Target -eq 'Mvp2') { 'MIGRAR-MVP2' } else { 'MIGRAR' }
Write-Host "Destino: $label"

$secure = Read-Host "Connection string do usuário de migrations, $label (SSL Mode=VerifyFull)" -AsSecureString
$bstr = [Runtime.InteropServices.Marshal]::SecureStringToBSTR($secure)
try {
    $connection = [Runtime.InteropServices.Marshal]::PtrToStringBSTR($bstr)
} finally {
    [Runtime.InteropServices.Marshal]::ZeroFreeBSTR($bstr)
}
if ($connection -notmatch 'SSL Mode=VerifyFull') { throw 'Use SSL Mode=VerifyFull na connection string do Neon.' }

$ef = @('ef', '--project', 'src/Griffy.Infrastructure', '--startup-project', 'src/Griffy.Infrastructure', '--configuration', 'Release')
Write-Host 'Migrations do repositório (as pendentes aparecem como "Pending"):'
& dotnet @ef migrations list --connection $connection
if ($LASTEXITCODE -ne 0) { throw 'Não foi possível ler as migrations. Confira a connection string.' }

$answer = Read-Host "Digite $word para aplicar as pendentes em: $label"
if ($answer -cne $word) { Write-Host 'Nada foi alterado.'; exit 0 }

& dotnet @ef database update --connection $connection
if ($LASTEXITCODE -ne 0) { throw 'A migração falhou. Nada foi publicado; confira o erro acima.' }
Write-Host "Atualizado: $label."
