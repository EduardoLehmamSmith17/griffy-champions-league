# Política de segurança

## Como reportar uma vulnerabilidade

Não abra issue pública. Use **Security → Report a vulnerability** neste repositório (aviso privado do GitHub).
Respondemos em até 7 dias.

## O que está no escopo

- Site público (Cloudflare Pages) e dados publicados (JSON e imagens no R2).
- Código deste repositório (API local de administração, motor de competição, workflows).

A API de administração roda só em `127.0.0.1` na máquina do organizador e não é exposta na internet.

## Controles automáticos

| Controle | Onde |
| --- | --- |
| Varredura de segredos no histórico inteiro (gitleaks) | `.github/workflows/ci.yml` |
| Pacotes vulneráveis (.NET e pnpm), toda PR e toda semana | `.github/workflows/ci.yml` |
| Análise estática CodeQL (C#, TypeScript e workflows) | `.github/workflows/security.yml` |
| Revisão de dependências novas em cada PR | `.github/workflows/security.yml` |
| Varredura dinâmica OWASP ZAP no site com os headers de produção | `.github/workflows/security.yml` |
| Atualizações automáticas de dependências e Actions | `.github/dependabot.yml` |
| Site no ar e dados válidos, de hora em hora | `.github/workflows/uptime.yml` |

Detalhes das camadas de proteção (CSP, rate limit, WAF, uploads): [docs/architecture.md, seção 7](docs/architecture.md#7-segurança-d10). Publicação e painéis: [docs/deploy.md](docs/deploy.md).
