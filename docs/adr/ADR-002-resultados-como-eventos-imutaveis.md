# ADR-002 — Resultados como eventos imutáveis e derivados reconstruíveis

- **Status:** Aceito (PRD v1.1, seções 8 e 15)
- **Data:** 27/11/2026
- **Decisões relacionadas:** D7, D11

## Contexto

O PRD exige que resultados sejam registrados como eventos imutáveis, que classificação, artilharia e estatísticas sejam sempre derivadas e que correções tenham trilha de auditoria pública (valor anterior, novo, data, motivo). Cópias manuais de tabelas são proibidas.

## Decisão

1. Cada mudança no resultado de uma partida gera uma linha append-only em `MatchResultEvent` com tipo (`Reported`, `Confirmed`, `Corrected`, `WalkoverApplied`, `Voided`, `Disputed`), placar, eventos opcionais, motivo público, motivo privado opcional, autor e timestamp UTC. Nenhum `UPDATE` ou `DELETE` nessa tabela (garantido no repositório e por permissão do usuário de banco da aplicação, quando viável).
2. O **resultado efetivo** de uma partida é derivado da sequência de eventos. Só resultados oficiais (confirmado, corrigido ou WO, e não anulado) alimentam derivados.
3. O cálculo de classificação, estatísticas, H2H, recordes e Hall da Fama vive no **motor puro** (`Griffy.Domain`), recebendo resultados efetivos e configuração congelada.
4. Projeções persistidas são **cache** reconstruível. Existe um comando "reconstruir tudo"; um teste garante que reconstrução total = estado incremental.
5. Confirmação/correção, atualização de projeções e registro na outbox de publicação ocorrem na **mesma transação**.
6. Não é adotado event sourcing completo para todas as entidades: cadastros (participantes, clubes, configuração em rascunho) usam CRUD com auditoria. Apenas fatos esportivos e de credibilidade são append-only.

## Alternativas consideradas

- **Event sourcing completo com event store dedicado:** complexidade desproporcional ao volume (centenas de partidas/ano).
- **Tabela de partida com placar mutável + log de auditoria:** risco de divergência entre placar e log; enfraquece D7.

## Consequências

- Correções e anulações recalculam tudo de forma determinística.
- Histórico público de correções sai direto dos eventos.
- Recalcular a temporada inteira a cada confirmação é aceitável para o volume esperado; otimização incremental só com medição.
