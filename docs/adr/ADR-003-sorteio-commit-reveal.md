# ADR-003 — Sorteio verificável por commit-reveal com algoritmo portável

- **Status:** Aceito (implementado no PROMPT 04, 28/11/2026)
- **Data:** 27/11/2026
- **Decisões relacionadas:** D6, D7

## Contexto

Nenhuma margem para suspeita de armação (D7). O PRD §7 exige: semente secreta gerada antes; publicação do hash SHA-256 da semente e das entradas antes do sorteio; cálculo determinístico documentado (ex.: Fisher–Yates sobre gerador semeado); animação que só revela; semente revelada ao confirmar; verificador público no site que reproduz o resultado.

O verificador roda no navegador (TypeScript) e o sorteio oficial roda na API (C#). Os dois precisam produzir **bit a bit** o mesmo resultado.

## Decisão proposta

1. **Semente:** 32 bytes de CSPRNG (`RandomNumberGenerator`), codificada em hexadecimal minúsculo.
2. **Compromisso:** `commitment = SHA-256(seed_bytes)` publicado antes do sorteio, junto com `inputs_hash = SHA-256(canonical_json(inputs))`.
   - Entradas canônicas: participantes em ordem definida (ex.: id estável), potes, restrições, clubes elegíveis, parâmetros da etapa, versão do algoritmo.
   - JSON canônico: chaves ordenadas, sem espaços, UTF-8, números inteiros (estrelas em décimos: 45 = 4,5) para evitar divergência de ponto flutuante.
3. **Gerador determinístico portável:** fluxo de bytes `HMAC-SHA256(key = seed, message = inputs_hash || counter_be64)`, contador começando em 0. Disponível nativamente em .NET e na Web Crypto API, sem bibliotecas extras.
4. **Inteiro uniforme sem viés:** amostragem por rejeição sobre 32 bits (`limit = floor(2^32 / n) * n`; descartar valores `>= limit`).
5. **Embaralhamento:** Fisher–Yates (Durstenfeld) de trás para frente.
6. **Restrições** (mesma plataforma, cabeças de chave, clube sem repetição): aplicadas por construção (sorteio dentro de cada pote/plataforma) e não por "sortear e refazer se inválido", para que o número de chamadas ao gerador seja previsível e documentado. Se as restrições forem inviáveis, o sorteio é bloqueado antes do compromisso.
7. **Versionamento:** `algorithm_version` (ex.: `griffy-draw/1`) é parte das entradas. Mudança de algoritmo = nova versão; versões antigas continuam no verificador.
8. **Vetores de teste compartilhados:** arquivos JSON (entradas + semente + resultado esperado) em `packages/contracts/test-vectors/draw/`, executados pelo xUnit e pelo Vitest. Qualquer divergência quebra o CI.
9. **Modo teste:** mesmo algoritmo, registro `IsTest = true`, nunca publicado e nunca reutilizando a semente do oficial.

## Alternativas consideradas

- `System.Random` / `Math.random`: não portáveis nem verificáveis.
- ChaCha20 como PRNG: sem API nativa no navegador; exigiria biblioteca.
- Beacon público externo (ex.: drand) como fonte de aleatoriedade: elimina confiança no organizador, mas adiciona dependência externa. Pode complementar no futuro (semente final = HMAC(seed, beacon)).

## Consequências

- Qualquer pessoa reproduz o sorteio no navegador com os dados públicos.
- Limitação conhecida do commit-reveal: o organizador poderia gerar várias sementes e escolher uma antes de publicar o compromisso. Mitigação: o compromisso publicado é registrado com data e é único por sorteio; novo compromisso para o mesmo sorteio fica visível no histórico público. Um beacon externo eliminaria o risco (pendência DP-T05 no roadmap).

## Implementação (PROMPT 04)

- C#: `Griffy.Domain/Draw/GriffyDraw.cs`. TS: `packages/contracts/src/draw.ts` (Web Crypto). Vetores: `packages/contracts/test-vectors/draw/*.json`, usados pelo xUnit e pelo Vitest.
- O JSON canônico das entradas é publicado como texto. O verificador calcula o hash desse texto exato, então não precisa canonicalizar de novo.
- O resultado é guardado como `text` e não como `jsonb`: o `jsonb` reordena as chaves, o que quebraria a comparação byte a byte do verificador.
- Pools sem tamanhos de grupo (formatos sem fase de grupos) só sorteiam clubes.
- Sem beacon externo (DP-T05). O que mitiga: histórico público de compromissos e cancelamento com motivo público.
- Sorteio sem potes nem cabeças de chave por enquanto (DP-20).

## Extensão (MVP 3, E3, 03/12/2026)

A distribuição de jogadores entre chaves paralelas usa o mesmo esquema: algoritmo `griffy-distribution/1`
(`GriffyDistribution` em C#, `runDistribution` em `packages/contracts`), mesmo gerador HMAC-SHA256, vetores em
`packages/contracts/test-vectors/distribution` e publicação em `transparency.json` com o mesmo formato (o "campeonato"
é o evento e cada grupo do resultado é uma chave). O zigue-zague não usa números aleatórios: a ordem publicada decide.

## Extensão (MVP 3, E4, 03/12/2026)

Finalistas com o mesmo clube (D23) recebem clube novo de mesmas estrelas pelo algoritmo `griffy-clubs/1`
(`GriffyClubDraw` em C#, `runClubDraw` em `packages/contracts`): para cada faixa de estrelas, embaralha os clubes
livres, embaralha os finalistas e o i-ésimo finalista fica com o i-ésimo clube. Mesmo gerador, vetores em
`packages/contracts/test-vectors/clubs`, mesma tabela e mesmo ciclo da distribuição, publicado em `transparency.json`.
