# ADR-005 — Token local da API e entrega ao admin

- **Status:** Aceito
- **Data:** 28/11/2026
- **Decisões relacionadas:** D10

## Contexto

A API local exige token em toda requisição, para que nenhum site aberto no navegador consiga acioná-la (PRD §16). O admin (React) precisa enviar esse token sem expô-lo a outras origens.

Alternativas avaliadas:

1. **Proxy do Vite injetando o token:** qualquer site poderia fazer requisição "simples" (sem preflight) para `localhost:5173/api`, e o proxy acrescentaria o token. Abre CSRF. Rejeitada.
2. **Token embutido no bundle (`VITE_*`):** o token fica em JavaScript servido pelo dev server; exposição desnecessária. Rejeitada.
3. **Token colado uma vez no admin e guardado no `localStorage` da origem do admin:** escolhida.

## Decisão

- `tools/setup-local.ps1` gera o token (32 bytes aleatórios, base64url) e grava em user-secrets (`Api:LocalToken`). A API recusa iniciar sem token ou com token curto (< 32 caracteres).
- O organizador cola o token uma vez em **Admin > Configurações**. Ele fica no `localStorage` da origem `http://localhost:5173`, inacessível a outras origens.
- O admin envia o token no cabeçalho `X-Griffy-Token`. Cabeçalho customizado força preflight CORS; a API só autoriza a origem do admin (`Api:AdminOrigin`).
- A API compara o token em tempo constante (`CryptographicOperations.FixedTimeEquals`).
- Camadas adicionais: bind em `127.0.0.1`, validação de Host (`localhost`/`127.0.0.1`) contra DNS rebinding, cabeçalhos de segurança e ProblemDetails sem detalhes internos.
- Rotação: `tools/setup-local.ps1 -RotateToken`, depois colar o novo token no admin.

## Consequências

- Uma etapa manual na primeira execução (colar o token).
- Uma falha de XSS no admin exporia o token; mitigação: as mesmas regras de D10 valem para o admin (sem `dangerouslySetInnerHTML`, lint bloqueando).
- Ambiente Production (Neon + R2) usa outro store de user-secrets (`griffy-champions-league-api-production`), com token próprio.

## Adendo (28/11/2026): token automático em desenvolvimento

A pedido do organizador, ele não precisa mais colar o token a cada execução:

- O dev server do admin (`tools/vite/local-token.ts`) lê `Api:LocalToken` dos user-secrets de Development desta máquina e o expõe ao admin só no modo `serve`.
- O build de produção (`vite build`) nunca recebe o token. Isso é conferido procurando o valor do token em `apps/admin/dist`.
- O dev server só escuta em `localhost`, e o Vite bloqueia requisições de módulos vindas de outras origens, então outros sites não leem o token.
- Em desenvolvimento, o token automático tem prioridade sobre um token colado em Configurações, para que uma rotação (`setup-local.ps1 -RotateToken`) nunca quebre o admin.
- As defesas da API continuam as mesmas: bind em 127.0.0.1, validação de Host, CORS só para o admin e o token em toda requisição.
