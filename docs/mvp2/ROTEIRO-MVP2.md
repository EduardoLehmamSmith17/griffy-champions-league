# Griffy Champions League — Roteiro do MVP 2

**Modalidades (Clubes reais, Ultimate Team, Clubs/Pro Clubs), times com elenco, inscrição por links e agenda com horário marcado.**

Versão 1.0 — 02/12/2026. Este arquivo é a fonte de verdade do MVP 2 e complementa o `docs/PRD.md`.
Uso no Claude Code: `Leia docs/mvp2/ROTEIRO-MVP2.md e execute o prompt M<n>.`

---

## 1. Estratégia de branch, ambientes e release

### Branches

- Todo o MVP 2 é desenvolvido na branch **`mvp2`**, criada a partir da `main`. Nada do MVP 2 vai para a `main` antes do prompt M10.
- Logo no M0, abrir um **Pull Request em rascunho `mvp2` → `main`**. O CI do repositório roda em `pull_request`, então cada push na `mvp2` executa build, testes, auditorias e gitleaks automaticamente.
- **Correções em produção** seguem sem depender do MVP 2: `hotfix/<nome>` sai da `main`, volta para a `main` por PR e é publicada. Depois disso, a `main` é mesclada na `mvp2` (passo 1 de todo prompt).
- **Migrations:** as do MVP 2 são sempre aditivas (colunas novas com valor padrão, tabelas novas). Se um hotfix precisar de migration, mesclar a `main` na `mvp2` antes de criar a próxima migration do MVP 2 e regenerar o snapshot do EF se houver conflito.

### Ambientes isolados (o MVP 2 nunca toca a produção antes do release)

| Recurso | Produção (`main`) | MVP 2 (`mvp2`) |
|---|---|---|
| Banco | Neon, branch principal | **Branch do Neon `mvp2`**, criada a partir da produção (cópia dos dados reais para testar migrations) |
| Publicação de JSON e imagens | Bucket/prefixo R2 de produção | **Bucket ou prefixo R2 `staging`** |
| Site público | Cloudflare Pages, branch `main` | **Deploy de prévia do Pages para a branch `mvp2`**, lendo os dados de `staging` |
| Configuração local | `.env` atual | **Perfil separado** (ex.: `.env.mvp2`), selecionado explicitamente; a API recusa publicar no destino de produção enquanto estiver na branch `mvp2` |

### Definição de pronto — vale para TODOS os prompts

Um prompt só termina quando:

1. `dotnet build` sem nenhum warning (o projeto já usa `TreatWarningsAsErrors`).
2. `dotnet format --verify-no-changes` limpo.
3. `dotnet test` verde (inclui Testcontainers + Postgres).
4. `pnpm lint` (0 warnings), `pnpm format:check`, `pnpm typecheck`, `pnpm test`, `pnpm build` e `pnpm test:e2e` verdes.
5. Migrations aplicam do zero **e** sobre a branch `mvp2` do Neon (cópia da produção), sem perda de dados existentes.
6. Funcionalidades atuais continuam funcionando: os testes existentes passam sem serem enfraquecidos ou removidos.
7. Testes novos cobrindo as funcionalidades principais e os controles de segurança da etapa (D10/D11 do PRD).
8. Documentação atualizada (`docs/roadmap.md`, ADRs, `docs/architecture.md`, `docs/domain-model.md` quando aplicável).
9. Commits pequenos e descritivos ao longo da etapa e **commit final + push na `mvp2`**, com o CI do PR verde.
10. Resumo final: o que foi feito, como testar manualmente e decisões pendentes.

### Release (prompt M10)

Ensaio completo sobre uma cópia nova da produção → backup → merge do PR → migrations em produção → publicação → smoke test → tag `v2.0.0`. Plano de rollback documentado antes do merge.

---

## 2. Decisões do MVP 2 (adicionar ao PRD como D12–D19)

| # | Tema | Decisão |
|---|---|---|
| D12 | Modalidades | Todo campeonato tem uma modalidade: **Clubes reais** (atual), **Ultimate Team** ou **Clubs (Pro Clubs)**. Rush 5x5 fica reservado para o futuro e reaproveita a estrutura de times. O motor (formatos, sorteio verificável, tabelas, desempates) é o mesmo para todas; muda o competidor e sua identidade. Campeonatos existentes viram "Clubes reais" automaticamente. |
| D13 | Ultimate Team | O participante tem, por versão do jogo, um time UT opcional (nome e escudo; sem escudo → monograma). Num campeonato UT o organizador escolhe os participantes e o sorteio define grupos e confrontos, sem etapa de clubes. Restrições de elenco opcionais por campeonato (overall máximo do elenco, limite de jogadores acima de certo overall, raridade, liga, nacionalidade, regra livre em texto), verificadas por evidência (print do elenco). |
| D14 | Clubs (Pro Clubs) | Competidor é um **time**: nome, sigla, escudo, cores, plataforma, capitão e vice. Jogador é o mesmo perfil de participante, vinculado ao time por inscrição em cada campeonato. Parâmetros: mínimo em campo, mínimo e máximo de elenco, goleiro obrigatório, janela de transferências. Um jogador só pode estar em um time por campeonato. Jogador inscrito após um jogo só fica apto para os seguintes. |
| D15 | Inscrição por links | O organizador gera um **link do capitão** por time; o capitão completa o time e cadastra jogadores ou gera um **link de jogadores**. Links são convites assinados, com validade, escopo (time + campeonato) e revogáveis. Envio protegido por Cloudflare Turnstile e limite de requisições. **Tudo entra numa fila de aprovação**; nada aparece no site ou vale no campeonato antes da aprovação do organizador. Coleta mínima (gamertag/EA ID, nome de exibição, posição, plataforma) e aceite de termos (LGPD). |
| D16 | Tipo de evento e agenda | **Longo** (jogos em dias diferentes) ou **Tiro curto** (começa e termina no mesmo dia, intervalo máximo de 10 min entre partidas). Toda partida tem horário marcado; tolerância padrão de 5 min, depois a partida vira **WO pendente** e o organizador confirma com um clique. Prazo de inscrição de jogador: até 2h antes de cada jogo do time (longo) ou até o início do evento (tiro curto) — ambos configuráveis. Gerador de grade para tiro curto com jogos simultâneos e verificação de viabilidade. |
| D17 | Estatísticas individuais (Clubs) | **Opcionais por campeonato, desligadas por padrão.** Quando ligadas, o capitão informa escalação, gols, assistências e craque da partida com print da súmula; o organizador aprova. O campeonato funciona 100% sem elas. |
| D18 | Comunicação | Check-in opcional antes das partidas. Calendário `.ics` por time/participante publicado junto do site. Botões "avisar no WhatsApp" com mensagem pronta. Sem serviços pagos de notificação. |
| D19 | Isolamento do MVP 2 | Desenvolvimento na branch `mvp2` com ambientes de staging próprios; release única para produção ao final, conforme a seção 1. |

**Regra de segurança adicional (amplia D10):** a escrita pública de D15 é a única porta de entrada externa do sistema. Ela não acessa o banco de produção diretamente com permissões amplas, não publica nada sozinha e é coberta por testes de segurança dedicados (token adulterado, expirado, revogado, fora de escopo; envio sem Turnstile; excesso de requisições; payloads de XSS; uploads maliciosos).

---

## 3. Prompts

Todo prompt começa com:

> Leia `CLAUDE.md`, `docs/PRD.md` e `docs/mvp2/ROTEIRO-MVP2.md`. Trabalhe somente na branch `mvp2`. Passo 1: `git fetch` e, se a `main` tiver commits novos, mescle a `main` na `mvp2`, resolva conflitos e rode a suíte completa antes de continuar. Apresente um plano curto, riscos e decisões pendentes antes de codificar. Termine cumprindo a "Definição de pronto" da seção 1.

### M0 — Preparação da branch e dos ambientes (sem funcionalidades)

- Criar a branch `mvp2` a partir da `main` atualizada; commitar este roteiro em `docs/mvp2/ROTEIRO-MVP2.md`.
- Adicionar as decisões D12–D19 ao `docs/PRD.md` (seção 0 e seções afetadas) e um capítulo "MVP 2" no `docs/roadmap.md` com M0–M10.
- ADRs novos: **ADR-006 Modalidades e competidor genérico** e **ADR-007 Escrita pública com fila de aprovação** (proposta; a escolha técnica final da fila é feita no M6).
- Ambientes de staging: perfil de configuração `mvp2` (branch do Neon, destino R2 `staging`), trava que impede publicar em produção a partir da branch `mvp2`, workflow de deploy de prévia do Pages para a branch `mvp2`. Documentar em `docs/deploy.md` o que o organizador precisa criar manualmente (branch no Neon, bucket/prefixo no R2, variáveis no GitHub).
- Abrir o PR em rascunho `mvp2` → `main` e confirmar o CI verde.
- Linha de base: rodar a suíte completa e registrar no roadmap o estado (testes, tempo de build).

### M1 — Modalidade e competidor genérico

- Campo `Modality` no campeonato (Clubes reais, Ultimate Team, Clubs) e abstração de **competidor** (participante individual ou time) usada por inscrições, sorteio, partidas, classificação, estatísticas, Hall da Fama e publicação.
- Migration aditiva: todo campeonato existente vira "Clubes reais" sem alteração de resultados. Teste de integração que compara classificação, estatísticas e Hall da Fama antes e depois da migration sobre dados reais (cópia da produção).
- Contratos JSON públicos versionados de forma compatível: o site público atual continua lendo os dados de produção sem mudanças.
- Admin e site público mostram a modalidade; filtros e rankings separáveis por modalidade.
- Nenhuma funcionalidade de UT ou Clubs ainda — apenas a fundação.

### M2 — Ultimate Team

- Time UT do participante por versão do jogo (nome, escudo pelo fluxo de upload seguro existente, monograma como fallback).
- Criação de campeonato UT: seleção de participantes, sorteio verificável de grupos/confrontos sem etapa de clubes (mesmo commit-reveal e verificador público).
- Restrições de elenco opcionais (D13) configuráveis e exibidas no regulamento; evidência de elenco (privada) anexável por partida.
- Páginas públicas: card do participante com o time UT, tabelas e confrontos.
- Testes: sorteio UT determinístico e verificável, campeonato UT completo do sorteio à classificação, regressão de "Clubes reais".

### M3 — Tipo de evento, horário marcado e WO

- Tipo de evento (Longo / Tiro curto) com os parâmetros de D16, para qualquer modalidade.
- Horário marcado por partida, tolerância configurável, estado **WO pendente** automático após a tolerância e confirmação do organizador com um clique (auditada).
- **Gerador de grade de tiro curto:** início, duração estimada da partida (incluindo entrada na sala), intervalo máximo, jogos simultâneos; aponta se o evento cabe no período e o horário previsto de término.
- Calendário `.ics` por campeonato, time e participante publicado junto do site; botões de WhatsApp com mensagem pronta (link `wa.me` sem API paga).
- Testes: cálculo da grade (casos viáveis e inviáveis), transição para WO pendente nos limites exatos de tempo e fuso America/Sao_Paulo, validade dos arquivos `.ics`.

### M4 — Clubs: times e elencos (cadastro pelo organizador)

- Entidades de time (D14), capitão e vice, elenco por campeonato, histórico de times do jogador.
- Parâmetros de elenco e elegibilidade: mínimo em campo, limites de elenco, goleiro obrigatório, janela de transferências, um time por campeonato, prazo de inscrição por jogo ou até o início (D16).
- Motor, sorteio, calendário e classificação funcionando com times como competidores; política de plataforma configurável (Clubs tem cross-play na mesma geração).
- Páginas públicas do time: escudo, elenco, capitão, jogos e campanha.
- Testes: regras de elegibilidade nos limites de prazo, jogador em dois times recusado, campeonato de Clubs completo.

### M5 — Clubs: súmula e estatísticas individuais (opcionais)

- Opção por campeonato, desligada por padrão (D17).
- Súmula da partida: escalação (jogadores aptos), gols, assistências, craque da partida, print da súmula como evidência; lançamento pelo organizador nesta etapa.
- Artilharia, assistências, goleiro menos vazado, craques e seleção do campeonato; estatísticas de carreira do jogador somando campeonatos.
- Testes: campeonato com estatísticas desligadas funciona e não exibe nada disso; consistência (gols da súmula = placar); correção e anulação refletindo nos rankings individuais.

### M6 — Infraestrutura de escrita pública segura

- Propor e registrar no ADR-007 a solução técnica, respeitando: Cloudflare Worker no plano gratuito, Turnstile, limite de requisições, **fila de envios isolada** (sem acesso amplo ao banco de produção — ex.: armazenamento dedicado do Cloudflare ou tabela própria com usuário que só pode inserir), validação de schema e sanitização na entrada, uploads com as mesmas regras de D10.
- Convites assinados (HMAC) com escopo, validade, revogação e uso registrado; segredo de assinatura fora do repositório.
- O admin local busca a fila, valida de novo no servidor e só então aplica no banco após aprovação.
- **Antes de implementar, me apresente a proposta e aguarde minha aprovação.**
- Testes de segurança obrigatórios: token adulterado, expirado, revogado, fora de escopo; envio sem Turnstile; excesso de requisições; payloads de XSS e SQL; uploads disfarçados e SVG; garantia de que nada da fila é publicado sem aprovação.

### M7 — Fluxos de inscrição por link

- Admin: gerar/revogar link do capitão por time; ver status dos links.
- Página pública do capitão: completar dados do time, cadastrar jogadores, gerar link de jogadores.
- Página pública do jogador: inscrição com dados mínimos e aceite de termos; respeita prazo de inscrição e janela de transferências.
- **Fila de aprovação no admin:** aprovar/recusar em lote, recusa com motivo, detecção de duplicidade (mesmo gamertag/EA ID em outro time do campeonato).
- Capitão vê o status do elenco (pendente, apto, recusado) pelo próprio link.
- Testes E2E: fluxo completo capitão → jogadores → aprovação → time apto no site; prazo vencido bloqueia; link revogado bloqueia.

### M8 — Check-in e resultado enviado pelo capitão (opcionais)

- Check-in por partida dentro de uma janela configurável, usando a mesma infraestrutura do M6.
- Capitão (Clubs) ou participante (1x1) envia placar e evidência; se estatísticas estiverem ligadas, envia também a súmula. Tudo entra na fila; o resultado só vale após aprovação.
- Sem check-in após a tolerância: sugestão de WO pendente (M3).
- Testes: janela de check-in, envio duplicado, divergência entre os dois lados, aprovação refletindo na classificação.

### M9 — Polimento e integração

- Regulamento gerado automaticamente com os parâmetros de cada modalidade e tipo de evento.
- Artes (pré-jogo, resultado, classificação, campeão) para UT e Clubs, incluindo escudos de times e artilheiros quando houver estatísticas.
- Hall da Fama e rankings por modalidade; perfis mostrando 1x1 e Clubs separadamente e somados.
- Revisão de usabilidade do admin para as novas telas; revisão de acessibilidade e responsividade.
- E2E de ponta a ponta para as três modalidades e para os dois tipos de evento.

### M10 — Ensaio de release e publicação em produção

- Mesclar a `main` mais recente; suíte completa verde.
- Recriar a branch do Neon a partir da produção atual e ensaiar as migrations; validar que todos os campeonatos existentes continuam idênticos.
- Revisão de segurança final (checklist D10 + escrita pública), atualização de `SECURITY.md`, `README.md`, `docs/deploy.md` e changelog.
- Documentar plano de rollback (restaurar backup, reverter deploy do Pages, desligar o Worker).
- **Pare e me peça confirmação** antes de: backup de produção, marcar o PR como pronto, merge na `main`, migrations em produção e publicação.
- Após minha confirmação: executar o release, smoke test no site público, tag `v2.0.0`.

---

## 4. Ordem e dependências

```
M0 → M1 → M2 (UT)
          └→ M3 (agenda e WO) → M4 (Clubs) → M5 (estatísticas, opcional)
                                          └→ M6 (escrita pública) → M7 (links) → M8 (check-in/resultados)
M2, M5, M8 → M9 → M10
```

Se em algum momento você decidir não abrir a escrita pública, M6–M8 são pulados e o restante funciona com cadastro feito pelo organizador.
