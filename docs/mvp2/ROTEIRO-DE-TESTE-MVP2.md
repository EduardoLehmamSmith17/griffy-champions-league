# Roteiro de teste do MVP 2 (antes do release)

Bateria de testes do organizador antes de publicar o MVP 2 no R2 de produção. Cobre M0 a M10 de
[ROTEIRO-MVP2.md](ROTEIRO-MVP2.md). O roteiro geral do MVP 1 continua em [../roteiro-de-teste.md](../roteiro-de-teste.md).

**Regra de ouro:** tudo aqui roda na branch `mvp2`, no perfil **Development** (banco Docker, site lendo
`.data/public`). Nada vai para o Neon de produção nem para o R2 de produção. A API recusa iniciar no perfil
Production enquanto o canal for `preview`.

Marque cada item com `[x]`. Anote falhas no modelo da seção 12.

---

## 1. Validação do roteiro (03/12/2026)

| Etapa | Situação | Observação |
| --- | --- | --- |
| M0 Branch e ambientes | Entregue | Pendentes do organizador: branch `mvp2` no Neon, bucket `griffy-staging`, ambiente `staging` no GitHub (opcional) |
| M1 Modalidade | Entregue | **Falta a comparação antes/depois sobre a cópia da produção** (seção 11 deste roteiro) |
| M2 Ultimate Team | Entregue | — |
| M3 Agenda e WO | Entregue | — |
| M4 Clubs: times e elencos | Entregue | — |
| M5 Súmula e estatísticas | Entregue | — |
| M6 Escrita pública | Entregue sem deploy | Worker testado só em testes automáticos |
| M7 Links e fila | Entregue sem deploy | Teste completo na sua máquina pelo modo local (seção 9.2) |
| M8 Check-in e resultado | Entregue sem deploy | **Diferença do roteiro original, decidida por você:** placares iguais dos dois lados valem sem aprovação (DP-32) |
| M9 Polimento | Entregue | Acessibilidade sem auditoria automática (axe): a revisão é manual (seção 10). Abas corrigidas para o teclado |
| M10 Release | Preparado | Parado antes do backup, PR pronto, merge, migrations em produção e publicação |

Validação feita também com o **modo local da escrita pública** (Worker e Turnstile de teste na sua máquina, sem
Cloudflare): ele achou e corrigiu um bug real. O link do participante (1x1 e Ultimate Team) era sempre recusado
("Este link não vale mais"), porque o token dizia `player` e o Worker esperava `competitor`. Agora há teste de
regressão. O ciclo site → Worker → fila → revalidação → recibo foi conferido de ponta a ponta.

---

## 2. Preparação (cerca de 10 minutos)

1. `git checkout mvp2` e `git pull`.
2. Faça um backup do banco local antes de começar: `.\tools\backup.ps1`.
3. Suba o ambiente em três terminais: `pnpm db:up`, `pnpm api` e `pnpm dev`.
4. Admin em http://localhost:5173 (faixa de ambiente aparece só no perfil Staging) e site em http://localhost:5174.
5. Use dados **reais** (sem "demonstração") para que apareçam no site. No fim, arquive o que for só de teste.

- [ ] Admin abre, **Configurações** mostra "API local conectada".
- [ ] **Publicar agora** funciona e o site mostra os dados atuais.

## 3. Suíte automática (cerca de 15 minutos, pode rodar enquanto testa à mão)

```powershell
dotnet build GriffyChampionsLeague.slnx -c Release
```

```powershell
dotnet test --solution GriffyChampionsLeague.slnx
```

```powershell
pnpm lint; pnpm format:check; pnpm typecheck; pnpm test; pnpm build; pnpm test:e2e
```

Esperado (linha de base de 03/12/2026): build com 0 avisos; .NET 299 aprovados; contracts 68, Worker 19, site 14,
ui 5, admin 5; e2e 90 aprovados.

- [ ] Tudo verde.

---

## 4. Regressão: Clubes reais (MVP 1) (cerca de 10 minutos)

O MVP 2 não pode mudar nada do que já existe.

1. Antes de qualquer teste, abra o site local e anote: campeão atual, 1º da tabela, artilheiro de um campeonato e os
   números do Hall da Fama de 2 jogadores.
2. Depois de subir a API do MVP 2 (migrations aplicadas), publique e compare.

- [ ] Campeonatos antigos aparecem como **Clubes reais**, com tabelas, jogos e números idênticos.
- [ ] Hall da Fama: sem abas quando só existe Clubes reais; números iguais aos anotados.
- [ ] Perfil do jogador igual (sem tabela "1x1, Clubs e total" quando ele não jogou Clubs).
- [ ] Criar, congelar, sortear e lançar um resultado num campeonato de Clubes reais funciona como antes.
- [ ] Regulamento e artes de Clubes reais sem mudanças.

## 5. Ultimate Team (M2) (cerca de 15 minutos)

1. **Participantes → Novo participante**: crie 1 jogador já com foto e time UT (versão, nome e escudo) no mesmo
   formulário. Nos outros, use **Editar → Times Ultimate Team** até ter 4 com time UT (2 com escudo, 2 sem) e 1 sem
   time UT.
2. **Campeonatos → novo**, modalidade **Ultimate Team**. Restrições de elenco: só overall máximo (ex.: 85) e raridade.
3. Inscreva os 4, congele e faça o sorteio em **tela cheia**.
4. **Calendário**: lance 2 resultados, anexe o print do elenco de um jogador.

- [ ] Foto e escudo aparecem logo depois de salvar (admin e lista de participantes).
- [ ] A lista de inscrição do UT mostra só quem tem time UT na versão; o jogador sem time UT não aparece.
- [ ] **Clubes e times → Ultimate Team** lista os times da versão com escudo e dono.
- [ ] Inscrição não pede clube; o sorteio sorteia só grupos ou confrontos.
- [ ] Sorteio ocupa a tela toda, letras legíveis de longe; cada revelação mostra jogador, time UT e plataforma.
- [ ] Sem escudo, o site mostra as iniciais do time.
- [ ] Restrições aparecem no regulamento e no quadro "Elenco (Ultimate Team)" do site.
- [ ] Print do elenco não aparece no site (privado).
- [ ] Verificador público do sorteio confere o sorteio UT.
- [ ] Tentar enviar SVG como escudo é recusado.

## 6. Agenda, WO e tiro curto (M3) (cerca de 15 minutos)

1. **Horários e WO** do campeonato: só **Tolerância** (minutos depois do horário) e **Intervalo entre partidas** (do
   início de uma ao início da próxima), mais a opção **Check-in pelo link**.
2. Num campeonato **Evento longo**, **Calendário → Marcar horário** em uma partida para daqui a 2 minutos, tolerância 1 min.
3. Espere passar o horário + tolerância.
4. Num campeonato **Tiro curto** com intervalo de 20 min, abra a grade: início, jogos simultâneos e um fim que **não**
   cabe; depois um que cabe.

- [ ] No limite exato da tolerância a partida ainda **não** é WO pendente; um minuto depois é.
- [ ] Confirmar o WO é um clique; o motivo público aparece na transparência e o WO conta na tabela.
- [ ] Grade que não cabe avisa e não deixa aplicar; a que cabe mostra o fim previsto e aplica.
- [ ] Ninguém joga duas partidas no mesmo horário; cada leva começa 20 min depois da anterior.
- [ ] Site: "Adicionar ao calendário" baixa o `.ics`; ele abre no Google Agenda ou Outlook com o horário de Brasília certo.
- [ ] Botão de WhatsApp abre o `wa.me` com a mensagem pronta.

## 7. Clubs: times, elencos e súmula (M4 e M5) (cerca de 25 minutos)

1. **Clubes e times → Pro Clubs**: crie 4 times (nome, sigla, escudo, plataforma; sem cores).
2. **Participantes → Editar → Pro Clubs**: ligue 2 jogadores a cada time, com posição. Troque um jogador de time.
3. **Clubes e times → Pro Clubs → time**: escolha capitão e vice no elenco.
4. **Campeonatos → novo**, modalidade **Clubs**, com mínimo/máximo de elenco, goleiro obrigatório e janela de transferências.
   Inscreva os 4 times e salve.
5. Aba **Elencos**: confira o elenco copiado. Tente colocar o mesmo jogador em dois times.
6. Ligue **Estatísticas individuais**, congele e sorteie.
7. **Calendário**: lance o placar de uma partida e depois a **Súmula** (escalação, gols, assistências, goleiro, craque).
8. Corrija o placar dessa partida para outro valor.

- [ ] O escudo do time aparece logo depois de salvar (sem as iniciais).
- [ ] Participantes mostra o time de Pro Clubs com o escudo; trocar de time tira o jogador do time anterior.
- [ ] Ao inscrever os times, o elenco de cada um vem copiado com capitão e vice.
- [ ] Sorteio mostra cada time com o capitão.
- [ ] Jogador em dois times é recusado.
- [ ] Congelar sem capitão ou sem goleiro (quando exigido) é recusado com a pendência explicada.
- [ ] Súmula com gols que não batem com o placar é recusada.
- [ ] Depois de corrigir o placar, o admin mostra "Súmula diverge" e os rankings tiram essa súmula.
- [ ] Site: página do time `/times/...` com escudo, elenco, capitão, jogos e campanha.
- [ ] Site: "Destaques individuais" (artilharia, assistências, craque, goleiro menos vazado) e seleção do campeonato.
- [ ] Campeonato Clubs com estatísticas **desligadas** não mostra nada de súmula no admin, no site nem no regulamento.
- [ ] Elegibilidade: jogador inscrito depois do prazo não pode entrar na súmula daquela partida.

## 8. Encerramento, Hall da Fama, perfis, regulamento e artes (M9) (cerca de 20 minutos)

1. Encerre o campeonato Clubs da seção 7 (pódio proposto, confirmar).
2. Encerre o campeonato UT da seção 5.
3. Publique.

- [ ] Hall da Fama mostra as abas **Geral**, **Clubes reais**, **Ultimate Team** e **Clubs**; "Geral" soma tudo.
- [ ] Cada jogador do time campeão do Clubs **que jogou** ganha o título; quem estava no elenco e não jogou, não.
- [ ] Perfil de quem jogou Clubs: tabela "1x1, Clubs e total", e o total é a soma das duas linhas.
- [ ] Rivalidades continuam só com confrontos 1x1.
- [ ] Regulamento de cada modalidade e de cada tipo de evento traz as regras certas (restrições UT, elenco Clubs,
      tolerância, check-in e resultado pelo link quando ligados).
- [ ] **Artes**: pré-jogo, resultado, tabela e campeão do Clubs com o escudo do time; artilharia do Clubs com os
      jogadores da súmula e o escudo do time; artes UT com o escudo do time UT.
- [ ] Arquivar um campeonato com jogos pede confirmação e tira os números dele das estatísticas, rivalidades, Hall da
  Fama e perfis; restaurar traz tudo de volta.

## 9. Links, fila, check-in e resultado (M6 a M8)

### 9.1 Sem o modo local ligado

- [ ] **Inscrições → Links** sem os user-secrets `Invites:*` e `Inbox:*`: aviso claro de canal não configurado, sem erro técnico.
- [ ] Site local `/convite`: "Envios pelo site desativados".
- [ ] Com o modo local configurado mas o Worker **desligado**, **Buscar envios** mostra o aviso "O Worker da fila
      não respondeu…" (rode `pnpm inbox:local`) e o admin continua funcionando.
- [ ] Jogador aprovado pelo link do Pro Clubs aparece em Participantes ligado ao time (com escudo) e no elenco do time.
- [ ] Testes automáticos dedicados verdes:

```powershell
dotnet test --solution GriffyChampionsLeague.slnx --filter "FullyQualifiedName~InboxTests|FullyQualifiedName~PublicFlowsTests"
```

```powershell
pnpm --filter @griffy/inbox-worker test
```

```powershell
pnpm --filter @griffy/e2e exec playwright test invite.spec.ts
```

### 9.2 Com o modo local (recomendado, cerca de 30 minutos)

Ligue o modo local ([setup-local.md, seção 10](../setup-local.md#10-escrita-pública-local-mvp-2-sem-cloudflare)):
`tools\inbox-local.ps1`, reinicie a API, `pnpm inbox:local` em outro terminal e **Publicar agora**. Use uma janela
normal e uma anônima do navegador como se fossem duas pessoas. Marque os campeonatos de teste como
**demonstração** e arquive no fim.

**Clubs (capitão e jogadores)**

1. Campeonato Clubs de demonstração, 2 times, congelado e sorteado, com janela de transferências aberta.
2. **Inscrições → Links**: gere o link do capitão do time A e abra.
3. Capitão: altere dados do time e envie um escudo; cadastre 1 jogador; gere o link de jogadores.
4. Na janela anônima, abra o link de jogadores e inscreva um jogador aceitando os termos. Inscreva outro com o mesmo
   ID no jogo de alguém do time B.
5. Admin: **Inscrições → Fila → Buscar envios**. Aprove um e recuse outro com motivo.
6. Capitão abre o link de novo. Depois, revogue o link do capitão.

- [ ] Envios aparecem na fila; nada vai para o site antes da aprovação.
- [ ] O ID repetido mostra aviso de duplicidade.
- [ ] Capitão vê "Apto", "Pendente" e "Recusado" com o motivo.
- [ ] Depois do prazo de inscrição, o formulário do jogador fica bloqueado.
- [ ] Link revogado (capitão e o de jogadores criado por ele): "Este link não vale mais".
- [ ] O widget anti-robô aparece só na página do convite.

**1x1 ou Ultimate Team (check-in e resultado)**

1. Campeonato de demonstração com 2 jogadores, pontos corridos, **Check-in (min)** 60 e **Resultado pelo link**
   ligados; congele, sorteie e gere os jogos.
2. **Calendário → Marcar horário** de uma partida para daqui a 30 minutos.
3. Gere o link de participante dos dois jogadores e abra cada um numa janela.
4. Um faz check-in. Depois de passar o horário, os dois mandam o mesmo placar com print.
5. Em outra partida, marque o horário para daqui a 2 minutos, espere e mandem placares **diferentes**.
6. Admin: **Buscar envios** depois de cada passo.

- [ ] Check-in antes de abrir a janela é recusado; dentro da janela vale na hora e aparece no Calendário.
- [ ] Na partida sem resultado depois da tolerância, o WO pendente sugere quem fez check-in.
- [ ] Placares iguais entram na tabela sozinhos (na fila, em "Aprovados", com a marca "Automático").
- [ ] Placares diferentes ficam na fila com o selo "Divergem"; aprovar um deles atualiza a tabela.
- [ ] Os prints ficam privados (não aparecem no site).

No fim: `tools\inbox-local.ps1 -Remove` e **Publicar agora**.

### 9.3 Com o Worker de staging (opcional)

Repete a 9.2 com o Worker real na Cloudflare ([deploy.md, seção 12](../deploy.md)), o perfil Staging, o bucket
`griffy-staging` e a prévia `https://mvp2.griffy.pages.dev`, agora pelo celular em rede móvel. Não toca o R2 de
produção. Só depois desta etapa o Turnstile real (com a checagem de ação) é exercitado.

## 10. Segurança, responsividade e acessibilidade (cerca de 15 minutos)

**Segurança**

- [ ] Depois do `pnpm build`, `apps/public/dist/_headers` tem a CSP sem `unsafe-inline` em `script-src`; sem
      `PUBLIC_INBOX_ORIGIN`, não aparece `challenges.cloudflare.com`.
- [ ] Nos JSONs de `.data/public`, procure por e-mail, telefone, observações privadas e prints: nada disso pode existir.

```powershell
Select-String -Path .data\public\*.json -Pattern '@gmail|@hotmail|evidence|Inscrito por convite|notes' | Select-Object -First 20
```

- [ ] Upload de `.svg` renomeado para `.png` é recusado (escudo de time, time UT e logo).
- [ ] A API não responde de outra máquina da rede (só `127.0.0.1`).

**Responsividade** (Ferramentas do desenvolvedor → modo dispositivo, iPhone e iPad, e monitor largo)

- [ ] Admin: Times, Elencos, Inscrições (Links e Fila), Calendário com grade e Súmula usáveis no celular.
- [ ] Site: página do time, Hall da Fama com abas, perfil com "1x1, Clubs e total" e `/convite` sem rolagem lateral.

**Acessibilidade** (manual)

- [ ] Navegar só com o teclado (Tab, Shift+Tab, Enter, Esc) nas telas novas: foco visível e modais fecham com Esc.
- [ ] Abas (Hall da Fama, Inscrições e demais): Tab entra só na aba ativa; setas esquerda e direita trocam de aba;
      Home e End vão para a primeira e a última.
- [ ] Zoom do navegador em 200%: nada some ou se sobrepõe.
- [ ] Imagens de escudo têm texto alternativo (nome do time); campos de formulário têm rótulo.

## 11. Ensaio na cópia da produção (M1 e M10, você no Neon)

Siga [deploy.md, seção 13.1](../deploy.md#131-ensaio-na-cópia-da-produção-você-faz-cerca-de-20-minutos). Ponto
central: comparar o site de produção com a prévia de staging, campeonato por campeonato.

- [ ] Migrations aplicadas na branch `mvp2` do Neon sem erro.
- [ ] Tabelas, jogos, Hall da Fama e perfis antigos idênticos aos de produção.
- [ ] Nenhum dado de teste do Development foi parar no Neon.

## 12. Registro de falhas

Para cada falha, anote e me mande:

```text
Seção/item: 7 - Súmula com gols que não batem
Passos: ...
Esperado: ...
Aconteceu: ... (mensagem exata, print)
Tela: admin ou site, celular ou desktop
```

Cada falha corrigida ganha um teste automático (D11).

## 13. Critério para seguir ao release

- [ ] Seções 3 a 8 e 10 sem falhas abertas.
- [ ] Seções 9.1 e 9.2 verdes (e 9.3, se feita).
- [ ] Seção 11 concluída.
- [ ] Sua confirmação explícita para: backup de produção, PR pronto, merge, migrations em produção e publicação
      ([deploy.md, seção 13.2](../deploy.md#132-release-só-depois-do-ensaio-ok-e-da-sua-confirmação-nesta-ordem)).
