# Roteiro de teste — Griffy Champions League

Teste de ponta a ponta de tudo o que existe até o PROMPT 09, nas duas visões:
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
2. **Site → Início**: nome e frase aparecem no topo.

## 2. Catálogo (Admin → Versões & Clubes)

1. Confira a versão **FC 27** com o crossplay PS5 + Xbox Series + PC.
2. **Novo clube** com escudo (PNG/JPEG/WebP). Ou **Importar CSV** (modelo para baixar, pré-visualizar, importar).
3. Para "excluir" um clube: desmarque **Ativo** (nada é apagado).
4. Segurança: um SVG ou um arquivo renomeado para .png é recusado.

## 3. Participantes (Admin → Participantes)

1. Cadastre 6 ou mais jogadores PS5, com foto.
2. Identidade (PSN) com e sem consentimento; status Inativo/Suspenso é o "excluir".
3. **Site → Jogadores**: só a identidade com consentimento aparece; clique para abrir o perfil.

## 4. Campeonato e regulamento

1. **Admin → Campeonatos → Novo campeonato**: categoria **Principal**, formato **Grupos + mata-mata**, grupos de 3,
   2 classificados, peso do título automático (5★). Inscreva os jogadores. **Salvar campeonato**.
2. **Admin → Regulamento**: veja o modelo com as suas regras (4 minutos por tempo, derrota dupla, anti-jogo) e as
   regras do sistema preenchidas automaticamente. Edite algo e salve (sem motivo enquanto as inscrições estão abertas).
3. Abra as inscrições e depois **feche e congele** as regras: o regulamento congela junto.
4. Edite o regulamento de novo: agora ele pede **motivo público** e cria a versão 2. **Exportar PDF** gera o arquivo
   pela impressão do navegador ("Salvar como PDF").
5. **Site → Regulamento**: texto, versões com o motivo e **Baixar PDF**.
6. **Arquivar** (em um rascunho de teste): some da lista e do site; **Restaurar** traz de volta.

## 5. Sorteio (Admin → Sorteio)

1. **Sorteio de teste** (nunca publicado) para ver a animação.
2. **Preparar sorteio oficial** → **Apresentar** → **Confirmar**. A tabela do admin não mostra mais códigos (hash).
3. **Refazer sorteio (admin)**: com motivo, só antes do primeiro resultado. O anterior fica como "substituído" em
   **Site → Transparência** (os códigos de verificação ficam em "Dados técnicos da verificação").
4. Prepare e confirme o novo sorteio.

## 6. Calendário, resultados e punições (Admin → Calendário)

1. **Gerar calendário**. As linhas mostram foto, escudo, clube e plataforma.
2. **Lançar**: placar digitado ou pela foto (**Ler placar da foto**). Salvar fecha o modal.
3. **Editar** com motivo público; aba **WO**; aba **Anular**.
4. Aba **Punição**:
   - **Segurar o resultado**: escolha o infrator → perde por 1 x 0.
   - **Resultado combinado**: os dois perdem 0 x 3 e −3 pontos cada (aparece "(−3)" na tabela e em "Punições" no site).
5. **Excluir jogador**: todos os jogos restantes dele viram WO para os adversários.
6. Aba **Tabela**: classificação com foto e escudo; pontos já com punições.

## 7. Mata-mata e encerramento

1. Termine os grupos → **Gerar mata-mata** (1º x 2º de outro grupo). Na aba **Tabela** aparece a árvore animada.
2. Semifinal com agregado empatado: o sistema exige o **vencedor nos pênaltis** no jogo de volta. Final e 3º lugar
   aparecem sozinhos.
3. **Encerrar campeonato**: o sistema propõe campeão, vice e 3º; confirme. **Reabrir** exige motivo público.

## 8. Painel, estatísticas, rivalidades, Hall da Fama e artes

1. **Admin → Dashboard**: resumo, destaques com foto e escudo, últimos e próximos jogos, avisos (arquivar tira do site).
2. **Admin → Estatísticas**, **Rivalidades** e **Hall da Fama** (importar histórico, critérios).
3. **Admin → Artes**: escolha a arte (pré-jogo, resultado, classificação, artilharia, campeão, sorteio) e o formato
   (feed, story, link). Pré-visualize e **Baixar PNG**. Resultado só aparece para partidas com resultado oficial;
   campeão só depois de encerrar.
4. **Site → Início**: banner do **último campeão** (foto, escudo, final e adversário), indicadores, classificação
   resumida e jogos.
5. **Site → Campeonato atual / Tabelas**: árvore do mata-mata e tabelas dos grupos (classificados destacados).
6. **Site → Jogos, Rivalidades, Hall da Fama, perfil do jogador**: foto e escudo em todas as listas.
7. Pré-visualização de link: depois de publicar, abra `http://localhost:5174/data/og/inicio.png` (ou `jogos.png`,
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

## 10. Segurança (rápido)

1. Token errado (fora do modo automático) → mensagem amigável com código `GCL-...`; o detalhe fica no log:
   `Select-String -Path .data\logs\*.log -Pattern "GCL-XXXXXXXX"`.
2. Nomes, motivos, avisos e regulamento com `<script>` ou `<img onerror>` aparecem como texto (ou são removidos) no site.
3. Nenhum ID de banco aparece nas telas.
4. Rajadas de requisições na API recebem "Muitas solicitações em pouco tempo" (429).
