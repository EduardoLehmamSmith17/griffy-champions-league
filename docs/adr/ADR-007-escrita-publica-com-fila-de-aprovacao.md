# ADR-007 — Escrita pública com fila de aprovação

- **Status:** Proposto (a escolha técnica final é feita e aprovada pelo organizador no prompt M6)
- **Data:** 02/12/2026
- **Decisões relacionadas:** D10, D15, D18, D19; ADR-001, ADR-005

## Contexto

Até o MVP 1 o sistema não tem nenhuma entrada externa: o admin e a API rodam só na máquina do organizador
(ADR-001) e o site público é estático e somente leitura. O MVP 2 (D15) permite que capitães e jogadores completem
times e inscrições por **links de convite**, e opcionalmente façam check-in e enviem resultados (M8). Isso cria a
primeira porta de entrada vinda da internet, e D10 continua inegociável.

## Decisão (proposta, a confirmar no M6)

Princípios que qualquer solução escolhida precisa cumprir:

- **Nada vale sem aprovação:** todo envio entra numa **fila de aprovação**; nada aparece no site nem vale no
  campeonato antes de o organizador aprovar no admin local.
- **Sem acesso amplo ao banco oficial:** quem recebe os envios só consegue gravar na fila. Opções a avaliar no M6:
  armazenamento próprio da Cloudflare (D1/KV/R2) atrás de um Worker, ou uma tabela dedicada no Neon com um usuário
  que só pode inserir nela.
- **Cloudflare Worker no plano gratuito** com **Turnstile** em todo formulário e **limite de requisições** por IP e
  por convite.
- **Convites assinados (HMAC):** escopo (time + campeonato), validade, revogação e registro de uso. O segredo de
  assinatura fica fora do repositório (GitHub Secrets / secrets do Worker / user-secrets).
- **Validação dupla:** schema estrito e sanitização na entrada (Worker) e de novo no servidor local antes de aplicar
  no banco. Uploads com as mesmas regras de D10 (PNG/JPEG/WebP pela assinatura, regravados, sem SVG).
- **Coleta mínima e LGPD:** gamertag/EA ID, nome de exibição, posição e plataforma, com aceite de termos.
- O admin local **busca** a fila (pull); o Worker nunca chama a máquina do organizador.

## Alternativas consideradas

1. **Expor a API local na internet:** contraria ADR-001 e D10. Rejeitada.
2. **Formulário de terceiros (Google Forms etc.):** dados pessoais fora do controle do projeto, sem convite
   assinado nem validação. Rejeitada.
3. **Sem escrita pública (cadastro só pelo organizador):** continua possível; nesse caso M6–M8 são pulados.

## Consequências

- Testes de segurança dedicados: token adulterado, expirado, revogado e fora de escopo; envio sem Turnstile;
  excesso de requisições; payloads de XSS e SQL; uploads disfarçados e SVG; nada publicado sem aprovação.
- Novo componente para manter (Worker) e novos segredos para rotacionar.
- Antes de implementar, a proposta concreta é apresentada ao organizador e só segue com a aprovação dele (M6).
