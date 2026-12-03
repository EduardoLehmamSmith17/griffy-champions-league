# Política de segurança

## Como reportar uma vulnerabilidade

Não abra issue pública. Use **Security → Report a vulnerability** neste repositório (aviso privado do GitHub).
Respondemos em até 7 dias.

## O que está no escopo

- Site público (Cloudflare Pages) e dados publicados (JSON e imagens no R2).
- Código deste repositório (API local de administração, motor de competição, workflows).

A API de administração roda só em `127.0.0.1` na máquina do organizador e não é exposta na internet.

A partir do MVP 2 há **uma** porta de entrada pública: o Worker `griffy-inbox` (Cloudflare), que recebe inscrições,
check-ins e resultados enviados pelo site. Ele está no escopo, com estas garantias:

- Só aceita envios com **convite assinado** (HMAC-SHA256 com chave rotacionável), com validade, limite de usos,
  escopo (campeonato e time ou participante) e revogação. O link leva o convite no fragmento (`#`), que não vai para
  logs de servidor.
- Todo envio passa pelo **Turnstile** e por limites por convite e por IP (o IP é guardado só como hash com sal).
- Nada vai direto para o banco: o Worker guarda numa fila isolada (D1) e num bucket R2 **privado**. A API local busca
  a fila com um token próprio, valida tudo de novo e só aplica o que o organizador aprovar. As únicas exceções
  automáticas são check-in dentro da janela, o link de jogadores do capitão e placares **iguais** enviados pelos dois
  lados; mesmo essas passam pela validação completa da API.
- Imagens só PNG, JPEG ou WebP conferidos pela assinatura do arquivo, regravados sem metadados; SVG é recusado.
- O site só libera o Worker e o Turnstile na CSP quando o build recebe o endereço do Worker.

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
| Testes de segurança do Worker (convite adulterado, vencido, revogado, fora de escopo, sem Turnstile, excesso de requisições, XSS e upload malicioso) | `apps/inbox-worker/test` |

Detalhes das camadas de proteção (CSP, rate limit, WAF, uploads, escrita pública e [ADR-007](docs/adr/ADR-007-escrita-publica-com-fila-de-aprovacao.md)): [docs/architecture.md, seção 7](docs/architecture.md#7-segurança-d10). Publicação e painéis: [docs/deploy.md](docs/deploy.md).
