# Griffy Champions League

Hub de campeonatos de EA SPORTS FC entre amigos: gestão, sorteios verificáveis, estatísticas, rivalidades, Hall da Fama e artes.

- Administração somente local (API ASP.NET Core .NET 11 em 127.0.0.1 + admin React).
- Banco oficial PostgreSQL no Neon; site público estático no Cloudflare Pages lendo JSONs publicados no R2.

## Documentação

- [PRD](docs/PRD.md) — fonte da verdade do produto
- [Arquitetura](docs/architecture.md) e [ADRs](docs/adr/README.md)
- [Modelo de domínio](docs/domain-model.md)
- [Roadmap e decisões pendentes](docs/roadmap.md)
- [Setup local](docs/setup-local.md)

## Estrutura

```
apps/admin        Admin local (React + Vite)
apps/public       Site público (React + Vite, Cloudflare Pages)
apps/e2e          Testes E2E (Playwright)
packages/ui       Design system Griffy
packages/contracts  Contratos dos JSONs públicos
src/              Solução .NET (Domain, Application, Infrastructure, Api)
tests/            Testes .NET (xUnit v3, Testcontainers)
```
