---
title: "GRIFFY CHAMPIONS LEAGUE"
subtitle: "Documento-mestre de visão, requisitos e execução — versão 1.1"
---

**UM HUB DE COMPETIÇÕES EA SPORTS FC**
Gestão • Sorteios ao vivo • Estatísticas • Rivalidades • Hall da Fama • Artes

Versão 1.1 | 27 de novembro de 2026

Este documento é a fonte principal de contexto do projeto. O Claude Code deve lê-lo antes de planejar ou implementar qualquer etapa. A cópia canônica para o repositório é `docs/PRD.md` (Markdown, mais fácil de versionar e de ler por agentes); este .docx é a versão de leitura.

# Como utilizar este documento

Este arquivo reúne a visão do produto, as regras iniciais, os requisitos funcionais e não funcionais, as decisões técnicas e os prompts separados por etapa. Ele deve permanecer no repositório em `/docs/PRD.md`.

- Antes de cada etapa, envie ao Claude Code o prompt correspondente da seção 17.
- O Claude deve consultar este documento e o estado real do repositório antes de propor ou alterar código.
- Não implementar todas as fases de uma vez. Cada etapa deve terminar com build, testes, revisão e documentação atualizada.
- Quando houver dúvida ou conflito entre requisitos, o Claude deve apontar a decisão pendente em vez de inventar regras.
- Decisões já tomadas pelo organizador estão registradas na seção 0 e prevalecem sobre sugestões anteriores.

# Sumário

- 0\. Registro de decisões do organizador (v1.1)
- 1\. Visão e objetivos do produto
- 2\. Marca, identidade e direção visual
- 3\. Escopo do MVP e fora de escopo
- 4\. Participantes, perfis e estatísticas individuais
- 5\. Versões do jogo, clubes e estrelas
- 6\. Campeonatos, divisões e motor configurável
- 7\. Sorteio ao vivo estilo Champions League
- 8\. Partidas, resultados e validação
- 9\. Dashboard e campeonato atual
- 10\. Estatísticas, rivalidades e freguesia
- 11\. Hall da Fama e ranking histórico
- 12\. Gerador de artes
- 13\. IA e automações
- 14\. Regulamento inicial
- 15\. Arquitetura, hospedagem e publicação
- 16\. Requisitos não funcionais e critérios de qualidade
- 17\. Prompts de execução por etapa
- 18\. Critérios de aceite e decisões em aberto

# 0. Registro de decisões do organizador (v1.1)

| # | Tema | Decisão |
|--|----------|------------------------------------|
| D1 | Plataformas na 1ª fase | Premissa padrão: na primeira fase de cada campeonato, console enfrenta o mesmo console (PS5 x PS5, Xbox x Xbox, PC x PC). É uma regra do motor (configurável por campeonato) e também consta no regulamento. Fases seguintes podem permitir confronto entre plataformas compatíveis. |
| D2 | Web desde o início | O site público entra no MVP: somente leitura, sem login, mostrando os dados principais. Tudo o que o organizador fizer localmente reflete automaticamente na web. Dados restritos e toda a administração ficam apenas no ambiente local do organizador. |
| D3 | Custo e licenças | Priorizar tecnologias open source e serviços com plano gratuito sem prazo de expiração. Nenhuma dependência obrigatória de serviço pago. |
| D4 | Versões do jogo | O sistema não fica amarrado ao FC 27: suporta FC 26, 27, 28 e versões futuras. Cada campeonato pertence a uma versão do jogo. |
| D5 | Regras: código x documento | Regras que impactam o funcionamento do sistema (pontuação, desempate, WO, restrição de plataforma, alocação de clubes, formato) são parâmetros do motor. Regras de conduta e procedimento (respeito, gravação, queda de conexão) ficam apenas no texto do regulamento. |
| D6 | Onde fica a "experiência Champions" | A experiência de evento estilo Champions League é exclusiva do sorteio. Campeonatos e regras têm menu próprio, administrativo e totalmente personalizável. |
| D7 | Credibilidade | Nenhuma margem para suspeita de armação: sorteios verificáveis publicamente, resultados com trilha de auditoria pública e regras congeladas antes do início. |
| D8 | Clubes, estrelas e divisões | Campeonatos separados por divisões quando houver jogadores suficientes. O pool de clubes começa nos 5 estrelas e desce (4,5; 4; …) conforme a quantidade de jogadores. No primeiro campeonato não haverá divisões: todos os jogadores num pote único; clubes atribuídos por sorteio, automaticamente por estrelas ou por escolha do organizador. Todos os clubes ficam cadastrados na base, com possibilidade de cadastrar mais. |
| D9 | Escopo de uso | Opção A: uma única liga (Griffy). O organizador é o único administrador; ele decide quem é cadastrado e joga. Sem contas de participantes no MVP. |
| D10 | Segurança | Inegociável, mesmo sendo um site entre amigos. Proteção contra DDoS, scripts maliciosos (XSS), uploads perigosos, vazamento de segredos e de dados privados, e ataques à cadeia de dependências. Detalhes na seção 16. |
| D11 | Testes | Sem inflar a suíte: testes obrigatórios para as funcionalidades principais (motor, sorteio, resultados, publicação) e para todos os controles de segurança. Detalhes na seção 16. |

## Decisões do MVP 2 (D12–D19)

Detalhes, prompts M0–M10 e estratégia de branch no roteiro do MVP 2 (local, fora do git). ADRs: ADR-006 e ADR-007.

| # | Tema | Decisão |
|--|----------|------------------------------------|
| D12 | Modalidades | Todo campeonato tem uma modalidade: **Clubes reais** (atual), **Ultimate Team** ou **Clubs (Pro Clubs)**. Rush 5x5 fica reservado para o futuro e reaproveita a estrutura de times. O motor (formatos, sorteio verificável, tabelas, desempates) é o mesmo para todas; muda o competidor e sua identidade. Campeonatos existentes viram "Clubes reais" automaticamente. |
| D13 | Ultimate Team | O participante tem, por versão do jogo, um time UT opcional (nome e escudo; sem escudo, monograma). Num campeonato UT o organizador escolhe os participantes e o sorteio define grupos e confrontos, sem etapa de clubes. Restrições de elenco opcionais por campeonato (overall máximo do elenco, limite de jogadores acima de certo overall, raridade, liga, nacionalidade, regra livre em texto), verificadas por evidência (print do elenco). |
| D14 | Clubs (Pro Clubs) | Competidor é um **time**: nome, sigla, escudo, cores, plataforma, capitão e vice. Jogador é o mesmo perfil de participante, vinculado ao time por inscrição em cada campeonato. Parâmetros: mínimo em campo, mínimo e máximo de elenco, goleiro obrigatório, janela de transferências. Um jogador só pode estar em um time por campeonato. Jogador inscrito após um jogo só fica apto para os seguintes. |
| D15 | Inscrição por links | O organizador gera um **link do capitão** por time; o capitão completa o time e cadastra jogadores ou gera um **link de jogadores**. Links são convites assinados, com validade, escopo (time + campeonato) e revogáveis. Envio protegido por Cloudflare Turnstile e limite de requisições. **Tudo entra numa fila de aprovação**; nada aparece no site ou vale no campeonato antes da aprovação do organizador. Coleta mínima (gamertag/EA ID, nome de exibição, posição, plataforma) e aceite de termos (LGPD). |
| D16 | Tipo de evento e agenda | **Longo** (jogos em dias diferentes) ou **Tiro curto** (começa e termina no mesmo dia, intervalo máximo de 10 min entre partidas). Toda partida tem horário marcado; tolerância padrão de 5 min, depois a partida vira **WO pendente** e o organizador confirma com um clique. Prazo de inscrição de jogador: até 2h antes de cada jogo do time (longo) ou até o início do evento (tiro curto), ambos configuráveis. Gerador de grade para tiro curto com jogos simultâneos e verificação de viabilidade. |
| D17 | Estatísticas individuais (Clubs) | **Opcionais por campeonato, desligadas por padrão.** Quando ligadas, o capitão informa escalação, gols, assistências e craque da partida com print da súmula; o organizador aprova. O campeonato funciona 100% sem elas. |
| D18 | Comunicação | Check-in opcional antes das partidas. Calendário `.ics` por time/participante publicado junto do site. Botões "avisar no WhatsApp" com mensagem pronta. Sem serviços pagos de notificação. |
| D19 | Isolamento do MVP 2 | Desenvolvimento na branch `mvp2` com ambientes de staging próprios (branch `mvp2` do Neon, bucket R2 de staging, prévia do Pages) e release única para produção ao final (prompt M10). O código da `mvp2` roda no canal de release `preview`: a API recusa o perfil Production e qualquer bucket que não seja de staging. |

> **Ajustes do organizador (03/12/2026, prevalecem sobre D13, D14 e D16):** DP-33 (agenda só com tolerância e intervalo entre partidas, do início de uma ao início da próxima; check-in é opção), DP-34 (time sem campos de cor; o jogador fica ligado ao time no cadastro e o elenco é copiado ao inscrever), DP-35 (arquivado sai de tudo), DP-36 (restrições do UT só com overall máximo e raridade) e DP-57 (final do Pro Clubs com vaga repassada). Detalhes em `docs/roadmap.md`.

## Decisões do MVP 3 (D20–D28)

Regras R1–R9 e etapas E0–E10 resumidas no capítulo "MVP 3" de `docs/roadmap.md` (o roteiro completo fica só na máquina do organizador). ADRs: ADR-008, ADR-009 e ADR-010.
Decisão de 03/12/2026: o MVP 3 é feito na branch `mvp2` e sai para produção junto com o MVP 2.

| # | Tema | Decisão |
|--|----------|------------------------------------|
| D20 | Evento | Novo nível acima do campeonato; tipos: avulso, paralelo independente, paralelo com final, divisões e misto por modalidade. Campeonatos existentes viram eventos avulsos (mesmo id). |
| D21 | Participação | Regras R1–R9 no motor e no banco. Eliminado fica liberado para outra competição da mesma modalidade (padrão; opção por competição para manter ativo até o encerramento). Em evento misto, uma competição por modalidade. |
| D22 | Distribuição | Manual, sorteio verificável, zigue-zague por ranking e por plataforma, combináveis. |
| D23 | Clubes no evento | Pool compartilhado, separado ou escalonado; regra de conflito de clube na final escolhida na criação do evento. |
| D24 | Finais | Regras de classificação combináveis, desempate normalizado entre competições; classificado que recusa ou toma WO é substituído pelo próximo da mesma competição, com registro público. |
| D25 | Visibilidade | Hub de eventos, "Ao vivo agora", página do evento e da competição, "seguir" sem login, link pessoal do jogador. |
| D26 | Consolidado | Níveis partida → carreira, categorias separadas, métricas normalizadas, Griffy Rating por categoria. |
| D27 | Escala e segurança | Publicação particionada e incremental, monitoramento de limites, ASVS nível 2, LGPD, flags de funcionalidade, deploy independente. |
| D28 | Parte B | Operação com streamer só após aprovação do admin na web; até lá, administrador único local. |

**Regra de segurança adicional (amplia D10):** a escrita pública de D15 é a única porta de entrada externa do sistema. Ela não acessa o banco de produção diretamente com permissões amplas, não publica nada sozinha e é coberta por testes de segurança dedicados (token adulterado, expirado, revogado, fora de escopo; envio sem Turnstile; excesso de requisições; payloads de XSS; uploads maliciosos).

# 1. Visão e objetivos do produto

A Griffy Champions League será uma plataforma web de administração e acompanhamento de campeonatos entre amigos de EA SPORTS FC, válida para qualquer versão do jogo. O produto deve combinar a organização de uma competição esportiva com a identidade visual de uma transmissão de esports: experiência premium, dados confiáveis, sorteios envolventes, rivalidades, conquistas e conteúdo compartilhável.

## Objetivo principal

Permitir que o organizador administre todo o ciclo de vida de campeonatos — cadastro de participantes, configuração, sorteio, calendário, resultados, classificação, estatísticas, regulamento, encerramento e histórico — com o mínimo possível de trabalho manual, e que os participantes acompanhem tudo pela web sem precisar de login.

## Princípios do produto

- Objetivo e fácil de operar: telas claras, ações importantes evidentes e poucos passos para tarefas frequentes.
- Automação com rastreabilidade: uma informação é cadastrada uma vez e todos os lugares dependentes são atualizados de forma consistente.
- Histórico confiável: preservar resultados, configurações, versões de regulamento e alterações administrativas.
- Transparência como regra (D7): tudo o que afeta o resultado esportivo é verificável publicamente.
- Atemporal (D4): a marca e o histórico atravessam as versões do jogo; o Hall da Fama acumula FC 26, 27, 28…
- Experiência de evento no sorteio (D6): sorteios e anúncios de campeão são atraentes para compartilhar em tela ou transmissão.
- Mobile-first na consulta: os participantes devem visualizar tabelas, jogos e cards confortavelmente no celular, inclusive a partir de links enviados no WhatsApp.

# 2. Marca, identidade e direção visual

## Nome

Nome definido: GRIFFY CHAMPIONS LEAGUE. A marca tem personalidade própria, independente do nome de um clube, participante ou versão do jogo.

## Conceito de logo

Explorar um emblema original que combine três referências: águia ou coruja como símbolo de visão, força e inteligência; atmosfera de fantasia acadêmica/mística inspirada em brasões, casas, pergaminhos e símbolos arcanos; e linguagem visual de futebol competitivo e esports. A referência a Harry Potter deve ser apenas inspiração estética geral (heráldica, magia, coruja, atmosfera), sem copiar personagens, brasões, logotipos, fontes ou elementos protegidos.

- Preferência visual: escudo ou brasão moderno, com uma águia/coruja estilizada e referências sutis a uma bola ou campo.
- Evitar excesso de detalhes, aparência infantil ou cópia de marcas conhecidas.
- Criar versões horizontal, vertical, monocromática, ícone/favicon e versão para fundos claros/escuros.
- Paleta: carvão/preto, dourado envelhecido, branco e uma cor de destaque configurável por temporada.

## Direção de interface

- Tema escuro premium, com contraste acessível e dourado usado como acento, não em todos os elementos.
- Sidebar com navegação persistente; no celular, navegação compacta ou menu recolhível.
- Cards de partidas com escudos dos clubes, avatares/fotos, nomes, placar, status, rodada e competição.
- Animações sutis e microinterações; efeitos marcantes reservados ao sorteio e ao anúncio de campeão (D6).
- Gráficos legíveis, tabelas responsivas, filtros e estados vazios bem desenhados.
- 3D é opcional e progressivo: não comprometer carregamento, acessibilidade ou dispositivos modestos.
- Links compartilhados devem gerar pré-visualização bonita (Open Graph) no WhatsApp.

# 3. Escopo do MVP e fora de escopo

## MVP — primeira versão utilizável

- Aplicação administrativa local (somente o organizador), sem autenticação de participantes.
- Site público somente leitura publicado na web desde o MVP (D2), atualizado automaticamente a partir das ações do organizador.
- Cadastro de versões do jogo, catálogo de clubes com estrelas por versão e importação em lote (CSV).
- Cadastro, edição, ativação/inativação de participantes e suas plataformas/IDs.
- Cadastro e configuração de campeonatos e divisões, modelos reutilizáveis e clonagem de temporadas.
- Formatos: pontos corridos, grupos, mata-mata e grupos + mata-mata.
- Restrição de plataforma por fase (padrão: mesma plataforma na 1ª fase — D1).
- Alocação de clubes por sorteio, automática por estrelas ou manual (D8).
- Sorteio interativo verificável (commit-reveal) com modo de apresentação em tela cheia.
- Geração de confrontos e calendário conforme o formato configurado.
- Cadastro e validação administrativa de resultados; atualização centralizada de tabelas e estatísticas.
- Dashboard, página do campeonato atual, cards de confrontos e perfis com estatísticas da temporada e carreira.
- Hall da Fama com campeões por temporada e ranking histórico de títulos.
- Rivalidades/head-to-head com partidas, vitórias, empates, derrotas, gols pró e contra.
- Página pública de transparência: sorteios verificáveis e histórico de correções.
- Regulamento editável e exportação para PDF, conforme viabilidade da etapa.
- Gerador inicial de artes para partidas, resultados, classificação e campeão.
- Backup automático do banco.

## Fora do MVP — preparar arquitetura, implementar depois

- Login, contas individuais, recuperação de senha e permissões completas para participantes.
- Portal do participante para confirmar resultados, enviar evidências e gerir perfil. *(MVP 2: substituído por links de convite com fila de aprovação, D15, sem contas de participante.)*
- Múltiplas ligas/organizadores (descartado por D9; não modelar agora).
- Notificações por e-mail/WhatsApp/push, integrações externas e streaming incorporado. *(MVP 2: só botões de WhatsApp com mensagem pronta e calendário `.ics`, D18.)*
- Avatar 3D avançado, editor de personagem complexo e recursos sociais extensos.
- IA autônoma para decisões disciplinares ou alteração de resultados: não permitir.

Importante: dados demonstrativos nunca são tratados como dados oficiais nem misturados com a camada real de domínio, e nunca são publicados no site público.

# 4. Participantes, perfis e estatísticas individuais

## Cadastro do participante

- Nome de exibição obrigatório; nome completo opcional (privado).
- Foto de perfil ou imagem escolhida pelo participante; no MVP o organizador gerencia.
- Plataforma(s): PlayStation, Xbox, PC, Switch e outras categorias configuráveis.
- Identificadores independentes: PSN ID, Xbox Gamertag, EA ID, Steam/PC e outros.
- Plataforma de inscrição por campeonato: o participante declara em qual plataforma joga cada edição (usada pela regra D1).
- Status: ativo, inativo, suspenso; observações administrativas (privadas).
- Data de cadastro e histórico de participação em temporadas.
- Avatar ilustrado/customizável como evolução; foto e avatar podem coexistir.

## Perfil e card do jogador

O perfil apresenta resumo da temporada atual e números da carreira, deixando explícito o escopo de cada estatística.

| Indicador | Definição |
|---|---|
| Partidas | Total de partidas oficiais disputadas; separar temporada e carreira. |
| Vitórias / empates / derrotas | Contagem baseada nos resultados oficiais validados. |
| Gols pró / gols contra | Gols marcados e sofridos em partidas oficiais. |
| Saldo de gols | Gols pró menos gols contra. |
| Aproveitamento | Pontos conquistados divididos pelos pontos possíveis, conforme formato aplicável. |
| Títulos / vice-campeonatos | Conquistas históricas vinculadas a campeonatos encerrados. |
| Participações | Campeonatos em que o participante esteve inscrito e efetivamente competiu. |
| Versões jogadas | Em quais versões do jogo (FC 26, 27…) o participante competiu. |

Rating recreativo: se existir, será um "Griffy Rating" com fórmula pública e determinística (ex.: Elo), recalculável a partir dos resultados oficiais. Nunca apresentar uma nota arbitrária como dado oficial. Fica fora do MVP salvo decisão contrária.

## Dados públicos x privados

| Público (site web) | Privado (somente local) |
|------------------|------------------|
| Nome de exibição, foto/avatar, plataforma da edição | Nome completo, observações administrativas |
| Estatísticas, títulos, histórico, rivalidades | IDs de plataforma (PSN, Gamertag, EA ID) — publicar apenas se o participante autorizar |
| Resultados oficiais e motivo público de correções | Evidências brutas (prints, gravações) até decisão de publicação |
| Sorteios e suas provas de verificação | Rascunhos, modo teste, dados de demonstração |

# 5. Versões do jogo, clubes e estrelas

## Versão do jogo (D4)

- Entidade "Versão do jogo" (ex.: EA SPORTS FC 26, FC 27, FC 28), com ano, status (ativa/legada) e regras de compatibilidade entre plataformas daquela versão.
- Cada campeonato pertence a exatamente uma versão. Estatísticas de carreira e Hall da Fama somam todas as versões, com filtro por versão.
- Compatibilidade de plataformas é dado da versão, não código: grupos de compatibilidade (ex.: geração atual PS5/Xbox Series/PC; geração antiga PS4/Xbox One; Switch isolado). Deve ser editável pelo organizador.

## Catálogo de clubes

- Clube como entidade estável (nome, país, liga, escudo, cores) e "clube na versão" com a avaliação em estrelas daquela edição do jogo (5; 4,5; 4; 3,5…) e, opcionalmente, ataque/meio/defesa/geral.
- O catálogo inicial de cada versão é carregado por importação CSV, com fonte e data da coleta registradas. O organizador pode cadastrar, editar e desativar clubes a qualquer momento.
- Seleções nacionais e times especiais (ex.: clássicos/lendas) são suportados como tipos de clube.
- Escudos são enviados pelo organizador; na ausência, exibir monograma gerado com as cores do clube. Não versionar escudos oficiais no repositório público.

# 6. Campeonatos, divisões e motor configurável

O sistema tem um motor de competição reutilizável. Não implementar lógica isolada para cada quantidade de participantes. A estrutura permite etapas configuráveis e regras específicas por campeonato. O menu de Campeonatos é administrativo e totalmente personalizável (D6).

## Regras no motor x regras no texto (D5)

| Vai para o motor (parâmetro com efeito no sistema) | Fica só no texto do regulamento |
|---|---|
| Formato, fases, grupos, turnos, classificados | Conduta, respeito, punições disciplinares |
| Pontuação (vitória/empate/derrota) | Procedimento de queda de conexão |
| Critérios de desempate e sua ordem | Gravação/transmissão e forma de envio de evidência |
| Regras de WO (placar padrão, efeito) | Configurações dentro do jogo (minutos, lesões, clima) |
| Restrição de plataforma por fase (D1) | Comunicação e combinação de horários |
| Alocação de clubes, faixa de estrelas, troca de clube proibida | Exceções formais aprovadas pela organização |
| Prazos por rodada, mando, ida/volta, agregado | |

O regulamento em texto pode exibir automaticamente os parâmetros do motor (ex.: "Vitória: 3 pontos"), para que texto e sistema nunca divirjam.

## Formatos iniciais

- Pontos corridos: turno único ou ida e volta.
- Fase de grupos: grupos, participantes por grupo, jogos e classificação configuráveis.
- Mata-mata: jogo único ou ida e volta, com regras de desempate.
- Grupos + mata-mata: classificação dos grupos alimenta automaticamente a chave eliminatória.
- Evolução futura opcional: fase de liga em modelo suíço (estilo Champions atual).

## Restrição de plataforma por fase (D1)

- Cada fase tem a política: "somente mesma plataforma" (padrão da 1ª fase), "plataformas compatíveis" ou "livre".
- Com "somente mesma plataforma", grupos e confrontos são formados dentro de cada plataforma (potes por plataforma).
- Caso uma plataforma tenha poucos jogadores para formar grupo/confronto válido, o sistema deve bloquear o sorteio e exigir decisão do organizador (ex.: unir com plataforma compatível); nunca resolver sozinho.

## Divisões (D8)

- Um campeonato pode ter uma ou mais divisões (ex.: Série A, Série B), cada uma com seus participantes, formato e faixa de clubes.
- Primeira edição: divisão única, todos os jogadores num pote único.
- Quando houver histórico, a distribuição entre divisões usa critério configurável (ex.: classificação da edição anterior, ranking histórico); acesso/rebaixamento fica como evolução, a definir.

## Alocação de clubes (D8)

Três modos, escolhidos por campeonato ou divisão e registrados publicamente:

1. Sorteio do pool por estrelas: o sistema monta o pool a partir dos clubes mais bem avaliados (5 estrelas e, se faltar, 4,5; 4; …) até ter clubes suficientes para todos os participantes, e o sorteio distribui.
2. Automático por estrelas: mesmo pool, distribuído de forma determinística por regra configurada.
3. Escolha do organizador: o organizador define o clube de cada participante. Para preservar a credibilidade (D7), toda escolha manual aparece como "definida pela organização" na página pública.

Regras associadas: quando a faixa de estrelas de corte tiver mais clubes do que vagas, a escolha dentro dessa faixa é por sorteio; clube não se repete na mesma divisão (configurável); troca de clube após o sorteio é bloqueada, salvo exceção formal auditada.

## Configurações por campeonato

- Nome, temporada/edição, versão do jogo, descrição, banner, logo e status (rascunho, inscrições, sorteio, em andamento, encerrado, arquivado).
- Divisões, participantes, plataforma de inscrição e política de plataforma por fase.
- Formato, grupos, participantes por grupo, classificados por grupo e número de turnos.
- Pontuação, critérios de desempate (lista ordenada) e regras de WO.
- Configuração de partidas: mando, ida/volta, final, terceiro lugar e desempates.
- Datas de início/fim, prazo por rodada e fuso horário (padrão America/Sao_Paulo).
- Clubes: modo de alocação, faixa de estrelas, restrições.
- Regulamento associado e versão congelada para aquela edição.

## Congelamento

Ao sair do status "inscrições", as regras do motor e o regulamento são congelados e publicados com um identificador de versão. Alterações posteriores exigem ação administrativa auditada e ficam visíveis no histórico público.

## Modelos e clonagem

Permitir salvar qualquer configuração como modelo, criar campeonato a partir de modelo e clonar o campeonato anterior. A clonagem copia regras e estrutura, nunca placares, estatísticas, validações ou ocorrências.

# 7. Sorteio ao vivo estilo Champions League

O sorteio é o único lugar com experiência de evento estilo Champions (D6). O organizador compartilha a tela ou transmite; no MVP não há streaming integrado, apenas uma rota de sorteio em tela cheia.

## Experiência desejada

- Tela de abertura com marca, nome da temporada, versão do jogo, data e participantes inscritos.
- Animação de bolas/esferas ou envelopes, revelação gradual e som opcional controlável.
- Etapas separadas: sorteio de grupos/confrontos e sorteio de clubes, quando aplicável.
- Mostrar nome, foto/avatar, plataforma e clube sorteado (com estrelas) em cada revelação.
- Apresentar os grupos montados em tempo real e a composição final.
- Pausar, avançar, voltar visualmente e retomar sem alterar o resultado já sorteado.
- Modo de teste separado do oficial e nunca publicado.

## Sorteio verificável — anti-armação (D7)

1. Antes do sorteio oficial, o sistema gera uma semente secreta e publica no site o compromisso (hash SHA-256 da semente), junto com a lista ordenada de participantes, potes, clubes elegíveis e restrições.
2. O sorteio é calculado de forma determinística a partir da semente, com algoritmo documentado (ex.: Fisher–Yates sobre gerador pseudoaleatório criptográfico semeado).
3. A animação apenas revela o resultado já calculado; nunca escolhe.
4. Após confirmar, a semente é revelada e publicada. Qualquer pessoa pode conferir na página de transparência que o hash confere e que a mesma semente reproduz exatamente o mesmo resultado (verificador público no próprio site).
5. Registrar data, responsável, sequência e versão do algoritmo. Após confirmação, bloquear alterações comuns; correções exigem ação administrativa auditada e ficam públicas.

Potes e restrições (ex.: mesma plataforma na 1ª fase, cabeças de chave) são entradas do sorteio e também ficam publicadas antes dele.

# 8. Partidas, resultados e validação

## Card de confronto

Cada partida tem um card com os dois jogadores, avatares/fotos, clubes da temporada, placar, competição, divisão, grupo/rodada ou fase, data/prazo e status. Funciona em lista, calendário, dashboard e perfil.

## Estados de partida

| Estado | Uso |
|---|---|
| Agendada | Confronto criado, ainda sem resultado. |
| Aguardando resultado | Partida realizada, resultado ainda não informado. |
| Em validação | Resultado informado e aguardando análise do organizador. |
| Confirmada | Resultado oficial e refletido nas estatísticas. |
| Contestada | Divergência apontada. |
| WO | Resultado administrativo aplicado conforme regulamento. |
| Cancelada / anulada | Sem efeito esportivo, com justificativa e trilha de auditoria. |

## Fluxo de lançamento

1. Selecionar partida e informar placar.
2. Opcionalmente registrar autores dos gols, assistências, cartões e observações, se o campeonato usar esses dados.
3. Anexar imagem do placar e/ou link de gravação como evidência.
4. No MVP o organizador valida; a confirmação pelos jogadores fica preparada para o futuro.
5. Somente resultados confirmados alimentam classificação e estatísticas oficiais e são publicados.
6. Correções geram evento de auditoria com valor anterior, valor novo, data e motivo; o motivo público aparece no histórico de correções do site.

Os resultados são registrados como eventos imutáveis; classificação, artilharia e estatísticas são sempre derivadas desses eventos. Não manter cópias manuais. Cache/read models apenas para performance e publicação, sempre reconstruíveis.

# 9. Dashboard e campeonato atual

Home como painel de leitura rápida. Mesma informação no admin local e no site público (sem as ações administrativas).

- Banner do último campeão, com foto/arte, vice e placar final/agregado identificado.
- Resumo do campeonato ativo: participantes, partidas disputadas, pendentes, gols e média de gols.
- Classificação resumida e link para tabela completa.
- Artilheiro, melhor defesa, maior goleada, sequência de vitórias e outros recordes da edição.
- Últimos resultados e próximos confrontos em cards.
- Avisos do organizador.
- Sem campeão ou campeonato ativo: estados vazios, sem inventar informação.

## Página do campeonato

Abas: visão geral, divisões, grupos/classificação, calendário, partidas, mata-mata, estatísticas, participantes, clubes, regulamento e transparência. Filtros por divisão, grupo, rodada, fase, plataforma e status.

# 10. Estatísticas, rivalidades e freguesia

## Estatísticas da temporada e carreira

- Artilharia e gols sofridos; vitórias, empates, derrotas e aproveitamento.
- Maior goleada a favor/contra, maior sequência de vitórias, invencibilidade e jejum.
- Mais jogos, mais gols, melhor defesa e melhor campanha.
- Comparação entre temporadas e entre versões do jogo.
- Filtros por campeonato, divisão, temporada, versão do jogo, plataforma e período.

## Rivalidade / confronto direto

Destacar automaticamente os pares que mais se enfrentaram, sem rivalidade escolhida manualmente.

- Total de partidas, vitórias de cada um, empates, gols pró/contra e saldo.
- Últimos resultados e sequência recente; maior goleada e placares mais frequentes.
- Competições, temporadas e versões em que se enfrentaram.
- Rótulos recreativos (rivalidade equilibrada, freguesia, carrasco) com critérios transparentes e mínimo configurável de confrontos (padrão: cinco), sempre exibindo os números que sustentam o rótulo.

# 11. Hall da Fama e ranking histórico

Registro permanente das temporadas e conquistas, somando todas as versões do jogo.

| Ranking | Ordenação sugerida |
|---|---|
| Maiores campeões | Títulos oficiais; desempate por vices e participações. |
| Mais finais disputadas | Finais alcançadas. |
| Mais vice-campeonatos | Segundos lugares. |
| Mais participações | Campeonatos disputados. |
| Mais vitórias na carreira | Vitórias em partidas oficiais. |
| Maior artilheiro histórico | Gols marcados. |
| Melhor aproveitamento | Percentual de pontos, com mínimo de partidas configurável. |
| Mais jogos disputados | Partidas oficiais. |

Cada ranking abre o perfil e mostra quais temporadas compõem o total. Distinguir categorias de competição (principal, divisão inferior, copa, amistoso) e divisões, por configuração.

## Registro de temporada encerrada

- Campeão, vice, pódio e participantes, por divisão.
- Chaveamento/tabela final, estatísticas e recordes.
- Artilheiro, melhor defesa, melhor campanha e prêmios configurados.
- Clubes utilizados por cada participante e modo de alocação.
- Regulamento vigente, prova do sorteio e histórico de correções.
- Arte oficial de campeão e resumo compartilhável.

Campeonatos anteriores ao sistema podem ser importados como históricos, marcados como "importado".

# 12. Gerador de artes

Peças visuais consistentes com a identidade Griffy Champions League, para compartilhar no grupo.

## Templates prioritários

- Pré-jogo, resultado, classificação, artilharia, rivalidade, campeão e sorteio/grupos.

Formatos 1080×1080 e 1080×1920. Dados vêm diretamente do sistema, nunca redigitados. Templates determinísticos renderizam nomes, placares e números; IA nunca renderiza texto crítico. Não gerar arte com informação não confirmada. A mesma base de templates gera as imagens de pré-visualização (Open Graph) dos links públicos.

# 13. IA e automações

A IA é assistente e aceleradora, não autoridade sobre o resultado esportivo. Priorizar automações determinísticas. Qualquer IA deve ser opcional e sem custo obrigatório (D3).

| Recurso | Comportamento esperado |
|---|---|
| Geração de regulamento | Montar documento a partir das configurações do motor. |
| Resumo da rodada | Texto com resultados, destaques e próximos jogos usando dados oficiais. |
| Prévia de confronto | Histórico e estatísticas, sem prever resultado como fato. |
| Sugestão de calendário | Distribuição respeitando prazos e disponibilidade. |
| Alertas | Jogos próximos do prazo, resultados pendentes e inconsistências. |
| Assistente administrativo | Responder perguntas sobre dados do campeonato. |
| Artes | Selecionar template e preencher dados oficiais. |

Toda saída de IA é revisável antes de publicar. A IA nunca altera placares, aplica WO, suspende participantes, define punições ou altera sorteios.

# 14. Regulamento inicial

Base de trabalho sujeita à aprovação do organizador. Cada campeonato tem sua versão congelada. Itens marcados com [motor] são parâmetros do sistema (D5); os demais são apenas texto.

## Versão do jogo e plataformas

- Cada campeonato informa a versão do EA SPORTS FC em disputa. [motor]
- Primeira fase: confrontos somente entre jogadores da mesma plataforma (PS5 x PS5, Xbox x Xbox, PC x PC). [motor]
- Fases seguintes: confronto entre plataformas apenas quando a versão do jogo e o crossplay permitirem, conforme definido no campeonato. [motor]

## Clubes

- O pool de clubes parte dos clubes de 5 estrelas e desce de meia em meia estrela até cobrir todos os participantes. [motor]
- A atribuição pode ser por sorteio, automática por estrelas ou definida pela organização; o modo é informado antes do início e exibido publicamente. [motor]
- Cada jogador permanece com o clube atribuído durante toda a competição; troca proibida, salvo exceção formal aprovada e registrada. [motor]

## Sorteio

- Grupos, confrontos e clubes são sorteados ao vivo pelo sistema Griffy, com prova de verificação publicada antes e depois do sorteio. [motor]

## Fase de grupos

- Ida e volta, todos contra todos dentro do grupo, conforme calendário. [motor]
- Vitória: 3 pontos; empate: 1 ponto; derrota: 0 ponto. [motor]
- Desempate: pontos, saldo de gols, gols marcados, confronto direto, maior número de vitórias e, persistindo, partida de desempate. [motor] A aplicação do confronto direto em empates múltiplos deve ser definida antes do campeonato.

## Mata-mata

- Ida e volta, salvo formato específico da final. [motor]
- Melhor campanha decide o segundo jogo em casa. [motor]
- Igualdade no agregado: critério definido antes da competição (terceiro jogo, prorrogação/pênaltis). [motor]

## Gravação e evidências

- Transmissão ao vivo é opcional.
- Gravação da partida é obrigatória, observando limitações técnicas e alternativas acordadas.
- Mandante envia foto do placar final no grupo e marca o visitante.
- Link/arquivo da gravação pode ser solicitado em contestação; definir prazo de retenção.
- Sem evidência suficiente, a organização pode solicitar esclarecimentos ou determinar repetição conforme regra publicada.

## Queda de conexão

- Registrar minuto, placar e circunstâncias.
- Proposta: reiniciar e jogar o tempo restante, mantendo o placar no momento da interrupção.
- Confirmado pelos dois jogadores sempre que possível e comprovado por evidência.

## Prazos e WO

- Cada rodada tem prazo definido; jogadores combinam dia e horário. [motor: prazo]
- Ausência total pode gerar WO, placar padrão inicial 1×0. [motor]
- Definir tolerância, tentativas de contato, comprovação e reincidência antes do início.

## Configurações de partida

- 6 minutos por tempo; lesões desligadas; clima limpo; configurações competitivas padrão.
- Sem restrição de câmera ou controle, salvo decisão publicada.

## Conduta

- Respeito entre participantes; provocações saudáveis sem ultrapassar limites.
- Ofensas graves, assédio, discriminação ou brigas podem gerar advertência ou eliminação após análise.

## Transparência

- O sorteio é verificável publicamente; correções de resultado ficam registradas com motivo no site.

# 15. Arquitetura, hospedagem e publicação

## Visão geral (decisão proposta — ADR-001)

Modelo "admin local, leitura pública estática":

1. **Admin local** (somente na máquina do organizador): API ASP.NET Core .NET 11 + app React de administração, rodando em localhost. Não existe tela de administração na internet.
2. **Banco oficial na nuvem**: PostgreSQL gerenciado no Neon (plano gratuito sem prazo e sem pausa definitiva; compute escala a zero e acorda sob demanda). O admin local grava diretamente nele, então os dados não dependem do computador do organizador.
3. **Publicação automática**: após cada ação que muda dado público (resultado confirmado, sorteio, encerramento…), a API gera os "read models" públicos em JSON e envia para o Cloudflare R2 (object storage gratuito, sem custo de saída). Imagens (fotos, escudos, artes) também ficam no R2.
4. **Site público**: app React estático no Cloudflare Pages, que lê os JSONs publicados. Não acessa o banco, não tem segredos, não tem login e carrega rápido mesmo sem nenhum servidor ligado.
5. **Backup**: GitHub Actions agendado executa pg_dump e guarda cópias em bucket privado do R2; exportação manual também disponível no admin.

Benefícios: custo zero, sem cold start no site público, superfície de ataque mínima (nada administrativo exposto), dados públicos sempre consistentes com o banco e independência do PC estar ligado para os participantes consultarem.

Limitação aceita: só é possível administrar a partir de uma máquina com o ambiente local (o organizador pode instalar em outra máquina quando precisar).

Alternativas consideradas: Supabase (descartado como banco principal porque projetos gratuitos são pausados após 7 dias de baixa atividade); API .NET hospedada em Render/Koyeb gratuitos (descartado: hibernação com 30–60 s de cold start e disco efêmero); Postgres gratuito do Render (descartado: expira).

## Stack

| Camada | Tecnologia | Observação |
|----------|----------|------------------------|
| Frontends | React + TypeScript + Vite | Dois apps: `admin` (local) e `public` (Cloudflare Pages), com pacote de UI compartilhado. |
| UI | Tailwind CSS + shadcn/ui | Componentes acessíveis, tema escuro premium. |
| Ícones/animações | Lucide + Framer Motion | Animações marcantes só no sorteio e campeão. |
| Gráficos | Recharts | Estatísticas e comparativos. |
| Dados no front | TanStack Query + TanStack Router | Cache e rotas tipadas. |
| Monorepo | pnpm workspaces | `apps/admin`, `apps/public`, `packages/ui`, `packages/contracts`. |
| Backend | ASP.NET Core .NET 11 | API REST local, validação e regras de negócio. Política: sempre a versão estável mais recente do .NET (atualizar a cada novembro). |
| Arquitetura | Clean Architecture pragmática + monólito modular | Domain, Application, Infrastructure, Api. Motor de competição isolado e puro (sem I/O). |
| Persistência | EF Core + Npgsql + PostgreSQL | Migrations versionadas. Local: Postgres em Docker; oficial: Neon. |
| Publicação | AWSSDK.S3 → Cloudflare R2 | Read models JSON versionados + imagens. |
| Artes | Renderização por template (HTML/SVG → PNG) | Determinística; também gera imagens Open Graph. |
| Testes | xUnit, FluentAssertions, NSubstitute; Testcontainers (Postgres); Vitest + Testing Library; Playwright | Motor com cobertura alta. |
| Execução local | Docker Compose | Postgres local para desenvolvimento e testes. |
| CI/CD | GitHub + GitHub Actions | Build/testes em PR; deploy do `public` no Cloudflare Pages; backup agendado. |

Observação sobre licenças: os itens acima são open source. GitHub, Cloudflare e Neon são serviços com plano gratuito (não open source); limites verificados em 27/11/2026 e que devem ser revalidados antes de cada mudança: Neon Free 1 GB de storage e 100 CU-horas/mês por projeto; Cloudflare R2 10 GB e 10 milhões de leituras/mês sem custo de egress; Cloudflare Pages com arquivos estáticos gratuitos.

## Política de versões

- Sempre trabalhar na versão estável mais recente de cada tecnologia: .NET (hoje 11), Node.js LTS (hoje 26), pnpm, TypeScript, React, Vite, EF Core, PostgreSQL e bibliotecas.
- Nunca usar versões preview, RC, alpha ou "Current" não-LTS do Node em produção.
- Fixar versões no repositório (global.json, .nvmrc/engines, packageManager do pnpm, imagem do Postgres) para builds reproduzíveis, e atualizar de forma deliberada: winget/nvm para a máquina e Dependabot/Renovate para as dependências do projeto.
- O repositório terá um `nuget.config` próprio (somente nuget.org, com `<clear/>`), para não depender de feeds ou mapeamentos de pacotes configurados na máquina para outros projetos.

## Ambiente preparado (27/11/2026)

| Ferramenta | Versão |
|---|---|
| Windows 11 Pro | 16 GB RAM, ~100 GB livres em D: |
| Git | 2.56.1 (longpaths, branch padrão main) |
| Node.js | 26.13.1 LTS, gerenciado pelo nvm-windows |
| pnpm | 12.23.0 (instalado via winget, independente do Node) |
| .NET SDK | 11.0.100 (principal) e 10.0.404 (LTS de reserva) |
| dotnet-ef | 11.0.0 |
| Docker Desktop | 29.9.3, WSL 2, zerado (sem containers, imagens ou volumes) |
| VS Code | 1.148 com C# Dev Kit, ESLint, Prettier, Tailwind, Containers, EditorConfig, Postgres, Vitest e Playwright |
| GitHub CLI | 2.106, autenticado |

Pendentes fora da máquina: contas gratuitas no Cloudflare e no Neon (necessárias apenas na etapa de publicação).
- Atualizações de major passam por build e testes verdes antes de entrar na branch principal.

## Ambientes e segredos

- `Local/Development`: Postgres em Docker, publicação para pasta local ou bucket de teste.
- `Production`: Neon + R2 + Pages. Connection string e chaves R2 apenas em user-secrets/.env local e em GitHub Secrets; nunca no repositório nem no frontend.
- Dados de demonstração e modo teste do sorteio nunca são publicados em produção.

## Separação entre participante e usuário

Participante é a pessoa que joga. No MVP existe um único operador (o organizador) e nenhum login de participante. Manter o domínio livre de suposições que impeçam, no futuro, uma entidade User vinculada opcionalmente a Participant.

## Domínio sugerido (ponto de partida, validar antes de criar)

- GameVersion, PlatformCompatibilityGroup, Platform
- Club, ClubEdition (estrelas por versão)
- Participant, PlatformIdentity
- Competition, Season, Division, CompetitionTemplate
- CompetitionStage (com PlatformPolicy), Group, GroupMembership
- ClubAssignment (modo: sorteio/automático/manual)
- Draw, DrawCommitment, DrawStep
- Match, MatchResultEvent, MatchEvidence, MatchEvent
- RuleSet (pontuação, desempates, WO), RegulationVersion
- Standing / PlayerStatistics / HeadToHead (derivados)
- Achievement, TitleRecord
- AuditLog, PublicationLog

# 16. Requisitos não funcionais e critérios de qualidade

- Consistência: resultados oficiais atualizam tabelas e estatísticas de forma transacional e reproduzível.
- Transparência: sorteios verificáveis e correções públicas (D7).
- Auditoria: registrar ações administrativas críticas e correções.
- Segurança: conforme a subseção "Segurança (D10)" abaixo.
- Privacidade: publicar apenas dados da coluna "público" (seção 4); IDs de plataforma só com autorização.
- Performance: site público estático; imagens otimizadas; sem 3D pesado no carregamento inicial.
- Acessibilidade: contraste, navegação por teclado, labels, estados e feedback compreensíveis.
- Responsividade: desktop, tablet e celular.
- Confiabilidade: backup automático e procedimento de restauração documentado e testado.
- Custo: zero obrigatório; documentar limites gratuitos e o que acontece ao atingi-los.
- Manutenibilidade: código sem duplicação, nomes claros, documentação atualizada, ADRs para decisões.
- Qualidade: build limpo, testes automatizados e critérios de aceite por fase, conforme a subseção "Estratégia de testes (D11)".

## Segurança (D10)

A arquitetura já elimina a maior parte dos riscos: o site público é estático, não tem servidor próprio, login, formulários nem acesso ao banco; a administração só existe no computador do organizador. Sobre essa base:

**Camada pública (Cloudflare)**

- Site e arquivos públicos servidos pela rede da Cloudflare, que absorve ataques DDoS na borda; como não há servidor de aplicação exposto, não há o que derrubar por excesso de requisições.
- HTTPS obrigatório com HSTS.
- Cabeçalhos de segurança em todas as respostas (arquivo `_headers` do Pages): Content-Security-Policy restritiva (sem scripts inline, sem `eval`, apenas origens próprias e o domínio do R2), X-Content-Type-Options `nosniff`, Referrer-Policy, Permissions-Policy, `frame-ancestors 'none'` (impede o site de ser embutido por terceiros).
- Proteções gratuitas da Cloudflare ativadas: regras gerenciadas de WAF disponíveis no plano, modo contra bots e uma regra de limitação de requisições, se houver domínio próprio.
- Bucket público do R2 somente leitura; escrita apenas com token restrito àquele bucket, guardado só na máquina do organizador e no GitHub Secrets.

**Conteúdo e scripts maliciosos (XSS)**

- Todo texto vindo de cadastro (nomes, observações públicas, avisos, regulamento) é tratado como dado, nunca como HTML: React escapa por padrão; `dangerouslySetInnerHTML` proibido, salvo no regulamento em Markdown, que passa por sanitização (DOMPurify) com lista fechada de tags.
- Os JSONs publicados são validados contra o contrato (schema) antes do envio e na leitura pelo site.
- Geração de artes e imagens Open Graph escapa todo texto inserido nos templates.

**Uploads (fotos, escudos, evidências)**

- Aceitar apenas PNG, JPEG e WebP, verificados pelo conteúdo do arquivo (assinatura), não pela extensão; SVG proibido.
- Limite de tamanho e de dimensões; toda imagem é decodificada e regravada pelo sistema, o que descarta conteúdo embutido e remove metadados (EXIF/GPS).
- Nome do arquivo gerado pelo sistema; tipo de conteúdo fixado no upload ao R2.

**Administração local e API**

- API escuta somente em `127.0.0.1`; validação do cabeçalho Host (somente `localhost`) contra DNS rebinding; CORS liberado apenas para a origem do admin local.
- Token local obrigatório em toda requisição da API (gerado na instalação, guardado em user-secrets), para que nenhum site aberto no navegador consiga acionar a API local.
- Validação server-side de todas as entradas; consultas apenas via EF Core/parâmetros (sem SQL concatenado).
- Erros não expõem detalhes internos; logs sem segredos e sem dados pessoais.

**Banco de dados e segredos**

- Conexão com o Neon somente via TLS; usuário da aplicação com privilégios mínimos, separado do usuário de migrations.
- Segredos apenas em user-secrets/.env local (fora do Git) e GitHub Secrets; `.env.example` sem valores reais.
- Backups em bucket privado, com acesso restrito.
- Autenticação em dois fatores obrigatória nas contas GitHub, Cloudflare e Neon.

**Cadeia de dependências e repositório**

- Lockfiles versionados (`pnpm-lock.yaml`, `packages.lock.json`); scripts de instalação de pacotes bloqueados por padrão no pnpm, liberados apenas para os necessários.
- CI com auditoria de vulnerabilidades (`pnpm audit`, `dotnet list package --vulnerable`), varredura de segredos (gitleaks) e atualizações via Dependabot.
- GitHub Actions fixadas por hash de commit e com permissões mínimas.
- Branch principal protegida: merge somente com CI verde.

**Privacidade e integridade**

- Teste automático garante que nenhum campo privado (seção 4) aparece nos JSONs públicos.
- Sorteios com commit-reveal e correções públicas (D7) também protegem contra manipulação dos dados.

## Estratégia de testes (D11)

Testes enxutos e focados no que quebra o campeonato ou a segurança. Não perseguir porcentagem de cobertura fora do domínio.

| Área | O que precisa de teste | Tipo |
|---|---|---|
| Motor de competição | Pontuação, cada critério de desempate, empates múltiplos, geração de grupos, calendário, chaveamento, BYE, ida/volta e agregado, restrição de plataforma | Unitário (xUnit) |
| Sorteio | Determinismo (mesma semente = mesmo resultado), hash confere, restrições respeitadas, verificador público reproduz o resultado | Unitário + componente (Vitest) |
| Resultados | Confirmação, correção, anulação e WO refletem corretamente classificação e estatísticas | Integração (Testcontainers + Postgres) |
| Publicação | JSON gerado segue o contrato; nenhum dado privado ou de demonstração publicado | Integração |
| Segurança | Cabeçalhos e CSP presentes no site; uploads rejeitam SVG, arquivos disfarçados e tamanhos excessivos; API recusa Host diferente de localhost e requisições sem token; nomes com payloads de XSS são exibidos como texto | Unitário + integração + E2E |
| Fluxos críticos | Criar campeonato → sortear → lançar resultado → ver no site público | E2E (Playwright), poucos cenários |

Regra: todo bug corrigido ganha um teste que o reproduz. CI bloqueia merge com teste falhando.

# 17. Prompts de execução por etapa

Instrução geral: manter este documento em `/docs/PRD.md` e enviar ao Claude Code o prompt da etapa. O Claude lê o documento inteiro, em especial a seção 0, antes de trabalhar.

## PROMPT 00 — Ambiente, descoberta e plano técnico

> Leia integralmente /docs/PRD.md, com atenção às decisões da seção 0.
>
> Nesta etapa, NÃO implemente funcionalidades.
>
> 1. Verifique o ambiente da máquina (Git, Node.js LTS mais recente, pnpm, .NET SDK estável mais recente, Docker, IDE) conferindo com a tabela "Ambiente preparado" da seção 15; se algo divergir, orientar a correção antes de seguir.
> 2. Inspecione o repositório e não sobrescreva trabalho existente.
>
> Entregue:
> 1. Resumo executivo do produto e do MVP.
> 2. Matriz de requisitos funcionais e não funcionais.
> 3. Ambiguidades, conflitos e decisões pendentes.
> 4. Arquitetura conforme seção 15 (admin local, Neon, publicação em R2, site estático no Pages), com riscos e confirmação dos limites gratuitos vigentes.
> 5. Modelo de domínio inicial, incluindo GameVersion, ClubEdition, Division, PlatformPolicy e Draw verificável.
> 6. Fluxos: criar campeonato, configurar formato e divisões, alocar clubes, sortear, gerar calendário, lançar/validar resultado, publicar, encerrar temporada.
> 7. Estratégia de cálculo derivado (eventos → classificação, estatísticas, rivalidades, Hall da Fama) e de publicação dos read models.
> 8. Estratégia de testes e critérios de aceite.
> 9. Roadmap técnico em tarefas pequenas com dependências.
>
> Não invente regras de competição. Crie /docs/architecture.md, /docs/adr/ (começando por ADR-001 da seção 15), /docs/domain-model.md e /docs/roadmap.md.

## PROMPT 01 — Fundação, monorepo, design system e pipeline de publicação

> Leia o PRD e a documentação técnica. Implemente somente a fundação.
>
> - Monorepo: apps/admin, apps/public, packages/ui, packages/contracts (pnpm workspaces) e solução .NET 11 (Domain, Application, Infrastructure, Api, testes).
> - Docker Compose com Postgres local; EF Core configurado com migration inicial vazia.
> - Configuração por ambiente; segredos via user-secrets/.env, nunca versionados; .env.example documentado.
> - Tema escuro premium Griffy (carvão, dourado, branco, acento por temporada), tipografia, componentes base, sidebar responsiva e estados vazios no pacote ui.
> - Navegação do admin: Dashboard, Participantes, Versões & Clubes, Campeonatos, Calendário, Estatísticas, Rivalidades, Hall da Fama, Sorteio, Regulamento, Transparência, Configurações e Backups.
> - Navegação do public: Início, Campeonato atual, Tabelas, Jogos, Jogadores, Rivalidades, Hall da Fama, Regulamento, Transparência.
> - Esqueleto da publicação: serviço que grava um JSON de manifesto em storage S3-compatível (pasta local em desenvolvimento, R2 em produção) e app public que o lê.
> - GitHub Actions: build e testes em PR; deploy do apps/public no Cloudflare Pages.
> - Identidade provisória do emblema (águia/coruja, heráldica, futebol), original.
>
> - Base de segurança (seção 16): API só em 127.0.0.1 com validação de Host e token local; `_headers` com CSP e demais cabeçalhos no apps/public; nuget.config próprio; lockfiles; CI com testes, auditoria de vulnerabilidades, gitleaks e Dependabot; Actions fixadas por hash.
> - Projetos de teste criados (xUnit, Vitest, Playwright) com os primeiros testes de segurança: cabeçalhos do site, recusa de Host/token inválidos na API.
>
> Sem regras de campeonato nesta etapa. Mocks isolados e nunca publicados. Rode build, lint e testes; documente.

## PROMPT 02 — Versões do jogo, clubes e participantes

> Leia o PRD (seções 4 e 5). Implemente de ponta a ponta:
>
> - CRUD de versões do jogo e grupos de compatibilidade de plataforma.
> - Catálogo de clubes e ClubEdition com estrelas por versão; importação CSV com validação, fonte e data; cadastro manual; upload de escudo com fallback de monograma.
> - CRUD de participantes: nome de exibição, nome completo opcional, foto, status, observações e múltiplas identidades de plataforma.
> - Marcação de campos públicos x privados e publicação dos perfis públicos.
>
> Sem login de participantes e sem rating arbitrário. Persistência real, migrations, validações e testes.

## PROMPT 03 — Campeonatos, divisões e motor de competição

> Leia o PRD (seção 6). Implemente o núcleo de campeonatos e o motor configurável.
>
> - CRUD de campeonato/temporada vinculado a uma versão do jogo, com status de ciclo de vida e congelamento de regras.
> - Divisões, inscrição de participantes com plataforma da edição.
> - RuleSet: pontuação, lista ordenada de critérios de desempate (strategy por critério), WO.
> - Formatos: pontos corridos, grupos, mata-mata, grupos + mata-mata; ida/volta e jogo único.
> - PlatformPolicy por fase (mesma plataforma / compatíveis / livre), bloqueando configurações inviáveis com mensagem clara.
> - Alocação de clubes: pool por estrelas descendente, modo sorteio, automático e manual (manual sempre marcado como "definido pela organização").
> - Modelos e clonagem sem copiar resultados.
> - Motor puro (sem I/O) com testes unitários robustos: grupos, calendário, classificação, desempates, chaveamento, número ímpar, BYE.
>
> Antes de codificar, apresente plano curto e decisões pendentes. Sem sorteio animado nem artes.

## PROMPT 04 — Sorteio verificável e modo apresentação

> Leia o PRD (seção 7).
>
> - Commit-reveal: gerar semente, publicar hash SHA-256 e entradas (participantes, potes, clubes elegíveis, restrições) antes do sorteio; revelar semente ao confirmar.
> - Algoritmo determinístico documentado e versionado; mesmas entradas + semente = mesmo resultado.
> - Página pública de transparência com verificador que recalcula o sorteio no navegador e compara com o publicado.
> - Modo apresentação em tela cheia estilo Champions: abertura, bolas/envelopes, revelação de jogador, plataforma e clube com estrelas, grupos montando em tempo real, som opcional.
> - Controles iniciar, pausar, avançar, voltar visualmente e concluir, sem alterar o resultado.
> - Modo teste separado e nunca publicado.
> - Bloqueio após confirmação; correção apenas por ação auditada e pública.
>
> Testes de determinismo, integridade, distribuição e reprodução pelo verificador.

## PROMPT 05 — Jogos, calendário, resultados e classificação

> Leia o PRD (seção 8).
>
> - Gerar partidas e rodadas conforme formato e PlatformPolicy.
> - Card de confronto completo; calendário e filtros.
> - Lançamento de placar, evidências e eventos opcionais; estados de partida.
> - Resultados como eventos imutáveis; classificação e estatísticas derivadas; correções e WO auditados com motivo público.
> - Publicação automática dos read models após cada confirmação.
> - Testes: pontuação, saldo, desempates, ida/volta, agregado, correção e anulação.
>
> Liste as decisões pendentes que impedem concluir algum formato.

## PROMPT 06 — Dashboard, estatísticas e perfis

> Conecte admin e public aos dados reais: dashboard, campeonato atual, estatísticas de temporada/carreira/versão, recordes e perfis. Todos os números vêm da fonte oficial; nada de cálculo duplicado no frontend. Testes de consulta, incluindo resultados corrigidos e anulados.

## PROMPT 07 — Rivalidades, freguesia e Hall da Fama

> Implemente rivalidades automáticas com rótulos transparentes e mínimo configurável, e o Hall da Fama somando todas as versões do jogo, com rankings rastreáveis, categorias de competição e divisões, e importação de campeonatos históricos. Temporadas encerradas só mudam com auditoria.

## PROMPT 08 — Gerador de artes e pré-visualização de links

> Templates determinísticos: pré-jogo, resultado, classificação, artilharia, rivalidade, campeão e sorteio, em 1080×1080 e 1080×1920, com dados do sistema e pré-visualização. Gerar também as imagens Open Graph das páginas públicas. Testar nomes longos, ausência de foto e clubes sem escudo. Nunca gerar arte com dado não confirmado.

## PROMPT 09 — Regulamento, configurações, auditoria e backup

> - Editor de regulamento com versionamento e congelamento por edição; parâmetros do motor exibidos automaticamente no texto; exportação PDF.
> - Configurações gerais de marca e padrões.
> - Audit log e página pública de histórico de correções.
> - Backup automático (GitHub Actions + pg_dump → R2 privado), exportação manual e restauração validada com confirmação.
>
> Edição de regulamento nunca altera campeonatos encerrados. Testar exportação e restauração.

## PROMPT 10 — Automações e IA opcional

> Primeiro automações determinísticas: alertas de prazo, resumos de rodada, regulamento a partir das configurações, sugestão de calendário, prévia de confronto, preenchimento de artes. Depois, apenas se houver opção gratuita viável, assistente de IA opcional com revisão humana obrigatória e fallback sem IA. IA nunca altera dados esportivos.

## PROMPT 11 — Endurecimento da publicação e operação

> Revisar segurança do site público, CORS/headers, cache e invalidação dos JSONs, monitoramento simples, documentação de deploy, rollback e restauração, e verificação dos limites gratuitos vigentes com plano do que fazer ao atingi-los.

## PROMPT 12 — Portal de participantes (futuro, fora do MVP)

> Só iniciar com aprovação explícita do organizador. Exigirá reavaliar a arquitetura (API pública e autenticação). Participante nunca altera resultado oficial diretamente.

## MVP 2 — prompts M0–M10

Os prompts do MVP 2 (modalidades, times, inscrição por links e agenda) ficam no roteiro do MVP 2 (local, fora do git), seção 3.

# 18. Critérios de aceite e decisões em aberto

## Critérios gerais de aceite

- Build de produção sem erros e testes automatizados aprovados.
- Fluxos principais testados com dados reais persistidos.
- Atualização de placar reflete tabela, estatísticas, perfil, rivalidade, dashboard e site público.
- Resultados anulados/corrigidos não permanecem contabilizados.
- Sorteio oficial verificável publicamente e imutável sem auditoria.
- Campeonato encerrado gera histórico consultável e rankings atualizados.
- Site público sem nenhum dado privado ou de demonstração.
- Interface utilizável em desktop e celular, com estados vazios, carregamento e erro.
- Controles de segurança da seção 16 implementados e cobertos por testes.
- Documentação atualizada: setup local, arquitetura, ADRs, migrations, testes, publicação, segurança e limitações.

## Decisões resolvidas na v1.1

- Crossplay: premissa de mesma plataforma na 1ª fase (D1).
- Público na web: somente leitura sem login no MVP (D2).
- Administração: único administrador, apenas local (D2, D9).
- Versões do jogo: todas as versões suportadas (D4).

## Decisões que o organizador ainda precisa confirmar

- Formato exato da primeira edição: quantidade de participantes, grupos e classificados.
- O que fazer quando uma plataforma tiver jogadores insuficientes para a 1ª fase (ex.: um único jogador de Xbox).
- Modo de alocação de clubes da primeira edição (sorteio, automático ou escolha) e se o pool por estrelas deve garantir que todos joguem com a mesma faixa de estrelas.
- Critério para distribuir jogadores entre divisões a partir da segunda edição e se haverá acesso/rebaixamento.
- Final em jogo único ou ida e volta; regra definitiva de empate no agregado.
- Critérios de desempate completos para empate entre dois ou mais jogadores.
- WO, atrasos, desistência, abandono e prazo de contestação.
- Quais estatísticas individuais serão obrigatórias (gols, assistências, cartões).
- Como armazenar/compartilhar gravações sem prejudicar jogadores com internet limitada.
- Se IDs de plataforma (PSN, Gamertag) serão públicos.
- Fonte do catálogo inicial de clubes e estrelas de cada versão.

## Regra transversal para todos os prompts

Em toda etapa: aplicar os controles da seção "Segurança (D10)" que a etapa tocar e escrever os testes exigidos pela "Estratégia de testes (D11)" para o que foi implementado. Uma etapa só termina com esses testes verdes.

## Orientação final ao Claude Code

Trate este documento como especificação viva. Não implemente o produto inteiro em uma execução. Antes de cada etapa, leia o PRD, verifique o código existente, apresente plano e riscos, implemente apenas o escopo solicitado, rode build e testes, corrija regressões e atualize a documentação. Preserve decisões aprovadas. Quando encontrar requisito ambíguo, pergunte ou registre a pendência; nunca invente regra competitiva.

Prioridade máxima: confiabilidade dos resultados e do motor, credibilidade do sorteio, experiência clara para o organizador, identidade visual marcante e site público sempre consistente com os dados oficiais.

## Histórico do documento

| Versão | Data | Alterações |
|----------|----------|------------------------|
| 1.0 | 27/11/2026 | Consolidação inicial da visão, requisitos, regras-base, arquitetura e prompts por etapa. |
| 1.1 | 27/11/2026 | Segurança inegociável (D10) e estratégia de testes enxuta (D11). Backend em .NET 11 e política de versões sempre atualizadas. Decisões D1–D9: mesma plataforma na 1ª fase, site público no MVP, stack gratuita, multi-versão do jogo, regras no motor x texto, sorteio verificável, clubes por estrelas e divisões, liga única. Nova arquitetura (admin local, Neon, R2, Pages) e prompts revisados. |
| 1.2 | 02/12/2026 | MVP 2: decisões D12–D19 (modalidades, Ultimate Team, Clubs, inscrição por links com fila de aprovação, tipo de evento e agenda, estatísticas individuais opcionais, comunicação, isolamento em branch e staging). Prompts M0–M10 no roteiro do MVP 2 (local, fora do git). |
