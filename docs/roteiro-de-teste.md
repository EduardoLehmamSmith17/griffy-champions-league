# Roteiro de teste — Griffy Champions League

Teste de ponta a ponta de tudo o que existe até o PROMPT 11, nas duas visões:
**Admin** (http://localhost:5173, só no seu computador) e **Site público** (http://localhost:5174).

Tempo estimado: 60 a 90 minutos. Use dados reais (sem marcar "demonstração"), senão nada aparece no site.
Teste também com a janela estreita (celular) e larga (monitor): no navegador, Ferramentas do desenvolvedor → modo
dispositivo (iPhone, iPad). Modais viram tela cheia no celular e fecham sozinhos ao salvar.

## 0. Subir o ambiente

Em três terminais, na pasta do projeto:

```powershell
pnpm db:up
```

```powershell
pnpm api
```

```powershell
pnpm dev
```

(Ou a API pelo Visual Studio com F5, perfil **Development**.) Em **Configurações** deve aparecer "Detectado
automaticamente" e "API local conectada".

## 1. Marca (Admin → Configurações)

1. Em **Marca**, troque o nome da liga e escreva uma frase de apresentação. Salvar.
2. **Logo da liga**: envie a imagem (PNG, JPEG ou WebP; SVG é recusado). Ela vira o ícone da aba e o logo do menu,
   no admin e no site, e aparece pequena no canto de todas as artes.
3. **Instagram**: só o nome do perfil (ex.: `griffy.fc`). Aparece no rodapé das artes, no texto de compartilhar e no
   rodapé do site.
4. **Site → Início**: nome, frase, logo e Instagram aparecem em até 15 segundos, sem recarregar a página.

## 2. Catálogo (Admin → Versões e Admin → Clubes e times › Clubes reais)

1. Confira a versão **FC 27** com o crossplay PS5 + Xbox Series + PC.
2. **Novo clube** com escudo (PNG/JPEG/WebP). Ou **Importar CSV** (modelo para baixar, pré-visualizar, importar).
3. Para "excluir" um clube: desmarque **Ativo** (nada é apagado).
4. Segurança: um SVG ou um arquivo renomeado para .png é recusado.

## 3. Participantes (Admin → Participantes)

1. Cadastre 6 ou mais jogadores PS5, com foto.
2. Identidade (PSN) com e sem consentimento.
3. **Site → Jogadores**: só a identidade com consentimento aparece; clique para abrir o perfil.
4. **Arquivar** um jogador: ele some da lista, do site (Jogadores) e das novas inscrições, mas continua nos jogos,
   tabelas, estatísticas e Hall da Fama já registrados. **Mostrar arquivados** → **Restaurar** traz de volta.
5. Em notebook pequeno (janela com cerca de 1280 × 640): **Novo participante** abre com o primeiro campo visível e o
   modal rola por inteiro.

## 4. Campeonato e regulamento

1. **Admin → Campeonatos → Novo campeonato**: categoria **Principal**, formato **Grupos + mata-mata**, grupos de 3,
   2 classificados, peso do título automático (5★). Na aba **Inscrições**, a caixa do cabeçalho marca ou desmarca
   todos, e a pesquisa filtra por nome (a caixa vale só para quem está na lista filtrada). **Salvar campeonato**.
2. **Admin → Regulamento**: veja o modelo com as suas regras (4 minutos por tempo, derrota dupla, anti-jogo) e as
   regras do sistema preenchidas automaticamente. Edite algo e salve (sem motivo enquanto as inscrições estão abertas).
3. Na divisão, preencha **Inscrição (R$)** (ex.: 10) e, em **Clubes do sorteio → Escolher clubes**, veja só os clubes
   com as estrelas mínimas; desmarque alguns ou use **Selecionar todos**. Na aba **Inscrições**, a plataforma vem do
   cadastro do jogador (travada quando ele tem só uma).
4. **Validação e status**: confira **Total de jogos** (a conta aparece embaixo: 2 grupos de 4 em ida e volta = 2 × 12)
   e a **Premiação** (campeão 50%, vice 30%, administração 20%). Escolha **Abrir inscrições (publica no site)** ou
   **Congelar regras e ir para o sorteio** direto do rascunho; o regulamento congela junto.
5. Edite o regulamento de novo: agora ele pede **motivo público** e cria a versão 2. **Exportar PDF** gera o arquivo
   pela impressão do navegador ("Salvar como PDF").
6. **Site → Regulamento**: texto, versões com o motivo e **Baixar PDF**.
7. **Arquivar** (em um rascunho de teste): some da lista e do site; **Restaurar** traz de volta.

## 5. Sorteio (Admin → Sorteio)

1. **Sorteio de teste** (nunca publicado) para ver a animação.
2. **Preparar sorteio oficial** → **Apresentar** → **Confirmar**. A tabela do admin não mostra mais códigos (hash).
3. **Refazer sorteio (admin)**: com motivo, só antes do primeiro resultado. O anterior fica como "substituído" em
   **Site → Transparência** (os códigos de verificação ficam em "Dados técnicos da verificação").
4. Prepare e confirme o novo sorteio.
5. **Entrou ou saiu jogador?**: com motivo, só antes do primeiro resultado. O campeonato volta para
   inscrições; ajuste a lista, feche as inscrições, faça o novo sorteio e gere o calendário. Depois do primeiro
   resultado o botão recusa.
6. **Número ímpar**: inscreva 5 ou 7 jogadores. Nos pontos corridos e nos grupos, cada rodada mostra quem folga; no
   mata-mata, quem não tem adversário passa direto (BYE). Nunca há bot.

## 6. Calendário, resultados e punições (Admin → Calendário)

1. **Gerar calendário**. As linhas mostram foto, escudo, clube e plataforma.
2. **Lançar**: placar digitado ou pela foto (**Ler placar da foto**). Salvar fecha o modal.
3. **Editar** com motivo público; aba **WO**; aba **Anular**.
4. Aba **Punição**:
   - **Segurar o resultado**: escolha o infrator → perde por 1 x 0.
   - **Resultado combinado**: os dois perdem 0 x 3 e −3 pontos cada (aparece "(−3)" na tabela e em "Punições" no site).
   - **4ª queda de conexão**: escolha quem caiu → perde por 1 x 0 (até a 3ª queda, o jogo volta da minutagem).
5. **Excluir jogador**: todos os jogos restantes dele viram WO para os adversários.
6. Aba **Tabela**: classificação com foto e escudo; pontos já com punições.

## 7. Mata-mata e encerramento

1. Termine os grupos → **Gerar mata-mata** (1º x 2º de outro grupo). Na aba **Tabela** aparece a árvore animada.
2. Semifinal com agregado empatado: o sistema exige o **vencedor nos pênaltis** no jogo de volta. Final e 3º lugar
   aparecem sozinhos.
3. Derrota dupla no mata-mata (aba **Punição → Resultado combinado** num jogo do mata-mata): os dois são eliminados.
   Quando a fase termina, os 2 melhores perdedores dela jogam uma **repescagem** pela vaga (se só houver 1, ele avança).
4. **Mata-mata sem grupos**: crie um campeonato com formato **Mata-mata** e 12 jogadores. Sorteio oficial → **Gerar
   calendário**: a 1ª fase é sorteada (com BYE sorteado se sobrar vaga). Ao terminar a fase, em **Sorteio** aparece
   **Sortear próxima fase**: novo sorteio verificável até as quartas; das quartas em diante, a chave segue até a final.
5. **Encerrar campeonato**: o sistema propõe campeão, vice e 3º; confirme. **Reabrir** exige motivo público.

## 8. Painel, estatísticas, rivalidades, Hall da Fama e artes

1. **Admin → Dashboard**: resumo, destaques com foto e escudo, últimos e próximos jogos, avisos (arquivar tira do site).
2. **Admin → Estatísticas**, **Rivalidades** e **Hall da Fama** (importar histórico, critérios).
3. **Admin → Artes**: escolha a arte (visão geral, próximos jogos da rodada, resultados da rodada, alerta de prazo,
   pré-jogo, resultado, classificação, artilharia, defesa menos vazada, campeão, sorteio) e o formato (feed, story,
   link). Resultado só aparece para partidas com resultado oficial; campeão só depois de encerrar.
4. **Compartilhar**: o texto ao lado da arte vem pronto e pode ser editado.
   - **Compartilhar** abre a janela do sistema com a imagem e o texto (no celular: WhatsApp, Instagram e outros).
   - **WhatsApp** abre o WhatsApp com o texto; anexe a imagem baixada.
   - **Copiar texto** e **Baixar PNG** servem para o Instagram no computador.
   - Com `Publishing:SiteUrl` configurado, o texto termina com o link do site.
5. **Site → Início**: banner do **último campeão** (foto, escudo, final e adversário), indicadores, classificação
   resumida e jogos.
6. **Site → Campeonato atual / Tabelas**: árvore do mata-mata e tabelas dos grupos (classificados destacados).
7. **Site → Jogos, Rivalidades, Hall da Fama, perfil do jogador**: foto e escudo em todas as listas.
8. Pré-visualização de link: depois de publicar, abra `http://localhost:5174/data/og/inicio.png` (ou `jogos.png`,
   `hall-da-fama.png`...). Em produção, colar o link do site no WhatsApp mostra esse cartão.

## 9. Auditoria e backup

1. **Admin → Auditoria**: tudo o que você fez aparece (o quê, ação, campos; nunca os valores).
2. **Admin → Backups** e no PowerShell:

```powershell
.\tools\backup.ps1
```

```powershell
.\tools\restore.ps1 -File .data\backups\ARQUIVO.dump
```

   A validação restaura num banco separado e mostra o conteúdo; nada muda sem `-Apply` e sem digitar RESTAURAR.

## 9.1 Dados sempre atualizados

1. Deixe o site aberto numa aba. No admin, troque o nome de um clube (**Clubes e times › Clubes reais**) ou a foto de um jogador.
2. Em até 15 segundos o site mostra a mudança, sem recarregar. As telas do admin (Rivalidades, Artes, Calendário)
   também já mostram o nome novo.
3. Lance um resultado e abra **Artes**: aparecem a arte de resultado e a de pré-jogo do mesmo jogo.
4. **Site → Jogos**: as linhas ficam alinhadas em colunas, mesmo com nomes e clubes longos.
5. **Tabelas**: quando dois jogadores empatam em todos os critérios, aparece só um ícone ⓘ ao lado da posição, com a
   explicação.

## 10. Segurança (rápido)

1. Token errado (fora do modo automático) → mensagem amigável com código `GCL-...`; o detalhe fica no log:
   `Select-String -Path .data\logs\*.log -Pattern "GCL-XXXXXXXX"`.
2. Nomes, motivos, avisos e regulamento com `<script>` ou `<img onerror>` aparecem como texto (ou são removidos) no site.
3. Nenhum ID de banco aparece nas telas.
4. Rajadas de requisições na API recebem "Muitas solicitações em pouco tempo" (429).
5. Abas (Versões, Clubes e times, Calendário, Estatísticas e demais): nenhuma barra de rolagem vertical na linha das abas.
6. Varredura como no CI (opcional, com Docker): `pnpm --filter @griffy/public build`, depois
   `node tools/serve-static.mjs` num terminal e, em outro, o OWASP ZAP:

```powershell
docker run --rm -v "${PWD}/.zap:/zap/wrk" -t ghcr.io/zaproxy/zaproxy:stable zap-baseline.py -t http://host.docker.internal:4180/ -c rules.tsv -j
```

   (Para o ZAP alcançar o servidor, rode-o com `$env:SERVE_HOST="0.0.0.0"` antes.) Esperado: `FAIL-NEW: 0` e `WARN-NEW: 0`.

## 10.1 Ultimate Team (MVP 2, branch `mvp2`)

Rode só na branch `mvp2`, em Development (banco local) ou Staging. Nunca aponte para o R2 ou o Pages de produção: a
API recusa iniciar nesses casos.

1. Admin → Participantes → editar um jogador → "Times Ultimate Team": escolha a versão, digite o nome e clique
   **Adicionar**. Envie um escudo PNG/JPEG/WebP (um SVG deve ser recusado). Repita para mais 3 jogadores; deixe um
   sem escudo para ver as iniciais.
2. Admin → Campeonatos → **Novo campeonato** com Modalidade **Ultimate Team**. Na configuração, confira que os
   campos de clubes (sorteio, estrelas, clubes do sorteio) sumiram. Preencha "Overall máx. do elenco" = 85 e salve.
   Teste também "Máx. de jogadores" sem "Acima do overall": deve mostrar erro.
3. Inscreva os 4 jogadores (não há coluna de clube) e **Congelar**. A validação não deve pedir clubes.
4. Regulamento: confira a linha "Modalidade: Ultimate Team", "não há sorteio de clubes" e "Overall máximo do
   elenco: 85".
5. Sorteio: prepare e confirme. O resultado tem só grupos/ordem, sem clubes; o verificador da Transparência confere.
6. Calendário: gere os jogos, lance um placar e anexe o **print do elenco** de cada jogador. Abra de novo a partida:
   os prints aparecem com o nome do jogador.
7. Site: o campeonato mostra "Ultimate Team" no topo e o quadro "Elenco (Ultimate Team)"; inscritos, jogos e
   tabelas mostram o nome do time UT; o perfil do jogador mostra o time UT e a tabela "Por modalidade".
8. Regressão: um campeonato de Clubes reais continua igual (clubes, sorteio de clubes, nada de "modalidade" no site).

## 10.2 Horários, WO pendente e tiro curto (MVP 2, M3)

1. Admin → Campeonatos → um campeonato em rascunho → "Tipo de evento" = **Tiro curto**; em "Horários e WO" ajuste a
   tolerância (ex.: 10) e salve. Congelar, sortear e gerar o calendário.
2. Admin → Calendário: aparece o quadro "Grade do tiro curto". Escolha o início (ex.: hoje às 14:00), intervalo 10,
   2 simultâneos e **Ver grade**: confira os horários, o fim previsto e "Cabe no período". Coloque "Terminar até"
   cedo demais: deve aparecer "Não cabe" e o botão **Aplicar horários** fica desligado. Intervalo acima do máximo
   deve dar erro. Volte aos valores bons e **Aplicar horários**.
3. Em uma partida, **Mudar horário** para alguns minutos atrás (passando da tolerância) e salve: aparece
   **WO pendente**. Clique em "WO para …" do jogador que compareceu: a partida vira WO com o motivo público.
4. Botão **WhatsApp** de uma partida: abre o WhatsApp com a mensagem pronta (horário de Brasília e tolerância).
5. Site: o jogo mostra o horário; o campeonato mostra "Evento: Tiro curto", a tolerância e o botão **Adicionar jogos
   ao calendário** (baixa o `.ics`; importe no Google Agenda ou no celular e confira o horário). O perfil do
   jogador tem "Meus jogos no calendário".

## 10.3 Clubs: times e elencos (MVP 2, M4)

1. Admin → **Times** → **Novo time**: nome, sigla (ex.: GFC), plataforma, cores e escudo (PNG/JPEG/WebP; SVG deve
   ser recusado). Crie 4 times. Nome repetido deve dar erro.
2. Admin → Campeonatos → **Novo campeonato** com Modalidade **Clubs**. Em "Elencos (Clubs)" defina elenco mínimo 2,
   máximo 3 e goleiro obrigatório; salve. Aba **Inscrições**: marque os 4 times e salve.
3. Aba **Elencos**: para cada time, adicione um goleiro e um atacante. Tente pôr o mesmo jogador em outro time: deve
   aparecer "O jogador já está em outro time neste campeonato.". Em **Validação e status**, o congelamento pede
   "escolha o capitão"; defina o capitão (função) de cada time e congele.
4. Sorteio e calendário como sempre (sem clubes). Lance resultados: a tabela é por time.
5. Elencos → "Elegibilidade por partida": um jogador adicionado depois do prazo aparece como fora do prazo naquela
   partida.
6. Participantes → editar um jogador do elenco: o quadro "Times em Clubs" mostra o time e a função.
7. Site: inscritos com escudo do time; clique no time para abrir a página `/times/…` (escudo, sigla, elenco com
   capitão, jogos, campanha e "Jogos no calendário"). O perfil do jogador mostra o time de Clubs. Carreira, Hall
   da Fama e rivalidades **não** recebem números de Clubs (DP-31).

## 10.4 Clubs: súmula e estatísticas individuais (MVP 2, M5)

1. Admin → Campeonatos → **Novo campeonato** Clubs. Em "Elencos (Clubs)" marque **Estatísticas individuais** antes
   de congelar. Inscreva 2 ou mais times com elencos (goleiro e linha), congele, sorteie e gere o calendário.
2. Calendário → lance um placar (ex.: 3 x 0). Aparece o botão **Súmula** na partida.
3. Súmula: marque os jogadores escalados, gols e assistências, o goleiro de cada time e o craque. Deixe a soma
   diferente do placar: o selo fica vermelho e salvar dá erro. Use **Gols contra do adversário** para fechar a soma
   (gol contra não conta na artilharia). Anexe o print (PNG/JPEG/WebP; SVG recusado). Salve: o selo "Súmula"
   aparece na partida.
4. Aba **Destaques**: artilharia, assistências, craque e goleiro menos vazado (média, com pelo menos metade dos
   jogos do time). A seleção do campeonato aparece como **Sugestão**; use **Ajustar seleção**, salve (vira
   "Ajustada") e depois **Voltar à sugestão**.
5. Corrija o placar da partida (Editar → Corrigir placar): a partida passa a mostrar "Súmula diverge" e os números
   somem dos Destaques até você ajustar a súmula. Anular a partida também tira os números.
6. Site: na página do campeonato aparecem os **Destaques individuais** e a **Seleção do campeonato**; clique no
   artilheiro para ver a **Carreira no Clubs** no perfil. Num campeonato sem estatísticas ligadas nada disso
   aparece.

## 10.5 Escrita pública segura (MVP 2, M6)

O M6 entrega a infraestrutura (telas no M7, seção 10.6). Confira pelos testes:

1. `pnpm --filter @griffy/inbox-worker test`: os 14 testes do Worker (convite adulterado, expirado, revogado e fora
   de escopo, sem Turnstile, excesso de requisições, XSS e SQL, SVG e uploads disfarçados, canal de administração e
   retenção) devem passar.
2. `dotnet test --filter "FullyQualifiedName~Inbox"`: assinatura compatível com o Worker, segunda validação e
   "nada publicado antes da aprovação".
3. Sem os user-secrets `Invites:*` e `Inbox:*`, criar convite pela API responde erro claro ("Escrita pública não
   configurada"). Nada é enviado para a Cloudflare.

## 10.6 Links do capitão, de jogadores e fila (MVP 2, M7)

Sem o Worker na Cloudflare, teste pelos testes automáticos e pela tela do admin:

1. Admin → **Inscrições** → aba **Links**: escolha um campeonato Clubs em andamento, gere o link do capitão de um time.
   O link aparece uma vez (copiar e WhatsApp). Sem os user-secrets `Invites:*` e `Inbox:*` aparece o aviso de canal
   não configurado.
2. Revogue o link: a situação vira "revogado" (e os links de jogadores criados por ele também).
3. Aba **Fila**: "Buscar envios" traz o que o Worker recebeu; aprovar ou recusar em lote (recusa pede motivo). Avisos
   de duplicidade aparecem no cartão do envio.
4. Página pública: `pnpm test:e2e -- invite.spec.ts` cobre capitão, jogador com prazo vencido, link revogado, forjado
   ou vencido e canal desativado.
5. `dotnet test --filter "FullyQualifiedName~InboxTests"`: link de jogadores, duplicidade, aprovação publicando o
   jogador apto, dados do time, recibos e revogação em cascata.

## 10.7 Check-in e resultado pelo link (MVP 2, M8)

1. Num campeonato novo, em **Campeonatos → Agenda**, defina "Check-in (min)" (ex.: 60) e marque "Resultado pelo
   link". Isso congela com o campeonato.
2. Em **Inscrições → Links**, gere o link do participante (1x1/UT) ou use o do capitão (Clubs).
3. No **Calendário**, a partida mostra "Check-in: <nome>" para quem fez check-in; no WO pendente aparece a sugestão
   de quem compareceu (o botão fica destacado). Confirmar continua sendo um clique seu.
4. `dotnet test --filter "FullyQualifiedName~PublicFlowsTests"`: janela, repetido, divergência na fila com o selo
   "Divergem", correção do mesmo lado aplicando sozinha e o reflexo na tabela.

## 10.8 Hall da Fama, perfis, regulamento e artes (MVP 2, M9)

1. Com campeonatos de mais de uma modalidade encerrados, o **Hall da Fama** do site mostra as abas Geral, Clubes
   reais, Ultimate Team e Clubs. "Geral" soma tudo.
2. Encerre um campeonato Clubs: cada jogador do elenco campeão **que jogou** (súmula, ou apto quando não há súmula)
   ganha o título no Hall; quem não jogou não ganha.
3. Perfil de um jogador que jogou Clubs: tabela "1x1, Clubs e total".
4. Regulamento de um campeonato com check-in e resultado pelo link explica a janela e a regra dos placares iguais.
5. Artes: no Clubs com estatísticas, a artilharia mostra os jogadores (gols da súmula) com o escudo do time.

## 10.9 Eventos, regras e rankings (MVP 3, flag `Features:Events`)

A flag vem ligada no perfil Development. Use só participantes de teste.

1. **Eventos** (Admin → Eventos): crie um evento, anexe dois campeonatos (viram paralelas) e clone uma paralela. Crie
   outro evento com um campeonato de Ultimate Team e um de Pro Clubs: o tipo vira "Misto por modalidade".
2. **R1 e R3**: a mesma pessoa em dois campeonatos da mesma modalidade é recusada com "R1"; em UT e Pro Clubs ao mesmo
   tempo é aceita; o mesmo jogador em dois times do mesmo Pro Clubs é recusado com "R3". Filtre a lista de
   campeonatos por modalidade.
3. **Identidade (R6)**: dois cadastros com o mesmo PSN são recusados; em Participantes, unifique um duplicado.
4. **Distribuição**: no evento com paralelas, distribua por sorteio e por zigue-zague ("ordenar pelo Griffy Rating").
   Confira o sorteio na Transparência do site. No UT, quem não tem time UT na versão impede a confirmação.
5. **Final**: encerre as paralelas e confira as vagas automáticas; recuse um classificado e veja a vaga passar ao
   próximo, com registro público. No Pro Clubs, se a vaga repassada cair num time com jogador ativo em outro
   campeonato de Pro Clubs, ele joga os dois (DP-57).
6. **Site**: Eventos (filtros), Ao vivo, página do evento (links "Rankings do evento"), competição (links de
   regulamento, transparência e rankings) e partida; "Seguir" um jogador e ver o próximo jogo no início; Rankings
   (categoria, métrica, nível e a fórmula do Griffy Rating).
7. **Limites gratuitos**: cartão no Painel do admin.
8. **LGPD** (Admin → Configurações e Participantes): e-mail de contato e nomes sinalizados; exporte e remova os dados
   de um participante de teste; confira a página Privacidade do site.
9. **Links**: um convite de jogador do Pro Clubs para quem já joga outro Pro Clubs ativo é recusado na aprovação
   (R1). Na súmula pelo link, o craque da partida precisa ser de um dos dois times do jogo.

## 11. Publicação

Siga [deploy.md](deploy.md) (Neon, R2, Pages, segredos e proteção na Cloudflare) e a checklist da seção 7 de lá.
Depois, no celular, abra o site e cole o link num grupo de teste do WhatsApp para ver o cartão de prévia.
