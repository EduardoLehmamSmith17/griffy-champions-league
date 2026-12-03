# ADR-007 — Escrita pública com fila de aprovação

- **Status:** Aceito em 03/12/2026 (proposta aprovada pelo organizador: fila no D1, bucket privado de quarentena,
  retenção de 30/90 dias). Implementado no M6; nada foi implantado na Cloudflare.
- **Data:** 02/12/2026
- **Decisões relacionadas:** D10, D15, D17, D18, D19; ADR-001, ADR-005

## Contexto

Até o MVP 1 o sistema não tem nenhuma entrada externa: o admin e a API rodam só na máquina do organizador
(ADR-001) e o site público é estático e somente leitura. O MVP 2 (D15) permite que capitães e jogadores completem
times e inscrições por **links de convite** (M7), e opcionalmente façam check-in e enviem resultado e súmula (M8).
Isso cria a primeira porta de entrada vinda da internet, e D10 continua inegociável.

Princípios definidos no M0 e mantidos aqui:

- **Nada vale sem aprovação:** todo envio entra numa fila; nada aparece no site nem vale no campeonato antes de o
  organizador aprovar no admin local.
- **Sem acesso amplo ao banco oficial:** quem recebe os envios só consegue gravar na fila.
- **Worker no plano gratuito**, **Turnstile** em todo formulário e **limite de requisições**.
- **Convites assinados (HMAC)** com escopo, validade, revogação e registro de uso; segredo fora do repositório.
- **Validação dupla** (na entrada e de novo no servidor local) e uploads com as regras de D10.
- **O admin busca a fila (pull);** o Worker nunca chama a máquina do organizador.
- **Coleta mínima (LGPD):** gamertag/EA ID, nome de exibição, posição e plataforma, com aceite de termos.

## Proposta (M6)

### Visão geral

```
navegador (site público estático, Pages)
   │  POST /v1/submissions  (convite no cabeçalho, token Turnstile, JSON ou imagem)
   ▼
Cloudflare Worker "griffy-inbox" (plano gratuito)
   ├─ Turnstile (siteverify) ─ limite por IP e por convite ─ HMAC do convite ─ schema estrito
   ├─ D1 "griffy-inbox"      → fila de envios, registro de convites, revogações e log de uso
   └─ R2 privado "griffy-inbox-quarantine" → imagens em quarentena (sem URL pública)
            ▲
            │  GET /v1/admin/queue · POST /v1/admin/ack · PUT /v1/admin/invites (token de coleta)
            │  (sempre iniciado pela máquina do organizador; saída HTTPS)
API local (127.0.0.1) + admin
   └─ valida de novo (domínio C#), regrava imagens, mostra a fila → aprovar/recusar → aplica no banco (auditado)
      → publicação normal (só o que está no banco oficial vai para os JSONs)
```

### 1. Onde fica a fila: Cloudflare D1 (recomendado)

| Critério | **D1 (recomendado)** | Tabela própria no Neon com usuário só-inserção |
| --- | --- | --- |
| Credencial do banco oficial na internet | **Nenhuma.** O Worker não conhece o Neon. | O Worker guarda uma credencial do banco de produção. |
| Efeito de um vazamento do Worker | Só a fila (dados ainda não aprovados) fica exposta. | Inserção (e talvez leitura por engano de permissão) no banco oficial. |
| Ataque de volume | Enche só o D1; o campeonato continua intacto. | Gasta horas de computação e armazenamento do Neon de produção. |
| Custo | Plano gratuito do Workers/D1. | Gratuito, mas consome a cota do banco oficial. |
| Complexidade | Um schema pequeno a mais (SQL do D1) e o pull no admin. | Papéis e grants no Postgres; migração separada. |

A fila no D1 isola completamente a escrita pública do banco oficial: **o banco de produção só muda quando o
organizador aprova, na máquina dele.** Tabelas (todas com consultas preparadas, nunca SQL concatenado):

- `invites` — `id`, `kid`, escopo (`kind` capitão/jogador, `season_id`, `team_id`), `expires_at`, `max_uses`,
  `uses`, `revoked_at`. Registrado pelo admin ao gerar o link.
- `submissions` — `id`, `invite_id`, `kind`, `payload` (JSON já validado), `image_key` (opcional), `status`
  (`pending` → `pulled` → apagado após o ack), `created_at`.
- `invite_uses` — `invite_id`, `at`, `action`, `result`, `client` (HMAC do IP com sal diário; o IP nunca é
  guardado em claro).

Retenção: envio confirmado pelo admin (ack) é apagado do D1 e da quarentena; o que não for coletado expira em
**30 dias**; o log de uso expira em **90 dias**.

### 2. Convites assinados (HMAC-SHA256)

- Formato: `v1.<payload base64url>.<assinatura base64url>`, payload
  `{ "kid", "inv" (id do convite), "kind", "season", "team", "exp" }`.
- Assinado pela **API local** quando o organizador gera o link; o Worker só verifica. A chave fica em
  **user-secrets** (local) e em **secret do Worker** (`wrangler secret put`), nunca no repositório nem no CI.
  `kid` permite rotacionar a chave sem invalidar tudo de uma vez.
- O Worker recusa (sempre com a mesma resposta genérica `401`, sem dizer o motivo): assinatura inválida
  (comparação em tempo constante), `kid` desconhecido, `exp` vencido, convite não registrado, revogado, com usos
  esgotados ou **fora de escopo** (o envio pede outro time ou campeonato que o do convite).
- O token vai no **fragmento da URL** (`/convite#v1....`), que o navegador não envia ao servidor nem no
  `Referer`; a página o lê e o manda no cabeçalho `Authorization`.
- Revogar no admin grava `revoked_at` no D1 pelo canal de administração (abaixo) e vale na hora.

### 3. Turnstile e limite de requisições

- Todo `POST` exige token Turnstile validado no servidor (`siteverify`) com a chave secreta em secret do Worker;
  confere `success`, `hostname` (domínio do site) e `action`. Token só vale uma vez.
- Limites (valores iniciais, ajustáveis): **10 envios por minuto por IP**, **30 envios por hora por convite** e
  `max_uses` por convite. Implementado com o binding de rate limiting do Workers e, se o Worker estiver no domínio
  próprio, também uma regra de rate limiting do WAF (o plano gratuito tem uma regra).
- Corpo máximo: **32 KB** para JSON e **5 MB** para imagem; só `POST` e `GET`; CORS só para a origem do site
  público; cabeçalhos de segurança (`nosniff`, `no-store`, CSP `default-src 'none'`) nas respostas.

### 4. Validação e sanitização

- Schemas **zod estritos** em `packages/contracts` (novo `submissions.ts`), compartilhados entre a página pública e
  o Worker: campos desconhecidos são recusados, textos com limite de tamanho, normalização Unicode (NFC), sem
  caracteres de controle, enums fechados (posição, plataforma). HTML nunca é interpretado: textos são guardados
  como texto e exibidos como texto (D10).
- **Segunda validação no servidor local** com os mesmos validadores de domínio C# usados pelo admin (nome,
  gamertag, posição, elegibilidade, prazo e janela de transferências). Um envio válido no Worker ainda pode ser
  recusado no admin.

### 5. Uploads (escudo do time, print de súmula/resultado)

- No Worker: só PNG/JPEG/WebP conferidos pela **assinatura dos bytes** (o tipo declarado e a extensão não
  bastam), tamanho e dimensões máximas; **SVG e qualquer outro formato são recusados**. A imagem vai para o bucket
  R2 **privado de quarentena**, sem domínio público e separado do bucket do site.
- No servidor local, ao coletar: a imagem passa pelo mesmo processamento do upload do admin (decodificação,
  regravação em WebP, remoção de EXIF). Só depois da aprovação ela vira um asset publicado.

### 6. Canal de administração (pull)

- Rotas `/v1/admin/*` exigem um **token de coleta** (256 bits, secret do Worker e user-secrets local, comparação em
  tempo constante), diferente da chave de assinatura dos convites. Sem ele, `404`.
- O admin: registra/revoga convites (`PUT /v1/admin/invites`), busca envios pendentes
  (`GET /v1/admin/queue`) e confirma o recebimento (`POST /v1/admin/ack`). A API local nunca abre porta para a
  internet; tudo é saída HTTPS iniciada pelo organizador (botão "Buscar envios" e ao abrir a tela da fila).
- Os envios coletados ficam numa tabela local `inbox_items` (pendente, aprovado, recusado com motivo), fora de
  qualquer read model público. **A publicação só lê o banco oficial**, então nada da fila chega aos JSONs sem
  aprovação.

### 7. Componentes novos

- `apps/inbox-worker` (TypeScript, Wrangler, workspace pnpm): Worker, schema do D1 em migrações SQL versionadas,
  `wrangler.toml` sem segredos. Deploy manual pelo organizador, documentado em `docs/deploy.md` (criar D1, bucket
  privado, widget Turnstile e os secrets). Nenhum deploy no M6/M7 sem autorização.
- API local: `InviteSigner` (HMAC), `InboxClient` (HTTP para o Worker), `InboxService` (coleta, revalidação,
  aprovação), endpoints `/api/invites` e `/api/inbox` protegidos pelo token local (ADR-005).
- CI: testes do Worker com o ambiente local do Workers (Miniflare via `@cloudflare/vitest-pool-workers`),
  auditoria de dependências e gitleaks como hoje.

### 8. Testes de segurança obrigatórios

| Controle | Onde | Caso |
| --- | --- | --- |
| Convite adulterado | Worker | payload ou assinatura alterados → `401` e nada gravado |
| Convite expirado | Worker | `exp` no passado → `401` |
| Convite revogado | Worker | `revoked_at` preenchido → `401`; vale na hora |
| Fora de escopo | Worker e API local | envio para outro time/campeonato → `401` / recusa |
| Sem Turnstile | Worker | sem token ou `siteverify` falso → `403` |
| Excesso de requisições | Worker | acima do limite por IP e por convite → `429` |
| XSS e SQL | Worker, API local e site | payloads recusados pelo schema ou guardados como texto inerte; consultas sempre preparadas |
| Upload disfarçado e SVG | Worker e API local | extensão/tipo falsos, SVG, poliglota → recusados; aceitos são regravados sem EXIF |
| Canal de administração | Worker | sem token de coleta ou token errado → `404` |
| Nada publicado sem aprovação | API local (integração) | coletar a fila não muda nenhum JSON publicado; só aprovar muda |

### 9. Custo e limites

Tudo no plano gratuito da Cloudflare (Workers, D1, R2, Turnstile), com folga para um campeonato entre amigos
(dezenas de envios por dia). Os limites atuais dos planos serão conferidos na documentação oficial no início da
implementação e registrados em `docs/deploy.md`.

## Pontos para o organizador aprovar

1. Fila no **D1** (recomendado) em vez de tabela no Neon.
2. Bucket R2 **privado** de quarentena separado do bucket público.
3. Worker em subdomínio `workers.dev` no início ou já no domínio próprio (o domínio próprio permite a regra de
   rate limiting do WAF).
4. Retenção: 30 dias para envios não coletados e 90 dias para o log de uso.

## Alternativas consideradas

1. **Expor a API local na internet:** contraria ADR-001 e D10. Rejeitada.
2. **Formulário de terceiros (Google Forms etc.):** dados pessoais fora do controle do projeto, sem convite
   assinado nem validação. Rejeitada.
3. **Tabela no Neon com usuário só-inserção:** isola menos (credencial do banco oficial na internet). Comparada
   acima; não recomendada.
4. **Sem escrita pública (cadastro só pelo organizador):** continua possível; nesse caso M7 e M8 são pulados.

## Consequências

- Novo componente para manter (Worker + D1 + bucket privado) e novos segredos para rotacionar (chave dos convites,
  token de coleta, chave secreta do Turnstile).
- A escrita pública nunca toca o banco oficial; o custo é um passo manual a mais para o organizador (buscar e
  aprovar), que é exatamente a garantia de D15.

## Implementação (M6, 03/12/2026)

O que foi feito difere da proposta apenas nos pontos abaixo; o resto segue as seções 1 a 9.

- **Local do Worker:** começa em `workers.dev` (ponto 3). O domínio próprio continua em aberto (DP-T03); quando
  existir, basta mudar `ALLOWED_ORIGIN`, `TURNSTILE_HOSTNAME` e a rota no `wrangler.toml`.
- **Limite por convite:** o binding de rate limiting do Workers só aceita janelas de 10 ou 60 segundos, então o
  limite por convite (30 envios por hora) é uma contagem no próprio log de uso do D1. O limite por IP (10 por minuto)
  usa o binding. Os dois respondem `429`.
- **Sem Wrangler como dependência:** o workspace usa `strictDepBuilds` e o Wrangler traz scripts de instalação. O
  deploy (manual, pelo organizador) usa `pnpm dlx wrangler@<versão fixada>`, documentado em `docs/deploy.md`.
- **Testes do Worker em Node:** em vez do pool do Miniflare, os testes rodam no Vitest com um D1 de teste sobre
  `node:sqlite` (aplicando a migração SQL real) e um R2 em memória; Turnstile, relógio e IDs são injetados. Assim
  nenhum teste usa rede.
- **Ordem das checagens no Worker:** origem, tamanho do corpo (JSON até 32 KB, multipart até 5 MB + 64 KB),
  limite por IP, assinatura do convite, convite registrado e ativo, limite por convite, Turnstile (sucesso, hostname
  e ação), schema e escopo. Só então grava; todas as recusas de convite entram no log de uso. O IP nunca é gravado:
  o log guarda um HMAC diário com sal (`LOG_SALT`).
- **Formato do convite:** `v1.<claims em base64url>.<HMAC-SHA256 em base64url>`, claims em ordem fixa (`kid`, `inv`,
  `kind`, `season`, `team`, `exp`). O vetor de teste compartilhado entre C# e TypeScript fica em
  `packages/contracts/fixtures/invite-vector.example.json` (chave de teste pública, sem valor real).
- **Segunda validação:** a API local repete o schema (`SubmissionPayloads`, espelho do `submissions.ts`), confere o
  escopo e o estado do convite **no registro local** (revogado ou vencido antes do envio é recusado) e regrava a
  imagem (`ClubCrest`, sem metadados). Itens recusados ficam guardados só como registro (sem dados e sem imagem).
- **Aprovar aplica com as mesmas regras do admin:** inscrição cria o participante (dados mínimos de D15) e a vaga
  no elenco numa única gravação; escudo vira asset do time. Só a aprovação publica. Interface do admin para convites
  e fila fica no M7, que trata dos fluxos.

## Implementação (M7 e M8, 03/12/2026)

- **Link de jogadores criado pelo capitão:** o Worker assina um convite `player` com o mesmo `kid` do capitão,
  validade no máximo igual à dele e o mesmo prazo de inscrição, e enfileira um item `PlayerInvite`. A API local
  importa esse convite (registro com `ParentId`) na próxima busca, antes dos envios feitos com ele. Revogar o capitão
  revoga os filhos nos dois lados.
- **Recibos:** cada envio gera um recibo no D1 (`receipts`: tipo, rótulo, situação e motivo, sem dados pessoais além
  do nome escolhido). A API devolve as decisões (`PUT /v1/admin/receipts`) e o remetente as vê com o próprio convite
  (`GET /v1/status`, que não consome usos). Recibos somem em 90 dias.
- **Prazo de inscrição** (`registration_closes_at`): calculado pela API (D16) e enviado ao Worker a cada busca; o
  Worker recusa inscrições depois dele com `403 closed`, e a API confere de novo pelo horário do envio.
- **Novos tipos** (`TeamProfile`, `CheckIn`, `MatchResult`) e o convite `competitor`. Envios JSON em
  `POST /v1/submissions`; com arquivo (escudo e print do resultado) em `POST /v1/uploads` (multipart com exatamente
  `turnstileToken`, `payload` e `file`).
- **Aplicação sem o organizador (exceções deliberadas, decididas em 03/12/2026):** check-in dentro da janela, o
  registro do link de jogadores e placares **iguais** enviados pelos dois lados. Tudo o mais continua esperando a
  aprovação; divergências ficam na fila com o selo "Divergem".
- **Site:** o Turnstile é carregado só na página `/convite`; a CSP libera o Worker e `challenges.cloudflare.com` só
  quando o build recebe `PUBLIC_INBOX_ORIGIN`. Endereço do Worker e *site key* vão no `manifest.json`
  (`publicWrite`), ambos públicos.

