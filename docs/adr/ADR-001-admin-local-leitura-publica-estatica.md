# ADR-001 — Admin local, banco no Neon, leitura pública estática

- **Status:** Aceito (PRD v1.1, seção 15)
- **Data:** 27/11/2026
- **Decisões relacionadas:** D2, D3, D9, D10

## Contexto

O organizador é o único administrador (D9). O site público precisa existir desde o MVP, sem login, refletindo automaticamente o que o organizador faz (D2). O custo deve ser zero, sem serviço pago obrigatório (D3). A segurança é inegociável (D10). Hospedar uma API .NET gratuitamente na nuvem implica hibernação (cold start de 30–60 s) e disco efêmero.

## Decisão

1. A administração roda **somente na máquina do organizador**: API ASP.NET Core .NET 11 em `127.0.0.1` + `apps/admin` (React/Vite). Não existe tela ou endpoint administrativo na internet.
2. O **banco oficial é PostgreSQL no Neon** (plano Free). O admin local grava direto nele via TLS; os dados não dependem do computador do organizador.
3. Após cada ação que muda dado público, a API gera **read models JSON** e os envia ao **Cloudflare R2** (bucket público somente leitura). Imagens também ficam no R2.
4. O **site público** é um app React estático no **Cloudflare Pages** que lê os JSONs. Não acessa o banco, não tem segredos nem login.
5. **Backup**: GitHub Actions agendado executa `pg_dump` e guarda em bucket R2 privado; exportação manual no admin.
6. Desenvolvimento e testes usam Postgres em Docker; publicação em desenvolvimento grava em pasta local (storage S3-compatível abstraído).

## Alternativas consideradas

| Alternativa | Motivo da rejeição |
|---|---|
| Supabase como banco principal | Projetos gratuitos pausados após 7 dias de baixa atividade |
| API .NET em Render/Koyeb gratuitos | Hibernação com cold start e disco efêmero; superfície administrativa exposta |
| Postgres gratuito do Render | Instância gratuita expira |
| Banco local na máquina do organizador | Dados dependeriam de um único computador; backup frágil |

## Consequências

**Positivas**
- Custo zero dentro dos limites vigentes (ver `docs/architecture.md`, seção 6).
- Superfície de ataque mínima: nada administrativo exposto; site estático atrás da borda da Cloudflare.
- Site público rápido, sem cold start e independente do PC do organizador.
- Read models reconstruíveis permitem republicação total a qualquer momento.

**Negativas / limitações aceitas**
- Administração só a partir de máquina com ambiente local instalado.
- Atualização do site depende de a publicação ter sido executada; falhas ficam visíveis no admin (outbox) e podem ser reenviadas.
- O admin depende da disponibilidade do Neon; cota esgotada suspende gravação até o mês seguinte.
- A latência admin → Neon depende da região escolhida (proposta: região mais próxima do Brasil disponível no Neon; confirmar no PROMPT 01).
