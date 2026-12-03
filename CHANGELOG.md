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
