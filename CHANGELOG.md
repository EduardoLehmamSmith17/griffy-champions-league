# Changelog

Mudanças relevantes para o organizador e para quem joga. Formato inspirado em
[Keep a Changelog](https://keepachangelog.com/pt-BR/1.1.0/); versões seguem [SemVer](https://semver.org/lang/pt-BR/).

## [2.0.0] — não lançada (branch `mvp2`, aguardando ensaio e confirmação)

### Novidades

- **Modalidades** (D12): todo campeonato é Clubes reais, Ultimate Team ou Clubs (Pro Clubs). Campeonatos antigos
  viram Clubes reais sem mudar nada.
- **Ultimate Team** (D13): time UT por versão do jogo com escudo, sorteio sem clubes, restrições de elenco opcionais
  conferidas por print privado.
- **Clubs** (D14): times com nome, sigla, escudo e cores; elencos com capitão e vice, prazo de inscrição e janela de
  transferências; página pública do time.
- **Agenda** (D16): evento longo ou tiro curto, horário por partida, tolerância, WO pendente confirmado em um clique,
  grade automática do tiro curto, calendário `.ics` e mensagem pronta para o WhatsApp.
- **Súmula opcional no Clubs** (D17): artilharia, assistências, craque da partida, goleiro menos vazado e seleção do
  campeonato.
- **Envios pelo site** (D15, ADR-007): link do capitão, link de jogadores e link de participante, com convite
  assinado, Turnstile, limites, fila isolada e aprovação do organizador. Quem envia vê o recibo (pendente, aprovado
  ou recusado com motivo).
- **Check-in e resultado pelo link** (D18): check-in aberto 60 min antes do jogo; placares iguais enviados pelos dois
  lados valem na hora, divergentes vão para a fila com o selo "Divergem". O check-in sugere o lado do WO pendente.
- **Hall da Fama por modalidade** (DP-30): rankings gerais e uma aba por modalidade.
- **Títulos do Clubs por jogador** (DP-31): cada jogador do elenco que jogou ao menos uma partida recebe o título e
  os números do time; o perfil mostra 1x1, Clubs e o total.
- Regulamento por modalidade e tipo de evento; artes de UT e Clubs (artilharia pela súmula, com escudo do time).

### MVP 3 (na mesma versão, atrás de flags)

- **Eventos** (D20): vários campeonatos no mesmo evento, lado a lado. Cada chave mantém tabela, jogos e
  estatísticas próprios. Campeonatos antigos viram eventos avulsos sem mudar nada. Nova chave paralela copia a
  configuração de outra.
- **Flags de funcionalidade** (ADR-010): funcionalidades novas sobem desligadas e são ligadas na configuração.
- **Regras de participação** (D21, ADR-009): uma pessoa joga no máximo uma competição ativa por modalidade, uma vez
  por campeonato e por um só time de Pro Clubs. Eliminado fica liberado (ou preso até o fim, se o campeonato
  escolher). Garantido também no banco, mesmo com duas inscrições ao mesmo tempo.
- **Distribuição entre chaves** (E3): sorteio verificável ou zigue-zague pelo ranking do organizador, opcionalmente
  plataforma por plataforma. Publicada na Transparência e conferível no navegador; inscreve todas as chaves de uma vez.
- **Pool de clubes do evento**: separado, compartilhado (os mesmos clubes em todas as chaves) ou escalonado (cada chave
  na sua faixa de estrelas).
- **Final do evento** (E4): vagas preenchidas sozinhas quando as chaves encerram (N primeiros, melhores entre chaves
  por critérios normalizados, convidados). Empate em tudo vira jogo classificatório; desistência ou conflito de R1
  passa a vaga ao próximo da mesma chave; o finalista fica preso na modalidade até a final (R4). Conflito de clubes
  com quatro regras e sorteio verificável de clube novo de mesmas estrelas.
- **Séries com acesso e rebaixamento** (E4): papel Série A–E no evento e "Criar próxima edição" com os jogadores
  já movidos.
- **Site público por eventos** (E5): menu Eventos (filtros) e Ao vivo; páginas do evento (agenda unificada, vagas e
  chaveamento da final), da competição e da partida, com trilha de volta. "Seguir" jogadores, times e campeonatos
  sem login (só no navegador) com próximo adversário e meus jogos no início; perfil com competições ativas e
  próximos jogos.
- **Griffy Rating e rankings** (E6): Elo clássico por categoria, com fórmula pública e as partidas por trás de
  cada número; rankings por carreira, versão, evento e competição sem misturar categorias; usado no zigue-zague e
  como critério da final.
- **Limites gratuitos** (E7): cartão no Painel com banco, R2, gravações do mês e maior arquivo público, com alerta
  em 70%; o build do site falha se passar do orçamento de tamanho.
- **Privacidade e LGPD** (E8): página Privacidade, exportar e remover dados de um participante (anonimização),
  provas apagadas 180 dias após o fim do campeonato e lista de nomes sinalizados.
- **Eventos mistos** (E9): Ultimate Team e Pro Clubs no mesmo evento; a mesma pessoa joga um campeonato de cada
  modalidade, e a inscrição por link segue as mesmas regras R1–R9 das telas do admin.
- **Final do Pro Clubs com vaga repassada** (DP-57): o jogador que já joga outro Pro Clubs pode jogar os dois.
- **Atalhos no site**: a página da competição leva ao regulamento dela, à transparência e aos rankings; a do evento
  abre os rankings do evento por categoria. Lista de campeonatos do admin com filtro por modalidade.
- **Correções**: o formulário do capitão no site não pede mais cores do time (DP-34); na súmula enviada pelo link,
  o craque da partida precisa ser de um dos dois times do jogo.
- **Identidade única** (R6): EA ID, PSN, Xbox e Nintendo pertencem a um só participante; possíveis duplicados
  aparecem em Participantes com o botão "Unificar" (auditado, só para cadastro sem histórico).

### Ajustes do teste do organizador (03/12/2026)

- Menus **Clubes e times** (abas Clubes reais, Ultimate Team e Pro Clubs) e **Versões** no lugar de "Versões & Clubes"
  e "Times".
- Cadastro do participante com o time UT já na criação e o time de Pro Clubs (um por vez, com posição). Inscrever o
  time num campeonato copia o elenco permanente (DP-34).
- Time sem campos de cor; o escudo aparece logo depois de salvar.
- Horários só com tolerância e intervalo entre partidas; check-in vira uma opção (DP-33). Restrições de elenco do UT
  só com overall e raridade (DP-36).
- Inscrições filtradas por modalidade: no UT só quem tem time UT na versão.
- Arquivar qualquer campeonato tira os números dele de estatísticas, rivalidades, Hall da Fama e perfis; restaurar
  traz de volta (DP-35).
- Sorteio em tela cheia com letras grandes; UT mostra o time UT e a plataforma, Pro Clubs mostra o capitão.
- "Buscar envios" com o Worker desligado mostra um aviso em vez de quebrar; o admin local lê fotos e escudos da
  publicação local.

### Ajustes do teste geral (04/12/2026)

- Pro Clubs (DP-58): jogador pode estar em mais de um time; a cópia do elenco pula quem já joga outro campeonato da modalidade.
- Cadastro de participante: marca vários times e cria um time novo digitando o nome (sigla gerada, escudo e cores depois).
- Modal de time de Pro Clubs reorganizado (escudo e caixa de demonstração sem sobreposição).
- Campos com erro ficam destacados em vermelho; erros do nome do grupo de compatibilidade aparecem na versão do jogo.
- Mata-mata em ida e volta mostra "Ida" e "Volta"; placar com pênaltis em linha própria, sem invadir os nomes.
- "Turno e returno" explica que cada dupla joga 2 vezes; o sorteio e a validação mostram o nome das plataformas.
- Novo clube: busca no catálogo do FC 27 por país, liga e clube (16 ligas), preenchendo nome, sigla, país e liga. Estrelas continuam manuais (sem fonte oficial completa).

### Segurança

- Uma única porta de entrada pública (Worker `griffy-inbox`), sem acesso ao banco oficial. Testes de convite
  adulterado, vencido, revogado e fora de escopo, envio sem Turnstile, excesso de requisições, XSS e upload malicioso.
- CSP do site libera o Worker e o Turnstile só quando o build recebe o endereço do Worker.

### Banco

- Migrations só aditivas, mais a remoção da chave estrangeira `invites.TeamId → teams` (o convite de participante
  aponta para um participante). Plano de rollback em [docs/deploy.md](docs/deploy.md#81-plano-de-rollback-do-lançamento-do-mvp-2).

## [1.0.0] — versão atual da `main` (sem tag)

Primeira versão em produção: catálogo, participantes, campeonatos, motor de competição, sorteio verificável,
resultados, estatísticas, Hall da Fama, rivalidades, artes, regulamento e site público.
