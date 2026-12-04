# ADR-009 — Regras de participação e garantia no banco

- **Status:** Aceito em 03/12/2026 (implementado no E2)
- **Decisões relacionadas:** D21; ADR-008

## Contexto

Com vários campeonatos ao mesmo tempo, a mesma pessoa não pode jogar duas competições da mesma modalidade, nem ter
dois competidores no mesmo campeonato, nem dois times de Pro Clubs na mesma competição (R1–R3). Validar só na
aplicação não basta: duas inscrições simultâneas podem passar ao mesmo tempo (R9).

## Decisão

- **Categoria de participação = modalidade** (Clubes reais, Ultimate Team, Pro Clubs).
- **Ativo** = da inscrição confirmada até o encerramento da competição **ou a eliminação** (decisão do organizador
  em 03/12/2026: eliminado fica liberado por padrão; cada competição pode optar por manter ativo até o encerramento).
  Classificado para uma final continua ativo até a final terminar (R4).
- Validação única no domínio, chamada em todos os pontos de entrada (inscrição manual, link, sorteio, distribuição,
  transferência, classificação, fila) com mensagem que diz a regra e a competição em conflito.
- Garantia no banco: tabela de **participações ativas** (pessoa, categoria, competição) mantida na mesma transação,
  com índice único parcial por (pessoa, categoria) enquanto ativa e por (pessoa, competição); Pro Clubs entra pelas
  pessoas do elenco.

## Como ficou no E2

- Tabela `participation_claims` com chave (pessoa, competição) e índice único (pessoa, modalidade). Duas operações
  ao mesmo tempo: a segunda bate no índice e recebe 409 com a mensagem da R1.
- "Inscrição confirmada" = inscrição salva no campeonato ou aprovada na fila, em qualquer status do campeonato.
  Campeonatos de demonstração, arquivados e encerrados não seguram ninguém.
- Eliminado = fora do mata-mata (não se classificou) ou perdeu confronto decidido sem nada mais a jogar (3º lugar e
  repescagem contam como algo a jogar). Sem mata-mata ninguém é eliminado antes do fim.
- As linhas são preenchidas aos poucos: campeonatos antigos não ganham linhas até alguém mexer neles; a checagem da
  aplicação lê as inscrições de verdade, então a regra vale desde o primeiro dia.
- R6: EA ID, PSN, Xbox e Nintendo únicos (sem diferenciar maiúsculas); o link reaproveita o cadastro que já tem o
  identificador. Duplicidade (mesmo identificador, nome parecido ou mesmo nome completo) aparece em Participantes;
  unificar só absorve cadastro sem histórico (partidas, títulos, elencos, campeonato congelado) e é auditado.
- R4 chega com as finais (E4).

## Consequências

- Testes de corrida com duas inscrições simultâneas (uma falha com a mensagem da regra).
- A unificação manual de cadastros duplicados (R6) é auditada e revalida R1–R3.
