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
| M7 Links e fila | Entregue sem deploy | O fluxo público completo só roda com o Worker no ar (seção 9) |
| M8 Check-in e resultado | Entregue sem deploy | **Diferença do roteiro original, decidida por você:** placares iguais dos dois lados valem sem aprovação (DP-32) |
| M9 Polimento | Entregue | Acessibilidade sem auditoria automática (axe): a revisão é manual (seção 10) |
| M10 Release | Preparado | Parado antes do backup, PR pronto, merge, migrations em produção e publicação |

Limitação importante: o manifesto só liga os envios pelo site quando `Publishing:InboxUrl` é **https**. Por isso a
página `/convite` não funciona de ponta a ponta na sua máquina sem um Worker publicado. Esses fluxos estão cobertos
pelos testes automáticos (Worker, integração e e2e com o Worker simulado). Para testá-los à mão, há dois caminhos:
um modo local do Worker (ainda não existe; pode ser feito antes da bateria) ou o Worker de staging (seção 9.2).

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

1. **Participantes → editar → Times Ultimate Team**: crie um time UT para 4 jogadores (2 com escudo, 2 sem).
2. **Campeonatos → novo**, modalidade **Ultimate Team**. Preencha restrições de elenco (ex.: overall máximo 85).
3. Inscreva os 4, congele e faça o sorteio.
4. **Calendário**: lance 2 resultados, anexe o print do elenco de um jogador.

- [ ] Inscrição não pede clube; o sorteio sorteia só grupos ou confrontos.
- [ ] Sem escudo, o site mostra as iniciais do time.
- [ ] Restrições aparecem no regulamento e no quadro "Elenco (Ultimate Team)" do site.
- [ ] Print do elenco não aparece no site (privado).
- [ ] Verificador público do sorteio confere o sorteio UT.
- [ ] Tentar enviar SVG como escudo é recusado.

## 6. Agenda, WO e tiro curto (M3) (cerca de 15 minutos)

1. Num campeonato **Evento longo**, **Calendário → Marcar horário** em uma partida para daqui a 2 minutos, tolerância 1 min.
2. Espere passar o horário + tolerância.
3. Num campeonato **Tiro curto**, abra a grade: início, intervalo, jogos simultâneos e um fim que **não** cabe; depois um que cabe.

- [ ] No limite exato da tolerância a partida ainda **não** é WO pendente; um minuto depois é.
- [ ] Confirmar o WO é um clique; o motivo público aparece na transparência e o WO conta na tabela.
- [ ] Grade que não cabe avisa e não deixa aplicar; a que cabe mostra o fim previsto e aplica.
- [ ] Ninguém joga duas partidas no mesmo horário.
- [ ] Site: "Adicionar ao calendário" baixa o `.ics`; ele abre no Google Agenda ou Outlook com o horário de Brasília certo.
- [ ] Botão de WhatsApp abre o `wa.me` com a mensagem pronta.

## 7. Clubs: times, elencos e súmula (M4 e M5) (cerca de 25 minutos)

1. **Times**: crie 4 times (nome, sigla, escudo, cores, plataforma).
2. **Campeonatos → novo**, modalidade **Clubs**, com mínimo/máximo de elenco, goleiro obrigatório e janela de transferências.
3. Aba **Elencos**: monte os elencos com capitão e vice. Tente colocar o mesmo jogador em dois times.
4. Ligue **Estatísticas individuais**, congele e sorteie.
5. **Calendário**: lance o placar de uma partida e depois a **Súmula** (escalação, gols, assistências, goleiro, craque).
6. Corrija o placar dessa partida para outro valor.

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

## 9. Links, fila, check-in e resultado (M6 a M8)

### 9.1 Na sua máquina (sem Worker)

- [ ] **Inscrições → Links** sem os user-secrets `Invites:*` e `Inbox:*`: aviso claro de canal não configurado, sem erro técnico.
- [ ] Site local `/convite`: "Envios pelo site desativados".
- [ ] **Campeonatos → Agenda**: "Check-in (min)" e "Resultado pelo link" aparecem e congelam com o campeonato.
- [ ] **Calendário**: partida com check-in mostra "Check-in: nome" e, no WO pendente, a sugestão do lado que compareceu
      (coberto pelos testes; à mão só com o Worker).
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

### 9.2 Com o Worker de staging (opcional, depois das seções 4 a 8)

Exige criar na Cloudflare o Worker, o D1, o bucket privado e o Turnstile ([deploy.md, seção 12](../deploy.md)) e
usar o perfil Staging com o bucket `griffy-staging` e a prévia `https://mvp2.griffy.pages.dev`. Não toca o R2 de
produção. Use um campeonato Clubs e um 1x1 de teste.

1. Gere o link do capitão e abra no celular (rede móvel, fora do Wi-Fi).
2. Capitão: complete dados do time e escudo, cadastre 1 jogador e gere o link de jogadores.
3. Jogador (outro aparelho): inscreva-se aceitando os termos.
4. Admin: **Inscrições → Fila → Buscar envios**, aprove um e recuse outro com motivo.
5. Capitão abre o link de novo.
6. Revogue o link do capitão.
7. Num campeonato com check-in e resultado pelo link: os dois lados fazem check-in e mandam placar com print; repita com placares diferentes.

- [ ] Envios aparecem na fila; nada vai para o site antes da aprovação.
- [ ] Inscrição com o mesmo ID no jogo em outro time mostra aviso de duplicidade.
- [ ] Capitão vê "Apto", "Pendente" e "Recusado" com o motivo.
- [ ] Inscrição depois do prazo é bloqueada na página.
- [ ] Link revogado (capitão e jogadores criados por ele): "Este link não vale mais".
- [ ] Check-in fora da janela é recusado; dentro vale na hora.
- [ ] Placares iguais entram na tabela sozinhos; diferentes ficam na fila com "Divergem".
- [ ] Turnstile aparece só na página do convite.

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
- [ ] Abas do Hall da Fama alcançáveis com Tab e trocam com Enter. (Achado da validação: as abas ainda não trocam
      com as setas, como o padrão ARIA de abas recomenda; correção pequena no componente `Tabs`.)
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
- [ ] Seção 9.1 verde (e 9.2, se feita).
- [ ] Seção 11 concluída.
- [ ] Sua confirmação explícita para: backup de produção, PR pronto, merge, migrations em produção e publicação
      ([deploy.md, seção 13.2](../deploy.md#132-release-só-depois-do-ensaio-ok-e-da-sua-confirmação-nesta-ordem)).
