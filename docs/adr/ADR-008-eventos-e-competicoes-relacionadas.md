# ADR-008 — Eventos e competições relacionadas

- **Status:** Aceito em 03/12/2026 (MVP 3, E1)
- **Decisões relacionadas:** D20, D21, D24; ADR-002, ADR-006

## Contexto

Até o MVP 2 cada campeonato vive sozinho. O MVP 3 precisa de vários campeonatos ao mesmo tempo (chaves paralelas,
final alimentada por classificação, divisões, eventos mistos por modalidade) sem misturar tabela, jogos,
estatísticas, regulamento e sorteio de cada um.

## Decisão

- Novo agregado **Evento** (`LeagueEvent`, tabela `events`): nome, descrição, criação e arquivamento. Período,
  modalidades e tipo são **derivados** das competições, nunca gravados.
- Todo campeonato (`Season`) pertence a **exatamente um** evento (`EventId`, chave estrangeira obrigatória) e tem um
  **papel**: Principal, Paralela, Divisão ou Final.
- **Evento avulso = mesmo id do campeonato.** A migration cria um evento avulso para cada campeonato existente com o
  mesmo id, nome, data de criação e arquivamento; nada mais muda. Todo campeonato novo ganha o seu evento avulso no
  mesmo `SaveChanges` (regra no `GriffyDbContext`, vale para qualquer ponto que cria campeonato).
- Papel: sozinho no evento → Principal; com outros → Paralela, Divisão (série) ou Final (E4). Um evento esvaziado
  por uma movimentação é removido (nunca guardou dados).
- Resultados, classificação e estatísticas **continuam por campeonato**; o evento só agrupa (ADR-002 intacto).
- Tudo atrás da flag `events` (ADR-010): rotas `/api/events` respondem 404 e `events.json` não é publicado com a
  flag desligada.

## Como ficou no E4 (03/12/2026)

- **Final**: uma por evento (`Role = Final`). As regras de classificação (`Season.Qualification`, JSON) dizem
  quantos de cada chave, quantos melhores entre chaves, os critérios normalizados e a regra de conflito de clubes.
  As vagas são **derivadas** (resolvedor puro no domínio) das chaves encerradas e das decisões públicas
  (`final_decisions`: desistência e vencedor de jogo classificatório, revogáveis, nunca apagadas). O serviço grava
  as vagas preenchidas como inscrições da final (R4) e marca `QualificationComplete`; congelar exige vagas completas.
- **Séries**: `Role = Division` com `DivisionLevel` (1 = Série A); o evento guarda `Promotion`/`Relegation`. A
  próxima edição é um evento novo, criado pela mesma clonagem das chaves paralelas, com as inscrições já movidas.
- O sorteio de clube novo para finalistas em conflito usa a mesma tabela e o mesmo ciclo da distribuição
  (`event_distributions`, algoritmo `griffy-clubs/1`, ADR-003).

## Como ficou no E5 (03/12/2026)

- `events.json` passou a levar o nível das séries, acesso e rebaixamento e as vagas públicas da final (com as
  decisões). Situação, período, modalidades e plataformas do evento continuam derivados no site a partir de
  `seasons.json` e `matches.json`, nunca gravados.

## Alternativas

- `EventId` opcional (sem evento = avulso): menos linhas, mas dois caminhos de código para sempre e contradiz D20
  ("todo campeonato existente vira um evento avulso").
- Tipo de evento gravado: duplicaria a verdade e poderia divergir das competições.

## Consequências

- Contrato público novo `events.json` (versão 1) e campos opcionais; o site antigo continua funcionando.
- Atenção de vocabulário: "Tipo de evento" do MVP 2 (longo ou tiro curto) é a agenda de **um campeonato**; "Evento"
  do MVP 3 é o agrupador. Na interface o agrupador aparece como "Evento" e o outro como "Agenda".
