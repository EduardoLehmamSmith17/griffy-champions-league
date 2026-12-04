# Roadmap técnico — Griffy Champions League

> Tarefas pequenas por etapa (prompts da seção 17 do PRD), com dependências. Uma etapa só termina com build, lint e testes verdes e documentação atualizada.
> Última revisão: 02/12/2026 (MVP 2, M3 e M4).

## Estado atual

| Etapa | Status |
|---|---|
| Preparação do repositório (git, GitHub privado) | Concluída |
| Proteção da branch `main` | Concluída (ruleset `protect-main`); exigência de CI verde entra no PROMPT 01 |
| PROMPT 00 — Descoberta e plano técnico | Concluída (aguardando decisões pendentes) |
| PROMPT 01 — Fundação | Concluída em 28/11/2026. O deploy no Pages está preparado e espera a conta Cloudflare |
| PROMPT 02 — Versões, clubes e participantes | Concluída em 28/11/2026 |
| PROMPT 03 — Campeonatos e motor | Concluída em 28/11/2026 |
| PROMPT 04 — Sorteio verificável | Concluída em 28/11/2026 (inclui o modelo de resposta e o leitor de placar beta) |
| PROMPT 05 — Jogos, calendário, resultados e classificação | Concluída em 28/11/2026 (mata-mata a partir dos grupos entregue no PROMPT 07) |
| PROMPT 06 — Dashboard, estatísticas e perfis | Concluída em 28/11/2026 |
| Ajustes de 30/11/2026 (pedido do organizador) | Concluídos: telas responsivas (celular, tablet, notebook e monitores grandes), arquivamento no lugar de exclusão, modais que fecham ao salvar (já era assim), nenhum ID de banco na interface, limite de requisições e limites do servidor na API |
| PROMPT 07 — Rivalidades, freguesia e Hall da Fama | Concluída em 30/11/2026 (inclui o mata-mata a partir dos grupos e o encerramento de temporada) |
| Ajustes de 30/11/2026 (2º pedido do organizador) | Concluídos: último campeão no início, foto e escudo em todas as listas, árvore animada do mata-mata, refazer sorteio só pelo admin, hash do sorteio fora das telas, punições (derrota dupla, anti-jogo, exclusão), regra dos 4 minutos no regulamento |
| PROMPT 08 — Gerador de artes e pré-visualização de links | Concluída em 30/11/2026 |
| PROMPT 09 — Regulamento, configurações, auditoria e backup | Concluída em 30/11/2026 (backup automático na nuvem preparado e desligado até existirem Neon e R2) |
| PROMPT 10 — Automações e IA opcional | Concluída em 30/11/2026: kit de compartilhamento com texto determinístico; IA não adotada (ver I01) |
| PROMPT 11 — Endurecimento da publicação e operação | Concluída em 30/11/2026: auditoria automática, cache, monitoramento e guia de publicação. Contas Neon e Cloudflare a configurar pelo organizador (docs/deploy.md) |
| Ajustes de 01/12/2026 (teste local do organizador) | Concluídos: dados sempre atualizados (o site confere publicação nova a cada 15 s; o admin atualiza todas as telas após qualquer gravação; editar clube ou versão republica), lista de jogos alinhada em colunas, arte de pré-jogo também depois do resultado, "empate sem critério" virou ícone com explicação, selecionar todos e pesquisa nas inscrições, logo da liga (ícone do site e do admin, cabeçalho e todas as artes) e Instagram (artes, textos e rodapé do site) |
| Ajustes de 02/12/2026 (2º pedido, teste em produção) | Concluídos: textos internos ("PROMPT 09") fora das telas, **congelar direto do rascunho** (sem abrir inscrições no site), **escolha dos clubes do sorteio** (só os da versão com as estrelas mínimas; marcar ou desmarcar todos), plataforma do inscrito travada no cadastro do jogador, total de jogos com a conta explicada, tabela dos grupos já no calendário antes de gerar os jogos, sorteio cabendo na tela sem rolagem, nomes longos com "…" e dica, site sem quebra no celular, **inscrição e premiação** (DP-29) |
| Ajustes de 02/12/2026 (primeira publicação) | Concluídos: deploy do site pelo GitHub Actions, estado vazio antes da primeira publicação, regra de número ímpar e inscrição tardia (DP-28) com folga por rodada, **gravação instantânea**: publicação em segundo plano enviando só o que mudou (salvar caiu de 34 s para menos de 0,1 s; publicar, de 34 s para 1 a 2 s) |
| Ajustes de 30/11/2026 (3º pedido do organizador) | Concluídos: modal cortado em notebook pequeno, rolagem vertical nas abas, arquivar participante, regra de queda de conexão (DP-26), derrota dupla no mata-mata (DP-27), mata-mata sem grupos (DP-23) |
| MVP 2 — M0 (branch `mvp2`) | Concluído em 02/12/2026: branch, D12–D19, ADR-006/007, staging isolado com trava de produção, prévia do Pages. Ver capítulo "MVP 2" |
| MVP 2 — M1 e M2 (branch `mvp2`) | Concluídos em 02/12/2026: modalidade e competidor genérico; Ultimate Team (time UT por versão, sorteio sem clubes, restrições de elenco, print do elenco por partida). Ver capítulo "MVP 2" |
| MVP 2 — M3 e M4 (branch `mvp2`) | Concluídos em 02/12/2026: evento longo ou tiro curto, horário por partida, WO pendente com confirmação em um clique, grade automática do tiro curto, calendários `.ics`, mensagem pronta no WhatsApp; Clubs com times, elencos, capitão e vice, prazo de inscrição e página pública do time. Ver capítulo "MVP 2" |
| MVP 2 — M5 a M9 (branch `mvp2`) | Concluídos em 03/12/2026: súmula e estatísticas individuais (opcionais); escrita pública segura (Worker, convites assinados, fila de aprovação); links do capitão, de jogadores e do participante; check-in e resultado pelo link; Hall da Fama geral e por modalidade (DP-30); Clubs na carreira de quem jogou (DP-31). Worker sem deploy. Ver capítulo "MVP 2" |
| MVP 3 — E0 a E5 (na branch `mvp2`) | Concluídos em 03/12/2026: D20–D28, ADR-008/009/010, flags de funcionalidade, Evento (avulso e paralelo independente), migration de eventos avulsos, tela Eventos no admin, `events.json`, regras de participação R1–R6/R8/R9 com garantia no banco e unificação de duplicados, distribuição verificável entre paralelas, pool de clubes compartilhado/escalonado, final com vagas automáticas, conflito de clubes, séries com acesso e rebaixamento, e no site público hub de eventos, "Ao vivo", página do evento, da competição e da partida, e "Seguir" sem login. Ver capítulo "MVP 3" |
| MVP 2 — M10 (release) | Preparado em 03/12/2026 (documentação, revisão de segurança, rollback). **Aguardando confirmação do organizador** para backup, PR pronto, merge, migrations em produção e publicação |

## MVP 2 (branch `mvp2`)

Fonte de verdade: roteiro do MVP 2 (local, fora do git). Decisões D12–D19 no PRD (seção 0). Todo o
MVP 2 fica na branch `mvp2`, com PR em rascunho para a `main` que **não é mesclado antes do M10**. Nada do MVP 2
publica no R2 nem no Pages de produção (D19).

| Prompt | Escopo | Status |
|---|---|---|
| M0 | Preparação da branch e dos ambientes (sem funcionalidades) | Concluído em 02/12/2026 |
| M1 | Modalidade e competidor genérico (ADR-006) | Concluído em 02/12/2026 |
| M2 | Ultimate Team | Concluído em 02/12/2026 (DP-30 resolvida no M9) |
| M3 | Tipo de evento, horário marcado e WO pendente | Concluído em 02/12/2026 |
| M4 | Clubs: times e elencos (cadastro pelo organizador) | Concluído em 02/12/2026 (DP-31 resolvida no M9) |
| M5 | Clubs: súmula e estatísticas individuais (opcionais) | Concluído em 03/12/2026 |
| M6 | Infraestrutura de escrita pública segura (ADR-007; proposta aprovada antes de codificar) | Concluído em 03/12/2026 (sem deploy do Worker) |
| M7 | Fluxos de inscrição por link e fila de aprovação | Concluído em 03/12/2026 (sem deploy do Worker) |
| M8 | Check-in e resultado enviado pelo capitão (opcionais) | Concluído em 03/12/2026 |
| M9 | Polimento e integração | Concluído em 03/12/2026 (DP-30 e DP-31 resolvidas) |
| M10 | Ensaio de release e publicação em produção (com confirmação do organizador) | Preparado em 03/12/2026: documentação, revisão de segurança e plano de rollback. **Parado** antes do backup, do PR pronto, do merge, das migrations em produção e da publicação |

### M0 — entregue

- Branch `mvp2` criada da `main` (`be618d0`, PR #18) e roteiro versionado.
- PRD 1.2 com D12–D19 e a regra de segurança da escrita pública; ADR-006 e ADR-007 (propostos).
- **Canal de release `preview`** (`Release:Channel` no `appsettings.json`): na branch `mvp2` a API recusa iniciar no
  perfil Production e com bucket R2 sem `staging` no nome, antes de conectar ao banco ou ao storage. Testes em
  `ReleaseChannelTests` (inclui um teste que falha se o canal sair de `preview` antes do M10).
- Perfil **Staging** (Visual Studio e `--launch-profile Staging`) com store de user-secrets próprio
  (`griffy-champions-league-api-staging`); `/api/health` informa o ambiente e o admin mostra a faixa
  "Ambiente de teste do MVP 2". Admin em staging: `pnpm --filter @griffy/admin dev:staging` (token lido do store de
  Staging).
- Workflow **Deploy preview site (MVP 2)**: prévia do Pages com `--branch=mvp2`, dados do bucket de staging e
  `X-Robots-Tag: noindex`; desligado até `CLOUDFLARE_PREVIEW_ENABLED=true` e recusa a origem de dados de produção.
- `tools/migrate-production.ps1 -Target Mvp2` para a branch `mvp2` do Neon (palavra de confirmação própria).
- `docs/deploy.md`, seção 11: o que o organizador cria à mão (branch no Neon, bucket `griffy-staging` e chave
  restrita, ambiente `staging` no GitHub, user-secrets de Staging).

**Pendências do M0 que dependem do organizador** (sem elas o MVP 2 roda 100% local, perfil Development):

- [M0-a] Criar a branch `mvp2` no Neon e aplicar as migrations com `-Target Mvp2` (item 5 da definição de pronto
  passa a valer a partir do M1, primeira etapa com migration).
- [M0-b] Criar o bucket `griffy-staging`, a chave restrita e os user-secrets de Staging.
- [M0-c] (Opcional) Ambiente `staging` no GitHub para a prévia do site.

**Obrigatório no M10:** voltar `Release:Channel` para `stable` e atualizar o teste
`Repository_defaults_to_the_preview_channel_on_the_mvp2_branch`.

### M1 — entregue

- `Modality` no campeonato (`RealClubs` padrão, `UltimateTeam`, `Clubs`). `Clubs` é recusado até o M4 com a mensagem
  "chega numa próxima etapa"; valores desconhecidos também são recusados.
- Competidor genérico no domínio (`Competitor` = id + `CompetitorKind`). Em Clubes reais e Ultimate Team o
  competidor é o próprio participante, então `Match.HomeId/AwayId`, classificação e sorteio não mudaram.
- Migration aditiva `ModalityAndUltimateTeam`: `seasons.Modality` (padrão 0 = Clubes reais), `seasons.SquadRules`
  (jsonb, opcional), `match_evidence.Kind` e `ParticipantId`, tabela `ultimate_teams`. Nenhum dado existente muda.
- Compatibilidade com o site de produção: campos novos do JSON público (`modality`, `squadRules`, `ultimateTeams`,
  `modalities`) ficam **fora do arquivo** em Clubes reais. O snapshot congelado de Clubes reais mantém exatamente as
  chaves do MVP 1, então o hash das regras não muda (teste `Real_clubs_championship_keeps_the_mvp1_shape`).
- Admin: seletor de modalidade ao criar e editar o campeonato (Clubs aparece como "em breve"), modalidade na lista.
  Site: modalidade no cabeçalho do campeonato; perfil do jogador com tabela "Por modalidade". `stats.json` ganha
  `modalities` (totais por modalidade) só quando existe campeonato que não é de Clubes reais.
- Não feito no M1 por depender de dados reais: a comparação de classificação, estatísticas e Hall da Fama antes e
  depois da migration **sobre uma cópia da produção**. Ela roda quando a branch `mvp2` do Neon existir (M0-a): aplicar
  a migration com `-Target Mvp2` e comparar os JSONs publicados no staging com os de produção.

### M2 — entregue

- **Time UT por versão do jogo** (Admin → Participantes → editar → "Times Ultimate Team"): nome (2 a 40 caracteres) e
  escudo pelo mesmo upload seguro dos clubes (PNG/JPEG/WebP regravado, sem SVG); sem escudo, o site mostra as
  iniciais. Um time por jogador e versão.
- **Campeonato UT**: a inscrição não leva clube (recusado pelo domínio), a validação não pede pool de clubes e o
  sorteio commit-reveal (`griffy-draw/1`) sorteia só grupos ou a ordem dos confrontos. Em pontos corridos UT, a ordem
  sorteada define os confrontos de cada rodada; em Clubes reais nada mudou.
- **Restrições de elenco (D13)**, opcionais: overall máximo do elenco, até N jogadores acima de um overall, raridade,
  liga, nacionalidade e texto livre. Vazio = elenco livre. Entram no snapshot congelado, no regulamento e no site.
- **Print do elenco por partida** (Admin → Calendário → lançar resultado): um arquivo por jogador, privado como as
  outras evidências; só aceita jogadores da partida e só em campeonato UT.
- Site: time UT no lugar do clube nos inscritos, jogos, tabelas e chips; perfil com os times UT; quadro "Elenco
  (Ultimate Team)" no campeonato.
- Testes: `ModalityTests` (domínio) e `UltimateTeamTests` (integração: campeonato UT completo do cadastro do time à
  classificação, com sorteio sem clubes, evidência de elenco e JSON publicado; validações; regressão de Clubes reais).
  Contratos e e2e cobrem o campeonato UT e o perfil com time UT.

### M3 — entregue

- **Tipo de evento** por campeonato (qualquer modalidade): **Evento longo** (padrão, partidas ao longo de dias) ou
  **Tiro curto** (tudo no mesmo dia). Parâmetros D16 em "Horários e WO": tolerância (padrão 5 min), duração estimada
  da partida com a entrada na sala (20 min), intervalo máximo do tiro curto (10 min) e prazo de inscrição no elenco
  do Clubs (2 h). Entram no snapshot congelado, no regulamento e no site. Campeonatos de Clubes reais em evento longo
  com os valores padrão continuam com o snapshot e o JSON do MVP 1.
- **Horário marcado** por partida (Admin → Calendário → "Marcar horário"), sempre em horário de Brasília
  (`America/Sao_Paulo`) e gravado em UTC. Só partidas sem resultado mudam de horário.
- **WO pendente**: derivado na leitura, nunca gravado. A partida fica pendente quando o horário mais a tolerância
  passou **estritamente** (no limite exato ainda não está) e não há resultado. O organizador escolhe quem compareceu
  e confirma em um clique; o WO entra no histórico com o motivo público "Adversário não compareceu: partida marcada
  para dd/MM HH:mm, tolerância de N min." e na auditoria, como qualquer resultado.
- **Grade do tiro curto** (Admin → Calendário, só em tiro curto): início, intervalo (até o máximo do campeonato),
  jogos simultâneos e um fim opcional. Mostra os horários, o fim previsto e se cabe; "Aplicar horários" só grava
  quando cabe. Ninguém joga duas partidas no mesmo horário e cada competidor mantém a ordem das rodadas.
- **Calendários `.ics`** publicados com o site (RFC 5545, textos escapados, linhas dobradas em 75 octetos): por
  campeonato, por time e por jogador (no Clubs, o jogador recebe os jogos do time). Só existem quando há partida com
  horário; o site mostra "Adicionar ao calendário" no campeonato, no perfil do jogador e na página do time.
- **WhatsApp**: botão por partida com mensagem pronta (`wa.me`, sem API paga); o organizador escolhe o grupo.
- Testes: `ScheduleTests` (fuso de São Paulo, WO pendente nos limites exatos, grade que cabe, que não cabe, outro
  dia e intervalo acima do máximo), `IcsCalendarTests` (CRLF, UTC, escape contra injeção de linhas, dobra sem
  quebrar caracteres) e `ClubsTests` (integração: grade, WO pendente pelo endpoint, arquivos `.ics` publicados).

### M4 — entregue

- **Times** (Admin → Times): nome (único), sigla de 2 a 5 letras ou números, escudo pelo upload seguro, cor
  principal e secundária, plataforma; arquivar em vez de excluir. A plataforma não muda enquanto o time estiver num
  campeonato congelado em andamento.
- **Campeonato Clubs**: inscrição de times (a plataforma vem do time), sem clubes do catálogo; o sorteio define
  grupos ou a ordem dos confrontos, como no UT. Motor, calendário, classificação, artes e publicação usam o time
  como competidor (ADR-006: o id do competidor é o id do time).
- **Elencos** (Campeonatos → aba Elencos): jogador, posição, capitão e vice (o novo capitão substitui o anterior).
  Um jogador só pode estar em um time por campeonato (índice único parcial no banco e regra no domínio). Sair do
  elenco é um estado (data de saída), nunca exclusão: o histórico de times do jogador fica no perfil.
- **Parâmetros do elenco** (opcionais; vazio = sem limite): mínimo em campo, elenco mínimo e máximo, goleiro
  obrigatório, janela de transferências. O congelamento exige, em cada time, capitão, mínimo, máximo e goleiro
  quando pedidos.
- **Mudanças de elenco**: livres antes do congelamento; depois, só dentro da janela de transferências quando ela
  existe; sem janela, continuam permitidas e o prazo de inscrição decide quem joga.
- **Elegibilidade** (Elencos → "Elegibilidade por partida"): evento longo, inscrito até N horas antes do horário da
  partida (limite exato vale); tiro curto, até o início do evento (primeira partida da grade); partida sem horário,
  até o primeiro resultado. Quem saiu antes do início da partida não joga.
- **Site**: página do time `/times/{id}` (escudo, elenco com capitão, jogos e campanha), time com escudo nos
  inscritos, jogos e tabelas; quadro "Elencos (Clubs)" no campeonato; times de Clubs no perfil do jogador.
  `teams.json` só existe quando há campeonato Clubs publicado (nada de demonstração).
- **Fora da carreira individual (DP-31, regra até o M9; ver M9)**: títulos e números de Clubs não entram na carreira, no Hall da Fama, nas
  rivalidades, no último campeão nem nos totais por versão e modalidade até a decisão. As estatísticas da temporada
  do campeonato Clubs continuam publicadas (por time).
- Testes: `RosterTests` (domínio: sigla e cores, jogador em dois times recusado, saída e nova entrada, pendências do
  congelamento, janela de transferências no último minuto, elegibilidade nos limites exatos do evento longo e do
  tiro curto, parâmetros só em Clubs) e `ClubsTests` (integração: campeonato Clubs completo do cadastro dos times à
  classificação, publicação de `teams.json` e calendários). Contratos (`teams.test.ts`) e e2e (campeonato Clubs com
  regras, link do calendário e página do time).
- Corrigido durante o M4 (com teste): o sorteio de Clubs era recusado com "Nada a sortear" e horários com fuso de
  Brasília não eram aceitos pelo Postgres (agora sempre gravados em UTC).

**Para o organizador:** a migration `EventScheduleAndTeams` é aditiva. Quando a branch `mvp2` do Neon existir (M0-a),
aplique com `.\tools\migrate-production.ps1 -Target Mvp2`.

### M5 — entregue

- **Opção por campeonato** (Campeonatos → Elencos (Clubs) → "Estatísticas individuais"): desligada por padrão
  (D17), faz parte das regras congeladas. Desligada, o campeonato funciona igual ao M4 e nada de súmula aparece no
  admin, no regulamento ou nos JSONs.
- **Súmula** (Calendário → botão "Súmula" em partida com placar confirmado): escalação só com jogadores elegíveis
  do elenco (regra do M4), gols, assistências, goleiro titular (um por time), **gols contra** por time e craque da
  partida (precisa estar escalado). Gols dos jogadores + gols contra do adversário **precisam bater com o placar**;
  assistências não passam do número de gols do time; mínimo em campo e máximo de 11 por time. Print da súmula como
  evidência privada (mesmas regras de upload, nunca publicado). Lançada pelo organizador neste prompt; capitães
  enviam pela fila no M8.
- **Correção e anulação refletem nos rankings**: a súmula só conta enquanto bate com o placar oficial atual de uma
  partida jogada. Corrigir o placar tira a súmula dos rankings (o admin mostra "Súmula diverge" e a lista de
  súmulas fora dos rankings) até ela ser ajustada; WO, punição e anulação também tiram.
- **Rankings** (Calendário → aba "Destaques" no admin; "Destaques individuais" no site): artilharia, assistências,
  craque da partida e **goleiro menos vazado** — menor média de gols sofridos por jogo como goleiro titular, com
  pelo menos metade dos jogos do time; empate favorece quem jogou mais (decisão de 02/12/2026). Gol contra conta no
  placar e para ninguém na artilharia (decisão de 02/12/2026).
- **Seleção do campeonato** (decisão de 02/12/2026: automática + ajuste): sugestão 4-3-3 pela posição no elenco
  (mais vezes craque, depois gols + assistências, depois jogos; o goleiro é o primeiro do ranking de menos vazado;
  vaga sem jogador da posição fica vazia). O organizador pode trocar jogadores e posições (até 11, um goleiro, só
  jogadores dos elencos) e voltar à sugestão. O site mostra "Pelos números" ou "Escolhida pela organização".
- **Carreira no Clubs**: o perfil do jogador soma campeonatos, jogos, gols, assistências e craque da partida dos
  campeonatos Clubs oficiais (sem demonstração nem amistoso) com estatísticas ligadas (`clubsCareer` em
  `stats.json`). A carreira 1x1 e o Hall da Fama continuavam sem Clubs até o M9 (DP-31).
- **Publicação**: bloco opcional `individual` por campeonato em `stats.json` e `clubsCareer`, só quando há campeonato
  com estatísticas ligadas; `clubsRules.individualStats` em `seasons.json` só quando ligado. Compatível com o site
  do MVP 1 (campos opcionais).
- Interpretações registradas (não são regra competitiva nova, apenas como a decisão foi aplicada): formação 4-3-3
  da sugestão; "jogos do time" = partidas com placar confirmado (WO e punições não contam); time do jogador nos
  rankings = o da súmula mais recente.
- Testes: `MatchSheetTests` no domínio (estatísticas desligadas, soma com gol contra, escalação, goleiros, craque,
  assistências, jogador inscrito depois do prazo, WO sem súmula, correção e anulação nos rankings, mínimo de 50% do
  goleiro, seleção sugerida e validada) e na integração (fluxo completo com publicação, ajuste da seleção, correção,
  anulação e campeonato com estatísticas desligadas sem nada publicado). Contratos (`stats.test.ts`) e e2e
  (destaques, seleção e carreira no site; campeonato sem estatísticas não mostra nada).

**Para o organizador:** a migration `MatchSheetsAndAllStars` é aditiva (tabelas `match_sheets` e
`all_star_selections`). Aplique na branch `mvp2` do Neon com `.\tools\migrate-production.ps1 -Target Mvp2`.

### M6 — entregue

Proposta aprovada em 03/12/2026 ([ADR-007](adr/ADR-007-escrita-publica-com-fila-de-aprovacao.md), com as notas de
implementação): fila no **D1**, bucket R2 **privado** de quarentena, retenção de 30 dias (envios não coletados) e 90
dias (log de uso), Worker começando em `workers.dev`.

- **Worker `apps/inbox-worker`** (plano gratuito, sem deploy neste prompt): recebe inscrição de jogador (JSON) e
  escudo do time (multipart) só com convite assinado válido, Turnstile e dentro dos limites (10 por minuto por IP,
  30 por hora por convite, máximo de usos do convite). Schema estrito, texto seguro (letras, números, espaço e
  `. ' _ -`), imagens só PNG/JPEG/WebP pela assinatura dos bytes (SVG e disfarces recusados). Cabeçalhos de
  segurança e CORS só para o site. Canal de administração com token próprio (`404` sem ele) e limpeza diária pela
  retenção aprovada.
- **API local**: `/api/invites` (criar convite de capitão ou de jogador para um time inscrito num campeonato Clubs
  em andamento, com validade de 1 hora a 30 dias e até 100 usos; revogar) e `/api/inbox` (buscar a fila, listar,
  ver a imagem regravada, aprovar, recusar com motivo). O link do convite aparece uma única vez e o token fica só no
  fragmento da URL (`#`), que não vai para logs de servidor.
- **Validação dupla e aprovação**: a API repete o schema, confere escopo, revogação e vencimento no registro local e
  regrava a imagem. Buscar a fila não muda nada publicado; só **aprovar** cria o participante e a vaga no elenco (ou
  troca o escudo) e publica.
- **Segredos**: chaves dos convites (`Invites:*`) e endereço/token do Worker (`Inbox:*`) só em user-secrets; no
  Worker, `INVITE_KEYS`, `PULL_TOKEN`, `TURNSTILE_SECRET` e `LOG_SALT` só como secrets do Wrangler. Passo a passo em
  `docs/deploy.md` (seção 12).
- Testes de segurança: Worker (14 testes: convite adulterado, expirado, revogado, desconhecido, esgotado e fora de
  escopo; sem Turnstile, token falso e hostname errado; excesso por IP e por convite; XSS e SQL; SVG e uploads
  disfarçados; origem, rota e tamanho; canal de administração; retenção), domínio (`InviteTests`), integração
  (`InboxTests`: vetor de assinatura compartilhado, revalidação, nada publicado antes da aprovação, item repetido,
  aprovar e recusar) e contratos (`submissions.test.ts`).
- Interface do admin para convites e fila e a página pública `/convite` ficam no **M7** (fluxos).

**Para o organizador:** a migration `InvitesAndInbox` é aditiva (tabelas `invites` e `inbox_items`). Aplique na
branch `mvp2` do Neon com `.\tools\migrate-production.ps1 -Target Mvp2`. Não crie o Worker na Cloudflare antes da
decisão de release.

### M7 — entregue

- **Admin, tela "Inscrições"** (`/inscricoes`): aba **Links** gera o link do capitão por time (Clubs) ou o link do
  participante (1x1 e Ultimate Team), com validade em dias; mostra situação (ativo, vencido, revogado), usos, quem
  veio do capitão e revoga. O link aparece uma única vez, com copiar e WhatsApp. Aba **Fila**: "Buscar envios",
  filtro por situação, seleção em lote para aprovar ou recusar (recusa exige motivo), avisos de duplicidade (mesmo ID
  no jogo no elenco de outro time ou em outra inscrição pendente; nome já cadastrado) e a imagem privada regravada.
- **Página pública `/convite`** (o token fica só no `#` da URL):
  - **capitão**: elenco com situação (apto, pendente, recusado com motivo), cadastro de jogador, link dos jogadores
    (gerado pelo Worker com a mesma assinatura e no máximo até o fim do link do capitão), dados do time (nome, sigla,
    cores) e escudo;
  - **jogador**: inscrição com os dados mínimos (nome no site, tipo e ID no jogo, plataforma do time, posição) e aceite
    dos termos (versão `2026-12-03`), bloqueada depois do prazo;
  - link inválido, vencido ou revogado não mostra formulário; sem canal configurado a página avisa que está desativada.
- **Prazo de inscrição**: tiro curto fecha no primeiro horário marcado; depois do congelamento, no fim da janela de
  transferências; campeonato encerrado fecha na hora. O prazo vai para o Worker (`registration_closes_at`) e é
  conferido de novo na API. A janela de aptidão do jogador (D14/D16) continua sendo avaliada na **aprovação**.
- **Retorno ao remetente**: cada decisão (aprovado ou recusado com motivo) volta ao Worker como recibo, e o capitão e o
  jogador veem pelo link (`GET /v1/status`; o link de jogadores vê só o que mandou).
- **Revogar** o link do capitão revoga também os links de jogadores criados por ele (aqui e no Worker).
- **Turnstile e CSP**: o script do Turnstile é carregado só na página do convite, sem script inline. A CSP do build
  só libera o Worker e `challenges.cloudflare.com` (script e frame) quando `PUBLIC_INBOX_ORIGIN` está definido; o
  endereço do Worker e a site key chegam no `manifest.json` (`publicWrite`), só quando `Publishing:InboxUrl` e
  `Publishing:TurnstileSiteKey` estão configurados.
- Testes: Worker (19, incluindo link de jogadores, prazo, recibos e envio do competidor), integração (`InboxTests`:
  link de jogadores importado, avisos de duplicidade, aprovação publicando o jogador apto, dados do time, recibos e
  revogação em cascata), contratos, `security-headers.test.ts`, `invite-api.test.ts` e e2e `invite.spec.ts` (capitão
  completo, prazo vencido, link revogado ou forjado, link vencido, canal desativado).

### M8 — entregue

- **Check-in** (opcional por campeonato, "Check-in (min)" na agenda; padrão sugerido 60): abre N minutos antes do
  horário e fecha no fim da tolerância. Feito pelo link do capitão (Clubs) ou do participante. Dentro da janela vale
  **na hora** (sem fila); repetido conta uma vez; fora da janela é recusado. No calendário do admin, cada lado com
  check-in ganha o selo e, no WO pendente, o lado que fez check-in aparece como **sugestão** (o organizador ainda
  confirma com um clique).
- **Resultado pelo link** (opcional, "Resultado pelo link" na agenda): placar e print da tela final; no Clubs com
  estatísticas, também a súmula do próprio time. Antes do horário é recusado. **Placares iguais dos dois lados valem
  na hora** (os dois prints viram evidência privada e a súmula dos dois lados é juntada quando fecha com o placar);
  **divergentes ficam na fila com o selo "Divergem"** para o organizador decidir. Um novo envio do mesmo lado substitui
  o anterior.
- A agenda (incluindo check-in e resultado pelo link) congela com o campeonato.
- Migration `PublicFlows`: tabela `match_check_ins`, colunas `ParentId` (convites) e `MatchId`, `Automatic`,
  `ReportedAt` (fila), e **remove a chave estrangeira `invites.TeamId → teams`** (o link do participante aponta para
  um participante, não para um time). Nenhum dado é apagado.
- Testes: domínio (janela de check-in, link derivado, link do competidor), integração (`PublicFlowsTests`: janela,
  repetido, divergência, correção do mesmo lado, aplicação automática refletida na tabela, recibos, resultado depois de
  confirmado recusado) e e2e (check-in e resultado com print; check-in fechado fora da janela).

### M9 — entregue

- **DP-30 resolvida**: Hall da Fama **geral + por modalidade**. Os rankings gerais somam todas as modalidades; quando há
  mais de uma, `hall-of-fame.json` traz `byModality` e o site mostra abas (Geral, Clubes reais, Ultimate Team, Clubs).
  Cada pódio informa a modalidade.
- **DP-31 resolvida**: no Clubs, título e números contam para **cada jogador do elenco que jogou pelo menos uma
  partida**. "Jogou" = está na súmula do time naquela partida; sem súmula, estava apto (inscrito no prazo e no elenco
  no horário). O jogador recebe os resultados do time nas partidas que jogou. Rivalidades continuam só entre
  competidores individuais (1x1).
- **Perfil**: tabela "1x1, Clubs e total" (`stats.json` ganha `clubsPlayerCareer` e `combinedCareer`, opcionais).
- **Regulamento** gerado com o check-in, o resultado pelo link e o link do capitão quando ligados.
- **Artes**: no Clubs com estatísticas, a arte de artilharia usa os gols das súmulas, com o escudo do time de cada
  jogador; campeão e pré-jogo do Clubs usam o escudo do time; Ultimate Team usa o escudo do time UT (já existente).
- Testes: domínio (`ClubsCreditTests`), integração (título e números no Hall e no perfil, quem não jogou fica de fora,
  artes de campeão e artilharia do Clubs, regulamento) e e2e `modalities.spec.ts` (abas por modalidade, perfil
  separado e somado, evento longo) somados aos e2e já existentes de Ultimate Team, Clubs e tiro curto.

**Correções antes da bateria de testes (03/12/2026):**

- **Bug**: o link do participante (1x1 e Ultimate Team) era sempre recusado pelo Worker. O token levava o tipo
  `player`, mas o Worker registrava `competitor`. Os testes não pegavam porque usavam o Worker simulado. Achado com o
  modo local; agora o tipo vem de uma única função (`InviteSigner.KindClaim`), com teste de regressão
  (`Competitor_link_signs_the_same_kind_the_worker_registers`).
- **Modo local da escrita pública** (`tools/inbox-local.ps1` + `pnpm inbox:local`): Worker no Wrangler local e chaves
  de teste do Turnstile, sem Cloudflare. O Worker só aceita chave de teste com o site em `http://localhost`; a API e o
  site só aceitam Worker em `http` no loopback. Guia em `docs/setup-local.md`, seção 10.
- **Acessibilidade**: abas (`Tabs`) seguem o padrão ARIA (só a aba ativa no Tab; setas, Home e End trocam), com teste.

**Para o organizador (M7–M9):** a migration `PublicFlows` é aditiva (só remove uma chave estrangeira). Aplique na
branch `mvp2` do Neon com `.\tools\migrate-production.ps1 -Target Mvp2`. O Worker continua sem deploy; o passo a passo
(incluindo as novas variáveis `PUBLIC_INBOX_ORIGIN`, `Publishing:InboxUrl` e `Publishing:TurnstileSiteKey`) está em
`docs/deploy.md`.

### Linha de base (03/12/2026, depois do M9 e da preparação do M10, máquina do organizador, Windows 11)

| Suíte | Resultado |
|---|---|
| `dotnet build` (Release) | 0 warnings, 0 erros |
| `dotnet format --verify-no-changes` | limpo |
| `dotnet test` (domínio, API, integração com Testcontainers) | 299 aprovados |
| `pnpm lint` / `format:check` / `typecheck` | 0 problemas |
| `pnpm test` | aprovados (contracts 68, inbox-worker 20, public 14, ui 7, admin 5) |
| `pnpm build` | ok |
| `pnpm test:e2e` (desktop + mobile) | 90 aprovados |

## MVP 3 (na branch `mvp2`)

Roteiro completo só na máquina do organizador (fora do git). Decisões D20–D28 no PRD (seção 0); regras R1–R9 abaixo.
**Decisão do organizador (03/12/2026):** o MVP 3 é feito na branch `mvp2`, no mesmo PR em rascunho, e vai para
produção junto com o MVP 2 depois do teste e do OK do organizador. Tudo novo fica atrás de flags (ADR-010).

| Prompt | Escopo | Status |
|---|---|---|
| E0 | Preparação: D20–D28, ADRs, flags de funcionalidade | Concluído em 03/12/2026 |
| E1 | Evento e tipos avulso e paralelo independente | Concluído em 03/12/2026 |
| E2 | Regras de participação R1–R9 e identidade | Concluído em 03/12/2026 (R4 entregue no E4, R7 na Parte B) |
| E3 | Distribuição entre paralelas e pool de clubes | Concluído em 03/12/2026 (DP-41 a DP-44) |
| E4 | Finais e regras de classificação | Concluído em 03/12/2026 (DP-45 a DP-48) |
| E5 | Visibilidade no site público | Concluído em 03/12/2026 |
| E6 | Estatísticas consolidadas e Griffy Rating | Concluído em 03/12/2026 (DP-49 a DP-52) |
| E7 | Escala do site público | Concluído em 03/12/2026 (DP-T08); teste de carga roda no staging, no E10 |
| E8 | Segurança e LGPD | Concluído em 03/12/2026 (DP-53 a DP-56) |
| E9 | Integração com o MVP 2 | Concluído em 03/12/2026: categoria = modalidade; evento misto UT + Pro Clubs e inscrição por link com R1–R9 testados |
| E10 | Ensaio de release e publicação (junto com o M10) | Ensaio local concluído em 03/12/2026 (suíte verde, migrations do zero, revisão de segurança sem achados, rollback 8.2); passos de produção aguardam o organizador |
| B0–B6 | Parte B (admin na web, moderadores) | Aguardando aprovação explícita |

### Regras de participação (R1–R9, implementação no E2)

| # | Regra |
|---|---|
| R1 | No máximo **uma competição ativa por modalidade** ao mesmo tempo (pode jogar 1 de Clubes reais + 1 de UT + 1 de Pro Clubs). |
| R2 | Numa competição, uma única inscrição por pessoa (um clube, um time UT ou um time de Pro Clubs). |
| R3 | Pro Clubs: no máximo um time por competição; capitão/vice não tem papel em outro time da mesma competição. |
| R4 | Classificado para uma final continua ativo na modalidade até a final terminar. |
| R5 | Ativo = da inscrição confirmada até o encerramento **ou a eliminação** (DP-37); opção por competição para manter ativo até o encerramento. |
| R6 | Uma pessoa = um participante; EA ID e gamertag únicos por plataforma; duplicidade sinalizada, unificação manual auditada. |
| R7 | (Parte B) moderador não modera competição em que joga. |
| R8 | Validado em todos os pontos de entrada, com mensagem que diz a regra e a competição em conflito. |
| R9 | Garantido também no banco (índices únicos), mesmo com duas operações simultâneas. |

### E0 — entregue

- Flags de funcionalidade (`Features` na configuração da API; `FeatureFlags.Known`): `/api/health` devolve
  `features` para o admin, o manifest publica `features` (opcional) para o site, rotas de funcionalidade desligada
  respondem 404. Produção: tudo desligado; desenvolvimento: `Events` ligado.
- D20–D28 no PRD; ADR-008 (eventos), ADR-009 (participação, proposto) e ADR-010 (flags).

### E1 — entregue

- `LeagueEvent` (tabela `events`) e `Season.EventId`/`Role`. Migration `Events`: cada campeonato existente vira um
  evento avulso com o mesmo id, nome, criação e arquivamento (teste sobre dados do schema anterior).
- Admin: menu **Eventos** (só com a flag): criar e editar evento, adicionar campeonato existente, **nova chave
  paralela copiando a configuração** de outra (sem participantes, clubes ou resultados), tirar do evento (volta a
  ser avulso), arquivar e restaurar o evento com todos os campeonatos.
- Publicação: `events.json` (contrato versionado em `packages/contracts`, fixture compartilhada) só com a flag.
- Testes: domínio (tipo derivado, validação), API (flags desligadas = 404), integração (avulso automático,
  paralelas, clonagem, tirar do evento, arquivar, publicação e contrato) e migration.

### E2 — entregue

- `ParticipationGuard`: checagem única chamada antes de salvar em inscrição manual, aprovação do link, elenco de
  Pro Clubs (adicionar, remover, copiar elenco permanente), clone com inscrições, restaurar, mudança de modalidade e
  sorteio. Mensagem diz a regra (R1/R2/R3), quem e a competição em conflito.
- Tabela `participation_claims` (R9) com índice único por pessoa e modalidade; corrida vira 409 com a mensagem da R1.
- Campeonato: opção "Eliminado continua preso a este campeonato até o fim" (padrão desligado = liberado ao ser
  eliminado, DP-37).
- R6: identificador de plataforma único por tipo; link reaproveita o cadastro existente; painel de possíveis
  duplicados em Participantes e "Unificar" auditado (só absorve cadastro sem histórico).
- Interpretação registrada no ADR-009: "inscrição confirmada" = inscrição salva ou aprovada; linhas da tabela
  preenchidas aos poucos; demonstração, arquivado e encerrado não seguram ninguém.
- Testes: domínio (eliminação, ativo, duplicado), integração (R1 com arquivar/restaurar, corrida simultânea, R6 e
  unificação, unificação bloqueada com histórico, clone com inscrições).

### E3 — entregue

- **Distribuição entre paralelas** (evento → "Distribuir jogadores entre as chaves"): sorteio verificável
  (commit-reveal, algoritmo `griffy-distribution/1` espelhado em TypeScript com vetores compartilhados) ou
  zigue-zague pela ordem da lista (DP-41); opção por plataforma (DP-42). Compromisso e entradas vão para a
  Transparência antes; ao confirmar, a semente é revelada e as inscrições de todas as chaves são gravadas de uma
  vez, pela mesma validação da inscrição manual (modalidade, plataforma, R1–R3). Falhou em uma chave, nada é
  gravado. Distribuição manual = inscrição de cada campeonato.
- **Pool de clubes do evento** (Clubes reais): separado (padrão, como antes), compartilhado (DP-43) ou escalonado
  com "Estrelas máx." por chave (DP-44). Não muda depois do primeiro sorteio oficial do evento. A validação ao
  congelar usa a mesma regra do sorteio.
- Site público: a Transparência mostra a distribuição (entradas, chaves e verificação no navegador).
- Testes: domínio (zigue-zague determinístico, equilíbrio por plataforma, sorteio depende só da semente, vetores),
  TypeScript (vetores e adulteração), integração (segredo até confirmar, publicação verificável, ordem do
  zigue-zague, tudo ou nada com R1, pool compartilhado sem repetição, escalonado descendo meia estrela).

### E4 — entregue

- **Final do evento** (evento → "Nova final", copia a configuração de uma chave, uma por evento) ou papel de cada
  campeonato no evento: chave paralela, Série A–E (com nível) ou final.
- **Vagas automáticas**: ao encerrar cada chave, a final recebe os classificados — os N primeiros de cada chave
  (padrão: o campeão), os N melhores entre as chaves por critérios normalizados (aproveitamento, saldo por jogo, gols
  por jogo; nunca números absolutos) e convidados (sempre mostrados como convite). Ordem de cada chave: pódio, fase
  alcançada no mata-mata, tabela ou campanha (DP-45). Empate em tudo: jogo classificatório registrado pelo
  organizador (DP-46).
- **R4**: vaga preenchida já inscreve o finalista na final, então ele fica preso na modalidade até a final acabar.
  Inscrição manual da final é recusada; congelar a final exige todas as vagas definidas.
- **Desistência e R1**: quem desiste (nota pública) ou já joga outro campeonato da modalidade (R1, automático) passa
  a vaga ao próximo da mesma chave (DP-38, DP-47). Decisões podem ser desfeitas e ficam no histórico.
- **Conflito de clubes na final** (Clubes reais, D23): espelho, prioridade pela campanha, sorteio do conflito ou novo
  sorteio geral. Clube novo de mesmas estrelas por sorteio verificável `griffy-clubs/1` (commit-reveal, espelhado em
  TypeScript com vetores, publicado na Transparência).
- **Séries** (DP-48): "Sobem/Caem por série" no evento e "Criar próxima edição" com todas as séries encerradas: novo
  evento em rascunho, mesma configuração, inscritos já movidos; empate na linha de acesso ou rebaixamento vira aviso.
- Regulamento gerado inclui as regras da final. Liga com clubes definidos pela organização agora sorteia a ordem
  (antes não podia começar).
- Testes: domínio (campeões, campeão e vice pelo pódio e fase, melhores N normalizados, desistência e substituto,
  jogo classificatório, convites, quatro modos de conflito, sorteio de clubes e vetores), TypeScript (vetores e
  adulteração), integração (final bloqueada até as vagas, R4, desistência desfeita, sorteio de clubes verificável,
  próxima edição com acesso e rebaixamento).

### E5 — entregue

- Site público (menu só com a flag `events`): **Eventos** (hub com filtros por situação, modalidade, plataforma e
  ano) e **Ao vivo** (campeonatos em andamento e jogos de hoje, horário de São Paulo, de todos os eventos).
- **Página do evento**: visão geral, situação e período derivados, campeonatos com o papel (Série A, chave, final),
  vagas da final com o registro público de desistências e jogos classificatórios, chaveamento da final, agenda
  unificada (próximos e últimos) e números simples do evento (os consolidados completos são do E6).
- **Página da competição** (`/campeonatos/{id}`) e **da partida** (`/partidas/{id}`), com trilha "Eventos › evento ›
  campeonato › partida" para voltar a qualquer nível. O placar na lista de jogos leva à partida.
- **Seguir sem login**: jogadores, times e campeonatos; só ids públicos no `localStorage` deste navegador, nada vai
  para servidor. Valor adulterado é descartado; navegador que recusa salvar mantém a escolha só na aba e avisa. No
  início, "Seguindo": próximo adversário, meus jogos e minhas competições.
- **Link pessoal do jogador/time**: o perfil mostra competições ativas em todos os eventos, próximos jogos e últimos
  resultados, além do calendário `.ics` que já existia.
- `events.json` ganhou `level` por campeonato, `promotion`/`relegation` e `final` (vagas e decisões públicas). Ainda
  não publicado em produção (flag desligada), então segue na versão 1.
- Testes: unitários (situação, período, agenda, jogos do dia, próximo adversário, ordem das séries, armazenamento
  do seguir com falha e valor adulterado), contrato (final no fixture), integração (vagas e decisão publicadas) e
  E2E em desktop e celular (menu só com a flag, filtros, evento → competição → partida e volta, Ao vivo, seguir pelo
  teclado e ver destaques, navegador sem armazenamento, valor adulterado sem XSS, nomes acessíveis, um h1 por
  página e sem rolagem horizontal).

### E6 — entregue

- **Griffy Rating** (DP-49 a DP-51): Elo clássico por categoria (1500, K = 32), recalculado dos resultados oficiais;
  WO e amistosos contam, anuladas não; pênaltis = empate; derrota dupla = derrota para os dois; Pro Clubs = time.
  Espelho em TypeScript (`packages/contracts/src/rating.ts`) com vetor compartilhado `test-vectors/rating`.
- `stats.json` ganhou `categories`: por modalidade, carreira, versões, eventos (sem amistosos) e ratings com o
  histórico de cada partida que mexeu no número.
- Site (flag `events`): página **Rankings** com filtros de categoria, métrica e nível (carreira, versão, evento,
  competição), mínimo de partidas do Hall da Fama nas métricas normalizadas, fórmula pública e as partidas por trás
  de cada número.
- Admin (DP-52): "Ordenar pelo Griffy Rating" no zigue-zague (`/api/ratings/{modalidade}`) e critério Griffy Rating
  na final.

### E7 — entregue

- **Monitor de limites gratuitos** no Painel do admin (`/api/usage`): banco, R2, gravações do mês e maior arquivo
  público, com alerta em 70% e o plano de cada limite (detalhes em `docs/deploy.md`, seção 9).
- **Orçamento de desempenho:** o build do site falha acima de 100 KB por script ou 300 KB de scripts (gzip); cada
  JSON público tem orçamento de 1 MB, conferido em teste e no monitor.
- **Teste de carga** `tests/load/public-site.k6.js` (pico de live, 500 visitantes); roda só no staging, no E10.

### E8 — entregue

- **LGPD:** exportação dos dados de um participante (JSON) e remoção por anonimização (DP-54), com auditoria;
  retenção de provas por 180 dias após o fim do campeonato (DP-53), limpa ao iniciar a API e diariamente; página
  **Privacidade** no site com Instagram e e-mail de contato (DP-55).
- **Nomes sinalizados** (DP-56): lista editável em Configurações; aviso em Participantes e na fila, sem recusar.
- **ASVS nível 2** registrado em `SECURITY.md`; teste de restauração de backup no checklist de release.

## Decisões pendentes

Nenhuma regra competitiva será implementada antes da decisão correspondente. A coluna "Bloqueia" indica a primeira etapa que precisa da resposta.

### Regras competitivas e de produto (organizador)

| ID | Decisão | Contexto / opções | Bloqueia |
|---|---|---|---|
| DP-01 | ~~Formato da 1ª edição~~ **Resolvida em 28/11/2026** | **Grupos + mata-mata.** Fase de grupos na mesma plataforma (D1), depois mata-mata. A quantidade de jogadores, grupos e classificados é configurada no admin quando estiver definida. | — |
| DP-02 | ~~Plataforma com jogadores insuficientes~~ **Resolvida em 28/11/2026** | **Unir ao grupo de crossplay.** O sistema bloqueia a configuração. O organizador pode autorizar, por campeonato e com motivo público auditado, que a plataforma jogue a 1ª fase com as plataformas do mesmo grupo de compatibilidade da versão do jogo. | — |
| DP-03 | ~~Alocação de clubes da 1ª edição~~ **Resolvida em 28/11/2026** | **Sorteio por estrelas.** O pool começa nos clubes de 5★ e desce de 0,5 em 0,5 até cobrir todos os jogadores. Na faixa de corte, se houver mais clubes que vagas, a escolha é por sorteio. Mesma faixa para todos não é exigido. | — |
| DP-04 | ~~Granularidade de plataforma~~ **Resolvida em 28/11/2026** | **Por console**: cada console é uma plataforma (PS5, PS4, Xbox Series, Xbox One, PC, Switch). PS5 × PS4 não conta como mesma plataforma. O cadastro de plataformas é editável. Qual plataforma enfrenta qual é definido pelos grupos de compatibilidade de cada versão do jogo. **Ajuste de 28/11:** o cadastro inicial tem só as plataformas que cruzam com o PS5 no FC 27 (PS5, Xbox Series X|S e PC). PS4 e Xbox One formam outro grupo de crossplay, e Switch e Switch 2 não têm crossplay. Pesquisa feita em sites de terceiros; não achei página oficial da EA específica do FC 27.  — |
| DP-05 | ~~Final e empate no agregado~~ **Resolvida em 28/11/2026** | **Final em jogo único**, e as demais fases do mata-mata em ida e volta. Empate no agregado ou na final é decidido com prorrogação e pênaltis jogados na partida decisiva. | — |
| DP-06 | ~~Confronto direto com 3+ empatados~~ **Resolvida em 28/11/2026** | **Mini-tabela entre os empatados**: pontos, saldo e gols marcados só nos jogos entre eles, reaplicada enquanto separar alguém. Ordem completa: pontos, saldo, gols marcados, confronto direto, vitórias e partida de desempate. | — |
| DP-07 | ~~WO, atrasos, desistência, contestação~~ **Resolvida em 28/11/2026** | **WO conta em tudo**: o placar do WO (padrão 1×0, configurável) entra na tabela, nas estatísticas, na artilharia e na carreira, como um jogo normal. Desistência no meio do campeonato: os jogos restantes viram WO para os adversários. Tolerância de atraso e prazo de contestação ficam no regulamento em texto. | — |
| DP-08 | ~~Prorrogação e pênaltis~~ **Resolvida em 28/11/2026** | **Gols da prorrogação contam**: o placar registrado inclui a prorrogação; o vencedor nos pênaltis é registrado à parte; pênaltis nunca contam como gol. Nas estatísticas de carreira, decisão por pênaltis conta como empate. | — |
| DP-09 | ~~Gravações e evidências~~ **Resolvida em 28/11/2026** | **Foto no sistema, vídeo por link**: a foto do placar é enviada ao sistema (privada, retenção de 1 ano). A gravação fica onde o jogador quiser e só o link é guardado. Nada disso aparece no site público. | — |
| DP-10 | ~~IDs de plataforma públicos~~ **Resolvida em 28/11/2026** | **Só com consentimento**: o ID é privado por padrão. Cada identidade tem a marcação "autoriza publicar", e só as marcadas entram no JSON público. | — |
| DP-11 | ~~Estatísticas individuais~~ **Resolvida em 28/11/2026** | **Gols do placar**: artilharia = gols marcados pelo participante, somando os placares oficiais das suas partidas (prorrogação conta, pênaltis não). Autor do gol dentro do jogo, assistências e cartões ficam fora do MVP. | — |
| DP-12 | ~~Escopo das estatísticas de carreira~~ **Resolvida em 28/11/2026** | **Todas as partidas oficiais**: grupos, pontos corridos e mata-mata entram nas estatísticas e no aproveitamento (pontos da regra congelada de cada campeonato; decisão por pênaltis = empate, DP-08; WO conta, DP-07). Amistosos e copas, quando existirem (PROMPT 07), ficam fora da carreira principal, com filtro próprio. Também decidido: **jejum = maior sequência de jogos sem vencer** (par da invencibilidade = jogos sem perder); **avisos do organizador** entram no painel (título, texto curto, validade; texto puro). | — |
| DP-13 | ~~Hall da Fama por categoria~~ **Resolvida em 28/11/2026** | **Título é título, com peso**: cada divisão tem uma importância de 1 a 5 estrelas (padrão: divisão 1 = 5, divisão 2 = 4, divisão 3 = 3...; copa configurável, uma copa 5 estrelas vale o mesmo que a divisão 1). Amistoso não dá título. "Maiores campeões" ordena pela soma dos pesos, depois número de títulos, vices e participações, e sempre mostra a contagem e as temporadas que compõem o total. | — |
| DP-14 | ~~Divisões a partir da 2ª edição~~ **Resolvida em 03/12/2026 (DP-48)** | **Acesso e rebaixamento**: N sobem e N caem por série na próxima edição (E4). | — |
| DP-15 | ~~Status "suspenso" público?~~ **Resolvida em 28/11/2026** | **Não mostrar**: o status (ativo, inativo, suspenso) fica só no admin. O perfil público mantém o histórico. | — |
| DP-16 | ~~"Melhor campanha"~~ **Resolvida em 28/11/2026** | **Aproveitamento** (pontos ÷ pontos possíveis), depois saldo por jogo, gols marcados por jogo e vitórias. Se ainda empatar, o caso fica marcado como empate não resolvido para o organizador decidir. | — |
| DP-17 | ~~Disputa de terceiro lugar~~ **Resolvida em 28/11/2026** | **Sim**: jogo único entre os perdedores das semifinais. | — |
| DP-18 | ~~Classificados que não fecham potência de 2~~ **Resolvida em 28/11/2026** | **BYE para as melhores campanhas**: elas avançam direto até fechar 2, 4, 8…, e os demais jogam uma fase preliminar. | — |
| DP-03b | Regra do modo "automático por estrelas" | O PRD prevê distribuir o pool por uma regra determinística configurada, mas não define qual (ex.: ordem do sorteio de grupos, ranking histórico, campanha anterior). Hoje o modo é recusado pelo sistema até a regra ser definida. | Quando for usado |
| DP-19 | ~~Fonte do catálogo inicial~~ **Resolvida em 28/11/2026** | **CSV preenchido pelo organizador**: modelo de CSV com validação e prévia antes de importar, registrando a fonte e a data da coleta. Sem raspagem automática de sites. | — |
| DP-20 | Potes e cabeças de chave no sorteio de grupos | O PRD cita potes e cabeças de chave, mas não define o critério (ranking histórico, campanha anterior, sorteio puro). Hoje o sorteio distribui aleatoriamente dentro de cada pote de plataforma (D1), sem cabeças de chave. | Antes do 1º sorteio oficial, se quiser cabeças de chave |
| DP-21 | Leitor de placar por foto | OCR local no admin (tesseract.js), que só sugere o placar; o organizador confirma. Desde o PROMPT 05 fica dentro do formulário de resultado, junto da foto de evidência. Falta validar a precisão com fotos reais da tela de fim de jogo do FC 27. | Com fotos reais |
| DP-22 | ~~Cruzamento dos grupos para o mata-mata~~ **Resolvida em 28/11/2026** | **Cruzado 1º x 2º**: 1º do A x 2º do B, 1º do B x 2º do A, e assim por diante; o mais bem colocado decide em casa (jogo de volta). Com número ímpar de grupos ou BYEs, completa pelas melhores campanhas (DP-16/DP-18). Mesmo grupo não se cruza na 1ª fase quando possível. Também decidido: **encerramento automático com confirmação** (pontos corridos: 1º, 2º e 3º da tabela; mata-mata: final e disputa de 3º; só grupos: organizador define o pódio com motivo público); temporada encerrada fica imutável, salvo ação auditada. **Rivalidades**: mínimo de confrontos configurável (padrão 10); freguesia/carrasco quando um lado tem pelo menos 70% das vitórias do confronto; equilibrada quando a diferença de vitórias é no máximo 1; fora disso, sem rótulo; números sempre exibidos. | — |
| DP-23 | ~~Mata-mata direto (sem grupos)~~ **Resolvida em 30/11/2026** | **Re-sorteio até as quartas**: antes das quartas, cada fase tem um sorteio verificável novo entre os classificados; ao chegar nas quartas (ou se o campeonato já começa nelas), um sorteio define a chave até a final. Sobra de vagas vira BYE sorteado. | — |
| DP-24 | ~~Punições por jogo sujo~~ **Resolvida em 30/11/2026** | **Resultado combinado**: derrota dupla por 0 x 3 para os dois jogadores e −3 pontos na tabela para cada um; reincidência pode levar à exclusão do campeonato (jogos restantes viram WO). **Segurar o resultado** (anti-jogo), com provas: o infrator perde por 1 x 0. Partidas de 4 minutos por tempo, ida e volta (regra de procedimento, no regulamento). Derrota dupla não existe no mata-mata (alguém precisa avançar). | — |
| DP-25 | ~~Refazer sorteio~~ **Resolvida em 30/11/2026** | Só o organizador e só até o primeiro resultado da divisão. O sorteio anterior fica público como "substituído" com o motivo (semente e resultado continuam verificáveis); o calendário não jogado é desfeito. | — |
| DP-26 | ~~Queda de conexão~~ **Resolvida em 30/11/2026** | Até 3 quedas o jogo volta da minutagem em que parou e joga o restante. Na **4ª queda** do mesmo jogador, o jogo é encerrado com **1 x 0** para quem não caiu (aplicado pelo organizador com motivo público). | — |
| DP-27 | ~~Derrota dupla no mata-mata~~ **Resolvida em 30/11/2026** | Os dois jogadores do confronto são eliminados. A vaga vai para uma **repescagem** entre os 2 melhores perdedores daquela fase (melhor campanha; sem fase de grupos, melhor posição no sorteio), em jogo único; o vencedor segue. Se só houver 1 outro perdedor, ele avança direto. Interpretação registrada a partir da resposta "passam os 2 melhores que perderam" (há uma única vaga aberta). | — |
| DP-28 | ~~Número ímpar e inscrição tardia~~ **Resolvida em 02/12/2026** | **Nunca há bot.** Pontos corridos e grupos com número ímpar: a cada rodada um jogador folga (método do círculo); os grupos são equilibrados e diferem em no máximo 1 jogador (o grupo maior fica com um a mais). Mata-mata sem fechar 2, 4, 8…: BYE, pelas melhores campanhas quando vem dos grupos (DP-18) ou sorteado no mata-mata direto (DP-23). **Inscrição tardia ou desistência até o primeiro resultado do campeonato**: o organizador reabre as inscrições com motivo público; os sorteios ficam públicos como "substituído", o calendário não jogado é desfeito e um novo sorteio verificável é feito. Depois do primeiro resultado não entra ninguém; a saída vira exclusão com WO nos jogos restantes (DP-24). | — |
| DP-31 | ~~Clubs na carreira e no Hall da Fama~~ **Resolvida em 03/12/2026** | **Conta para cada jogador do elenco que jogou pelo menos 1 partida** (título e números). "Jogou" = está na súmula do time; sem súmula, estava apto para a partida. Perfis mostram 1x1 e Clubs separados e somados. Rivalidades continuam só 1x1. | — |
| DP-30 | ~~Hall da Fama e Ultimate Team~~ **Resolvida em 03/12/2026** | **Geral + por modalidade**: os rankings gerais somam todas as modalidades e há um ranking por modalidade (abas no site). | — |
| DP-32 | ~~Check-in e resultado pelo link~~ **Resolvida em 03/12/2026** | Check-in **60 min antes, automático** (abre N minutos antes, fecha no fim da tolerância, configurável; vale sem fila e só informa o WO pendente). Resultado: **placares iguais aprovam sozinhos**; divergentes ficam na fila com a recomendação de aprovação manual mostrando o que cada lado mandou. | — |
| DP-33 | ~~Horários do campeonato~~ **Resolvida em 03/12/2026** | Só **tolerância** (minutos depois do horário até virar WO) e **intervalo entre partidas** (do início de uma ao início da próxima, com o jogo incluído). O campo "duração" sai; o check-in vira a opção "Check-in pelo link" (abre 60 min antes). | — |
| DP-34 | ~~Elenco do Pro Clubs~~ **Resolvida em 03/12/2026** | O jogador fica ligado ao time **no cadastro** (um time por vez). Inscrever o time num campeonato **copia o elenco atual** (com capitão e vice); depois as mudanças seguem a janela de transferências. Quem se inscreve pelo link do Pro Clubs entra no elenco permanente do time. | — |
| DP-35 | ~~Campeonato arquivado~~ **Resolvida em 03/12/2026** | Qualquer campeonato pode ser arquivado. Arquivado sai **de tudo**: listas, site, estatísticas, rivalidades, Hall da Fama, perfis e totais. Restaurar traz tudo de volta. | — |
| DP-36 | ~~Inscrição no Ultimate Team~~ **Resolvida em 03/12/2026** | Só entra quem tem **time UT na versão do campeonato** (sem marcação extra). Restrições de elenco: só **overall máximo** e **raridade** (vazio = todas). | — |
| DP-37 | ~~R5: eliminado liberado?~~ **Resolvida em 03/12/2026** | **Sim**: eliminado fica liberado para outra competição da mesma modalidade. Cada competição pode optar por manter ativo até o encerramento. | — |
| DP-38 | ~~Substituto de classificado para a final~~ **Resolvida em 03/12/2026** | **Próximo da mesma competição** (ex.: vice da Paralela A), com registro público. | — |
| DP-39 | ~~Evento misto por modalidade~~ **Resolvida em 03/12/2026** | **Sim, uma competição por modalidade** no mesmo evento (R1). | — |
| DP-40 | Parte B do MVP 3 (admin na web, moderadores) | Mudança de arquitetura (ADR-011). Só começa com aprovação explícita do organizador. | B0 |
| DP-41 | ~~Ranking do zigue-zague~~ **Resolvida em 03/12/2026** | **Ordem do organizador** (lista ordenada no admin). O Griffy Rating entra como opção quando existir (E6). | — |
| DP-42 | ~~Distribuição "por plataforma"~~ **Resolvida em 03/12/2026** | **Espalhar por igual**: cada plataforma é dividida entre as chaves, combinável com sorteio ou zigue-zague. | — |
| DP-43 | ~~Pool compartilhado com chaves de tamanhos diferentes~~ **Resolvida em 03/12/2026** | **Pool da maior chave**: o primeiro sorteio oficial (da chave com mais inscritos) fixa os clubes; as outras sorteiam dentro dele, sem repetir clube na mesma chave. | — |
| DP-44 | ~~Pool escalonado com faixa sem clubes suficientes~~ **Resolvida em 03/12/2026** | **Desce meia estrela** abaixo da faixa, com a mesma regra de corte por sorteio do DP-03. | — |
| DP-45 | ~~Ordem dos classificados de cada chave~~ **Resolvida em 03/12/2026** | **Pódio, fase, campanha**: pódio confirmado, depois a fase alcançada no mata-mata, depois a tabela ou a campanha normalizada. | — |
| DP-46 | ~~Empate em todos os critérios para a final~~ **Resolvida em 03/12/2026** | **Jogo classificatório** (campeonatos normais, UT e Pro Clubs); o organizador registra o vencedor com nota pública. | — |
| DP-47 | ~~Classificado que já joga outra competição da modalidade (R1)~~ **Resolvida em 03/12/2026** | **A vaga passa ao próximo** da mesma chave, com registro público automático. | — |
| DP-48 | ~~Divisões entre edições~~ **Resolvida em 03/12/2026** | **Acesso e rebaixamento**: N sobem e N caem por série na próxima edição. | — |
| DP-49 | ~~Fórmula do Griffy Rating~~ **Resolvida em 03/12/2026** | **Elo clássico**: começa em 1500, K = 32; vitória 1, empate 0,5, derrota 0; decisão por pênaltis conta como empate; o placar não muda o ganho. | — |
| DP-50 | ~~WO e amistoso no rating~~ **Resolvida em 03/12/2026** | **Tudo conta**: WO e amistosos entram no rating (partidas anuladas não). | — |
| DP-51 | ~~Rating no Pro Clubs~~ **Resolvida em 03/12/2026** | **Do time**: no Pro Clubs o competidor é o time. | — |
| DP-53 | ~~Retenção das provas privadas~~ **Resolvida em 03/12/2026** | **180 dias** depois do fim do campeonato (substitui o prazo de 1 ano do DP-09); imagens de envios decididos, 180 dias após a decisão. | — |
| DP-54 | ~~Exclusão a pedido (LGPD)~~ **Resolvida em 03/12/2026** | **Anonimizar**: dados pessoais, foto, IDs, times UT e prints somem; placares e títulos ficam. | — |
| DP-55 | ~~Contato para pedidos de dados~~ **Resolvida em 03/12/2026** | **Instagram e e-mail** da liga, publicados na página Privacidade. | — |
| DP-56 | ~~Lista de nomes proibidos~~ **Resolvida em 03/12/2026** | **Só aviso**: o admin destaca o nome; nada é recusado. | — |
| DP-58 | ~~Jogador de Pro Clubs em mais de um time~~ **Resolvida em 04/12/2026** | O jogador pode estar no elenco fixo de vários times de Pro Clubs, mas joga só um campeonato por modalidade (R1), por um time (R3). Ao inscrever um time, quem já está ativo em outro campeonato de Pro Clubs não é copiado para o elenco (exceto vaga repassada na final, DP-57). Substitui a regra "um time por vez" de 03/12/2026. | — |
| DP-57 | ~~Final do Pro Clubs com jogador ativo em outro campeonato~~ **Resolvida em 03/12/2026** | No fluxo normal vale a R1 (o jogador não entra em outro campeonato de Pro Clubs). Se o time chega à final **por vaga repassada** (desistência e afins) e um jogador dele já joga outro campeonato de Pro Clubs ativo, ele pode jogar os dois: a entrada no elenco da final fica isenta da R1. 1x1 e UT seguem o DP-47. | — |
| DP-52 | ~~Uso do rating~~ **Resolvida em 03/12/2026** | **Zigue-zague e final**: botão "ordenar pelo Griffy Rating" na distribuição em zigue-zague e critério opcional entre paralelas na final. | — |
| DP-29 | ~~Inscrição e premiação~~ **Resolvida em 02/12/2026** | Cada divisão pode ter um **valor de inscrição por jogador**. O total arrecadado (valor × inscritos) é dividido em **50% campeão, 30% vice e 20% administração**; centavos que sobram ficam com a administração. Percentuais fixos no código por enquanto (podem virar configuração depois). Aparece na validação do admin, no regulamento e no site. | — |

### Técnicas e operacionais

| ID | Decisão | Contexto / opções | Bloqueia |
|---|---|---|---|
| DP-T01 | ~~Proteção da branch `main`~~ **Resolvida em 27/11/2026** | GitHub Free não protege branch em repositório privado. Decisão do organizador: repositório **público**. Antes da mudança, o autor dos commits foi reescrito para o e-mail noreply do GitHub. Ruleset `protect-main` ativo: exige PR, proíbe deleção e force push, histórico linear, merge por squash ou rebase. No PROMPT 01: adicionar o check do CI como obrigatório no ruleset. Consequência: código, PRD e docs são públicos; nada privado, segredo ou escudo oficial pode entrar no repositório (já exigido por D10). | — |
| DP-T02 | Node.js ativo diverge do PRD | Máquina usa Node 24.19.0 de uma instalação avulsa em `C:\Program Files\nodejs`, que ocupa o caminho do symlink do nvm-windows. Node 26.13.1 está instalado no nvm, mas não ativo. Correção: desinstalar o Node avulso em Configurações > Aplicativos e rodar `nvm use 26.13.1` em terminal administrador. | 01 |
| DP-T03 | Domínio próprio | `*.pages.dev` é gratuito; domínio próprio tem custo anual e habilita regra de rate limiting do WAF. | 11 |
| DP-T04 | Região do Neon | Proposta: região mais próxima do Brasil disponível no plano Free. | 01/publicação |
| DP-T05 | ~~Beacon público no sorteio~~ **Decidida em 28/11/2026 (técnica)** | **Sem beacon externo**, para não ter dependência de terceiros. Mitigação: cada compromisso publicado fica no histórico, e o cancelamento exige motivo público, então trocar de semente fica visível. Dá para adicionar um beacon depois, como `griffy-draw/2`. | — |
| DP-T06 | Backup | Frequência (proposta: diário) e retenção (proposta: 30 diários + 12 mensais) no R2 privado. | 09 |
| DP-T08 | ~~Particionar os JSONs públicos~~ **Decidida em 03/12/2026 (técnica)** | Hoje o maior arquivo tem cerca de 12 KB. A publicação já é incremental (só o que mudou) e versionada por hash (`?v=`, cache longo na borda). Particionar agora mudaria o site inteiro sem ganho; o monitor avisa em 70% do orçamento de 1 MB por arquivo e o plano é dividir jogos e estatísticas por temporada. | — |
| DP-T07 | ~~`.docx` do documento-mestre no repositório~~ **Decidida em 03/12/2026** | Removido do repositório; fica só na máquina do organizador. O canônico é `docs/PRD.md`. | — |

### Pendências de ambiente

- Docker, .NET SDK 11.0.100, dotnet-ef 11.0.0, pnpm 12.23.0, Git 2.56.1, VS Code 1.148 e gh 2.106 conferem com a tabela do PRD.
- Node: ver DP-T02.
- SDKs .NET extras instalados (10.0.303 e 10.0.401) além de 10.0.404; o script local `ferramentas/limpar-computador.ps1` remove os antigos (opcional).
- Contas Cloudflare e Neon: criar apenas na etapa de publicação, com 2FA.

## Tarefas por etapa

Notação: `[ID] tarefa — depende de`.

### PROMPT 01 — Fundação (concluída)

Itens entregues: F01 a F14 e F16. F15 (deploy no Pages) está preparado e desligado por variável até a conta Cloudflare existir. Detalhes em `docs/setup-local.md`.

Pendências que ficaram da etapa:
- [F15b] Criar contas Cloudflare e Neon com 2FA, o bucket R2 e o projeto Pages, e ligar `CLOUDFLARE_PAGES_ENABLED`.
- [F17] Ainda não há CSP no admin, porque o dev server do Vite injeta script inline de HMR. Avaliar CSP no build do admin quando ele passar a ser servido pela API.
- [F18] Usuário de migrations separado do usuário da aplicação no Neon (F15b).

Itens planejados:

- [F01] Fixar versões: `global.json`, `.nvmrc`, `package.json` (`packageManager`, `engines`), `pnpm-workspace.yaml` — DP-T02
- [F02] `nuget.config` (só nuget.org), `Directory.Build.props` (nullable, warnings as errors, analyzers), `Directory.Packages.props`, lock files — F01
- [F03] Solução .NET: Domain, Application, Infrastructure, Api + projetos de teste — F02
- [F04] Docker Compose com Postgres (tag explícita); EF Core + migration inicial vazia — F03
- [F05] Configuração por ambiente; user-secrets; `.env.example`; `.gitignore` ampliado (bin/obj/node_modules/dist) — F03
- [F06] Segurança da API: bind 127.0.0.1, validação de Host, token local, CORS, ProblemDetails; testes — F03
- [F07] Workspace pnpm: `apps/admin`, `apps/public`, `packages/ui`, `packages/contracts` — F01
- [F08] Design system Griffy no `packages/ui` (tema, tipografia, componentes base, sidebar responsiva, estados vazios) — F07
- [F09] Navegação do admin e do public (rotas vazias com estados vazios) — F08
- [F10] Emblema provisório original (SVG somente no código-fonte do design system, nunca como upload) — F08
- [F11] Esqueleto de publicação: storage S3-compatível (pasta local / R2), manifesto, leitura no public, schema em `contracts` — F04, F07
- [F12] `_headers` com CSP e demais cabeçalhos; teste de cabeçalhos — F09
- [F13] Vitest e Playwright configurados com primeiros testes de segurança — F12
- [F14] CI GitHub Actions: build, lint, testes, `pnpm audit`, `dotnet list package --vulnerable`, gitleaks, Actions por SHA, `permissions` mínimas; Dependabot — F06, F13, DP-T01
- [F15] Deploy do `apps/public` no Cloudflare Pages (workflow preparado; segredos só no GitHub Secrets) — F14
- [F16] Documentação: setup local, ADR do token local — todas

### PROMPT 02 — Versões, clubes e participantes (concluída)

Itens C01 a C07 entregues:
- Versões do jogo e grupos de compatibilidade de plataforma.
- 7 plataformas iniciais (seed), uma por console.
- Clubes e estrelas por versão (ClubEdition).
- Importação de CSV em duas etapas: prévia e importação. Só importa se não houver nenhum erro.
- Upload seguro de escudo e foto, com monograma quando não há escudo.
- Participantes com identidades e consentimento.
- Publicação automática de `participants.json` e página pública Jogadores.

Pendências que ficaram da etapa:
- [C08] O catálogo de clubes ainda não é publicado no site. Vai entrar quando a alocação de clubes for exibida (PROMPT 03/04).
- [C09] Imagens antigas que ninguém usa continuam no storage. Criar uma limpeza administrativa quando o volume justificar.


- [C01] Entidades GameVersion, Platform, PlatformCompatibilityGroup + CRUD — F04, DP-04
- [C02] Club, ClubEdition + CRUD — C01
- [C03] Importação CSV com validação, fonte e data — C02, DP-19
- [C04] Upload seguro de imagem (assinatura, limites, regravação, sem EXIF) + testes — F11
- [C05] Escudo com fallback de monograma — C02, C04
- [C06] Participant, PlatformIdentity + CRUD — F04, DP-10, DP-15
- [C07] Publicação de perfis públicos + teste de vazamento de campos privados — C06, F11

### PROMPT 03 — Campeonatos e motor (concluída)

Itens M01 a M10 entregues:
- Motor puro, sem I/O, em `Griffy.Domain/Competition/Engine`:
  - classificação com desempates configuráveis, incluindo mini-tabela para confronto direto (DP-06);
  - turno e returno com BYE para número ímpar;
  - planejamento de grupos por política de plataforma, com bloqueio e exceção (DP-02);
  - mata-mata com cabeças de chave, BYE (DP-18), final em jogo único (DP-05) e 3º lugar (DP-17);
  - ranking de campanha por aproveitamento (DP-16);
  - pool de clubes por estrelas (DP-03).
- Campeonato (Season) com divisões, regras, inscrições por plataforma, exceções de plataforma com motivo público, ciclo de vida (rascunho, inscrições, congelado) e congelamento com hash SHA-256.
- Modelos, clonagem e prévia de viabilidade.
- Publicação de `seasons.json` e página pública "Campeonato atual". Tela de Campeonatos no admin.

Pendências que ficaram da etapa:
- [M11] Mudança auditada depois do congelamento (PROMPT 09). Hoje fica bloqueada.
- [M12] Acesso e rebaixamento entre divisões (DP-14, futuro).
- [M13] Regra do modo automático de clubes (DP-03b).


- [M01] Season, Division, Registration, ciclo de vida — C06, C01
- [M02] RuleSet/RuleSetVersion e congelamento — M01, DP-06, DP-07
- [M03] Strategies de desempate com testes isolados — M02, DP-06
- [M04] Gerador round-robin (turno/returno, N ímpar com BYE) — M01
- [M05] Formato grupos + PlatformPolicy com bloqueio de inviáveis — M04, DP-02, DP-04
- [M06] Mata-mata: chaveamento, ida/volta, agregado, BYE — M04, DP-05, DP-16, DP-17, DP-18
- [M07] Grupos + mata-mata: alimentação da chave — M05, M06, DP-01
- [M08] Pool de clubes por estrelas e modos de alocação — C02, DP-03
- [M09] Modelos e clonagem — M01, M02
- [M10] Regulamento versionado associado ao congelamento (texto simples nesta etapa) — M02

### PROMPT 04 — Sorteio verificável (concluída)

Itens S01 a S06 entregues:
- Algoritmo `griffy-draw/1` em C# e TS, verificado por vetores compartilhados em `packages/contracts/test-vectors/draw`.
- Sorteio oficial e de teste: preparar (publica entradas e compromisso), apresentar, confirmar (revela a semente, publica e aplica grupos e clubes) e cancelar (motivo público).
- `transparency.json` e página pública com verificador no navegador.
- Modo apresentação em tela cheia.

Também entregue nesta etapa:
- Modelo de resposta: log detalhado com referência, ProblemDetails amigável com código e referência, catálogo compartilhado de mensagens e toasts.
- Leitor de placar por foto (beta) em Calendário.

Pendências que ficaram da etapa:
- [S07] Potes e cabeças de chave (DP-20).
- [S08] Precisão do OCR com fotos reais (DP-21).


- [S01] Especificação e vetores de teste do algoritmo `griffy-draw/1` (ADR-003) — M05, M08
- [S02] Implementação C# + testes de determinismo, restrições e distribuição — S01
- [S03] Implementação TS em `contracts` + mesmos vetores no Vitest — S01
- [S04] Fluxo commit → apresentação → confirmação → revelação; modo teste — S02
- [S05] Página pública de transparência + verificador — S03, S04
- [S06] Modo apresentação em tela cheia (Framer Motion) — S04

### Ajustes de usabilidade (28/11/2026, retorno do teste do organizador)

- Formulários em modal, com tudo num passo e um único Salvar que fecha o modal (clubes com escudo, participantes com foto).
- Clube simplificado: sem cores (monograma automático), sem atributos ATA/MEI/DEF/GER e sem fonte na tela. Estrelas com 5 por padrão. O CSV agora só exige nome e estrelas.
- Campeonato: rascunho único entre as abas e um botão "Salvar campeonato". A validação avisa quando há alteração não salva.
- Códigos DP-xx saíram das telas. Rótulos curtos com explicação em tooltip (componente Hint).
- Sorteio: pote com bolinhas que chacoalha, foto do jogador junto com o escudo do clube, fanfarra original e trilha opcional escolhida pelo organizador. O hino da UEFA não é incluído porque tem direitos autorais.
- Token local detectado automaticamente em desenvolvimento (ADR-005, adendo). Scripts `pnpm setup`, `db:up`, `db:down` e `api`.

### PROMPT 05 — Jogos, resultados e classificação

- [R01] Geração de partidas e rodadas a partir do sorteio — S04, M07
- [R02] Card de confronto, calendário e filtros — R01
- [R03] MatchResultEvent append-only e estados derivados — R01, DP-08
- [R04] Projeções de classificação/estatísticas na mesma transação + reconstrução total — R03
- [R05] Correção, WO e anulação auditados — R03, DP-07
- [R06] Evidências (upload/link) — C04, DP-09
- [R07] Outbox de publicação e read models da temporada — R04, F11
- [R08] Testes de integração (Testcontainers) do ciclo de resultado — R04, R05

Entregue em 28/11/2026: R01, R02 (cards por rodada; filtros ficam para depois), R03, R05, R06, R08. R04 e R07 simplificados: a classificação é derivada na hora (sem projeção gravada) e a publicação roda logo após cada mudança, sem outbox. Leitor de placar dentro do lançamento. Pendente: mata-mata a partir dos grupos (DP-22).

### PROMPT 06 a 11

- [D01] Dashboard e página do campeonato (06) — R07
- [D02] Estatísticas de temporada/carreira/versão e recordes (06) — R04, DP-12
- Entregue em 28/11/2026 (PROMPT 06): D01 (painel no admin e no site, avisos do organizador, perfil do jogador) e D02. Filtros por plataforma e período ficam para depois. Banner do campeão espera o encerramento (PROMPT 07).
- [H01] Rivalidades com rótulos transparentes (07) — R04
- [H02] Encerramento de temporada, TitleRecord e Hall da Fama (07) — R04, DP-13
- [H03] Importação de históricos (07) — H02
- Entregue em 30/11/2026 (PROMPT 07): H01, H02, H03, mais o mata-mata a partir dos grupos (DP-22) com avanço automático (agregado, prorrogação e pênaltis), encerramento com proposta do sistema e confirmação do organizador, reabertura auditada, peso de título por estrelas e categoria de competição (DP-13), critérios configuráveis (mínimo de confrontos e de partidas). Pendente: mata-mata direto (DP-23).
- [A01] Gerador de artes e Open Graph (08) — D01, D02
- [G01] Editor de regulamento com parâmetros do motor, PDF (09) — M10
- [G02] Audit log e histórico público de correções (09) — R05
- [G03] Backup agendado, exportação e restauração testada (09) — DP-T06
- [I01] Automações determinísticas e IA opcional (10) — D02
- [O01] Endurecimento, cache, monitoramento, revalidação de limites (11) — tudo acima, DP-T03
- Entregue em 30/11/2026 (PROMPT 10): I01. Artes novas (visão geral, próximos jogos e resultados da rodada, defesa menos vazada, alerta de prazo nos próximos 3 dias). Cada arte tem texto pronto gerado dos mesmos dados confirmados, editável antes de enviar, com o link do site e a hashtag da liga. Envio pelo botão Compartilhar do aparelho (WhatsApp, Instagram), link do WhatsApp, copiar texto e baixar PNG. Sem postagem automática: a API do Instagram exige conta comercial, app aprovado pela Meta e hospedagem da imagem; o WhatsApp não tem API gratuita para grupos. IA não adotada: não há opção gratuita, estável e sem enviar dados a terceiros; o texto determinístico é a base e o organizador revisa tudo.
- Entregue em 30/11/2026 (PROMPT 11): O01. Workflow Security (CodeQL, dependency review, OWASP ZAP baseline com os headers de produção), CI semanal, monitor de disponibilidade de hora em hora, SECURITY.md e security.txt, cache de 60 s na borda para os JSON, aviso de consulta do EF eliminado (split query), guia docs/deploy.md com papéis do Neon, buckets e chaves do R2, Pages, segredos do GitHub, proteção na Cloudflare, rollback e limites gratuitos, e script de migração de produção. DP-T03 continua aberta: WAF, rate limiting e cache rules exigem domínio próprio.
