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

## Revisão OWASP ASVS nível 2 (MVP 3, E8, 03/12/2026)

Checklist do ASVS 4.0.3 nível 2 aplicado ao que existe: site estático, API local de administração (só `127.0.0.1`) e o
Worker de escrita pública. "N/A" = a superfície não existe (por exemplo, não há login de usuário final).

| Capítulo | Situação | Como é atendido |
| --- | --- | --- |
| V1 Arquitetura | Atende | Admin só local (ADR-001), leitura pública estática, escrita pública isolada em fila (ADR-007), flags (ADR-010). |
| V2 Autenticação | Atende / N/A | Sem contas no site. API: token local de 256 bits comparado em tempo constante (ADR-005). Worker: convite HMAC. |
| V3 Sessão | N/A | Sem sessão nem cookies; o "Seguir" fica só no `localStorage`, saneado. |
| V4 Controle de acesso | Atende | Token obrigatório em toda rota da API; convite com escopo, validade, usos e revogação; R1–R9 também no banco. |
| V5 Validação e codificação | Atende | Validação no domínio e nos contratos zod `strictObject`; React sem `dangerouslySetInnerHTML` (exceto regulamento com DOMPurify); chaves de objeto validadas contra path traversal. |
| V6 Criptografia | Atende | SHA-256 e HMAC-SHA256 da plataforma; sorteios commit-reveal; IP só como hash com sal. |
| V7 Erros e logs | Atende | Erro 500 sem detalhes, com código de referência; auditoria de toda alteração (campos, nunca valores). |
| V8 Proteção de dados | Atende | Lista positiva do que é público; dados privados nunca publicados (teste); retenção de 180 dias; exportação e exclusão (LGPD). |
| V9 Comunicação | Atende | HTTPS na Cloudflare com HSTS; API só em loopback. |
| V10 Código malicioso | Atende | Lockfiles, `--frozen-lockfile`, sem scripts de instalação, Actions fixadas por hash, CodeQL, dependency review. |
| V11 Lógica de negócio | Atende | Limites por convite e por IP, Turnstile, fila com aprovação, idempotência dos envios. |
| V12 Arquivos | Atende | Só PNG/JPEG/WebP pela assinatura, regravados sem metadados, nome pelo hash; SVG recusado. |
| V13 API | Atende | Host validado, CORS só para o admin local, corpo limitado, 404 em rotas de funcionalidade desligada. |
| V14 Configuração | Atende | Segredos só em user-secrets/GitHub Secrets; gitleaks; CSP restritiva e cabeçalhos testados no CI. |

Pontos que dependem do painel da Cloudflare (não ficam no repositório): WAF gerenciado, Bot Fight Mode e regra de
cache, descritos em [docs/deploy.md, seção 6](docs/deploy.md#6-proteção-na-cloudflare-painel-plano-gratuito).

## Dados pessoais (LGPD)

- **Política pública:** página **Privacidade** do site, com o Instagram e o e-mail de contato configurados no admin.
- **Exportação:** Participantes → botão de download: JSON com tudo o que a liga guarda sobre a pessoa.
- **Exclusão:** Participantes → "Remover dados" (confirmação digitando o nome). A pessoa é anonimizada: somem nome
  completo, observações, foto, IDs, plataformas, nomes e escudos de times UT, prints de elenco e envios da fila;
  placares e títulos ficam. Tudo fica na auditoria.
- **Retenção:** prints e links de gravação são apagados 180 dias depois do fim do campeonato; imagens de envios
  decididos, 180 dias depois da decisão. A API faz a limpeza ao iniciar e uma vez por dia.
- **Nomes sinalizados:** lista editável no admin; nomes com essas palavras aparecem com aviso (nada é recusado).
- **Backup:** dump diário privado (`backup.yml`); a cada release, restaure o dump mais recente numa base local com
  `tools/restore.ps1` antes de seguir (passo do checklist em [docs/deploy.md](docs/deploy.md)).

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
