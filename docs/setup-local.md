# Setup local — Griffy Champions League

Guia para rodar o projeto na máquina do organizador (Windows 11). Versões fixadas no repositório: `global.json`, `.nvmrc`, `package.json` (`packageManager`, `engines`), `docker-compose.yml`.

## 1. Pré-requisitos

| Ferramenta | Versão | Conferir |
|---|---|---|
| .NET SDK | 11.0.100 | `dotnet --version` |
| Node.js | 26.13.1 LTS (nvm-windows) | `node --version` |
| pnpm | 12.23.0 | `pnpm --version` |
| Docker Desktop | 29.x com WSL 2 | `docker info` |
| dotnet-ef | 11.0.0 | `dotnet ef --version` |

O `pnpm install` recusa outra versão de Node (`engineStrict`).

## 2. Primeira execução

```powershell
# Gera .env (senha do Postgres local) e user-secrets da API (token local + connection string). Mostra o token uma vez.
powershell -ExecutionPolicy Bypass -File tools\setup-local.ps1

docker compose up -d --wait          # Postgres 19 em 127.0.0.1:55432
pnpm install                          # dependências JS (lockfile, sem scripts de instalação)
pnpm --filter @griffy/e2e install-browsers   # Chromium do Playwright (só para E2E)
```

## 3. Rodar (cada parte no seu lugar)

Ordem: banco → API → front. O token local é detectado sozinho pelo admin em desenvolvimento (ADR-005, adendo).

| Parte | Onde | Comando |
|---|---|---|
| Banco (Postgres) | qualquer terminal, na raiz | `pnpm db:up` (ou `docker compose up -d --wait`). Para parar: `pnpm db:down` |
| API (.NET) | Visual Studio: abra `GriffyChampionsLeague.slnx`, escolha `Griffy.Api` como projeto de inicialização e o perfil **Development**, e aperte **F5** (ou Ctrl+F5) | ou no terminal: `pnpm api` (equivale a `dotnet run --project src/Griffy.Api --launch-profile Development`) |
| Front (admin + site) | terminal do VS Code, na raiz | `pnpm dev` (admin em http://localhost:5173 e site em http://localhost:5174) |

Notas:
- O banco fica num volume Docker: os dados continuam lá entre as execuções.
- A API aplica as migrations sozinha no Postgres local ao iniciar.
- Se o Node certo não estiver ativo, `pnpm dev` recusa e mostra `ERR_PNPM_UNSUPPORTED_ENGINE` (ver seção 8).

No admin, **Configurações** mostra "Detectado automaticamente". Clique em **Publicar agora** para gerar o manifesto em `.data/public/` (fora do Git), que o site de desenvolvimento serve em `/data`.

## 4. Verificações (as mesmas do CI)

```powershell
dotnet build GriffyChampionsLeague.slnx
dotnet format GriffyChampionsLeague.slnx --verify-no-changes
dotnet test --solution GriffyChampionsLeague.slnx      # requer Docker (Testcontainers)
pnpm lint
pnpm format:check
pnpm typecheck
pnpm build
pnpm test
pnpm test:e2e                                          # requer pnpm build antes
```

## 5. Segredos

| Onde | O quê |
|---|---|
| `.env` (raiz, fora do Git) | `POSTGRES_PASSWORD`, `POSTGRES_PORT` do Docker local |
| user-secrets `griffy-champions-league-api` (Development) | `Api:LocalToken`, `ConnectionStrings:Griffy` (Postgres local) |
| user-secrets `griffy-champions-league-api-production` (Production) | `Api:LocalToken`, `ConnectionStrings:Griffy` (Neon, `SSL Mode=VerifyFull`), `Publishing:Provider=R2`, `Publishing:R2:AccountId`, `Publishing:R2:Bucket`, `Publishing:R2:AccessKeyId`, `Publishing:R2:SecretAccessKey` |
| GitHub Secrets | `CLOUDFLARE_API_TOKEN`, `CLOUDFLARE_ACCOUNT_ID` (deploy do site) |
| GitHub Variables | `CLOUDFLARE_PAGES_ENABLED=true`, `CLOUDFLARE_PAGES_PROJECT`, `PUBLIC_DATA_ORIGIN` (URL pública do bucket R2) |

Exemplo para Production (rodar em terminal próprio; nunca colar segredos em arquivos versionados):

```powershell
dotnet user-secrets set "ConnectionStrings:Griffy" "<connection string do Neon>" --id griffy-champions-league-api-production
```

Rotacionar o token local: `tools\setup-local.ps1 -RotateToken` e colar o novo valor no admin.

## 6. Produção (preparado, ainda não ativo)

Pendente da criação das contas Cloudflare e Neon (com 2FA):

1. Neon: criar projeto **Postgres 19**, região mais próxima do Brasil (DP-T04); usuário de migrations separado do usuário da aplicação.
2. R2: bucket público somente leitura para os read models e token de API restrito ao bucket; configurar CORS do bucket para a origem do site.
3. Pages: criar o projeto e preencher secrets/variables acima. O workflow `deploy-public.yml` só roda com `CLOUDFLARE_PAGES_ENABLED=true`.
4. Rodar a API com `--launch-profile Production`.
5. Proteção contra abuso no site público (painel da Cloudflare, plano gratuito): ativar **Bot Fight Mode**, deixar **Always Use HTTPS** ligado e criar uma regra de **rate limiting** para `/*` (por exemplo, 100 requisições por 10 s por IP, ação "Block" por 1 minuto). O site é estático e os dados são JSON em cache; a API nunca fica exposta na internet.
6. Roteiro de teste completo das duas visões: [docs/roteiro-de-teste.md](roteiro-de-teste.md).

## 7. Backup e restauração

- Backup agora (banco ligado): `.\tools\backup.ps1` → `.data/backups/griffy-AAAAMMDD-HHMMSS.dump` (mantém os 30 mais recentes).
- Validar um backup (não altera nada): `.\tools\restore.ps1 -File .data\backups\ARQUIVO.dump`.
- Restaurar: pare a API e rode com `-Apply`. O script valida num banco separado, pede que você digite RESTAURAR, faz um backup de segurança do banco atual e só então substitui.
- Banco oficial (Neon): `.github/workflows/backup.yml` roda todo dia quando a variável `BACKUP_ENABLED=true` e os segredos listados no arquivo existirem (bucket R2 **privado**).

## 8. Logs e diagnóstico

- A API grava um log detalhado (JSON por linha) em `.data/logs/griffy-api-AAAAMMDD.log`, fora do Git.
- Quando a tela mostra um erro com código `GCL-XXXXXXXX`, procure esse código no log para ver o detalhe completo:

```powershell
Select-String -Path .data\logs\*.log -Pattern "GCL-XXXXXXXX"
```

- O leitor de placar (Calendário) roda o OCR no navegador. Os arquivos do motor (cerca de 15 MB) são servidos pelo próprio admin em `/ocr/`, e a primeira leitura demora alguns segundos.

## 9. Problemas comuns

- **`ERR_PNPM_UNSUPPORTED_ENGINE`**: Node errado ativo. Ver DP-T02 no roadmap.
- **`ERR_PNPM_NO_MATURE_MATCHING_VERSION`**: a versão pedida foi publicada há menos de 24 h (`minimumReleaseAge`). Use a anterior ou espere.
- **API: `Api:LocalToken is missing`**: rode `tools\setup-local.ps1` e use `--launch-profile Development`.
