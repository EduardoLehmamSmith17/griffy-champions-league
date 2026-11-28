# ADR-004 — Monorepo pnpm + solução .NET e política de versões

- **Status:** Aceito (PRD v1.1, seção 15)
- **Data:** 27/11/2026
- **Decisões relacionadas:** D3, D10

## Decisão

### Estrutura do repositório

```
/
├─ apps/
│  ├─ admin/            React + Vite (local)
│  ├─ public/           React + Vite (Cloudflare Pages)
│  └─ e2e/              Playwright
├─ packages/
│  ├─ ui/               Design system Griffy
│  └─ contracts/        Schemas dos read models, verificador de sorteio, vetores de teste
├─ src/
│  ├─ Griffy.Domain/          Entidades + motor puro + algoritmo de sorteio
│  ├─ Griffy.Application/     Casos de uso
│  ├─ Griffy.Infrastructure/  EF Core, storage, imagens
│  └─ Griffy.Api/             ASP.NET Core
├─ tests/
│  ├─ Griffy.Domain.Tests/
│  ├─ Griffy.Api.Tests/
│  └─ Griffy.IntegrationTests/
├─ docs/
├─ global.json  .nvmrc  package.json (packageManager)  pnpm-workspace.yaml
├─ nuget.config  Directory.Build.props  Directory.Packages.props
└─ docker-compose.yml
```

Nomes finais de projetos .NET podem ser ajustados no PROMPT 01; a separação Domain/Application/Infrastructure/Api é fixa.

### Stack

Conforme tabela do PRD §15: React + TypeScript + Vite, Tailwind + shadcn/ui, Lucide + Framer Motion, Recharts, TanStack Query + Router, ASP.NET Core .NET 11, EF Core + Npgsql, AWSSDK.S3, xUnit + FluentAssertions + NSubstitute + Testcontainers, Vitest + Testing Library, Playwright, Docker Compose, GitHub Actions.

Ponto de atenção: confirmar no PROMPT 01 a licença vigente de cada biblioteca (D3 exige open source / gratuito). Ex.: verificar se FluentAssertions na versão mais recente mantém licença compatível com uso gratuito; se não, usar alternativa (ex.: Shouldly ou asserts do xUnit).

### Política de versões

- Sempre a versão **estável** mais recente: .NET 11 (SDK 11.0.100), Node.js 26 LTS, pnpm 12, PostgreSQL com tag explícita.
- Proibido preview, RC, alpha ou Node "Current" não-LTS.
- Versões fixadas: `global.json` (com `rollForward: latestFeature`), `.nvmrc`, `engines` e `packageManager`, `Directory.Packages.props` (Central Package Management), tags Docker explícitas.
- `nuget.config` próprio com `<clear/>` e somente nuget.org (a máquina tem mapeamentos de outros projetos).
- Lockfiles versionados: `pnpm-lock.yaml` e `packages.lock.json` (restore em modo travado no CI).
- Atualização deliberada via Dependabot; majors só com build e testes verdes.

## Ajustes na implementação (PROMPT 01, 28/11/2026)

- **TypeScript 6.0.3**, não 7.0: o typescript-eslint 8.74 aceita só `typescript <6.1`. Subir para 7.x quando o typescript-eslint suportar.
- **Shouldly** no lugar de FluentAssertions: FluentAssertions 8 tem licença comercial, o que conflita com D3.
- **xUnit v3 com Microsoft.Testing.Platform**: `global.json` define `test.runner`, e os testes rodam com `dotnet test --solution`.
- **Solução em `.slnx`**: é o formato padrão do .NET 11.
- **PostgreSQL 19.0** (`postgres:19.0-alpine3.24`). O projeto no Neon deve ser criado em 19, porque o padrão do Neon ainda é 18.
- **Dependências npm**: o pnpm exige 24 h de publicação (`minimumReleaseAge`), aplica `strictDepBuilds` e `engineStrict`. O primeiro install recusou eslint 10.16.0 e lucide-react 1.82.0, ambos com menos de um dia, e o projeto ficou com 10.15.0 e 1.81.0.
- **Imagens (PROMPT 02)**: SkiaSharp 4.x (MIT), com `SkiaSharp.NativeAssets.Linux.NoDependencies` para o CI no Linux; no Windows os binários vêm no próprio pacote. O ImageSharp 4 foi descartado porque o build exige uma chave de licença da Six Labors (`No Six Labors license found`), mesmo em projeto open source, o que conflita com D3. O decoder do Skia só recebe arquivos que já passaram pela checagem de assinatura (PNG, JPEG ou WebP).
- **gitleaks no CI**: binário oficial com SHA-256 conferido, em vez da action.

## Consequências

- Um único CI cobre .NET e frontends.
- `packages/contracts` é o ponto de acoplamento entre backend e site público; mudanças de contrato exigem teste de contrato nos dois lados.
