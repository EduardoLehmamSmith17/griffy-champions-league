# Griffy Champions League — instruções para o Claude Code

Site de gestão de campeonatos de EA SPORTS FC (todas as versões) entre amigos.
Fonte da verdade: `docs/PRD.md`. Leia a seção 0 (decisões D1–D11) antes de qualquer etapa.

## Como trabalhar

- Siga os prompts da seção 17 do PRD, um por vez. Nunca implemente várias etapas de uma vez.
- Antes de codificar: leia o PRD e o código existente, apresente plano curto, riscos e decisões pendentes.
- Nunca invente regra competitiva: registre a dúvida em `docs/roadmap.md` (seção "Decisões pendentes") e pergunte.
- Uma etapa só termina com build, lint e testes verdes e documentação atualizada.
- Responda e documente em português do Brasil. Código, nomes de tipos e commits em inglês.

## Arquitetura (resumo; detalhes na seção 15 do PRD)

- Admin somente local: API ASP.NET Core .NET 11 em 127.0.0.1 + `apps/admin` (React/Vite).
- Banco oficial: PostgreSQL no Neon. Desenvolvimento e testes: Postgres em Docker.
- Publicação: read models JSON + imagens no Cloudflare R2; site público estático `apps/public` no Cloudflare Pages.
- Monorepo pnpm (`apps/admin`, `apps/public`, `packages/ui`, `packages/contracts`) + solução .NET (Domain, Application, Infrastructure, Api, testes).
- Motor de competição puro (sem I/O). Resultados como eventos imutáveis; classificação e estatísticas sempre derivadas.

## Segurança (D10) — inegociável

- Nenhum segredo no repositório. Segredos só em user-secrets/.env local (no .gitignore) e GitHub Secrets.
- API: bind em 127.0.0.1, validação de Host, token local obrigatório, CORS só para o admin local.
- Site público: CSP restritiva via `_headers`, sem scripts inline; nunca `dangerouslySetInnerHTML` (exceto regulamento sanitizado com DOMPurify).
- Uploads: só PNG/JPEG/WebP validados pela assinatura, regravados (sem EXIF); SVG proibido.
- Nada privado ou de demonstração pode ir para os JSONs públicos.
- Dependências com lockfile; CI com auditoria de vulnerabilidades e gitleaks; Actions fixadas por hash.

## Testes (D11)

Enxutos e obrigatórios para: motor, sorteio, resultados, publicação e cada controle de segurança (tabela na seção 16 do PRD). Todo bug corrigido ganha um teste.

## Ambiente (Windows 11)

Node 26 LTS (nvm), pnpm 12, .NET SDK 11.0.100, dotnet-ef 11, Docker Desktop + WSL 2, Git 2.56, GitHub CLI autenticado.
Sempre versões estáveis mais recentes, fixadas no repo (`global.json`, `.nvmrc`, `packageManager`, imagens Docker com tag explícita).
Use o `nuget.config` do repositório (somente nuget.org) — a máquina tem mapeamentos de pacotes de outros projetos.
