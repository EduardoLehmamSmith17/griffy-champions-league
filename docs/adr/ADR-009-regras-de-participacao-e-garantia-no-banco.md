# ADR-009 — Regras de participação e garantia no banco

- **Status:** Proposto em 03/12/2026 (implementação no E2)
- **Decisões relacionadas:** D21; ADR-008

## Contexto

Com vários campeonatos ao mesmo tempo, a mesma pessoa não pode jogar duas competições da mesma modalidade, nem ter
dois competidores no mesmo campeonato, nem dois times de Pro Clubs na mesma competição (R1–R3). Validar só na
aplicação não basta: duas inscrições simultâneas podem passar ao mesmo tempo (R9).

## Decisão (proposta)

- **Categoria de participação = modalidade** (Clubes reais, Ultimate Team, Pro Clubs).
- **Ativo** = da inscrição confirmada até o encerramento da competição **ou a eliminação** (decisão do organizador
  em 03/12/2026: eliminado fica liberado por padrão; cada competição pode optar por manter ativo até o encerramento).
  Classificado para uma final continua ativo até a final terminar (R4).
- Validação única no domínio, chamada em todos os pontos de entrada (inscrição manual, link, sorteio, distribuição,
  transferência, classificação, fila) com mensagem que diz a regra e a competição em conflito.
- Garantia no banco: tabela de **participações ativas** (pessoa, categoria, competição) mantida na mesma transação,
  com índice único parcial por (pessoa, categoria) enquanto ativa e por (pessoa, competição); Pro Clubs entra pelas
  pessoas do elenco.

## Consequências

- Testes de corrida com duas inscrições simultâneas (uma falha com a mensagem da regra).
- A unificação manual de cadastros duplicados (R6) é auditada e revalida R1–R3.
