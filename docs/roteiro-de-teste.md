# Roteiro de teste — Griffy Champions League

Teste de ponta a ponta de tudo o que existe até o PROMPT 07, nas duas visões:
**Admin** (http://localhost:5173, só no seu computador) e **Site público** (http://localhost:5174).

Tempo estimado: 40 a 60 minutos. Use dados reais (não marque "demonstração"), senão nada aparece no site.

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

(Ou rode a API pelo Visual Studio com F5, perfil **Development**.) O admin detecta o token sozinho em desenvolvimento:
em **Configurações** deve aparecer "Detectado automaticamente" e "API local conectada".

Dica: teste também com a janela estreita (celular) e larga (monitor). Em Ferramentas do desenvolvedor do navegador,
use o modo dispositivo (iPhone, iPad). Modais viram tela cheia no celular e fecham sozinhos ao salvar.

## 1. Catálogo (Admin → Versões & Clubes)

1. Confira a versão **FC 27** com o grupo de crossplay PS5 + Xbox Series + PC.
2. **Novo clube**: nome, estrelas (5 vem preenchido) e escudo (PNG/JPEG/WebP). Salvar fecha o modal.
3. **Importar CSV**: baixe o modelo, cole 8+ clubes, **Pré-visualizar** e **Importar**.
4. Edite um clube e desmarque **Ativo**: ele fica riscado na lista (inativar, nunca excluir).
5. Segurança: tente enviar um SVG ou um arquivo renomeado para .png → deve ser recusado.

## 2. Participantes (Admin → Participantes)

1. Cadastre 6 jogadores com plataforma PS5 (e foto em pelo menos um).
2. Em um deles, adicione uma identidade (PSN) **com** consentimento e outra **sem**.
3. Status Inativo/Suspenso é a forma de "excluir" um jogador (nada é apagado).
4. **Site → Jogadores**: só a identidade com consentimento aparece. Clique no nome para abrir o **perfil**.

## 3. Campeonato (Admin → Campeonatos)

1. **Novo campeonato** a partir do zero: nome, edição, FC 27. Abre o editor.
2. **Configuração**: categoria **Principal**, formato **Grupos + mata-mata**, grupos de 3, 2 classificados,
   prazo por rodada 7 dias, **Peso do título** automático (divisão 1 = 5★). Data de início preenchida.
3. **Inscrições**: inscreva os 6 jogadores (PS5). **Salvar campeonato** (um botão salva tudo; trocar de aba não perde dados).
4. **Validação e status**: abrir inscrições → fechar e congelar regras (aparece o hash das regras).
5. Teste o **Arquivar** em um campeonato de rascunho: some da lista (marque "Mostrar arquivados" para ver) e do site;
   **Restaurar** traz de volta. Campeonato já iniciado não pode ser arquivado.
6. **Site → Campeonato atual**: regras congeladas, inscritos e hash.

## 4. Sorteio (Admin → Sorteio)

1. **Sorteio de teste** (nunca publicado) para ver a animação.
2. **Preparar sorteio oficial**: o compromisso aparece em **Site → Transparência** antes do sorteio.
3. **Apresentar** → **Confirmar**: grupos e clubes definidos; a semente é revelada.
4. **Site → Transparência**: o verificador confere no navegador que semente, compromisso e resultado batem.

## 5. Calendário e resultados (Admin → Calendário)

1. **Gerar calendário**: rodadas com prazo, ida e volta.
2. **Lançar** um jogo: digite o placar ou anexe a **foto do placar** e use **Ler placar da foto** (beta). Salvar fecha o modal.
3. **Editar** o mesmo jogo: corrija o placar com **motivo público**.
4. Em outro jogo use a aba **WO**; em outro, **Anular** (com motivo).
5. Aba **Tabela**: classificação atualizada (WO conta; anulado sai).
6. **Site → Jogos / Tabelas / Transparência**: resultados oficiais, histórico público de correções
   (a observação interna e as evidências nunca aparecem).

## 6. Mata-mata, pênaltis e encerramento

1. Lance todos os jogos dos grupos. O botão **Gerar mata-mata** só libera quando não houver jogo pendente.
   Se houver empate sem critério na linha de classificação, o sistema pede a partida de desempate.
2. **Gerar mata-mata**: 1º de um grupo x 2º do outro (nunca o mesmo grupo na semifinal), ida e volta,
   o melhor colocado decide em casa.
3. Lance a ida e a volta de uma semifinal com **agregado empatado**: o sistema exige o **vencedor nos pênaltis**
   no jogo de volta. A **Final** e a **Disputa de 3º lugar** aparecem sozinhas.
4. Lance a final (empate + pênaltis, por exemplo) e o 3º lugar.
5. **Encerrar campeonato**: o sistema propõe campeão, vice e 3º; confirme. Se escolher outro pódio, ele pede motivo público.
6. Tente corrigir um resultado depois de encerrar → bloqueado. **Reabrir** pede motivo público; os títulos ficam
   como "revogados" no Hall da Fama (com o motivo). Encerre de novo no final.

## 7. Painel, estatísticas, rivalidades e Hall da Fama

1. **Admin → Dashboard**: resumo (participantes, jogos, pendentes, gols, média), destaques, últimos e próximos jogos.
   Crie um **aviso** (com validade). **Arquivar** tira o aviso do site sem apagar.
2. **Admin → Estatísticas**: abas Temporada, Carreira e Por versão.
3. **Admin → Rivalidades**: números de cada confronto; rótulos só a partir do mínimo de confrontos.
4. **Admin → Hall da Fama → Critérios**: mude o mínimo de confrontos para 2 e veja os rótulos aparecerem
   (freguesia quando um lado tem 70% ou mais das vitórias; equilibrada com diferença de até 1 vitória).
5. **Admin → Hall da Fama → Importar histórico**: baixe o modelo, preencha títulos antigos com nomes de jogadores
   cadastrados, **Pré-visualizar** (nomes desconhecidos são apontados) e **Importar**.
6. **Rankings e campeões**: clique num jogador para ver os campeonatos que compõem o total (peso em estrelas).
7. **Site → Início, Rivalidades, Hall da Fama e perfil do jogador**: os mesmos números do admin.

## 8. Segurança (rápido)

1. No admin, Configurações → token inválido (fora do modo automático) → mensagem amigável com código `GCL-...`.
2. Procure o código no log: `Select-String -Path .data\logs\*.log -Pattern "GCL-XXXXXXXX"`.
3. Nomes, motivos e avisos com `<script>` ou `<img onerror>` aparecem como texto puro no site.
4. Nada de ID de banco na tela: só nomes. Os códigos longos da Transparência são os hashes de verificação do sorteio.
5. Rajadas de requisições na API recebem resposta 429 amigável ("Muitas solicitações em pouco tempo").
