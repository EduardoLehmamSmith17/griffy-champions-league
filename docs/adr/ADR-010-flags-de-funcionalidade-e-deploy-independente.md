# ADR-010 — Flags de funcionalidade e deploy independente

- **Status:** Aceito em 03/12/2026 (MVP 3, E0)
- **Decisões relacionadas:** D27; ADR-001

## Contexto

O MVP 3 entra em produção aos poucos. O código novo precisa subir desligado e ser ligado depois, sem quebrar o
site público de produção durante a transição.

## Decisão

- Flags na configuração da API (seção `Features`, por exemplo `Features:Events`), em appsettings, user-secrets ou
  variável de ambiente. Produção: tudo desligado por padrão. Desenvolvimento: ligadas no
  `appsettings.Development.json`.
- Só nomes conhecidos pelo código valem (`FeatureFlags.Known`); nomes desconhecidos são ignorados.
- O **admin** lê as flags em `/api/health` (menu e telas aparecem só com a flag ligada); a **API** responde 404 nas
  rotas de uma funcionalidade desligada; o **site público** lê `features` no `manifest.json` (campo opcional:
  ausente = tudo desligado).
- Schema sempre aditivo e contratos versionados; site, Worker e banco seguem com pipelines independentes.

## Consequências

- Ligar uma funcionalidade = mudar a configuração e republicar; desligar é imediato e sem migration.
- Cada flag nova entra em `FeatureFlags.Known`, no tipo `FeatureFlag` de `packages/contracts` e nos testes.
