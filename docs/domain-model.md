# Modelo de domínio — Griffy Champions League

> Ponto de partida do PRD §15, validado no PROMPT 00. Nomes de tipos em inglês; descrições em pt-BR.
> Entidades marcadas **(append-only)** nunca sofrem UPDATE/DELETE. Entidades marcadas **(derivado)** são projeções reconstruíveis.
> Visibilidade: **Pub** = pode ir ao site público; **Priv** = somente local. Campos sem marcação seguem a visibilidade da entidade.
> Regras ainda não decididas pelo organizador aparecem como `⚠ DP-xx` (ver `docs/roadmap.md`).

## 1. Mapa de módulos

```
Catalog ──────────── Participants
 GameVersion          Participant
 Platform             PlatformIdentity
 PlatformCompatGroup
 Club / ClubEdition
        │                  │
        └──────┬───────────┘
               ▼
        Competitions ──────────── Regulations
         Competition               RegulationVersion
         Season                    RuleSet / RuleSetVersion
         Division
         CompetitionStage (PlatformPolicy)
         Group / GroupMembership
         Registration
         ClubAssignment
         CompetitionTemplate
               │
       ┌───────┴────────┐
       ▼                ▼
     Draws            Matches
      Draw             Match / Round
      DrawCommitment   MatchResultEvent (append-only)
      DrawStep         MatchEvidence
                       MatchEvent
               │
               ▼
     Statistics / HallOfFame (derivado)
      Standing, PlayerStatistics, HeadToHead, Record
      TitleRecord, Achievement
               │
               ▼
     Publishing / Audit
      PublicationOutbox, PublicationLog, AuditLog
```

## 2. Catálogo

### GameVersion
Versão do EA SPORTS FC (D4).

| Campo | Tipo | Notas |
|---|---|---|
| Id | Guid | |
| Name | string | "EA SPORTS FC 27" |
| ShortName | string | "FC 27" |
| ReleaseYear | int | |
| Status | `Active` \| `Legacy` | |
| CompatibilityGroups | PlatformCompatibilityGroup[] | Dados editáveis, não código |

### Platform
Cada console é uma plataforma (DP-04, resolvida). Seed inicial: só o grupo de crossplay do PS5 no FC 27, ou seja PS5, XBOX_SERIES (X|S) e PC. A decisão do organizador em 28/11/2026 removeu PS4, Xbox One e Switch. A versão FC 27 também vem cadastrada, com o grupo "Geração atual (crossplay)". O cadastro é editável, e uma plataforma pode ser desativada mas não excluída.

| Campo | Tipo |
|---|---|
| Id, Code, Name, IsActive | |

### PlatformCompatibilityGroup
Plataformas que podem se enfrentar numa versão (ex.: FC 27 geração atual = PS5 + Xbox Series + PC).

| Campo | Tipo |
|---|---|
| Id, GameVersionId, Name | |
| Platforms | PlatformId[] |

Invariante: uma plataforma pertence a no máximo um grupo por versão.

### Club
Entidade estável entre versões. **Pub**.

| Campo | Tipo | Notas |
|---|---|---|
| Id, Name, ShortName, Country, League | | |
| Type | `Club` \| `NationalTeam` \| `Special` | Especial = clássicos/lendas |
| PrimaryColor, SecondaryColor | string | Usadas no monograma |
| CrestAssetId | Guid? | Upload validado; ausente = monograma |
| IsActive | bool | |

### ClubEdition
Clube numa versão do jogo.

| Campo | Tipo | Notas |
|---|---|---|
| Id, ClubId, GameVersionId | | Único por (Club, GameVersion) |
| StarsTenths | int | 50 = 5 estrelas, 45 = 4,5. Inteiro evita ponto flutuante (ADR-003) |
| Attack, Midfield, Defence, Overall | int? | Opcionais |
| Source, CollectedAt | string, date | Fonte e data da coleta (importação CSV) |
| IsActive | bool | |

## 3. Participantes

### Participant
Pessoa que joga. Não é usuário do sistema (PRD §15: manter possível vínculo futuro com `User`).

| Campo | Tipo | Visibilidade |
|---|---|---|
| Id | Guid | Pub (slug público derivado) |
| DisplayName | string (obrigatório) | Pub |
| FullName | string? | **Priv** |
| PhotoAssetId / AvatarAssetId | Guid? | Pub |
| Status | `Active` \| `Inactive` \| `Suspended` | **Priv** (DP-15) |
| PlatformIds | Guid[] | Pub (plataformas em que joga) |
| AdminNotes | string? | **Priv** |
| RegisteredAt | date | Pub |
| IsDemo | bool | Nunca publicado se true |
| ArchivedAt | DateTimeOffset? | Pub como `archived` (o site esconde da lista de jogadores). Arquivado não entra em novas inscrições; jogos, tabelas, estatísticas e títulos já registrados continuam |

### UltimateTeam (MVP 2, D13)
Time do Ultimate Team do participante numa versão do jogo.

| Campo | Tipo | Notas |
|---|---|---|
| Id, ParticipantId, GameVersionId | | Único por (participante, versão) |
| Name | string (2–40) | Público |
| CrestAssetId | Guid? | Upload seguro (mesmo fluxo do escudo de clube); sem escudo, monograma |

### Team (MVP 2, D14)
Time de Clubs, cadastrado pelo organizador. É o competidor dos campeonatos Clubs (id do time no lugar do
participante).

| Campo | Tipo | Notas |
|---|---|---|
| Id | Guid | |
| Name | string (2–40) | Único |
| ShortName | string | 2 a 5 letras ou números, maiúsculas |
| PrimaryColor, SecondaryColor | `#RRGGBB` | Sem campo na tela desde 03/12/2026: novos times recebem a cor padrão |
| PlatformId | Guid | Plataforma do time; travada com o time num campeonato congelado em andamento |
| CrestAssetId | Guid? | Upload seguro (PNG/JPEG/WebP regravado) |
| IsDemo, ArchivedAt | | Arquivar em vez de excluir |

### TeamMember (MVP 2, DP-34)
Elenco permanente de um time de Pro Clubs, no cadastro. Inscrever o time num campeonato copia os membros ativos
(com capitão e vice) para o `RosterEntry` daquele campeonato.

| Campo | Tipo | Notas |
|---|---|---|
| Id, TeamId, ParticipantId | | Único ativo por jogador: um time por vez |
| Position, Role | como no `RosterEntry` | Novo capitão (ou vice) substitui o anterior |
| JoinedAt, LeftAt | DateTimeOffset | Trocar de time encerra o vínculo anterior; nada é apagado |

### RosterEntry (MVP 2, D14)
Jogador no elenco de um time num campeonato.

| Campo | Tipo | Notas |
|---|---|---|
| SeasonId, TeamId, ParticipantId | | Único ativo por (campeonato, jogador): um time por campeonato |
| Position | `Goalkeeper` \| `Defender` \| `Midfielder` \| `Forward` | |
| Role | `Player` \| `Captain` \| `ViceCaptain` | Um capitão e um vice por time |
| JoinedAt, LeftAt | DateTimeOffset | Sair é um estado; a entrada decide a elegibilidade pelo prazo |

### MatchSheet (MVP 2, D17)
Súmula de uma partida de Clubs, só em campeonato com `ClubsRules.IndividualStats` ligado. Uma por partida
(tabela `match_sheets`). O placar continua nos eventos de resultado; a súmula só conta enquanto bate com ele.

| Campo | Tipo | Notas |
|---|---|---|
| MatchId | Guid | Único; só partida com placar confirmado (sem WO, punição ou anulação) |
| SeasonId | Guid | |
| Lines | jsonb `SheetLine[]` | `ParticipantId`, `TeamId`, `Goals`, `Assists`, `Goalkeeper`; só jogadores elegíveis do elenco, máx. 11 por time, um goleiro por time |
| HomeOwnGoals, AwayOwnGoals | int | Gols contra feitos por jogadores de cada lado (contam para o adversário, para ninguém na artilharia) |
| ManOfTheMatchId | Guid? | Precisa estar escalado |
| UpdatedAt | DateTimeOffset | |

Invariante: gols dos jogadores + gols contra do adversário = placar oficial de cada lado. Rankings
(`IndividualStatsCalculator`) são derivados a cada leitura, só das súmulas consistentes.

### AllStarSelection (MVP 2, D17)
Ajuste do organizador na seleção do campeonato (tabela `all_star_selections`, chave = SeasonId). Sem ela vale a
sugestão 4-3-3 calculada. `Players`: jsonb `{ ParticipantId, Position }[]`, até 11, um goleiro, só jogadores dos
elencos do campeonato.

### PlatformIdentity

| Campo | Tipo | Visibilidade |
|---|---|---|
| Id, ParticipantId | | |
| Kind | `Psn` \| `XboxGamertag` \| `EaId` \| `Steam` \| `Nintendo` \| `Other` | |
| Value | string | **Priv** por padrão |
| PublicConsent | bool | Só publica se true (DP-10) |

## 4. Competições

> **Como ficou no PROMPT 03 (28/11/2026)**. A implementação simplificou o desenho original abaixo:
> - `Season` guarda `Rules` (ScoringRules, jsonb) e as `Divisions`. Cada divisão tem seu `DivisionConfig` em jsonb: formato, ida/volta, política da 1ª fase, tamanho do grupo, classificados, `KnockoutConfig` (ida/volta, final única, 3º lugar), política do mata-mata, alocação de clubes, estrelas mínimas, clube único e prazo por rodada.
> - `Registration` (participante, plataforma da edição, clube manual) e `PlatformMerge` (plataformas e motivo público, DP-02) são tabelas próprias de cada divisão.
> - As fases (`CompetitionStage`) são derivadas do formato. O congelamento grava `FrozenConfig` (snapshot JSON) e `FrozenConfigHash` (SHA-256), que substituem `RuleSetVersion`.
> - `CompetitionTemplate` guarda regras e divisões, nunca inscritos.
> - `Competition` (marca) ainda não existe: o nome do campeonato é texto da Season.
> - Os cálculos ficam em `Griffy.Domain/Competition/Engine`: `StandingsCalculator`, `RoundRobin`, `GroupPlanner`, `Knockout`, `TieOutcome`, `Campaign` e `ClubPoolBuilder`.

### Competition
Marca de competição recorrente (ex.: "Griffy Champions League", futura "Copa Griffy").

| Campo | Tipo | Notas |
|---|---|---|
| Id, Name, Slug | | |
| Category | `Main` \| `LowerDivision` \| `Cup` \| `Friendly` | Afeta Hall da Fama `⚠ DP-13` |

### LeagueEvent (MVP 3, D20, ADR-008)
Agrupa campeonatos que acontecem juntos (chaves paralelas, final, divisões, evento misto). Tabela `events`.

| Campo | Tipo | Notas |
|---|---|---|
| Id | Guid | Evento avulso usa o mesmo id do seu campeonato |
| Name, Description | | Nome 2–80; descrição opcional |
| CreatedAt, ArchivedAt | | Arquivar o evento arquiva todos os campeonatos dele |

Tipo (`Standalone`, `ParallelIndependent`, `ParallelWithFinal`, `Divisions`, `MixedModality`) é derivado dos papéis e
modalidades das competições; nunca gravado. Período e modalidades também são derivados.

`ClubPool` (`Separate`, `Shared` ou `Tiered`; E3): pool de clubes das chaves de Clubes reais. Não muda depois do
primeiro sorteio oficial do evento. A faixa do escalonado vem de `DivisionConfig.MaximumStarsTenths`.

### EventDistribution (MVP 3, E3)
Distribuição verificável de jogadores entre as chaves paralelas. Tabela `event_distributions`, mesmo ciclo do
`SeasonDraw` (compromisso → confirmação ou cancelamento com motivo público). Guarda as entradas canônicas, hash,
compromisso, semente, resultado e a plataforma escolhida de cada jogador (privada; as entradas publicam só o código).

O mesmo registro guarda o sorteio de clube novo dos finalistas em conflito (algoritmo `griffy-clubs/1`, E4).

### Final e séries (MVP 3, E4)
`Season.Qualification` (JSON, só no papel `Final`): `PerCompetition`, `BestOf`, `Criteria` (aproveitamento, saldo por
jogo, gols por jogo, em ordem), `ClubConflict` (`Mirror`, `CampaignPriority`, `ConflictDraw`, `GeneralRedraw`) e
`Invites`. `QualificationComplete` diz se todas as vagas estão preenchidas (exigido para congelar). As vagas são
derivadas por `QualificationResolver` das chaves encerradas e das decisões abaixo; vaga preenchida = inscrição na
final (R4). `Season.DivisionLevel` (1 = Série A) no papel `Division`; `LeagueEvent.Promotion`/`Relegation` (0–16).

### FinalDecision (MVP 3, E4)
Tabela `final_decisions`: desistência (`Decline`, inclusive a automática da R1) ou vencedor de jogo classificatório
(`PlayoffWinner`, com os empatados). Nota pública 5–300 caracteres; revogável (`RevokedAt`), nunca apagada.

### ParticipationClaim (MVP 3, D21, ADR-009)
Garantia no banco das regras R1–R3 (R9). Tabela `participation_claims`, uma linha por pessoa ativa em cada campeonato.

| Campo | Tipo | Notas |
|---|---|---|
| PersonId, SeasonId | Guid | Chave (pessoa, campeonato) = R2/R3 |
| Modality | | Índice único (pessoa, modalidade) = R1 |
| ClaimedAt | datetime | |

Mantida pelo `ParticipationGuard` em todo ponto de entrada (inscrição manual, link, elenco de Pro Clubs, clone,
restaurar, mudança de modalidade, sorteio). Linhas de campeonatos que deixaram de segurar a pessoa (encerrado,
arquivado, eliminada) saem quando ela entra em outro campeonato da mesma modalidade.

### Season (campeonato/edição)

| Campo | Tipo | Notas |
|---|---|---|
| Id, CompetitionId, GameVersionId | | Exatamente uma versão (D4) |
| Name, Edition, Description, BannerAssetId, LogoAssetId | | |
| Status | `Draft` → `Registration` → `Draw` → `InProgress` → `Finished` → `Archived` | Transições só para frente, exceto ação auditada |
| StartDate, EndDate, TimeZone | | Padrão `America/Sao_Paulo`; datas em UTC no banco |
| RuleSetVersionId | Guid? | Preenchido no congelamento |
| RegulationVersionId | Guid? | Preenchido no congelamento |
| FrozenAt | datetime? | Ao sair de `Registration` |
| Origin | `Native` \| `Imported` | Históricos importados |
| ClonedFromSeasonId / TemplateId | Guid? | |
| IsDemo | bool | |
| Modality | `RealClubs` \| `UltimateTeam` \| `Clubs` | D12/ADR-006. Padrão `RealClubs` |
| KeepActiveUntilFinished | bool | R5 (ADR-009): padrão `false` = eliminado fica liberado para outra competição da modalidade |
| SquadRules | SquadRules? (jsonb) | D13, só em Ultimate Team: overall máximo, N jogadores acima de um overall, raridade, liga, nacionalidade, texto livre. Vazio = elenco livre |
| EventType | `MultiDay` \| `ShortTournament` | D16. Evento longo (padrão) ou tiro curto |
| ScheduleOverrides | ScheduleSettings? (jsonb) | D16: tolerância (5 min), intervalo máximo do tiro curto (10 min), duração da partida (20 min), prazo de elenco (2 h). Só gravado quando difere do padrão |
| ClubsRules | ClubsRules? (jsonb) | D14, só em Clubs: mínimo em campo, elenco mínimo/máximo, goleiro obrigatório, janela de transferências (null = sem limite) |
| EventId | Guid (FK `events`) | D20: evento do campeonato, obrigatório. Avulso = mesmo id do campeonato |
| Role | `Main` \| `Parallel` \| `Division` \| `Final` | D20: sozinho no evento = Main; com outros = Parallel (Final e Division no E4) |

Invariantes:
- Só Clubes reais usa clubes do catálogo: em Ultimate Team a inscrição não leva clube e o sorteio não tem etapa de
  clubes (sorteia grupos ou a ordem dos confrontos).
- O snapshot congelado de Clubes reais em evento longo com horários padrão mantém as chaves do MVP 1; os demais
  acrescentam `modality`, `squadRules`, `clubsRules`, `eventType` e `schedule`.
- Em Clubs, o congelamento exige elenco válido em cada time (capitão; mínimo, máximo e goleiro quando pedidos).
- Ao sair de `Registration`, `RuleSetVersion`, `RegulationVersion` e a estrutura de fases ficam congelados.
- Alteração pós-congelamento exige `AuditLog` com motivo público.

### Division (D8)

| Campo | Tipo | Notas |
|---|---|---|
| Id, SeasonId, Name, Order | | Primeira edição: uma divisão |
| ClubAllocation | ClubAllocationConfig | Ver abaixo |
| Stages | CompetitionStage[] | Ordenadas |

### Registration
Inscrição de participante numa divisão da edição.

| Campo | Tipo | Notas |
|---|---|---|
| Id, DivisionId, ParticipantId | | Único por (Season, Participant) |
| Platform | PlatformId | Plataforma da edição (D1) |
| Seed / SeedingRank | int? | Cabeça de chave, se houver |
| Status | `Active` \| `Withdrawn` | `⚠ DP-07` efeito de desistência |

### CompetitionStage (fase)

| Campo | Tipo | Notas |
|---|---|---|
| Id, DivisionId, Order, Name | | |
| Format | `League` \| `Groups` \| `Knockout` | Grupos + mata-mata = duas fases encadeadas |
| PlatformPolicy | `SamePlatform` \| `CompatiblePlatforms` \| `Free` | Padrão 1ª fase = `SamePlatform` (D1) |
| Legs | `Single` \| `HomeAndAway` | Turno único / ida e volta |
| GroupCount, GroupSize | int? | Para `Groups` |
| QualifiersPerGroup | int? | |
| QualificationSource | StageLink? | Como a fase anterior alimenta esta (ex.: 1º A x 2º B) `⚠ DP-01` |
| KnockoutConfig | KnockoutConfig? | Ver abaixo |
| RoundDeadlineDays | int? | Prazo por rodada |

**KnockoutConfig**

| Campo | Notas |
|---|---|
| Legs | Jogo único ou ida e volta |
| FinalLegs | Final pode diferir `⚠ DP-05` |
| AggregateTieBreak | `ThirdMatch` \| `ExtraTimeAndPenalties` \| `Penalties` \| `AwayGoals`(não sugerido) `⚠ DP-05` |
| SecondLegHomeRule | `BetterCampaign` (PRD §14) `⚠ DP-16` definição de "melhor campanha" |
| ThirdPlaceMatch | bool `⚠ DP-17` |
| ByePolicy | Como tratar número não potência de 2 `⚠ DP-18` |

Invariante: com `SamePlatform`, cada grupo/confronto contém apenas uma plataforma. Inviabilidade (ex.: plataforma com 1 jogador) **bloqueia** o sorteio e gera erro que exige decisão do organizador `⚠ DP-02`.

### Group / GroupMembership

| Entidade | Campos |
|---|---|
| Group | Id, StageId, Name ("A"), Platform? (quando `SamePlatform`) |
| GroupMembership | GroupId, RegistrationId, PositionDrawn, DrawStepId |

### ClubAllocationConfig (por divisão)

| Campo | Notas |
|---|---|
| Mode | `DrawFromStarPool` \| `AutomaticByStars` \| `Manual` |
| MinStarsTenths | Piso opcional |
| UniqueClubPerDivision | bool, padrão true (PRD §6) |
| AutomaticRule | Regra determinística para `AutomaticByStars` `⚠ DP-03` |
| SameStarBandForAll | bool `⚠ DP-03` |

**Pool por estrelas (motor):** ordenar ClubEditions ativas por `StarsTenths` desc; acumular faixas inteiras enquanto total < vagas; a faixa de corte que excede as vagas é resolvida por sorteio (etapa do Draw). Resultado e faixas usadas são publicados.

### ClubAssignment (append-only)

| Campo | Notas |
|---|---|
| Id, RegistrationId, ClubEditionId | |
| Mode | `Draw` \| `Automatic` \| `Manual` |
| DrawStepId | Se sorteio |
| IsOrganizerDefined | true quando `Manual` — exibido como "definido pela organização" |
| SupersedesId, Reason | Troca por exceção formal auditada |

### CompetitionTemplate
Configuração salva (divisões, fases, RuleSet, alocação) sem dados de temporada. Clonar copia somente estrutura e regras, nunca resultados, estatísticas, validações ou ocorrências.

## 5. Regras e regulamento

### RuleSet → RuleSetVersion
RuleSet editável em rascunho; ao congelar, vira `RuleSetVersion` imutável com hash do conteúdo.

| Campo | Notas |
|---|---|
| PointsWin, PointsDraw, PointsLoss | Padrão PRD §14: 3/1/0 |
| TieBreakers | Lista ordenada de `TieBreakerKind` |
| HeadToHeadMode | Como aplicar confronto direto com 3+ empatados `⚠ DP-06` |
| WalkoverScore | Padrão 1×0 (PRD §14) |
| WalkoverCountsForStats | Gols do WO contam em artilharia/carreira? `⚠ DP-07` |
| DeadlinePolicy | Prazo, tolerância (texto + parâmetro) `⚠ DP-07` |

`TieBreakerKind` (strategies no motor, cada uma testada isoladamente): `Points`, `GoalDifference`, `GoalsFor`, `HeadToHead`, `Wins`, `PlayoffMatch`, e candidatos não confirmados `GoalsAgainst`, `AwayGoals`, `DrawLots` `⚠ DP-06`.

`PlayoffMatch` (partida de desempate, PRD §14) não é um cálculo: o motor marca o empate como "pendente de partida extra" e o organizador cria a partida, que entra como evento.

### RegulationVersion
Texto em Markdown (sanitizado no cliente com DOMPurify) com marcadores de parâmetros do motor (ex.: `{{rules.pointsWin}}`) renderizados a partir do RuleSetVersion congelado, para que texto e sistema nunca divirjam (D5). Imutável após congelamento.

## 6. Sorteio (Draw verificável)

### Draw

| Campo | Notas |
|---|---|
| Id, SeasonId, DivisionId?, StageId? | |
| Kind | `Groups` \| `Pairings` \| `Clubs` \| `Combined` |
| Status | `Prepared` → `Committed` → `Revealed`(apresentação) → `Confirmed`; ou `Cancelled` (auditado) |
| IsTest | bool — nunca publicado |
| Stage | int? — DP-23: fase do mata-mata sem grupos sorteada (2, 3...); nulo no primeiro sorteio da divisão |
| AlgorithmVersion | ex.: `griffy-draw/1` |
| CanonicalInputs | JSON canônico (participantes, potes, restrições, clubes elegíveis) **Pub antes do sorteio** |
| InputsHash | SHA-256 do JSON canônico **Pub** |
| ResultSnapshot | Resultado calculado **Pub após confirmar** |
| ConfirmedAt, ConfirmedBy | |

### DrawCommitment (append-only)

| Campo | Notas |
|---|---|
| DrawId | |
| CommitmentHash | SHA-256(seed) **Pub antes** |
| Seed | **Priv até confirmar**, então **Pub** |
| CommittedAt, RevealedAt | |

Invariante: um único compromisso ativo por Draw. Substituição só com auditoria pública (ADR-003).

### DrawStep
Passo determinístico do resultado (ordem de revelação): `Order`, `Kind` (participante → grupo, clube → participante), `Payload`. A apresentação lê os passos; nunca escolhe.

## 7. Partidas e resultados

Implementado no PROMPT 05 (`src/Griffy.Domain/Matches`). Rodada é um número na partida (sem entidade própria).

### Match

| Campo | Notas |
|---|---|
| Id, SeasonId, DivisionId | |
| Stage | `Group`, `League`, `Knockout` |
| TieId | Confronto do chaveamento (`R1-1`, `3P`...); ida e volta compartilham o mesmo TieId |
| GroupName, Round, Leg | Grupo do sorteio, número da rodada, turno (1 ida, 2 volta) |
| HomeId, AwayId | Participantes (mandante e visitante) |
| Deadline | Data de início + rodada × dias por rodada, quando configurados |
| State (derivado) | `Scheduled`, `Confirmed`, `Walkover`, `Voided`: sempre o último evento |

Calendário: `FixtureGenerator` usa o motor puro (`RoundRobin`) sobre os grupos do sorteio confirmado ou, em pontos corridos, sobre os inscritos.


Horário marcado (MVP 2, D16): `Match.ScheduledAt` (UTC, opcional, só muda sem resultado). **WO pendente** é
derivado: horário + tolerância já passou (estritamente) e a partida não tem resultado; o organizador confirma em um
clique e um evento `Walkover` com motivo público é anexado.
### ResultEvent (append-only, ADR-002)

| Campo | Notas |
|---|---|
| Id, MatchId, Sequence | Sequência única por partida; o histórico nunca é reescrito |
| Type | `Confirmed`, `Corrected`, `Walkover`, `Voided` |
| HomeGoals, AwayGoals | Incluem a prorrogação (DP-08). 0 a 99 |
| ShootoutWinnerId | Vencedor nos pênaltis, à parte; só com placar empatado; nunca vira gol |
| WalkoverWinnerId | Para WO. O placar do WO vem das regras congeladas e conta em tudo (DP-07) |
| PublicReason | **Pub**, obrigatório (5 a 500) em correção, WO e anulação |
| PrivateNote | **Priv**, nunca publicada |
| RecordedAt | |

Resultado oficial: o último evento, se for `Confirmed`, `Corrected` ou `Walkover`. Anulação tira a partida da tabela.

### Punições (PROMPT 07+, DP-24)
- `MatchState.DoubleDefeat` (evento `DoubleDefeat`): os dois perdem 0 x 3 (sem pontos, 3 gols sofridos cada). Só fora do mata-mata.
- `MatchState.Forfeit` (evento `Forfeit`): anti-jogo, o infrator perde por 1 x 0.
- `PointPenalty`: pontos descontados da tabela (−3 por jogador na combinação), sempre com motivo público; revogada (nunca apagada) quando o resultado punido muda.
- Exclusão: os jogos restantes do jogador viram WO para os adversários (DP-07).

### MatchEvidence
**Priv** (DP-09). Foto do placar (PNG/JPEG/WebP validada pela assinatura e regravada em WebP sem EXIF, guardada no banco) ou link https da gravação. Retenção de 1 ano (`ExpiresAt`). Nunca publicada.

### MatchEvent
Fora do MVP (DP-11): autor do gol, assistências e cartões não são registrados. Artilharia = gols do placar.

### Announcement
Aviso do organizador no painel: título (3 a 80), texto puro (1 a 500), validade opcional (`ExpiresOn`, inclusiva), demonstração (nunca publicado).

### Chaveamento (Division.Bracket)
Gerado uma vez a partir da classificação final dos grupos (DP-22, `KnockoutSeeding`): classificados ordenados por posição e, na mesma posição, por campanha (DP-16); chave padrão (melhor x pior, BYEs para as melhores campanhas, DP-18) com troca para evitar o mesmo grupo na 1ª fase. `BracketProgress` resolve cada vaga (vencedor/perdedor de outro confronto) pelos resultados oficiais: agregado com prorrogação e, empatado, os pênaltis do jogo decisivo. Confrontos são agendados assim que os dois lados são conhecidos (o pior colocado manda o jogo de ida). Depois de gerado, resultados da fase de grupos ficam bloqueados; uma correção no mata-mata que muda quem avança só é aceita se o confronto seguinte ainda não tiver resultado.

**Mata-mata sem grupos (DP-23, `KnockoutStages`)**: a ordem do sorteio verificável define a 1ª fase. Com mais de 8 jogadores, cada fase é sorteada de novo (`SeasonDraw.Stage`, confrontos com prefixo `S{fase}-`), com BYE sorteado quando o número não é potência de 2; com 8 ou menos, a chave fica fixa até a final (com 3º lugar, se configurado).

**Derrota dupla no mata-mata (DP-27)**: o confronto não tem vencedor. Quando a fase inteira está decidida, `BracketProgress.MissingRepechages` cria a repescagem (`RP-{confronto}`, jogo único) entre os 2 melhores perdedores da fase, ordenados pela posição de origem; com só 1 perdedor elegível, ele avança direto. Os jogos ainda agendados de um confronto com derrota dupla são anulados com motivo.

### TitleRecord (append-only)
Pódio (1º, 2º, 3º) de cada divisão encerrada ou importada do histórico: campeonato, divisão, versão, categoria, peso (1 a 5 estrelas, DP-13), se teve final, origem (`Computed`, `Organizer` com motivo público, `Historical`). Reabrir a temporada revoga os registros com motivo público (`RevokedAt`, `RevokedReason`); nada é apagado.

### Season (campos do PROMPT 07)
`Category` (`Main`, `Cup`, `Friendly`: amistoso não dá título nem entra na carreira), `FinishedAt` (encerramento confirmado), `ArchivedAt` (arquivamento, só para campeonatos que não começaram). Divisão: `TitleWeight` (automático: divisão 1 = 5, divisão 2 = 4...).

### LeagueSettings
Linha única: mínimo de confrontos para rótulo de rivalidade (padrão 10) e mínimo de partidas para o ranking de aproveitamento (padrão 10). Marca: `LeagueName`, `Tagline`, `LogoAssetId` (imagem `LeagueLogo`, validada e regravada em `images/brand/`; ícone do site e do admin, cabeçalho e todas as artes) e `Instagram` (só o nome do perfil, `^[A-Za-z0-9._]{1,30}$`; artes, textos de compartilhar e rodapé do site). Publicados no manifesto como `league.logoPath` e `league.instagram`.

### RegulationVersion (PROMPT 09)
Regulamento em Markdown por campeonato, com `{{regras-do-motor}}` preenchido a partir da configuração. Rascunho editável até o fim das inscrições; congela junto com as regras; depois, cada mudança é uma nova versão pública com motivo; campeonato encerrado não muda.

### AuditEntry (PROMPT 09)
Escrito automaticamente em cada gravação (interceptor do EF): entidade, chave, ação e nomes dos campos alterados. Nunca guarda valores.

### SeasonDraw.Superseded (DP-25)
Sorteio confirmado e depois refeito pelo organizador antes de qualquer resultado; continua público e verificável.

## 8. Derivados (projeções)

| Projeção | Entrada | Saída |
|---|---|---|
| Standing | Resultados efetivos do grupo/fase + RuleSetVersion | Posição, P, J, V, E, D, GP, GC, SG, aproveitamento, critério de desempate aplicado |
| PlayerStatistics | Resultados efetivos | Por escopo: temporada, carreira, versão do jogo, competição, plataforma |
| HeadToHead | Resultados efetivos por par | Totais, sequência, maior goleada, placares frequentes, rótulo com critério e números (mínimo padrão 5) |
| Record | Resultados efetivos | Maior goleada, sequências de vitórias/invencibilidade/jejum |
| TitleRecord | Encerramento confirmado | Campeão, vice, pódio por divisão, categoria |
| Achievement | Encerramento | Prêmios configurados (artilheiro, melhor defesa, melhor campanha) |
| HallOfFame | TitleRecord + PlayerStatistics | Rankings da PRD §11 com temporadas que compõem cada total |

Implementado no PROMPT 06: `StatsCalculator` (motor puro) calcula `PlayerStatistics`, `Record` e os destaques (artilheiro, melhor defesa, melhor campanha, mais vitórias, mais jogos, sequências, maior goleada) a partir dos resultados oficiais, sem nada gravado. Regras: todas as partidas oficiais contam, mata-mata incluído (DP-12); pontos pela regra congelada de cada campeonato; pênaltis = empate (DP-08); WO conta (DP-07); artilharia = gols do placar (DP-11); jejum = jogos sem vencer; a ordem das sequências é a do primeiro lançamento do resultado (correções não mudam a posição). Empates nos destaques mostram todos os empatados.

## 9. Publicação e auditoria

| Entidade | Notas |
|---|---|
| PublicationOutbox | Itens a publicar gravados na mesma transação; processados pelo publisher |
| PublicationLog (append-only) | Arquivo, hash, versão, data, sucesso/erro |
| AuditLog (append-only) | Ação crítica, entidade, antes/depois, motivo público, motivo privado, data |
| Asset | Arquivos enviados: Id, Kind, ContentType fixo, SHA-256, dimensões, IsPublic |

## 9.1 Escrita pública (MVP 2, ADR-007)

| Entidade | Notas |
|---|---|
| Invite | Convite assinado: **capitão** (Clubs: inscrição, dados do time, escudo, link de jogadores, check-in e resultado), **jogador** (só inscrição) ou **participante** (1x1 e Ultimate Team: check-in e resultado). Validade de 1 h a 30 dias, 1 a 100 usos, revogação. `ParentId` liga o link de jogadores ao convite do capitão que o criou (revogar o pai revoga os filhos; o filho nunca dura mais que o pai). `TeamId` é o competidor (time no Clubs, participante nos demais), sem chave estrangeira. O token assinado não é guardado; só o registro |
| InboxItem | Envio buscado do Worker com o mesmo Id: tipo, convite, dados validados de novo (jsonb), imagem regravada (privada), status Pending/Approved/Rejected, motivo da recusa. Recusado na revalidação fica sem dados e sem imagem. Nunca entra em read model; só a aprovação muda o campeonato. M8: `MatchId` (check-in e resultado), `Automatic` (aplicado sem o organizador: check-in na janela, link de jogadores, placares iguais dos dois lados) e `ReportedAt` (decisão já devolvida ao Worker como recibo) |
| MatchCheckIn | M8 (D18): presença de um competidor numa partida, feita pelo link dentro da janela (abre `CheckInMinutes` antes do horário e fecha no fim da tolerância). Única por partida e competidor. Só informa o WO pendente; quem confirma o WO é o organizador |

## 10. Invariantes transversais

1. Nada com `IsDemo` ou `IsTest` entra em read model público.
2. Campos **Priv** nunca entram em DTO de publicação (lista positiva por contrato).
3. Toda mutação após congelamento ou confirmação gera `AuditLog` com motivo público.
4. Motor e algoritmo de sorteio não fazem I/O nem leem relógio; recebem tudo por parâmetro.
5. Datas em UTC; exibição no fuso da temporada.
6. Estrelas sempre em décimos inteiros.
