# Decisões técnicas — consolidação

Registro das decisões técnicas do projeto, com o porquê e as alternativas
descartadas quando a fonte as menciona. A especificação do produto está em
[`../PRODUCT.md`](../PRODUCT.md); o histórico “como/porquê” de cada fase está
em [`PROGRESSO.md`](PROGRESSO.md); as decisões de design do frontend estão em
[`../DESIGN.md`](../DESIGN.md).

> **Honestidade deste arquivo:** os ADRs numerados (ADR-001 etc.) são citados
> no `PROGRESSO.md` e em comentários do código, mas **não existem como
> arquivos no repositório** — assim como `DATA_MODEL.md`, `API_CONTRACT.md`,
> `OPERATIONS.md`, `SECURITY.md`, `MESSAGING_AND_RELIABILITY.md`,
> `TEST_STRATEGY.md`, `DECISIONS.md` e `PRODUCT_SPEC.md`. Este documento
> consolida o que essas fontes afirmam; nada aqui foi inventado. Onde a
> fonte não permite recuperar o conteúdo de um ADR, isso está registrado na
> seção final. Numeração e nomes seguem as citações encontradas.

## Arquitetura e organização

| Decisão | Porquê | Alternativa descartada |
|---|---|---|
| **ADR-001 — Monólito modular em camadas** (`backend/src/{Api, Application, Domain, Infrastructure, Worker}`; Domain sem dependências; Application → Domain; Infrastructure → Application; Api/Worker → Application+Infrastructure) | Separação de responsabilidades e dependências apontando para dentro (SOLID), sem o custo de microsserviços para este escopo | Microsserviços (não citados como avaliados; o desafio pede monorepo) |
| **ADR-010 — Nomes de domínio em português** (entidades, tabelas, rotas, enums, payload da fila); nomes de camadas permanecem técnicos (padrão .NET) | Coerência com o desafio e com o avaliador; evita camadas com nomes híbridos | Nomes de domínio em inglês |
| **ADR-011 — Worker como projeto separado** (agendador, publisher e consumer) | API e Worker são processos/serviços separados, como exige o desafio; o esqueleto permitiu validar o Compose antes da Fase 4 | Agendador e consumer no mesmo processo da API |
| **DTOs explícitos; entidades nunca vazam para a API** | Contratos HTTP estáveis e sem mass assignment | Retornar entidades EF diretamente |
| **Controllers finos** (zero regra de negócio no controller) | Regra vive nos casos de uso, testável sem HTTP | Lógica em controllers |

## Dados e persistência

| Decisão | Porquê | Alternativa descartada |
|---|---|---|
| **PostgreSQL 16** (preferencial do desafio) | Atende ao desafio; JSONB, índices parciais e `FOR UPDATE SKIP LOCKED` sustentam Outbox/lease | SQL Server (outra opção do desafio) |
| **ADR-002 — DbContext único; PostgreSQL é a fonte de verdade** | Um único contexto concentra o mapeamento e as constraints; o banco (não a aplicação) é a autoridade do esquema | Múltiplos contextos / banco como detalhe |
| **Migrations versionadas, aplicadas na subida; nunca `EnsureCreated`** | Esquema versionado e reproduzível; `EnsureCreated` não versiona | `EnsureCreated` |
| **Unique `(usuario_id, ano)` e unique de e-mail normalizado no banco** (ADR-005; RN-01/RN-07/RN-08) | A garantia de idempotência e de e-mail único existe no banco, não só em memória/código | Verificação só em memória ou só na aplicação |
| **Índice parcial único de endereço principal** (`WHERE principal = true`) e CHECKs (CEP 8 dígitos, número só dígitos, UF 2 letras) | Exatamente um principal por usuário, garantido pelo banco | Validação só na aplicação |
| **Remoção de usuário em cascata** (endereços e notificações) | RN-15; verificado por teste de integração (0 endereços + 0 notificações após excluir) | Preservar o histórico (permitido pelo desafio, mas não escolhido) |
| **CEP gravado sem máscara; número somente dígitos** | Formato único no banco; máscara é só visual no frontend | Gravar com máscara |
| **Busca case-insensitive com `ToUpper()` + `Contains`** | Traduz para SQL padrão, sem vazar provider | `EF.Functions.ILike` (extensão Npgsql) |

## Rotina, mensageria e confiabilidade

| Decisão | Porquê | Alternativa descartada |
|---|---|---|
| **ADR-003 — Transactional Outbox**: notificação + mensagem Outbox na mesma transação | Nenhuma publicação se perde se o processo cair; impede dual write | Publicar na fila fora da transação |
| **ADR-004 — Idempotência e redelivery**: unique como última defesa; conflito em corrida = “já processado”, nunca falha global; entrega **pelo menos uma vez** | Duas execuções no mesmo dia (ou redelivery) não duplicam e-mail; crash na janela SMTP aceita duplicata em troca de não perder e-mail | Promessa de exactly-once SMTP |
| **ADR-015 — Lease de processamento** (`processando_ate_utc`, claim atômico via `UPDATE` condicional) | Resolve concorrência entre consumers/redeliveries sem estados extras e sem lock durante a rede | Lock durante chamada de rede; estados extras |
| **ADR-008 — ACK só depois da persistência** | O e-mail só é confirmado após o envio estar registrado | ACK antes de persistir |
| **Publisher com `FOR UPDATE SKIP LOCKED`, publisher confirms, mensagens persistentes, backoff exponencial com jitter ±20% (cap 1h) e rescan de leases expirados** | Publicação confiável e recuperação de crash entre claim e envio | Retry fixo sem jitter; sem rescan |
| **Consumer com retry, DLQ após esgotar tentativas e isolamento por mensagem** | Falha de um usuário não impede os demais; mensagem morta fica observável | Derrubar o consumer na primeira falha |
| **ADR-019 — Reprocessamento da DLQ cria um novo evento** (nova Outbox, novo `IdMensagem`); a mensagem morta original permanece na DLQ como evidência | Auditoria preservada; nada é apagado ou movido | Mover/apagar a mensagem morta |
| **ADR-013 — Agendador como `BackgroundService`, sem dependência extra**; horário `Rotina__Horario` (08:00) e recuperação de pendente na inicialização | Sem Hangfire/Quartz para este escopo; execução pendente nunca duplica (idempotência) | Hangfire ou Quartz.NET |
| **ADR-006 — “Hoje” é sempre `America/Sao_Paulo` (RN-05), nunca o fuso do host/contêiner**; `RelogioLocal` com `TimeProvider` injetável | Data de referência determinística e testável | Fuso do host |
| **Fuso da rotina é fixo por decisão de produto.** A variável `Rotina__Timezone` existe na configuração e é registrada no log do agendador, mas o código usa o fuso fixo (`RelogioLocal` e `AgendadorRotina`). Mudar a variável não muda o comportamento — por isso ela é documentada como informativa no `.env.example`. | O desafio fixa o padrão em `America/Sao_Paulo`; tornar o fuso configurável exigiria atravessá-lo por todos os casos de uso que calculam “hoje”, e um agendador num fuso diferente do cálculo de “hoje” produziria aniversariantes do dia errado | Fuso configurável de ponta a ponta (não implementado) |
| **E-mail: HTML + texto, nome e idade, nome escapado (anti-XSS)** | Exigência do desafio (§5.3); remetente configurável | Corpo só HTML; nome sem escape |
| **Payload mínimo na fila** (ids, ano, data de referência, versão, correlação) | O consumer busca o restante pelo banco; sem PII além do necessário | Payload com dados completos do usuário |

## API e segurança

| Decisão | Porquê | Alternativa descartada |
|---|---|---|
| **Problem Details (RFC 9457) único, em português**; 400/404/409/422/500, com campo + mensagem na validação; 500 genérico, detalhes só no log | Contrato único de erro (§3.4); frontend exibe o erro junto ao campo | Formatos de erro diferentes por endpoint; stack trace/SQL ao cliente |
| **ADR-007 — Abstrações de infraestrutura** (casos de uso não conhecem Npgsql, MailKit ou HttpClient) | Application não referencia implementações; testabilidade | Acoplar casos de uso a Npgsql/MailKit |
| **CEP somente via proxy da API (`GET /api/v1/ceps/{cep}`), com cache de sucessos e fallback manual** (ADR-007/ADR-012) | O navegador nunca chama a API pública; anti-SSRF (BaseAddress fixa por configuração, timeout 10 s); sucesso-only cache (um CEP inexistente pode passar a existir) | Frontend chamando o ViaCEP diretamente |
| **JWT (diferencial §9.2)**: HMAC-SHA256, issuer/audience/expiração validados, segredo ≥32 com fail-fast, 401 genérico anti-enumeração, token em `sessionStorage` (expira com a aba) | Login obrigatório em `/api/v1`; segredo fraco derruba a subida em vez de subir inseguro | `localStorage` para o token; segredo padrão válido no Compose (removido — ver abaixo) |
| **Segredo JWT sem default no `docker-compose.yml`** (`${JWT_SECRET:?…}`) | Um default válido versionado no Compose seria uma chave versionada; o `.env.example` traz apenas um valor de demonstração local e a API já fazia fail-fast sem ele | Default válido no Compose |
| **Rate limit por IP** (login e disparo manual, 429 com `Retry-After`) | Anti-força bruta e anti-abuso acidental | Sem rate limit |
| **CORS fechado por padrão** (lista em `Cors__OrigensPermitidas`; vazio = nenhuma origem) e proxy same-origin `/api` no Nginx | Fail-closed; evita CORS em produção no Compose | CORS aberto |
| **Corpo limitado a 1 MiB (413) e paginação com clamp em 100** | Limites de segurança e de recurso (§8 do desafio) | Sem limite / erro em vez de clamp |
| **OpenAPI + Scalar** (16 operações, exemplos e códigos) | Documentação exigida (§3.5); Scalar evitou a incerteza de versão do Swashbuckle para .NET 10 | Swashbuckle |
| **Métricas como snapshot sob demanda** (`GET /api/v1/metricas`, JWT, sem PII) | Auditoria durável já existe por notificação/Outbox; sem série temporal | Tabela de execuções / exportação Prometheus |

## Frontend

| Decisão | Porquê | Alternativa descartada |
|---|---|---|
| **Angular 22.3 + PrimeNG 21.1.10 MIT** (ADR-016) | Atende “Angular 17 ou superior”; PrimeNG 22 exibiu banner de licença (“Invalid PrimeUI License”), então o downgrade evita dependência paga | PrimeNG 22 |
| **`.npmrc` com `legacy-peer-deps=true`** | PrimeNG 21 declara peer do CDK 21 e o projeto usa Angular/CDK 22; combinação validada por testes e builds | `--force` |
| **Reactive Forms, services, interfaces tipadas e interceptor central de erros** | Exigência do desafio (§4.4); erros da API chegam ao campo, 0/5xx viram toast | Template-driven forms; erro tratado por tela |
| **Wizard de cadastro em 2 etapas** (dados → endereço), com confirmação e resumo antes do POST e volta sem perder dados | Exigência do desafio (§4.2) | Formulário único |
| **Datas sem `toISOString()`** (conversão local `Date ↔ yyyy-MM-dd`) | Evita deslocar o aniversário por fuso | `toISOString()` |
| **Paleta verde e tokens centralizados** | Ver [`../DESIGN.md`](../DESIGN.md) — 6 tons, exceções semânticas (erro `#B42318`, âmbar/azul só em estados) e contrastes medidos | Hex espalhado por componente |

## Testes e entrega

| Decisão | Porquê | Alternativa descartada |
|---|---|---|
| **ADR-014 — Testes contra PostgreSQL, RabbitMQ e Mailpit reais via Testcontainers** (não EF InMemory) | Testa constraints, unique, concorrência e o fluxo completo de verdade | EF InMemory / mocks de banco |
| **TDD (vermelho → verde)** e registro de contagens por fase no `PROGRESSO.md` | Processo do projeto: cada fase registra o que, os contratos, o porquê e a evidência | Implementar sem teste primeiro |
| **CI no GitHub Actions** (jobs `backend`, `frontend`, `e2e`, `imagens`) | Build e testes a cada push/PR; `docker compose config` + build das imagens; E2E Playwright contra API e Worker subidos com o Compose | Sem pipeline |
| **Monorepo** (`backend/`, `frontend/`, `docker-compose.yml` na raiz) | Exigência do desafio (§8) | Repositórios separados |
| **Seed com aniversariante do dia** (usuário reservado, data realinhada na inicialização) | O avaliador vê o e-mail chegar no primeiro teste | Base vazia |
| **Migrations aplicadas na subida, com `pg_advisory_lock`** | Réplicas não aplicam migrations em duplicidade | `EnsureCreated`; migration manual |

## Pendências conhecidas

Ver a seção “Decisões, alternativas e pendências” do [`../README.md`](../README.md):
renomeação dos commits para Conventional Commits e aviso pré-existente
`NG0318` em `app.spec.ts`. O placeholder `TrabalhoFase1.cs` foi removido
(nada o referenciava). O teste E2E de frontend (Playwright, Fase 14) foi
implementado: `frontend/e2e/fluxo-aniversario.spec.ts`, com job `e2e` no CI.

## O que não foi possível recuperar

- **ADR-018:** não localizada em `PROGRESSO.md`, `README.md`, `PRODUCT.md`
  ou comentários do código (as ADRs 015–017 são citadas em conjunto na
  Fase 6.7 — lease, PrimeNG 21/Angular 22 e inicialização com advisory lock,
  nessa ordem). Não foi inventada aqui.
- **Textos completos dos ADRs e dos documentos citados** (`DATA_MODEL.md`,
  `API_CONTRACT.md`, `OPERATIONS.md`, `SECURITY.md`,
  `MESSAGING_AND_RELIABILITY.md`, `TEST_STRATEGY.md`, `DECISIONS.md`,
  `PRODUCT_SPEC.md`): não existem como arquivos no repositório. As decisões
  acima foram reconstruídas a partir das citações a esses documentos no
  `PROGRESSO.md` e nos comentários do código — se os arquivos originais
  existiram fora do repo, este documento não os substitui.
- **Fases 10 e 11 do `PROGRESSO.md`:** foram reconstruídas a partir dos
  commits e do código (marcadas como reconstruídas no próprio arquivo),
  porque o log original terminava na Fase 9.
