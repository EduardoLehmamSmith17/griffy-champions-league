# Arquitetura — Griffy Champions League

> Documento técnico derivado do `docs/PRD.md` (v1.1). Em caso de conflito, o PRD e as decisões D1–D11 prevalecem.
> Decisões de arquitetura ficam registradas em `docs/adr/`. Modelo de domínio em `docs/domain-model.md`. Tarefas e decisões pendentes em `docs/roadmap.md`.
> Última revisão: 27/11/2026 (PROMPT 00).

## 1. Resumo executivo

A Griffy Champions League é um hub de campeonatos de EA SPORTS FC entre amigos, válido para qualquer versão do jogo (FC 26, 27, 28…). Um único organizador administra tudo a partir da própria máquina. Os participantes acompanham pela web, sem login.

O produto tem três pilares:

1. **Motor de competição configurável.** Formatos (pontos corridos, grupos, mata-mata, grupos + mata-mata), pontuação, desempates, WO, restrição de plataforma por fase e alocação de clubes por estrelas são parâmetros, não código específico por campeonato.
2. **Credibilidade.** Sorteios verificáveis por commit-reveal, resultados como eventos imutáveis com trilha de auditoria pública e regras congeladas antes do início.
3. **Experiência.** Sorteio estilo Champions em tela cheia, estatísticas, rivalidades, Hall da Fama e artes compartilháveis, com identidade visual própria.

**MVP:** admin local completo (participantes, versões e clubes, campeonatos e divisões, sorteio, calendário, resultados, estatísticas, rivalidades, Hall da Fama, regulamento, artes iniciais, backup) e site público estático somente leitura, atualizado automaticamente após cada ação que muda dado público.

**Fora do MVP:** contas de participantes, portal do participante, múltiplas ligas, notificações, streaming integrado, rating arbitrário e qualquer IA com poder de decisão.

## 2. Matriz de requisitos

Legenda de prioridade: **M** = MVP obrigatório; **F** = preparar arquitetura, implementar depois. Coluna "Etapa" aponta o prompt da seção 17 do PRD.

### 2.1 Requisitos funcionais

| ID | Requisito | Fonte PRD | Prioridade | Etapa |
|---|---|---|---|---|
| RF-01 | CRUD de versões do jogo (ano, status ativa/legada) | §5, D4 | M | 02 |
| RF-02 | Grupos de compatibilidade de plataforma por versão, editáveis | §5 | M | 02 |
| RF-03 | Catálogo de clubes (entidade estável) e ClubEdition com estrelas por versão | §5 | M | 02 |
| RF-04 | Importação CSV de clubes com validação, fonte e data da coleta | §5 | M | 02 |
| RF-05 | Upload de escudo com fallback de monograma | §5 | M | 02 |
| RF-06 | Tipos de clube: clube, seleção, especial (clássicos/lendas) | §5 | M | 02 |
| RF-07 | CRUD de participantes, status ativo/inativo/suspenso | §4 | M | 02 |
| RF-08 | Múltiplas identidades de plataforma por participante | §4 | M | 02 |
| RF-09 | Marcação de campos públicos x privados; IDs de plataforma só com autorização | §4, §16 | M | 02 |
| RF-10 | Campeonato/temporada ligado a uma versão do jogo, com ciclo de vida | §6 | M | 03 |
| RF-11 | Divisões com participantes, formato e faixa de clubes próprios | §6, D8 | M | 03 |
| RF-12 | Inscrição com plataforma da edição | §4, D1 | M | 03 |
| RF-13 | RuleSet: pontuação, lista ordenada de desempates, WO | §6, D5 | M | 03 |
| RF-14 | Formatos: pontos corridos, grupos, mata-mata, grupos + mata-mata; jogo único e ida/volta | §6 | M | 03 |
| RF-15 | PlatformPolicy por fase (mesma / compatíveis / livre), bloqueando configuração inviável | §6, D1 | M | 03 |
| RF-16 | Alocação de clubes: sorteio do pool, automático por estrelas, manual (marcado "definido pela organização") | §6, D8 | M | 03 |
| RF-17 | Congelamento de regras e regulamento ao sair de "inscrições" | §6, D7 | M | 03 |
| RF-18 | Modelos de campeonato e clonagem sem copiar resultados | §6 | M | 03 |
| RF-19 | Sorteio commit-reveal com entradas publicadas antes | §7, D7 | M | 04 |
| RF-20 | Verificador público no navegador | §7 | M | 04 |
| RF-21 | Modo apresentação em tela cheia com controles que não alteram o resultado | §7, D6 | M | 04 |
| RF-22 | Modo teste do sorteio, nunca publicado | §7 | M | 04 |
| RF-23 | Geração de partidas e rodadas conforme formato e PlatformPolicy | §8 | M | 05 |
| RF-24 | Card de confronto, calendário e filtros | §8, §9 | M | 05 |
| RF-25 | Lançamento de placar, evidências e eventos opcionais (gols, assistências, cartões) | §8 | M | 05 |
| RF-26 | Estados de partida (agendada … anulada) | §8 | M | 05 |
| RF-27 | Resultados como eventos imutáveis; correção, WO e anulação auditados com motivo público | §8, D7 | M | 05 |
| RF-28 | Publicação automática dos read models após cada mudança pública | §15, D2 | M | 01 (esqueleto), 05 |
| RF-29 | Dashboard e página do campeonato com abas e filtros | §9 | M | 06 |
| RF-30 | Estatísticas de temporada, carreira e por versão; recordes | §10 | M | 06 |
| RF-31 | Rivalidades automáticas com rótulos transparentes e mínimo configurável (padrão 5) | §10 | M | 07 |
| RF-32 | Hall da Fama e rankings históricos rastreáveis, com categorias e divisões | §11 | M | 07 |
| RF-33 | Registro de temporada encerrada e importação de campeonatos históricos ("importado") | §11 | M | 07 |
| RF-34 | Gerador de artes determinístico (7 templates, 1080×1080 e 1080×1920) e imagens Open Graph | §12 | M | 08 |
| RF-35 | Regulamento versionado, congelado por edição, com parâmetros do motor embutidos; exportação PDF | §14, D5 | M | 09 |
| RF-36 | Audit log e página pública de histórico de correções | §8, §16 | M | 09 |
| RF-37 | Backup automático, exportação manual e restauração validada | §15 | M | 09 |
| RF-38 | Automações determinísticas (alertas, resumos, sugestão de calendário) | §13 | M | 10 |
| RF-39 | Assistente de IA opcional, gratuito, com revisão humana | §13, D3 | F | 10 |
| RF-40 | Avisos do organizador | §9 | M | 06 |
| RF-41 | Griffy Rating (Elo público) | §4 | F | — |
| RF-42 | Fase de liga em modelo suíço | §6 | F | — |
| RF-43 | Acesso/rebaixamento entre divisões | §6 | F | — |
| RF-44 | Contas e portal de participantes | §3, D9 | F | 12 |

### 2.2 Requisitos não funcionais

| ID | Requisito | Fonte | Verificação |
|---|---|---|---|
| RNF-01 | Consistência: confirmação de resultado é transacional; derivados reproduzíveis a partir dos eventos | §16 | Teste de integração: reconstruir derivados do zero = estado atual |
| RNF-02 | Transparência: sorteio verificável e correções públicas | D7 | Teste do verificador; JSON de transparência |
| RNF-03 | Auditoria de ações críticas | §16 | Teste por ação crítica |
| RNF-04 | Segurança (D10, detalhes na seção 7 deste documento) | D10 | Testes de segurança obrigatórios |
| RNF-05 | Privacidade: só campos públicos nos JSONs | §4, §16 | Teste automático de vazamento |
| RNF-06 | Performance: site estático, imagens otimizadas, sem 3D pesado inicial | §16 | Lighthouse manual por etapa |
| RNF-07 | Acessibilidade: contraste, teclado, labels | §16 | Revisão + axe no Playwright (leve) |
| RNF-08 | Responsividade mobile-first no público | §1, §16 | Playwright em viewport mobile |
| RNF-09 | Confiabilidade: backup e restauração testados | §16 | Teste de restauração (PROMPT 09) |
| RNF-10 | Custo zero obrigatório; limites documentados | D3 | Seção 6 deste documento |
| RNF-11 | Manutenibilidade: ADRs, nomes claros, sem duplicação | §16 | Revisão |
| RNF-12 | Versões estáveis mais recentes fixadas no repositório | §15 | `global.json`, `.nvmrc`, `packageManager`, tags Docker |
| RNF-13 | Multi-versão do jogo sem código específico por versão | D4 | Testes com duas versões |
| RNF-14 | Fuso padrão America/Sao_Paulo; datas armazenadas em UTC | §6 | Teste de conversão |
| RNF-15 | Idioma: UI e documentação em pt-BR; código em inglês | CLAUDE.md | Revisão |

## 3. Visão geral da arquitetura (ADR-001)

Modelo **admin local, leitura pública estática**.

```
 Máquina do organizador (127.0.0.1)                     Nuvem (planos gratuitos)
┌───────────────────────────────────────┐
│ apps/admin (React/Vite, localhost)    │
│        │ HTTP + token local            │
│        ▼                               │   TLS    ┌──────────────────────┐
│ Api (ASP.NET Core .NET 11)            │─────────▶│ Neon PostgreSQL       │
│  ├─ Application (casos de uso)        │          │ (banco oficial)       │
│  ├─ Domain + Motor puro (sem I/O)     │          └──────────────────────┘
│  └─ Infrastructure (EF Core, S3, img) │   S3 API  ┌──────────────────────┐
│        │ Publisher                     │─────────▶│ R2 bucket público     │
└───────────────────────────────────────┘          │ (JSON + imagens, RO)  │
                                                    └──────────┬───────────┘
 GitHub Actions                                                │ fetch
  ├─ CI (build, testes, audit, gitleaks)                       ▼
  ├─ Deploy apps/public ─────────────────────────▶ ┌──────────────────────┐
  └─ Backup agendado (pg_dump) ──▶ R2 privado      │ Cloudflare Pages      │
                                                    │ apps/public (estático)│◀── Participantes
                                                    └──────────────────────┘
```

### 3.1 Componentes

| Componente | Responsabilidade | Tecnologia |
|---|---|---|
| `Griffy.Domain` | Entidades, value objects, invariantes, eventos de resultado | C# puro |
| `Griffy.Domain` → módulo `Competition.Engine` | Motor puro: geração de grupos, calendário, chaveamento, classificação, desempates, pool de clubes | C# puro, sem I/O, determinístico |
| `Griffy.Domain` → módulo `Draw` | Algoritmo de sorteio determinístico versionado | C# puro; espelhado em TypeScript para o verificador |
| `Griffy.Application` | Casos de uso, transações, autorização, orquestração de publicação | C# |
| `Griffy.Infrastructure` | EF Core/Npgsql, storage S3-compatível, processamento de imagem, relógio, RNG criptográfico | C# |
| `Griffy.Api` | REST em 127.0.0.1, validação de Host, token local, CORS só admin | ASP.NET Core |
| `apps/admin` | UI administrativa local | React + TS + Vite + Tailwind + shadcn/ui + TanStack |
| `apps/public` | Site público estático, lê JSONs do R2 | Mesma stack, sem segredos |
| `packages/ui` | Design system Griffy compartilhado | React + Tailwind |
| `packages/contracts` | Schemas dos read models públicos e tipos compartilhados; verificador de sorteio em TS | TypeScript + validação de schema |
| `apps/inbox-worker` (MVP 2, ADR-007) | Escrita pública: recebe envios com convite assinado, Turnstile e limites; fila no D1 e imagens em bucket R2 privado; o admin local busca (pull) e aprova. Nunca acessa o banco oficial | Cloudflare Workers + D1 + R2 (plano gratuito) |

A solução .NET é um **monólito modular** em Clean Architecture pragmática. Os módulos internos (Catalog, Participants, Competitions, Draws, Matches, Statistics, HallOfFame, Regulations, Publishing, Audit) compartilham o processo e o banco, mas não acessam tabelas uns dos outros diretamente fora de seus repositórios.

### 3.2 Contratos públicos

Os read models públicos são definidos uma vez em `packages/contracts` (fonte da verdade dos schemas). O backend gera os JSONs e valida contra o schema antes do envio. O site público valida na leitura. O teste de privacidade verifica que nenhuma chave privada aparece em nenhum JSON (lista negativa de campos + lista positiva do schema).

Mecanismo adotado (PROMPT 01): o schema fica em `packages/contracts` (zod, objetos estritos que recusam campos extras) e há fixtures compartilhadas em `packages/contracts/fixtures/`. O Vitest valida cada fixture com o schema. No .NET, um teste compara a forma do JSON gerado (caminhos e tipos) com a mesma fixture. Divergência quebra o CI.

## 4. Fluxos principais

### 4.1 Criar campeonato

1. Organizador cria campeonato a partir de modelo, clone da edição anterior ou do zero. Status `Draft`.
2. Escolhe versão do jogo, nome, edição, datas, fuso.
3. Configura divisões (primeira edição: divisão única, D8).
4. Configura RuleSet (pontuação, desempates, WO) e regulamento associado.
5. Sistema valida a configuração com o motor (sem persistir efeitos) e mostra erros claros.

### 4.2 Configurar formato e divisões

1. Por divisão: formato, fases (stages), grupos, participantes por grupo, turnos, classificados, regras de mata-mata (jogo único/ida-volta, agregado, final, terceiro lugar).
2. Por fase: PlatformPolicy (padrão da 1ª fase = mesma plataforma, D1).
3. Status `Registration`: inscrição de participantes com plataforma da edição.
4. Motor valida viabilidade (ex.: plataforma com jogadores insuficientes). Configuração inviável **bloqueia** o avanço e pede decisão ao organizador; o sistema nunca resolve sozinho.
5. Ao sair de `Registration`: regras do motor e regulamento são congelados e publicados com identificador de versão (RuleSetVersion, RegulationVersion). Status `Draw`.

### 4.3 Alocar clubes

1. Motor monta o pool por estrelas descendentes da versão do jogo (5; 4,5; 4…) até cobrir as vagas.
2. Faixa de corte com mais clubes que vagas: escolha dentro da faixa por sorteio.
3. Modo:
   - **Sorteio**: entra como etapa do sorteio verificável (4.4).
   - **Automático**: regra determinística configurada, publicada antes.
   - **Manual**: organizador define; publicado como "definido pela organização".
4. Alocação confirmada fica bloqueada; troca só por exceção formal auditada.

### 4.4 Sortear (commit-reveal)

1. Organizador prepara o sorteio: entradas canônicas (participantes ordenados, potes, restrições, clubes elegíveis, versão do algoritmo).
2. Sistema gera semente secreta (CSPRNG, 256 bits), calcula `commitment = SHA-256(semente)` e o hash das entradas.
3. Publica compromisso + entradas no site (read model de transparência) **antes** do evento.
4. Sistema calcula o resultado determinístico completo e o guarda.
5. Modo apresentação revela passo a passo o resultado já calculado (pausar/avançar/voltar não altera nada).
6. Organizador confirma. Sistema revela a semente e publica o resultado. Draw fica `Confirmed` e imutável.
7. Qualquer pessoa usa o verificador público: confere o hash e reexecuta o algoritmo em TS com a semente e as entradas.
8. Modo teste usa o mesmo fluxo em registro marcado `IsTest`, nunca publicado.

### 4.5 Gerar calendário

1. Após sorteio confirmado, motor gera partidas e rodadas da fase conforme formato, turnos, mando e PlatformPolicy.
2. Datas-limite por rodada a partir da configuração; organizador pode ajustar datas (ação auditada se após publicação).
3. Partidas criadas em `Scheduled`; publicação do calendário.

### 4.6 Lançar e validar resultado

> Implementado no PROMPT 05 de forma simplificada: o organizador lança e o lançamento já é a confirmação (evento `Confirmed`); não há etapa de validação separada nem contestação no sistema. Correção, WO e anulação são eventos novos com motivo público. A classificação é calculada na hora a partir dos resultados oficiais (sem projeção gravada) e a publicação roda logo depois da mudança.

1. Organizador seleciona partida, informa placar, eventos opcionais e evidências (upload validado).
2. Gera evento `ResultReported` (partida em `InValidation`).
3. Organizador confirma: evento `ResultConfirmed`. Transação única grava o evento, atualiza projeções e agenda publicação.
4. Correção: evento `ResultCorrected` com valor anterior, novo, motivo público e data. Projeções recalculadas.
5. WO: evento `WalkoverApplied` com placar padrão do RuleSet. Anulação: `MatchVoided` com justificativa.
6. Fim de fase de grupos: classificação alimenta o chaveamento (geração da fase seguinte é ação explícita do organizador, com prévia).

### 4.7 Publicar

1. Cada caso de uso que muda dado público marca os read models afetados como "sujos" no mesmo commit da transação (outbox).
2. Publisher processa a outbox: regenera os JSONs afetados a partir das projeções, valida contra o schema, filtra privados e demonstração, envia ao R2 com `Content-Type` fixo.
3. Manifesto (`manifest.json`) é enviado por último, apontando a versão de cada arquivo (escrita "atômica" do ponto de vista do leitor).
4. Falha de envio: item permanece na outbox e o admin mostra "publicação pendente" com botão de reenviar. Republicação total sempre possível (read models são reconstruíveis).

### 4.8 Encerrar temporada

1. Todas as partidas em estado final (confirmada, WO ou anulada) ou decisão explícita do organizador.
2. Sistema calcula campeão, vice, pódio por divisão e prêmios configurados; organizador revisa e confirma.
3. Gera TitleRecord/Achievement, congela o registro da temporada (status `Finished`), atualiza Hall da Fama e publica.
4. Alterações posteriores somente por ação auditada e pública. `Archived` só oculta da navegação principal.

## 5. Cálculo derivado e publicação

### 5.1 Fonte da verdade

- **Fatos imutáveis (append-only):** eventos de resultado (`MatchResultEvent`), sorteios confirmados, alocações de clube, congelamentos de regra, encerramentos, entradas de auditoria.
- **Configuração versionada:** RuleSet e regulamento congelados por edição.
- **Derivados (sempre reconstruíveis):** estado atual da partida, classificação, estatísticas, head-to-head, recordes, Hall da Fama, read models públicos.

O **resultado efetivo** de uma partida é o último evento válido da sua sequência (`Confirmed` → `Corrected`* → possivelmente `Voided`). Só partidas com resultado efetivo oficial (confirmado ou WO) alimentam derivados.

### 5.2 Pipeline

```
Eventos ──▶ EffectiveResult (por partida) ──▶ Motor (puro)
                                               ├─ Standings (por grupo/fase/divisão)
                                               ├─ PlayerStatistics (temporada, carreira, versão)
                                               ├─ HeadToHead (por par)
                                               ├─ Records (goleadas, sequências)
                                               └─ HallOfFame (a partir de TitleRecord + stats)
                                                     │
                                                     ▼
                                     Projeções persistidas (tabelas de cache)
                                                     │
                                                     ▼
                                          Read models JSON ──▶ R2
```

- Os cálculos ficam no **motor puro**, recebendo listas de resultados efetivos e configuração. A mesma função serve para recalcular do zero e para testar.
- Projeções persistidas são **cache**, recalculadas no escopo afetado (a temporada da partida + agregados de carreira dos dois participantes + H2H do par + Hall da Fama). Volume esperado (dezenas de participantes, centenas de partidas por ano) permite recalcular a temporada inteira a cada confirmação sem custo relevante; otimização incremental só se medição exigir.
- Comando administrativo "reconstruir tudo" recria todas as projeções a partir dos eventos. Teste de integração garante que reconstrução = estado incremental.
- Nenhum cálculo de estatística no frontend: os JSONs já trazem números prontos.

### 5.3 Read models públicos (proposta inicial)

| Arquivo | Conteúdo |
|---|---|
| `manifest.json` | Versão de cada arquivo, data da última publicação, campeonato atual |
| `dashboard.json` (implementado no PROMPT 06) | Resumo do campeonato atual (participantes, jogos, pendentes, gols, média), ids dos últimos resultados e próximos jogos (em `matches.json`) e avisos ativos. O banner do último campeão entra com o encerramento de temporada (PROMPT 07) |
| `seasons.json` (implementado no PROMPT 03) | Campeonatos que não são rascunho nem demonstração: regras, divisões, exceções de plataforma com motivo público, inscritos e hash das regras congeladas. O manifesto aponta o campeonato atual |
| `competitions/{slug}/overview.json` | Configuração pública, divisões, regras congeladas |
| `standings.json` (implementado no PROMPT 05) | Classificação por divisão/grupo, derivada dos resultados oficiais com as regras congeladas (WO conta) |
| `matches.json` (implementado no PROMPT 05) | Partidas, rodadas, prazos, estados, placares oficiais e histórico público (correções, WO e anulações com motivo). Sem observações internas nem evidências |
| `competitions/{slug}/bracket.json` | Chaveamento |
| `stats.json` (implementado no PROMPT 06) | Por temporada, carreira (todos os campeonatos oficiais) e versão do jogo: números por jogador e destaques/recordes, calculados pelo `StatsCalculator`. O site só exibe |
| `participants.json` (implementado no PROMPT 02) | Perfis públicos: nome, foto, plataformas e identidades autorizadas. Estatísticas entram no PROMPT 06 |
| `rivalries.json` (implementado no PROMPT 07) | Todo par que se enfrentou: jogos, vitórias de cada um, empates, gols, últimos placares, maiores goleadas, placares mais comuns, campeonatos e versões; rótulo (equilibrada / freguesia) só a partir do mínimo configurado, com os critérios publicados |
| `hall-of-fame.json` (implementado no PROMPT 07) | Rankings (maiores campeões por peso, finais, vices, participações, vitórias, gols, aproveitamento, jogos) com a composição de cada total, pódios dos campeonatos encerrados e importados, e o histórico público de títulos revogados |
| `transparency.json` (implementado no PROMPT 04) | Sorteios oficiais: entradas canônicas, hash das entradas, compromisso, semente (depois da confirmação), resultado, motivo de cancelamento |
| Histórico de correções | Exibido na Transparência a partir do `history` de `matches.json` (sem arquivo separado) |
| `regulations.json` (implementado no PROMPT 09) | Texto atual de cada campeonato com as regras do motor preenchidas e o histórico público de versões. O site sanitiza o Markdown com DOMPurify (lista fechada de tags) |
| `stats.json` → `seasons[].individual` e `clubsCareer` (MVP 2, M5) | Só em campeonatos Clubs com estatísticas individuais ligadas: artilharia, assistências, craque da partida, goleiro menos vazado e seleção do campeonato (fonte `auto` ou `organizer`); carreira Clubs por jogador. Derivados das súmulas consistentes com o placar; prints de súmula nunca são publicados |
| `teams.json` (MVP 2, M4) | Times de Clubs inscritos em campeonatos publicados: nome, sigla, cores, plataforma, escudo e elenco (posição e função) por campeonato. Só existe quando há campeonato Clubs publicado |
| `calendar/*.ics` (MVP 2, M3) | Calendários RFC 5545 por campeonato, time e jogador, com as partidas que têm horário. Textos escapados (nome não cria linha nem evento), linhas dobradas em 75 octetos, horários em UTC. Entram no manifesto como `calendar:season:{id}`, `calendar:team:{id}` e `calendar:participant:{id}`; o hash ignora o `DTSTAMP` |
| `og/{página}.png` (PROMPT 08) | Imagens de pré-visualização de links (1200 × 630), regeradas a cada publicação; o build do site escreve um HTML por página apontando para elas |

Nomes de arquivo versionados por hash (`*.{hash}.json`) com manifesto sem cache longo permitem cache agressivo na borda. Detalhar no PROMPT 01/11.

## 5.4 Modelo de resposta (sucesso e erro)

- **API:** todo erro vira ProblemDetails com `title` amigável em pt-BR, `detail` com orientação, `code` estável (`validation_failed`, `not_found`, `conflict`, `bad_request`, `unauthorized`, `unexpected_error`) e `reference` (`GCL-XXXXXXXX`). Erros inesperados dizem para contatar o suporte informando a referência. Exceção, stack e SQL nunca vão para o cliente.
- **Log de auditoria:** `Griffy.Infrastructure/Logging/JsonFileLoggerProvider` grava JSON por linha em `.data/logs/`, fora do Git. Cada linha guarda o detalhe completo e a mesma referência.
- **Front:** `packages/contracts/src/messages.ts` reúne os códigos e as mensagens de sucesso. Um teste .NET confere que os códigos dos dois lados são os mesmos. O admin mostra erros no campo (validação) ou em toast com a orientação, e sucesso em toast (`meta.success` da mutation, tratamento global em `main.tsx`).

## 5.5 Reuso entre apps e camadas

| O quê | Onde | Quem usa |
|---|---|---|
| Componentes visuais (AppShell, Card, Field, Tabs, ClubCrest, Avatar, Toaster, Emblem, Hint) e de estatística (StatTile, HighlightsGrid, PlayerStatsTable, PlayerRecords, FormStrip) | `packages/ui` | admin e site |
| Divisão de bundles (react, router, zod, ícones em chunks próprios) | `tools/vite/chunks.ts` | admin e site |
| Schemas dos JSONs públicos, rótulos, mensagens, formatação (`formatStars`), verificador do sorteio | `packages/contracts` | admin, site e testes .NET (via fixtures e vetores) |
| Plugins de dev/build (dados publicados locais, assets do OCR) | `tools/vite` | admin e site |
| Leitor de CSV (clubes, títulos históricos) | `Griffy.Application/Common/Csv.cs` | importações |
| Seções do calendário (rodadas e fases do mata-mata) | `packages/contracts` (`matchSections`) | admin e site |
| Hall da Fama e rivalidades (RankingCard, PodiumCard, RivalryCard) | `packages/ui` | admin e site |
| Jogador com foto e escudo (PlayerChip), tabela (StandingsTable), chaveamento (BracketTree), regulamento seguro (SafeMarkdown) | `packages/ui` | admin e site |
| Índice de pessoas (foto + clube atual) | `Griffy.Application/Publishing/PeopleIndex.cs` | participants.json, artes e telas do admin |
| Renderizador de artes (SkiaSharp + Inter) | `Griffy.Infrastructure/Images/SkiaArtRenderer.cs` | artes e Open Graph |
| Regras e cálculos | `Griffy.Domain` (motor puro) | API e testes |
| Validação de entrada | `Griffy.Domain.Common.Validator` | todas as entidades |
| Publicação automática | `Griffy.Api/Endpoints/Publication` | todos os endpoints que mudam dado público |

C# e TypeScript não compartilham código diretamente. O que garante que não divergem são os contratos compartilhados: fixtures JSON, vetores de teste e o catálogo de mensagens, cada um conferido por testes dos dois lados.

## 6. Hospedagem e limites gratuitos

Conferidos em 27/11/2026 nas páginas oficiais. Revalidar antes de cada mudança de etapa de publicação (PROMPT 01, 09, 11).

| Serviço | Limite gratuito vigente | Uso estimado | O que acontece ao atingir |
|---|---|---|---|
| Neon Free | 100 CU-horas/mês por projeto; 1 GB de storage por projeto; scale-to-zero após 5 min; 5 GB de transferência; restauração instantânea de 6 h | Admin usado poucas horas por semana; banco de poucos MB | Compute suspenso até o mês seguinte; admin não grava. Site público **não é afetado** (lê R2). |
| Cloudflare R2 | 10 GB-mês de storage Standard; 1 M operações Classe A (escrita/listagem) e 10 M Classe B (leitura) por mês; egress gratuito | JSONs (KB) + imagens (dezenas de MB); leituras dependem de acessos | Cobrança por excedente exige cartão cadastrado; sem cartão, operações são bloqueadas. Mitigação: cache na borda e arquivos versionados. |
| Cloudflare Pages | 500 builds/mês; 20.000 arquivos por site; 25 MiB por arquivo; banda de estáticos sem cobrança | Um deploy por mudança de código do site | Builds bloqueados até o mês seguinte; site continua no ar. Dados não dependem de build. |
| GitHub Free (repositório público) | Actions sem limite de minutos; CodeQL, dependency review e proteção de branch disponíveis | CI por PR e semanal, segurança, backup diário, uptime de hora em hora | Workflows agendados pausam após 60 dias sem commits (reativar no GitHub). |

Fontes: [Neon — limites do plano Free](https://neon.com/faqs/free-plan-limits-and-quotas), [Neon — plans](https://neon.com/docs/introduction/limits), [Cloudflare R2 — pricing](https://developers.cloudflare.com/r2/pricing), [Cloudflare Pages — limits](https://developers.cloudflare.com/pages/platform/limits).

Observação: o limite de 1 M escritas/mês no R2 é folgado para publicação incremental, mas uma republicação total com milhares de imagens deve ser evitada em loop. O publisher só reenvia arquivos cujo hash mudou.

## 7. Segurança (D10)

Resumo das camadas; requisitos completos no PRD §16. Cada controle tem teste obrigatório (seção 9).

| Camada | Controles | Etapa |
|---|---|---|
| Borda pública | Cloudflare (DDoS), HTTPS + HSTS, `_headers` com CSP restritiva (sem inline, sem eval, `connect-src` só próprio + domínio R2, `frame-ancestors 'none'`), nosniff, Referrer-Policy, Permissions-Policy | 01, 11 |
| Conteúdo | React escapa por padrão; `dangerouslySetInnerHTML` proibido exceto regulamento com DOMPurify e lista fechada de tags; JSON validado por schema na escrita e na leitura; artes escapam texto | 01, 08, 09 |
| Uploads | Somente PNG/JPEG/WebP por assinatura; SVG proibido; limite de bytes e dimensões; decodificar e regravar (remove EXIF/GPS e conteúdo embutido); nome gerado; `Content-Type` fixo | 02 |
| Abuso e negação de serviço | API: limite global de requisições (1200/min, resposta 429 amigável com `Retry-After`), corpo de até 1 MB (uploads têm limite próprio), até 100 conexões, timeout de cabeçalhos de 15 s, sem cabeçalho `Server`. Site público: estático no Cloudflare Pages + R2, com proteção DDoS da borda; recomendado ativar o Bot Fight Mode e uma regra de rate limiting gratuita no painel da Cloudflare (seção 6 do setup) | 01, 11 |
| API local | Bind 127.0.0.1; validação de Host (`localhost`/`127.0.0.1` com porta); token local obrigatório (header, comparação em tempo constante); CORS só origem do admin; validação server-side; EF Core parametrizado; ProblemDetails sem detalhes internos; logs sem segredos/PII | 01 |
| Banco e segredos | TLS obrigatório (`sslmode=verify-full`); usuário da aplicação com privilégios mínimos separado do de migrations; segredos em user-secrets/.env e GitHub Secrets; `.env.example` sem valores; 2FA em GitHub/Cloudflare/Neon | 01, 09 |
| Cadeia de dependências | Lockfiles (`pnpm-lock.yaml`, `packages.lock.json` com `RestoreLockedMode` no CI); `nuget.config` só nuget.org com `<clear/>`; scripts de instalação bloqueados no pnpm (`onlyBuiltDependencies`); `pnpm audit`, `dotnet list package --vulnerable`; gitleaks; Dependabot; Actions fixadas por SHA com `permissions` mínimas | 01 |
| Integridade | Commit-reveal; eventos imutáveis; auditoria pública de correções; teste de vazamento de campos privados e de dados de demonstração | 04, 05 |
| Auditoria automática (PROMPT 11) | `security.yml`: CodeQL (C#, TypeScript e workflows, consultas *security-extended*), dependency review em toda PR (falha em qualquer severidade), OWASP ZAP baseline no site construído e servido com o `_headers` de produção (`tools/serve-static.mjs`, qualquer aviso novo reprova; exceções justificadas em `.zap/rules.tsv`). CI semanal refaz auditorias de pacotes e gitleaks. `uptime.yml` confere de hora em hora site, CSP e manifesto. `SECURITY.md` e `/.well-known/security.txt` indicam o canal privado de reporte | 11 |
| Cache e invalidação (PROMPT 11, revisto em 01/12/2026) | Manifesto com `Cache-Control: public, max-age=0, s-maxage=10, must-revalidate` (o navegador sempre confere; a borda guarda 10 s). Os demais JSON são pedidos com o hash do conteúdo (`?v=`), então cada publicação é um endereço novo: `public, max-age=60, s-maxage=86400`. Página aberta confere o manifesto a cada 15 s e ao voltar para a aba: mudanças aparecem em segundos. Prévias de link com 5 min; imagens com nome pelo hash, `immutable` por 1 ano; `index.html` `no-cache` e `/assets/*` imutáveis. **Publicação** (revista em 02/12/2026): em segundo plano após cada mudança (`PublicationScheduler` + `PublicationWorker`, pedidos agrupados), enviando só os arquivos cujo conteúdo mudou (ignorando `generatedAt`), em paralelo, com o manifesto por último; prévias de link só são redesenhadas quando o conteúdo muda | 11 |
| Isolamento do MVP 2 (D19, M0) | A branch `mvp2` roda no canal de release `preview` (`Release:Channel`): a API recusa iniciar no ambiente Production e com bucket R2 sem `staging` no nome, antes de conectar ao banco ou ao storage. Ambiente **Staging** com store de user-secrets próprio (branch `mvp2` do Neon, bucket `griffy-staging`, chave R2 restrita a ele). Prévia do site com `--branch=mvp2` no Pages e `X-Robots-Tag: noindex`; o workflow recusa a origem de dados de produção. O release (M10) volta o canal para `stable` | M0 |
| Ultimate Team (M2) | Escudo do time UT pelo mesmo upload seguro dos clubes (assinatura PNG/JPEG/WebP, regravado sem EXIF, SVG recusado). Print do elenco é evidência privada (nunca publicada, expira como as outras) e só é aceito para jogadores da partida. Campos novos do JSON público ficam fora do arquivo em Clubes reais (contrato estrito continua recusando campos desconhecidos) | M2 |
| Auditoria e recuperação | Log de auditoria em toda gravação (só nomes, nunca valores); backup com pg_dump (local e, quando ativado, diário para R2 privado); restauração sempre validada em banco separado e com confirmação digitada | 09 |

Entrega do token local ao admin: o organizador cola o token uma vez, ele fica no `localStorage` da origem do admin e vai no cabeçalho `X-Griffy-Token`, que exige preflight CORS. Decisão e alternativas rejeitadas no ADR-005.

## 8. Riscos

| # | Risco | Impacto | Mitigação |
|---|---|---|---|
| R1 | Sem proteção de branch no GitHub Free para repositório privado | Merge sem CI verde possível | DP-T01 (roadmap). Interim: disciplina + hook local `pre-push` rodando testes. |
| R2 | Divergência entre algoritmo de sorteio C# e verificador TS | Verificador acusa falso "não confere" e mina credibilidade | Algoritmo especificado por vetores de teste compartilhados (mesmos arquivos de teste nos dois lados); PRNG simples e portável (HMAC-SHA256 em modo contador) e sem dependência de `System.Random`/`Math.random` (ADR-003). |
| R3 | Neon suspenso por cota | Admin sem gravar | Admin em uso esporádico; monitorar CU-horas; site público independente. |
| R4 | Regras competitivas ambíguas (desempate múltiplo, agregado, WO) | Motor errado ou retrabalho | Bloquear implementação da regra até decisão (roadmap); RuleSet parametrizável. |
| R5 | Publicação parcial (alguns JSONs enviados, outros não) | Site inconsistente | Outbox transacional + manifesto por último + republicação idempotente. |
| R6 | Vazamento de dado privado em JSON público | Privacidade | Read models com DTO próprio (lista positiva), teste automático de chaves proibidas e de dados `IsDemo`/`IsTest`. |
| R7 | Ambiente da máquina diverge do PRD (Node 24 ativo) | Builds com versão errada | `.nvmrc` + `engines` + verificação no CI; corrigir instalação local (ver roadmap). |
| R8 | Dependência de máquina única para administrar | Indisponibilidade do admin | Limitação aceita no ADR-001; instalação documentada para outra máquina. |
| R9 | Escudos e marcas oficiais | Questão de direitos | Escudos só enviados pelo organizador ao R2, nunca no repositório; monograma como fallback. |
| R10 | Domínio próprio é pago | Sem regra de rate limiting do WAF | `*.pages.dev` cobre DDoS na borda; rate limiting só se houver domínio (DP-T03). |
| R11 | Relógio/fuso em prazos | Prazos errados | UTC no banco; conversão America/Sao_Paulo na borda; `TimeProvider` injetado nos testes. |

## 9. Estratégia de testes e critérios de aceite

### 9.1 Pirâmide enxuta (D11)

| Área | Projeto | Tipo | Exemplos obrigatórios |
|---|---|---|---|
| Motor | `Griffy.Domain.Tests` | xUnit | Pontuação; cada critério de desempate isolado; empate entre 3+; geração de grupos; round-robin turno/returno com N par e ímpar (BYE); chaveamento com potência de 2 e com BYE; agregado; PlatformPolicy bloqueando inviáveis; pool por estrelas descendente e corte com sorteio |
| Sorteio | `Griffy.Domain.Tests` + `packages/contracts` (Vitest) | Unitário + componente | Mesma semente = mesmo resultado; hash confere; restrições respeitadas; vetores compartilhados C#/TS idênticos; distribuição aproximadamente uniforme (teste estatístico simples com tolerância) |
| Resultados | `Griffy.IntegrationTests` | Testcontainers + Postgres | Confirmação, correção, anulação e WO refletidos em classificação/estatísticas/H2H; reconstrução total = incremental |
| Publicação | `Griffy.IntegrationTests` | Integração | JSON segue schema; nenhum campo privado, `IsDemo` ou `IsTest`; manifesto enviado por último |
| Segurança | API: `Griffy.Api.Tests` (WebApplicationFactory); público: Vitest + Playwright | Unitário + integração + E2E | Host inválido = 400; sem token = 401; CORS bloqueia outra origem; `_headers` contém CSP e cabeçalhos; upload recusa SVG, arquivo disfarçado, tamanho/dimensão excessivos e remove EXIF; nome com payload XSS renderizado como texto |
| Fluxo crítico | `apps/e2e` (Playwright) | E2E | Criar campeonato → sortear → lançar resultado → ver no site público (publisher apontando para pasta local) |

Regra: todo bug corrigido ganha teste que o reproduz. CI bloqueia merge com teste falhando (depende de DP-T01).

### 9.2 Critérios de aceite por etapa

Uma etapa só termina com:

1. `dotnet build` e `pnpm -r build` sem erros e sem warnings novos tratados como erro.
2. Lint (`dotnet format --verify-no-changes`, ESLint, Prettier) verde.
3. Testes da etapa e de regressão verdes, incluindo os controles de segurança tocados.
4. Documentação atualizada (architecture, domain-model, roadmap, ADRs quando houver decisão nova).
5. Nenhum segredo, dado privado ou de demonstração em arquivo versionado ou publicado.
6. Critérios gerais do PRD §18 aplicáveis à etapa.
