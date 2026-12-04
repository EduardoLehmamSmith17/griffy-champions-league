# Griffy Champions League

Hub de campeonatos de EA SPORTS FC entre amigos: gestão, sorteios verificáveis, estatísticas, rivalidades, Hall da Fama e artes.

- **Administração só local:** API ASP.NET Core .NET 11 em `127.0.0.1` + admin React. Exige token local, valida o Host e só aceita CORS do próprio admin.
- **Site público estático:** Cloudflare Pages, lendo os JSONs publicados (pasta local em desenvolvimento, R2 em produção).
- **Banco:** PostgreSQL (Docker em desenvolvimento, Neon em produção).

## Funcionalidades até agora

| Área | O que já existe |
|---|---|
| Catálogo | Versões do jogo, plataformas e grupos de crossplay (FC 27: PS5 + Xbox Series X\|S + PC), clubes com estrelas por versão, importação de CSV com prévia, upload seguro de escudos |
| Participantes | Cadastro com dados privados, identidades de plataforma publicadas só com consentimento, foto |
| Campeonatos | Divisões, regras do motor (pontuação, desempates, WO), inscrições com a plataforma do cadastro do jogador, exceções de plataforma com motivo público, validação de viabilidade com total de jogos explicado, congelamento com hash (direto do rascunho ou depois das inscrições abertas no site), escolha dos clubes do sorteio, valor de inscrição e premiação (campeão 50%, vice 30%, administração 20%), modelos e clonagem |
| Motor | Classificação com desempates (mini-tabela), turno/returno com BYE, grupos por plataforma, mata-mata com BYE, final única e 3º lugar, pool de clubes por estrelas |
| Sorteio | Commit-reveal verificável (`griffy-draw/1`), modo apresentação em tela cheia, modo teste, verificador público no navegador |
| Jogos e resultados | Calendário gerado do sorteio (ou pontos corridos) com prazos, lançamento de placar com leitor por foto, correção com motivo público, WO que conta em tudo, anulação, evidências privadas (foto por 1 ano, vídeo por link), classificação derivada |
| Painel e estatísticas | Painel do campeonato atual (resumo, destaques, últimos e próximos jogos, avisos), estatísticas por temporada, carreira e versão do jogo, recordes (maior goleada, sequências, invencibilidade, jejum), perfil do jogador |
| Mata-mata e encerramento | Mata-mata gerado da classificação dos grupos (1º x 2º cruzado) ou direto, sem grupos (novo sorteio a cada fase até as quartas, BYE sorteado), ida e volta, prorrogação e pênaltis, avanço automático, encerramento com pódio proposto pelo sistema e confirmado pelo organizador, reabertura auditada |
| Hall da Fama e rivalidades | Rankings históricos somando todas as versões (títulos com peso por estrelas), pódios, importação de títulos antigos por CSV, rivalidades com rótulos transparentes (freguesia a partir de 70% das vitórias, mínimo configurável de confrontos) |
| Site público | Início com o último campeão e o painel, Campeonato atual (com árvore do mata-mata), Tabelas, Jogos, Jogadores (com perfil), Rivalidades, Hall da Fama, Regulamento e Transparência; com a flag de eventos, Eventos, Ao vivo, páginas de evento, competição e partida e "Seguir" sem login |
| Punições e sorteio | Derrota dupla (0 x 3 e −3 pontos; no mata-mata, os dois saem e há repescagem dos 2 melhores perdedores), anti-jogo e 4ª queda de conexão (derrota por 1 x 0), exclusão de jogador, refazer sorteio só pelo admin antes do 1º resultado |
| Artes e links | Visão geral do campeonato, próximos jogos e resultados da rodada, alerta de prazo, pré-jogo, resultado, tabela, artilharia, defesa menos vazada, rivalidade, campeão e sorteio em 1080×1080, 1080×1920 e 1200×630, só com dados confirmados; pré-visualização de link por página |
| Marca | Nome, frase, logo da liga (ícone do site e do admin, cabeçalho e todas as artes) e Instagram (artes, textos e rodapé do site) |
| Compartilhar | Texto pronto e editável para cada arte (sem IA, gerado dos dados confirmados), botão Compartilhar (WhatsApp, Instagram e outros apps do aparelho), link do WhatsApp, copiar texto e baixar imagem |
| Regulamento e operação | Regulamento versionado com as regras do motor preenchidas, exportação em PDF, marca da liga, auditoria de tudo, backup e restauração validada |
| Segurança e usabilidade | Telas responsivas (celular a monitor grande), foto e escudo em todas as listas, arquivar em vez de excluir (inclusive participantes, que somem das listas e continuam no histórico), limite de requisições na API, CSP restritiva no site, auditoria automática (CodeQL, revisão de dependências, OWASP ZAP, gitleaks), monitor de disponibilidade |
| Ferramentas | Leitor de placar por foto (beta, OCR local, dentro do lançamento de resultado) |
| MVP 2 (branch `mvp2`, pronto para o ensaio de release) | Modalidades: Clubes reais, Ultimate Team (time UT por versão com escudo, sorteio sem clubes, restrições de elenco, print do elenco privado) e Clubs (times com escudo e sigla, elencos com capitão e vice, prazo de inscrição e janela de transferências, página pública do time, súmula opcional com artilharia, assistências, craque, goleiro menos vazado e seleção do campeonato). Evento longo ou tiro curto, horário por partida, WO pendente confirmado em um clique, grade automática do tiro curto, calendários `.ics` e mensagem pronta no WhatsApp. Escrita pública segura: links do capitão, de jogadores e de participante (convites assinados, Turnstile, limites, fila isolada e aprovação do organizador, com recibo para quem enviou), check-in 60 min antes e resultado enviado pelos dois lados (iguais valem na hora, divergentes vão para a fila). Hall da Fama geral e por modalidade, títulos do Clubs creditados a cada jogador que jogou e perfis com 1x1, Clubs e total. Sem deploy ainda ([CHANGELOG](CHANGELOG.md)) |
| MVP 3 (mesma branch, atrás da flag `Features:Events`) | Eventos (avulso, paralelas, paralelas com final, séries com acesso e rebaixamento, misto por modalidade), regras de participação R1–R9 garantidas no banco, identidade única e unificação de duplicados, distribuição verificável entre paralelas (sorteio ou zigue-zague, por plataforma) e pool de clubes do evento, finais com vagas automáticas e substituição pública, site por eventos com "Ao vivo" e "Seguir" sem login, Rankings com Griffy Rating (Elo por categoria), monitor dos limites gratuitos, LGPD (exportar e anonimizar, retenção de 180 dias, página Privacidade) e aviso de nomes sinalizados |

## Começando

Veja [docs/setup-local.md](docs/setup-local.md). Resumo:

```powershell
pnpm setup        # 1ª vez: gera .env e user-secrets (token local, conexão)
pnpm install      # 1ª vez ou quando mudarem dependências
pnpm db:up        # banco (Docker)
pnpm api          # API (ou F5 no Visual Studio, perfil Development)
pnpm dev          # admin + site (terminal do VS Code)
```

O admin detecta o token local sozinho em desenvolvimento: não precisa colar nada.

- Admin: http://localhost:5173
- Site: http://localhost:5174

## Qualidade

```powershell
dotnet build GriffyChampionsLeague.slnx
dotnet test --solution GriffyChampionsLeague.slnx
pnpm lint
pnpm typecheck
pnpm test
pnpm build
pnpm test:e2e
```

O CI roda tudo isso, além de auditoria de dependências e gitleaks, em toda PR e toda semana. O workflow **Security** soma CodeQL, revisão de dependências e OWASP ZAP. A branch `main` só aceita PR com CI verde.

## Documentação

- [PRD](docs/PRD.md): fonte da verdade do produto
- [Arquitetura](docs/architecture.md) e [ADRs](docs/adr/README.md)
- [Modelo de domínio](docs/domain-model.md)
- [Roadmap e decisões pendentes](docs/roadmap.md)
- [Setup local](docs/setup-local.md)
- [Publicação em produção (Neon, R2, Pages)](docs/deploy.md)
- [Política de segurança](SECURITY.md)
- [Changelog](CHANGELOG.md)
- [Roteiro de teste das duas visões](docs/roteiro-de-teste.md)
- MVP 2 e MVP 3 (modalidades, times, links, eventos, finais, rankings): em desenvolvimento na
  branch `mvp2`, isolada da produção até o release ([staging](docs/deploy.md#11-staging-do-mvp-2-branch-mvp2-d19))

## Estrutura

```
apps/admin          Admin local (React + Vite)
apps/public         Site público (React + Vite, Cloudflare Pages)
apps/e2e            Testes E2E (Playwright)
apps/inbox-worker   Worker da escrita pública (MVP 2, ADR-007): convites, fila no D1 e quarentena privada
packages/ui         Design system Griffy (componentes compartilhados)
packages/contracts  Contratos dos JSONs públicos, mensagens, formatação, verificador do sorteio, vetores de teste
tools/              Scripts (setup local, backup, restauração, migração de produção, servidor estático para varredura) e plugins Vite
src/                Solução .NET (Domain com o motor puro, Application, Infrastructure, Api)
tests/              Testes .NET (xUnit v3, Testcontainers)
```

## Segurança

Nenhum segredo vai para o repositório: os segredos ficam em user-secrets e `.env` local, e os dados e logs locais em `.data/`, ambos no `.gitignore`. Regras completas no PRD §16 e em [docs/architecture.md](docs/architecture.md). Para reportar uma vulnerabilidade, veja [SECURITY.md](SECURITY.md).
