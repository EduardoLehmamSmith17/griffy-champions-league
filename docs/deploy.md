# Publicação em produção (MVP) — Griffy Champions League

Guia passo a passo para colocar o site no ar com Neon + Cloudflare (R2 e Pages), tudo no plano gratuito.
Você cria as contas, os bancos e as chaves nos painéis; nenhum segredo vai para o repositório nem para o chat.

## 0. Como as peças se ligam

```
Sua máquina (admin + API em 127.0.0.1)
  ├── grava no banco oficial ............ Neon (Postgres 19)
  └── "Publicar" envia JSON + imagens ... R2 (bucket público, só leitura para o mundo)
                                             ▲
Visitantes ── site estático (Pages) ─────────┘ lê os JSON publicados
GitHub Actions ── backup diário do Neon ──► R2 (bucket PRIVADO de backups)
```

**O que é "conectar o R2"**: o R2 é o armazenamento de arquivos da Cloudflare (equivalente ao S3). A API, rodando na
sua máquina, envia para um bucket do R2 os arquivos públicos (os JSON das tabelas, jogos e estatísticas e as imagens).
O site público só lê esses arquivos. Conectar = criar o bucket, uma chave de acesso restrita a ele e informar essa
chave à API, via user-secrets na sua máquina.

## Passo a passo simples (primeira vez, cerca de 40 minutos)

Faça na ordem. Cada passo aponta para a seção com os detalhes. Anote IDs e chaves num gerenciador de senhas, nunca
em arquivo do projeto nem no chat.

1. **Neon → banco**: crie o projeto (Postgres 19, região mais perto do Brasil) e o banco `griffy`. Copie a connection
   string do dono. *(seção 1)*
2. **Sua máquina → schema**: rode `.\tools\migrate-production.ps1`, cole a connection string do dono e digite MIGRAR.
3. **Neon → usuários**: no SQL Editor, crie `griffy_app` e `griffy_backup` e rode os GRANTs. *(seção 1, itens 3 e 5)*
4. **Cloudflare → R2**: ative o R2 (a Cloudflare pede um cartão mesmo no plano gratuito; o uso do Griffy fica no
   gratuito). Crie os buckets `griffy-public` e `griffy-backups`. No `griffy-public`, ligue o acesso público pelo
   `r2.dev` e cole a política de CORS. Crie as 2 chaves restritas. *(seção 2)*
5. **Cloudflare → Pages**: crie o projeto `griffy` por Direct Upload e o token de deploy. *(seção 3)*
6. **GitHub → Settings → Secrets and variables → Actions**: cadastre os secrets e as variables da tabela. *(seção 4)*
7. **Sua máquina → user-secrets de produção**: rode os comandos `dotnet user-secrets set` com os valores. *(seção 5)*
8. **Publicar**: abra a API com o perfil Production e o admin. Confira a marca e clique **Publicar agora**.
   Rode o workflow *Deploy public site* (GitHub → Actions) e abra o endereço `*.pages.dev`. *(seção 7)*
9. **Conferir**: rode *Backup database* e *Uptime* manualmente no GitHub Actions; os dois devem ficar verdes.

Sem domínio próprio, o site fica em `https://griffy.pages.dev` (ou o nome que você escolher) e os dados no
`r2.dev`. Isso basta para o MVP entre amigos. Para divulgar mais, registre um domínio e siga a seção 6.

## 1. Neon (banco oficial)

1. Crie o projeto **Postgres 19** na região mais próxima do Brasil (DP-T04). Ative 2FA na conta.
2. Crie o banco `griffy`. O usuário dono que o Neon cria (`neondb_owner` ou o nome escolhido) é o **usuário de migrations**.
3. No SQL Editor, crie os usuários da aplicação e do backup. Troque as senhas pelas geradas por você, em um gerenciador de senhas:

```sql
CREATE ROLE griffy_app LOGIN PASSWORD '<senha forte>';
CREATE ROLE griffy_backup LOGIN PASSWORD '<outra senha forte>';
GRANT CONNECT ON DATABASE griffy TO griffy_app, griffy_backup;
```

4. Aplique o schema com o usuário de migrations: `.\tools\migrate-production.ps1` (pede a connection string sem exibi-la).
5. Depois da primeira migração, dê as permissões (o schema `griffy` passa a existir):

```sql
GRANT USAGE ON SCHEMA griffy TO griffy_app, griffy_backup;
GRANT SELECT, INSERT, UPDATE, DELETE ON ALL TABLES IN SCHEMA griffy TO griffy_app;
GRANT USAGE, SELECT ON ALL SEQUENCES IN SCHEMA griffy TO griffy_app;
GRANT SELECT ON ALL TABLES IN SCHEMA griffy TO griffy_backup;
GRANT SELECT ON ALL SEQUENCES IN SCHEMA griffy TO griffy_backup;
ALTER DEFAULT PRIVILEGES IN SCHEMA griffy GRANT SELECT, INSERT, UPDATE, DELETE ON TABLES TO griffy_app;
ALTER DEFAULT PRIVILEGES IN SCHEMA griffy GRANT USAGE, SELECT ON SEQUENCES TO griffy_app;
ALTER DEFAULT PRIVILEGES IN SCHEMA griffy GRANT SELECT ON TABLES TO griffy_backup;
ALTER DEFAULT PRIVILEGES IN SCHEMA griffy GRANT SELECT ON SEQUENCES TO griffy_backup;
```

Connection strings (formato Npgsql): `Host=<host>.neon.tech;Database=griffy;Username=griffy_app;Password=<senha>;SSL Mode=VerifyFull`.
Use o host **direto** (sem `-pooler`): na janela *Connect* do Neon, desligue *Connection pooling*. O `pg_dump` do
backup precisa de `SELECT` também nas sequences (comando acima); sem ele o backup falha com
`failed to get data for sequence`.

## 2. Cloudflare R2 (arquivos)

1. **Bucket público** `griffy-public`: em *Settings → Public access*, conecte um **domínio próprio**
   (ex.: `dados.seudominio.com`). Se ainda não tiver domínio, use o endereço `r2.dev`, que serve para testes e tem
   limite de taxa. Para divulgar, prefira o domínio próprio, que ganha o cache e a proteção da Cloudflare.
2. **CORS** do bucket público (*Settings → CORS policy*), trocando pela URL do site:

```json
[{ "AllowedOrigins": ["https://griffy.pages.dev"], "AllowedMethods": ["GET", "HEAD"], "AllowedHeaders": ["*"], "MaxAgeSeconds": 3600 }]
```

3. **Bucket privado** `griffy-backups`: sem acesso público. Opcional: regra de ciclo de vida apagando arquivos com mais de 30 dias.
4. **Chaves (R2 → Manage API tokens)**, uma para cada uso, sempre "Apply to specific buckets only":
   - `griffy-api`: *Object Read & Write* só no `griffy-public` (usada pela API na sua máquina).
   - `griffy-backup`: *Object Read & Write* só no `griffy-backups` (usada pelo GitHub Actions).

## 3. Cloudflare Pages (site)

1. *Workers & Pages → Criar aplicação* → link **"Continuar para o Pages"** (embaixo dos cartões) → **Arraste e solte
   seus arquivos** → projeto `griffy`, enviando uma pasta com um `index.html` qualquer. O deploy de verdade é feito
   pelo GitHub Actions. Não use os cartões da tela inicial (GitHub, Hello World, "Upload your static files"): eles
   criam um **Worker**, que roda `npx wrangler deploy` na raiz do monorepo e falha.
2. Crie um **API token** (*My Profile → API Tokens → Custom*) com a permissão *Account · Cloudflare Pages · Edit*, só nesta conta.

## 4. GitHub (Settings → Secrets and variables → Actions)

Crie o ambiente **production** (*Settings → Environments*) e, nele, os segredos:

| Tipo | Nome | Valor |
| --- | --- | --- |
| Secret | `CLOUDFLARE_API_TOKEN` | token do Pages (passo 3.2) |
| Secret | `CLOUDFLARE_ACCOUNT_ID` | ID da conta Cloudflare |
| Secret | `R2_ACCOUNT_ID` | ID da conta (mesmo acima) |
| Secret | `R2_BACKUP_ACCESS_KEY_ID` / `R2_BACKUP_SECRET_ACCESS_KEY` | chave `griffy-backup` |
| Secret | `NEON_BACKUP_URL` | `postgresql://griffy_backup:<senha>@<host>.neon.tech/griffy?sslmode=verify-full&sslrootcert=system` |
| Variable | `CLOUDFLARE_PAGES_ENABLED` | `true` |
| Variable | `CLOUDFLARE_PAGES_PROJECT` | `griffy` |
| Variable | `PUBLIC_DATA_ORIGIN` | URL pública do bucket (ex.: `https://dados.seudominio.com`) |
| Variable | `PUBLIC_SITE_URL` | URL do site (ex.: `https://griffy.pages.dev`), liga o monitor `uptime.yml` |
| Variable | `BACKUP_ENABLED` | `true` |
| Variable | `R2_BACKUP_BUCKET` | `griffy-backups` |

As variables podem ficar no nível do repositório; os secrets, no ambiente `production`.

## 5. API em modo Production (na sua máquina)

Num terminal próprio (os valores ficam só nos user-secrets do Windows, fora do Git):

```powershell
$id = "griffy-champions-league-api-production"
dotnet user-secrets set "Api:LocalToken" "<gere com tools\setup-local.ps1 -RotateToken ou outro gerador>" --id $id
dotnet user-secrets set "ConnectionStrings:Griffy" "<connection string do griffy_app>" --id $id
dotnet user-secrets set "Publishing:Provider" "R2" --id $id
dotnet user-secrets set "Publishing:R2:AccountId" "<ID da conta>" --id $id
dotnet user-secrets set "Publishing:R2:Bucket" "griffy-public" --id $id
dotnet user-secrets set "Publishing:R2:AccessKeyId" "<chave griffy-api>" --id $id
dotnet user-secrets set "Publishing:R2:SecretAccessKey" "<segredo griffy-api>" --id $id
dotnet user-secrets set "Publishing:SiteUrl" "https://griffy.pages.dev" --id $id
```

Rodar: `dotnet run --project src/Griffy.Api --launch-profile Production` (ou o perfil Production no Visual Studio).

**Admin com a API de produção**: as imagens publicadas (fotos, escudos, logo) ficam no R2. Crie
`apps/admin/.env.local` (fora do Git) com `VITE_PUBLIC_DATA_URL=https://pub-….r2.dev` (endereço público do bucket, não
é segredo) e rode `pnpm --filter @griffy/admin dev`. Sem esse arquivo o admin procura as imagens na pasta local.

**Velocidade**: salvar no admin responde na hora; a publicação roda em segundo plano (cabeçalho
`X-Griffy-Publication: queued`, estado em `GET /api/publication/status`) e só envia ao R2 os arquivos que mudaram,
em paralelo. A primeira publicação depois de abrir a API envia tudo (alguns segundos); as seguintes, cerca de 1 a 2 s.
Se a publicação falhar, o admin mostra o aviso e "Publicar agora" tenta de novo. O Neon gratuito desliga o banco
após alguns minutos sem uso: o primeiro acesso depois disso demora um pouco mais.

## 6. Proteção na Cloudflare (painel, plano gratuito)

As regras abaixo valem para um **domínio próprio** na Cloudflare (registro pago, DP-T03). Sem domínio, o site em
`*.pages.dev` já tem HTTPS e proteção DDoS da borda, mas WAF, rate limiting e cache rules não ficam disponíveis, e os
dados no `r2.dev` têm limite de taxa. Para o MVP entre amigos isso basta; para divulgar mais, registre um domínio.

Com domínio próprio (para o host dos dados e, se quiser, do site):

- **SSL/TLS**: modo *Full (strict)*, *Always Use HTTPS* ligado e *Minimum TLS* 1.2.
- **Security → Bots**: *Bot Fight Mode* ligado.
- **Security → WAF → Rate limiting rules** (1 regra gratuita): URI path começa com `/`, 100 requisições por 10 s por IP, ação *Block* por 10 s.
- **Caching → Cache Rules**: para o host dos dados, *Eligible for cache* e "respeitar os headers de origem". O manifesto fica 10 s na borda e os demais JSON
  são pedidos com o hash do conteúdo (cada publicação é um endereço novo): um pico de acessos é servido pela borda e
  não pelo bucket, e uma publicação nova aparece em segundos. As imagens têm nome pelo hash e ficam em cache por 1 ano.
- A proteção contra DDoS (camadas 3, 4 e 7) já vem ligada em todos os planos.

## 7. Primeira publicação (checklist)

1. `.\tools\migrate-production.ps1` aplicado e permissões do passo 1.5 dadas.
2. API em Production e admin abertos. Em **Configurações**, confira nome da liga e frase.
3. Cadastre versões, clubes e participantes (ou importe) e crie o campeonato.
4. **Publicar agora**. Confira `https://<dados>/manifest.json` no navegador.
5. Faça push na `main` (ou rode o workflow *Deploy public site*). Abra o site e confira as páginas.
6. Rode o workflow *Backup database* manualmente uma vez e confira o arquivo no bucket privado.
7. Rode o *Uptime* manualmente: deve ficar verde.

## 8. Rollback e restauração

- **Site com problema depois de um deploy**: Pages → projeto → *Deployments* → deploy anterior → *Rollback*. Em seguida, corrija e faça um novo push.
- **Dado publicado errado**: corrija no admin (resultado corrigido, anulado etc.) e publique de novo. O histórico fica na transparência.
  O site mostra a versão nova em poucos segundos (as páginas abertas conferem a cada 15 s).
- **Banco oficial danificado**: baixe o dump mais recente do bucket privado `griffy-backups`, valide com
  `.\tools\restore.ps1 -File <arquivo>` e, para restaurar no Neon, use a restauração por ponto no tempo do próprio Neon
  (*Branches → Restore*, dentro da janela do plano) ou `pg_restore` com o usuário de migrations.
- **Chave vazada**: revogue no painel (R2, Pages ou Neon), crie outra e atualize user-secrets ou GitHub Secrets. Para o token local: `tools\setup-local.ps1 -RotateToken`.

### 8.1 Plano de rollback do lançamento do MVP 2

Antes do lançamento: backup manual do Neon (workflow *Backup database* → *Run workflow*) e anotação do deploy atual do Pages. Se algo der
errado, na ordem:

1. **Desligar a escrita pública** (o mais rápido): remova `Publishing:InboxUrl` dos user-secrets e publique de novo.
   O manifesto deixa de ter `publicWrite` e o site mostra "Envios pelo site desativados". Se precisar parar o Worker,
   no painel: Workers → `griffy-inbox` → *Settings* → *Disable* (ou `pnpm dlx wrangler@4.170.0 delete`). A fila do
   D1 continua guardada.
2. **Site**: Pages → *Deployments* → deploy anterior ao MVP 2 → *Rollback*. O site do MVP 1 lê os JSONs novos, porque
   os campos do MVP 2 são opcionais.
3. **Banco**: as migrations do MVP 2 só acrescentam (colunas e tabelas novas, mais a remoção de uma chave estrangeira
   em `invites`). A API do MVP 1 continua funcionando com elas; **não** reverta a migration em produção. Só em caso de
   dano real, restaure o backup feito antes do lançamento (passo "Banco oficial danificado" acima).
4. **API local**: volte para a branch `main` anterior ao merge (`git checkout <tag ou commit>`), rode a API e publique
   de novo para regravar os JSONs no formato antigo.
5. Registre o que aconteceu em `docs/roadmap.md` e abra uma correção com teste antes de tentar de novo.

### 8.2 Plano de rollback do MVP 3 (eventos, finais, rankings, LGPD)

O MVP 3 vai junto com o MVP 2 e fica atrás da flag `Features:Events` (ADR-010, desligada por padrão em
`appsettings.json`). Se algo der errado depois de ligar a flag, na ordem:

1. **Desligar a flag** (o mais rápido): `Features:Events = false` nos user-secrets do perfil Production, reinicie a
   API e publique de novo. O site deixa de mostrar Eventos, Ao vivo e Rankings e o `events.json` deixa de ser
   publicado; tabelas, jogos, Hall da Fama e perfis continuam como no MVP 2.
2. **Banco**: as migrations do MVP 3 (`Events` até `PrivacyAndRetention`) só acrescentam tabelas e colunas. A única
   escrita em dados existentes é a de `Events`, que cria um evento avulso para cada campeonato (mesmo id) e não muda
   resultados. **Não** reverta migration em produção; com a flag desligada nada disso aparece.
3. **Retenção (E8)**: o `RetentionWorker` apaga provas 180 dias após o fim do campeonato e roda ao iniciar a API.
   Antes do primeiro start em produção, confirme o backup do passo 13.2.1; arquivos apagados só voltam pelo backup.
4. **Site e API**: mesmo caminho do 8.1 (deploy anterior do Pages e commit anterior da `main`).

## 9. Limites do plano gratuito (plano de uso)

Confira os valores atuais nos painéis; os números abaixo são a referência usada no planejamento.

| Serviço | Limite gratuito | Uso esperado do Griffy | Se apertar |
| --- | --- | --- | --- |
| Cloudflare Pages | requisições ao site estático ilimitadas; 500 deploys/mês | poucos deploys por semana | agrupar mudanças antes do push |
| Cloudflare R2 | 10 GB armazenados; 1 milhão de escritas (classe A) e 10 milhões de leituras (classe B) por mês; saída gratuita | poucos MB; leituras absorvidas pelo cache da borda | cache rule do passo 6 |
| Neon Free | 100 CU-horas/mês e 1 GB por projeto; desliga sozinho quando ocioso | bem abaixo: a API só conecta quando você usa o admin | apagar campeonatos de teste |
| GitHub Actions | ilimitado em repositório público | CI, segurança semanal, backup diário, uptime de hora em hora | reduzir a frequência do uptime |

**Monitor no admin (E7):** o Painel mostra o cartão "Limites gratuitos" (`GET /api/usage`): tamanho do banco
(`pg_database_size`), arquivos no R2 (imagens e provas + dados públicos), gravações no R2 no mês (contadas pela API
desde que ela iniciou) e o maior arquivo público contra o orçamento de 1 MB. Qualquer item em 70% ou mais fica em
alerta e mostra o plano. Os limites mudam na seção `Limits` da configuração (`DatabaseBytes`, `StorageBytes`,
`MonthlyUploads`, `PublicFileBytes`, `AlertPercent`). Leituras do R2 e requisições do Worker não aparecem ali (a API
não guarda token da Cloudflare): confira no painel da Cloudflare uma vez por mês.

**Escala do site (E7):** o site é estático na borda da Cloudflare; os dados vão com o hash do conteúdo na URL
(`?v=`), então cada publicação é um endereço novo e só os arquivos alterados são enviados. O build do site falha se
o orçamento estourar (`apps/public/scripts/check-budget.mjs`: 100 KB por script e 300 KB de scripts, com gzip). Teste
de carga: `tests/load/public-site.k6.js`, só contra o staging (`k6 run -e BASE_URL=... tests/load/public-site.k6.js`).

Observações: workflows agendados param sozinhos após 60 dias sem commits no repositório (o GitHub avisa por e-mail;
basta reativá-los). O monitor `uptime.yml` manda e-mail de falha para o dono do repositório.

## 10. Divulgação

Com o site no ar e `Publishing:SiteUrl` configurado, o admin (**Artes**) gera a imagem e o texto prontos para o grupo
do WhatsApp e para o Instagram, com o link do site. Veja [roteiro-de-teste.md](roteiro-de-teste.md).

## 11. Staging do MVP 2 (branch `mvp2`, D19)

O MVP 2 é desenvolvido na branch `mvp2` e **nunca toca a produção antes do release (prompt M10)**. Nessa branch a API
roda no canal de release `preview` (`Release:Channel` no `appsettings.json`) e recusa iniciar:

- no perfil **Production** (que carregaria o banco oficial e o bucket `griffy-public`);
- com um bucket R2 cujo nome não contenha `staging`.

Para corrigir algo na produção durante o MVP 2, volte para a `main` (`git checkout main`), crie `hotfix/<nome>` e
use o perfil Production normalmente. Depois do merge do hotfix, a `main` é mesclada na `mvp2`.

O que você cria manualmente, uma vez (cerca de 20 minutos):

1. **Neon → branch `mvp2`**: no projeto, *Branches → New branch*, nome `mvp2`, a partir da branch principal com os
   dados atuais. Ela copia o schema, os dados, os usuários (`griffy_app`, `griffy_backup`) e as permissões; só o
   host muda (`ep-…`). Aplique as migrations do MVP 2 com o usuário dono **da branch**:
   `.\tools\migrate-production.ps1 -Target Mvp2` (pede a palavra `MIGRAR-MVP2`). No M10 a branch é recriada a partir
   da produção para o ensaio final. A branch usa as mesmas horas de computação do plano gratuito; confira o limite de
   branches no painel.
2. **Cloudflare → bucket `griffy-staging`**: crie o bucket (o nome precisa conter `staging`), ligue o acesso público
   pelo `r2.dev` e cole o CORS com o endereço da prévia:

   ```json
   [{ "AllowedOrigins": ["https://mvp2.griffy.pages.dev"], "AllowedMethods": ["GET", "HEAD"], "AllowedHeaders": ["*"], "MaxAgeSeconds": 3600 }]
   ```

   Crie a chave `griffy-api-staging` com *Object Read & Write* **só no `griffy-staging`**. Essa chave não consegue
   escrever no bucket de produção, mesmo por engano.
3. **Cloudflare → Pages**: nada novo. O projeto `griffy` publica a `main` em produção; o deploy com `--branch=mvp2`
   vira uma **prévia** em `https://mvp2.griffy.pages.dev`, com o cabeçalho `X-Robots-Tag: noindex` (fora dos
   buscadores). Confira em *Settings → Builds* que a branch de produção é `main`.
4. **GitHub → Settings → Environments → `staging`** (prévia opcional; sem ela o MVP 2 fica só na sua máquina):

   | Tipo | Nome | Valor |
   | --- | --- | --- |
   | Secret | `CLOUDFLARE_API_TOKEN` | mesmo token do Pages (passo 3.2) |
   | Secret | `CLOUDFLARE_ACCOUNT_ID` | ID da conta Cloudflare |
   | Variable | `STAGING_DATA_ORIGIN` | URL pública do `griffy-staging` (`https://pub-….r2.dev`) |
   | Variable | `CLOUDFLARE_PREVIEW_ENABLED` | `true` (liga o workflow *Deploy preview site (MVP 2)*) |

   O workflow recusa rodar se `STAGING_DATA_ORIGIN` estiver vazio ou igual ao `PUBLIC_DATA_ORIGIN` de produção.
5. **Sua máquina → user-secrets do Staging** (store separado do de produção):

   ```powershell
   $id = "griffy-champions-league-api-staging"
   dotnet user-secrets set "Api:LocalToken" "<token novo, diferente do de produção>" --id $id
   dotnet user-secrets set "ConnectionStrings:Griffy" "<connection string do griffy_app na branch mvp2>" --id $id
   dotnet user-secrets set "Publishing:Provider" "R2" --id $id
   dotnet user-secrets set "Publishing:R2:AccountId" "<ID da conta>" --id $id
   dotnet user-secrets set "Publishing:R2:Bucket" "griffy-staging" --id $id
   dotnet user-secrets set "Publishing:R2:AccessKeyId" "<chave griffy-api-staging>" --id $id
   dotnet user-secrets set "Publishing:R2:SecretAccessKey" "<segredo griffy-api-staging>" --id $id
   dotnet user-secrets set "Publishing:SiteUrl" "https://mvp2.griffy.pages.dev" --id $id
   ```

6. **Rodar**: na branch `mvp2`, perfil **Staging** no Visual Studio (ou
   `dotnet run --project src/Griffy.Api --launch-profile Staging`). Para o admin, crie
   `apps/admin/.env.staging.local` (fora do Git) com `VITE_PUBLIC_DATA_URL=<URL pública do griffy-staging>` e rode
   `pnpm --filter @griffy/admin dev:staging`. O admin lê o token do store de Staging sozinho e mostra a faixa
   "Ambiente de teste do MVP 2" em todas as telas.

Sem nada disso criado, o MVP 2 continua funcionando 100% local: perfil **Development** (Postgres no Docker e
publicação na pasta `.data/public`).

## 12. Escrita pública (MVP 2, M6, ADR-007)

O Worker `griffy-inbox` recebe inscrições e escudos enviados pelo site **só com convite assinado**. Ele guarda tudo
numa fila isolada (Cloudflare D1) e num bucket R2 **privado**; o admin local busca a fila, valida de novo e só aplica
o que você aprovar. O Worker nunca conhece o banco oficial nem a API local.

**Não faça nada desta seção antes da decisão de release do MVP 2 (M10).** Até lá tudo roda nos testes locais.

Quando chegar a hora (cerca de 20 minutos, tudo no plano gratuito):

1. **Wrangler sem instalar no projeto** (ele tem scripts de instalação, bloqueados pelo `strictDepBuilds`): use
   sempre a versão fixada, por exemplo `pnpm dlx wrangler@4.170.0 login`. Os comandos abaixo rodam dentro de
   `apps/inbox-worker`.
2. **Fila (D1)**: `pnpm dlx wrangler@4.170.0 d1 create griffy-inbox`. Copie o `database_id` mostrado para o
   `wrangler.toml` (o ID não é segredo) e aplique a migração:
   `pnpm dlx wrangler@4.170.0 d1 migrations apply griffy-inbox --remote`.
3. **Bucket privado**: `pnpm dlx wrangler@4.170.0 r2 bucket create griffy-inbox-quarantine`. **Não** ligue acesso
   público, `r2.dev` nem domínio nesse bucket.
4. **Turnstile** (painel → Turnstile → Add widget): hostname do site (por enquanto o `*.pages.dev`), modo
   *Managed*. A *site key* é pública (vai no site no M7); a *secret key* vai só para o Worker.
5. **Endereço do site** no `wrangler.toml`: `ALLOWED_ORIGIN` (ex.: `https://griffy.pages.dev`) e
   `TURNSTILE_HOSTNAME` (ex.: `griffy.pages.dev`). Não são segredos.
6. **Segredos do Worker** (cada comando pede o valor; nada vai para arquivo nem para o chat):

   | Secret | Valor |
   | --- | --- |
   | `INVITE_KEYS` | JSON `{"k1":"<chave base64 de 32 bytes>"}` (a mesma chave do passo 7) |
   | `PULL_TOKEN` | texto aleatório de 48+ caracteres (o mesmo do passo 7) |
   | `TURNSTILE_SECRET` | *secret key* do widget do passo 4 |
   | `LOG_SALT` | texto aleatório de 32+ caracteres (só no Worker) |

   `pnpm dlx wrangler@4.170.0 secret put INVITE_KEYS` (e assim por diante). Para gerar valores aleatórios no
   PowerShell: `$b = New-Object byte[] 32; [Security.Cryptography.RandomNumberGenerator]::Create().GetBytes($b); [Convert]::ToBase64String($b)`.
7. **Segredos da API local** (user-secrets, na pasta `src/Griffy.Api`):

   ```powershell
   dotnet user-secrets set "Invites:CurrentKid" "k1"
   dotnet user-secrets set "Invites:Keys:k1" "<mesma chave do INVITE_KEYS>"
   dotnet user-secrets set "Inbox:BaseUrl" "https://griffy-inbox.<sua-conta>.workers.dev"
   dotnet user-secrets set "Inbox:PullToken" "<mesmo PULL_TOKEN>"
   ```

   O `Publishing:SiteUrl` já usado nas artes define o endereço dos links de convite.
8. **Deploy**: `pnpm dlx wrangler@4.170.0 deploy`. Confira que `https://griffy-inbox.<conta>.workers.dev/v1/admin/queue`
   sem token responde `404`.
9. **Site com envios ligados (M7)**: o site só mostra a página `/convite` funcionando quando o manifesto traz o
   endereço do Worker e a *site key* (os dois são públicos). Na pasta `src/Griffy.Api`:

   ```powershell
   dotnet user-secrets set "Publishing:InboxUrl" "https://griffy-inbox.<sua-conta>.workers.dev"
   dotnet user-secrets set "Publishing:TurnstileSiteKey" "<site key do passo 4>"
   ```

   E no GitHub (Settings → Secrets and variables → Actions → **Variables**, não Secrets): `PUBLIC_INBOX_ORIGIN` com o
   endereço do Worker (produção) e `STAGING_INBOX_ORIGIN` (staging). O build do site usa esse valor para liberar o
   Worker e o Turnstile na CSP; sem ele a CSP continua fechada e o envio pelo site não funciona.
10. **Migração do D1**: a `0001_inbox.sql` foi ampliada no M7/M8 (recibos, prazo de inscrição, convites de jogador)
    antes de qualquer deploy. Como ela nunca foi aplicada em produção, aplique-a como está. Se você tiver aplicado uma
    versão antiga num teste, apague o banco D1 de teste e crie de novo.

**Conferência depois do deploy** (cerca de 5 minutos): gere um link de capitão no admin, abra no celular, mande uma
inscrição de teste e confira que ela chega em **Inscrições → Fila**; recuse com um motivo e veja o recibo "Recusado"
na página do link. Revogue o link e confira "Este link não vale mais".

**Rotação**: para trocar a chave dos convites, adicione `k2` ao `INVITE_KEYS` e aos user-secrets, mude
`Invites:CurrentKid` para `k2` e, depois que os convites antigos vencerem, remova `k1`. Para o `PULL_TOKEN`, troque
nos dois lados ao mesmo tempo. **Retenção** (automática, cron diário): envios não coletados em 30 dias e log de uso
em 90 dias.

**Limites do plano gratuito** (conferir na página oficial no dia do deploy): Workers 100 mil requisições por dia; D1
5 GB e 5 milhões de leituras por dia; R2 10 GB; Turnstile sem limite de verificações. O uso esperado é de dezenas de
envios por dia.

## 13. Release do MVP 2 (M10)

O código está pronto na branch `mvp2` (PR em rascunho). **Nada abaixo é feito pelo Claude**: cada passo de produção
espera a sua confirmação explícita.

### 13.1 Ensaio na cópia da produção (você faz, cerca de 20 minutos)

1. Neon → *Branches* → apague a branch `mvp2` antiga e crie de novo a partir da principal (dados de hoje).
2. Atualize `ConnectionStrings:Postgres` do Staging com o host novo, se ele mudou.
3. Na branch `mvp2`: `.\tools\migrate-production.ps1 -Target Mvp2` (palavra `MIGRAR-MVP2`). Todas as migrations do
   MVP 2 são aditivas, mais a remoção da chave estrangeira `FK_invites_teams_TeamId` (convites de participante).
4. Rode a API no perfil Staging e confira, campeonato por campeonato, que tabelas, jogos, Hall da Fama e perfis
   antigos estão idênticos aos do site de produção (todos viram "Clubes reais").
5. Publique no `griffy-staging` e abra a prévia `https://mvp2.griffy.pages.dev`. Se o Worker ainda não existir, o
   site mostra "Envios pelo site desativados", o que é esperado.
6. Siga o [roteiro de teste](roteiro-de-teste.md), seções 10 a 10.8.

**Teste de restauração (a cada release, E8):** baixe o dump mais recente do bucket `griffy-backups` e rode
`.\tools\restore.ps1 -File <arquivo>` numa base local; confira que a contagem de participantes e partidas bate com o
admin antes de seguir.

### 13.2 Release (só depois do ensaio ok e da sua confirmação, nesta ordem)

1. Backup manual do Neon (workflow *Backup database* → *Run workflow*) e anote o deploy atual do Pages.
2. Na `mvp2`, volte `Release:Channel` para `stable` (e ajuste o teste
   `Repository_defaults_to_the_preview_channel_on_the_mvp2_branch`). Marque o PR `mvp2 → main` como pronto, espere o
   CI verde e faça o merge.
3. Migrations em produção: `.\tools\migrate-production.ps1` (perfil Production, na `main`).
4. Worker e Turnstile: seção 12 (passos 1 a 10).
5. Publique pelo admin (perfil Production) e confira o site: início, campeonato, Hall da Fama, um perfil e `/convite`
   com um link de teste.
6. Tag: `git tag v2.0.0` e `git push origin v2.0.0`.

Se algo der errado, siga o [plano de rollback](#81-plano-de-rollback-do-lançamento-do-mvp-2).

