# ADR-006 — Modalidades e competidor genérico

- **Status:** Aceito (implementado nos prompts M1 e M2 do MVP 2, 02/12/2026)
- **Data:** 02/12/2026
- **Decisões relacionadas:** D12, D13, D14, D19; ADR-002, ADR-003

## Contexto

Hoje o competidor de todo campeonato é um **participante** (pessoa) jogando com um clube real sorteado. O MVP 2
(`docs/mvp2/ROTEIRO-MVP2.md`) acrescenta duas modalidades:

- **Ultimate Team (D13):** o competidor continua sendo o participante, mas com o time UT dele naquela versão do jogo
  (nome e escudo) e sem etapa de clubes no sorteio.
- **Clubs / Pro Clubs (D14):** o competidor é um **time** com elenco de vários participantes, capitão e vice.

O motor (formatos, desempates, classificação), o sorteio verificável (ADR-003) e os resultados como eventos imutáveis
(ADR-002) devem servir às três modalidades sem cópia de código. Os campeonatos existentes não podem mudar.

## Decisão (proposta)

- O campeonato ganha o campo **`Modality`**: `RealClubs` (padrão e valor de todos os campeonatos existentes),
  `UltimateTeam` e `Clubs`. `Rush` fica reservado e não é aceito até existir decisão.
- Introduzir o **competidor** como conceito do domínio: um identificador estável mais o tipo (`Participant` ou
  `Team`). Inscrições, sorteio, partidas, classificação, estatísticas, Hall da Fama e publicação passam a falar em
  competidor. Em "Clubes reais" e "Ultimate Team" o competidor é o próprio participante; em "Clubs", o time.
- O **motor continua puro** e recebe apenas identificadores de competidor; ele não sabe a modalidade. O que muda por
  modalidade fica nas camadas de aplicação e publicação: identidade exibida (clube sorteado, time UT ou escudo do
  time) e se há etapa de clubes no sorteio.
- **Migration aditiva:** coluna `Modality` com valor padrão `RealClubs`; o identificador de competidor dos dados
  existentes é o próprio id do participante, então nenhum resultado, hash de regras ou sorteio publicado muda.
  Um teste de integração compara classificação, estatísticas e Hall da Fama antes e depois da migration.
- **Contratos públicos compatíveis:** campos novos são opcionais; o site público de produção continua lendo os
  dados antigos sem mudança (mesmo padrão de `PublicDivision.Prize`).

## Alternativas consideradas

1. **Tabelas e motor separados por modalidade:** isolamento total, mas duplicaria sorteio, desempates e
   estatísticas. Rejeitada.
2. **Time de um jogador só para todas as modalidades:** uniformiza, mas obriga a migrar todos os dados atuais para
   "times" e muda identificadores publicados. Rejeitada pelo risco sobre a produção.

## Consequências

- M1 é só fundação: nenhuma tela de UT ou Clubs, apenas o campo, o competidor e a compatibilidade garantida por teste.
- Rankings e Hall da Fama precisam de filtro por modalidade (1x1 e Clubs não se misturam sem o organizador pedir).
- A detalhar no M1: nomes finais dos tipos, índices e o formato do identificador de competidor no JSON público.

## Implementação (M1, M2 e M4)

- Tipos: `Modality` (`RealClubs = 0`, `UltimateTeam = 1`, `Clubs = 2`), `CompetitorKind` e `Competitor` em
  `Griffy.Domain.Competition`. `Modalities.UsesCatalogClubs()` concentra a pergunta "esta modalidade usa clubes do
  catálogo?" (só Clubes reais).
- Identificador de competidor no JSON público: continua sendo o `participantId` em Clubes reais e Ultimate Team. No
  Clubs (M4) o mesmo campo carrega o **id do time** (`Registration.ParticipantId`, `Match.HomeId/AwayId` e as linhas
  da classificação), sem chave estrangeira para participantes; `teams.json` publica nome, sigla, escudo e elenco.
- `Competitors` (Application) resolve nome e imagem de qualquer competidor (jogador ou time), usado por sorteio,
  calendário, artes, encerramento e publicação.
- Identidade exibida: `UltimateTeamIndex` resolve (participante, versão) para nome e escudo do time UT e ocupa o
  lugar do clube nos DTOs de partida, nos inscritos publicados e nos chips de jogador.
- Compatibilidade: `modality` e `squadRules` saem do JSON quando nulos (Clubes reais) e o snapshot congelado de
  Clubes reais mantém as chaves do MVP 1.
