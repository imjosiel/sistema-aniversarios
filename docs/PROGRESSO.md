# Log de Implementação — como e porquê

Registro vivo do que foi construído, a cada fase, com os **contratos explícitos**
definidos/alterados e a justificativa de cada decisão. A especificação de produto
está na pasta raiz (`../PRODUCT_SPEC.md` etc.); este arquivo registra a execução.

Formato de cada entrada: **Data | Fase | O que foi feito | Contratos | Porquê | Evidência**.

---

## Fase 1 — Fundação (em andamento)

### 1.1 Ambiente verificado
**Data:** 2026-12-03

- **O que:** inventário do ambiente de execução.
- **Evidência:** Node v22.23.1, npm 10.9.8, Docker 29.7.2, Compose v5.3.1, Git 2.55.0.
  **Não havia SDK .NET instalado** — instalado .NET 10 SDK (LTS) por usuário via script
  oficial `dot.net/v1/dotnet-install.ps1` (sem admin; dir `%LOCALAPPDATA%\dotnet`).
- **Porquê:** o desafio exige ".NET 8 ou superior"; .NET 10 é o LTS vigente e atende o
  ADR-010/stack do README. Instalação por usuário não exige privilégios e não
  contamina o sistema.

### 1.2 Estrutura do monorepo
**Data:** 2026-12-03

- **O que:** criados `Projeto/{README.md, .gitignore, .env.example, docker-compose.yml, docs/PROGRESSO.md}`.
- **Contratos:**
  - **Layout do monorepo:** `backend/src/{Api, Application, Domain, Infrastructure, Worker}`,
    `backend/tests/{UnitTests, IntegrationTests}`, `frontend/`.
    *Porquê:* ADR-001 (monólito modular) + ADR-011 (Worker separado) + exigência do
    desafio de monorepo com pastas separadas.
  - **Nomes de módulos em português** (`Usuarios/`, `Enderecos/`, `Aniversarios/`,
    `Notificacoes/`) — coerência com ADR-010 (entidades/rotas em PT).
- **Porquê do `.gitignore`:** veda `bin/obj/node_modules/dist`, `.env*` (exceto
  `.env.example`) — critério eliminatório do desafio: nenhum segredo versionado.

### 1.3 Docker Compose (infraestrutura)
**Data:** 2026-12-03

- **O que:** `docker-compose.yml` com `postgres:16`, `rabbitmq:3-management`,
  `axllent/mailpit`, todos com healthcheck e volume nomeado.
- **Contratos (portas expostas ao host):**

  | Serviço | Porta host | Uso |
  |---|---|---|
  | PostgreSQL | 5432 | banco `aniversarios` |
  | RabbitMQ AMQP | 5672 | mensageria |
  | RabbitMQ Management | 15672 | inspeção de filas/DLQ |
  | Mailpit SMTP | 1025 | destino dos e-mails simulados |
  | Mailpit UI | 8025 | avaliador confere os e-mails |

- **Contrato de variáveis (`​.env.example`):** `POSTGRES_*`, `ConnectionStrings__Postgres`,
  `RabbitMQ__*`, `Smtp__*`, `Email__Remetente`, `Rotina__Horario|Timezone|MaxTentativas|
  RetryBaseSegundos`, `ViaCep__*`, `Cors__OrigensPermitidas`, `Logging__LogLevel__Default`.
  *Porquê:* desafio §5.2 — "horário, tentativas, remetente e dados de conexão vêm de
  configuração, nunca fixos no código". Nomes em `__` seguem a convenção do .NET
  (`IConfiguration` lê `A__B` como `A:B`).
- **Porquê dos healthchecks:** OPERATIONS.md §3 exige que a API/worker só iniciem com
  dependências saudáveis — sem healthcheck, `depends_on` não espera prontidão real.
- **Pendente:** serviços `api`, `worker`, `frontend` entram no compose nas Fases 2–5,
  quando existirem Dockerfiles.

### 1.4 Solução .NET (SDK 10.0.404, formato `.slnx`)
**Data:** 2026-12-03

- **O que:** `backend/Aniversarios.slnx` com 7 projetos: `src/{Api, Application, Domain, Infrastructure, Worker}` e `tests/{UnitTests, IntegrationTests}`; referências cruzadas conforme ADR-001 (Domain sem dependências; Application → Domain; Infrastructure → Application; Api/Worker → Application+Infrastructure).
- **Contratos:**
  - **Namespaces-raiz:** `Aniversarios.{Domain|Application|Infrastructure|Api|Worker}`.
    *Porquê:* nomes de CAMADAS permanecem técnicos (padrão .NET); conceitos de DOMÍNIO em PT (entidades, tabelas, rotas) — alinhado ao ADR-010 sem criar camadas com nomes híbridos.
  - **Projeto Worker separado** (ADR-011) — agendador/publisher/consumer da Fase 4.
- **Evidência:** `dotnet build` → Compilação com êxito, 0 erros.

### 1.5 Frontend Angular
**Data:** 2026-12-03

- **O que:** `frontend/` criado com Angular CLI.
- **Evidência/versão:** **Angular 22.3.0** (`package.json`) — atende "Angular 17 ou superior" (desafio §2). PrimeNG entra na Fase 5 (uso real, sem dependência morta).

### 1.6 Domínio + Persistência (esqueleto para a migration)
**Data:** 2026-12-03

- **O que:** entidades `Usuario`, `Endereco`, `NotificacaoAniversario`, `MensagemOutbox`; enums `Genero` (4 valores do enunciado) e `StatusNotificacao` (Pendente/Enviado/Falha — ADR-010); `AniversariosDbContext` + configurações EF; factory de design-time; `RabbitMqOpcoes`/`RabbitMqFabricaConexoes`; `AddInfrastructure()`.
- **Contratos explícitos (código ↔ banco):**

  | Tabela | Colunas-chave | Constraints no BANCO (não só código) |
  |---|---|---|
  | `usuarios` | `id` bigint identity-always; `email_normalizado` varchar(320) | índice único `ix_usuarios_email_normalizado_unico` (RN-01 case-insensitive) |
  | `enderecos` | FK `usuario_id` CASCADE | índice parcial único `ux_enderecos_um_principal_por_usuario` (WHERE `principal = true`); CHECKs `ck_enderecos_ce_8_digitos`, `ck_enderecos_numero_digitos`, `ck_enderecos_uf_2_letras` |
  | `notificacoes_aniversario` | unique `(usuario_id, ano)` | `ux_notificacoes_usuario_ano` (RN-07/RN-08); FK CASCADE (RN-15) |
  | `outbox` | `payload` jsonb | índice parcial `ix_outbox_pendentes` (WHERE `publicado_em_utc IS NULL`) |

  - **Exceções de domínio → HTTP** (Domain/Comum/Excecoes.cs, mapeadas em `TratadorGlobalExcecoes`):
    `ErroValidacaoException`→400 (com `errors` por campo, PT) · `NaoEncontradoException`→404 · `ConflitoException`→409 · `RegraNegocioException`→422 · outras→500 genérico (detalhes só no log).
    *Porquê:* contrato único RFC 9457 (desafio §3.4) decidido desde a fundação, para que controllers/casos de uso nunca montem resposta de erro manualmente.
  - **`DateTime` em UTC + `DateOnly` para nascimento**; timestamps em `timestamptz`. *Porquê:* RN-05 — a data "de hoje" é calculada em `America/Sao_Paulo` no caso de uso (Fase 4), o banco guarda só UTC.
- **Porquê de validações AINDA ausentes nas entidades:** TDD — as regras (idade 16, e-mail, CEP etc.) entram na Fase 2 *test-first*; aqui as entidades carregam apenas normalização e invariantes de persistência.

### 1.7 Migration inicial + EF tools
**Data:** 2026-12-03

- **O que:** `dotnet-ef` 11.0.0 instalado (global); migration `Inicial` gerada em `Infrastructure/Persistencia/Migrations` (`--project` e `--startup-project` = Infrastructure, via `AniversariosDbContextFactory`).
- **Porquê da factory de design-time:** gerar migration sem subir a Api e SEM referenciar `Design` no projeto web; usa `ConnectionStrings__Postgres` ou os valores do compose local como padrão (sem segredos reais).
- **Evidência:** migration contém as 4 tabelas, 3 CHECKs, índice parcial único de principal, unique usuário/ano, unique e-mail e índice parcial de outbox (grep no arquivo `20261203205254_Inicial.cs`).
- **Contrato:** migrations versionadas no repositório, aplicadas automaticamente na subida (a conectar na Fase 2); nunca `EnsureCreated` (DATA_MODEL.md §6).

### 1.8 Health checks + Program da Api + Worker esqueleto
**Data:** 2026-12-03

- **Contratos HTTP:**
  - `GET /health/live` → liveness (processo vivo);
  - `GET /health/ready` → readiness, roda apenas checks com tag `ready` (postgres + rabbitmq);
  - `GET /openapi/v1.json` + UI Scalar em `/scalar` (apenas em Development).
    *Porquê:* desafio §3.5 exige documentação OpenAPI; Scalar serve a UI sem versão incerta do Swashbuckle para net10.
  - **CORS** lido de `Cors:OrigensPermitidas` (lista separada por `;`); padrão vazio = nenhuma origem (fail-closed, SECURITY.md §4).
- **Worker:** `TrabalhoFase1` (BackgroundService placeholder) documentado como a ser substituído na Fase 4; `AddInfrastructure` compartilhado com a Api (mesma configuração, ADR-011).

### 1.9 Testes (primeira execução)
**Data:** 2026-12-03

- **UnitTests** `EnumeracoesTests`: fixam o contrato ADR-010 (4 valores de Genero; 3 de StatusNotificacao, dead-letter fora da linha).
- **IntegrationTests** `TestcontainersSmokeTests`: PostgreSQL 16 REAL em container + `SELECT 1` (ADR-014; provê a base para os testes de constraints da Fase 2).
- **Evidência:** `dotnet test` → **Aprovado! — Falha: 0, Aprovado: 3, Total: 3** (UnitTests 2 em 33 ms; IntegrationTests 1 em 12 s, incluindo pull da imagem).

### 1.10 Verificação da infraestrutura
**Data:** 2026-12-03

- `docker compose up -d` executado (após `copy .env.example .env`).
- **Evidência (`docker compose ps`): os 3 containers `healthy` em ~45 s** —
  `aniversarios-postgres (healthy)`, `aniversarios-rabbitmq (healthy)`, `aniversarios-mailpit (healthy)`.
- `pg_isready -U app_user -d aniversarios` → "accepting connections".
- Healthcheck do Mailpit (`wget --spider http://localhost:8025/livez`) → exit 0; UI acessível do host → HTTP 200.
- Fase 1 usa compose só com infra; api/worker/frontend entram no compose nas próximas fases (registrado no arquivo).

### 1.11 Pendências conhecidas da Fase 1
- Pipeline de CI (GitHub Actions) — diferencial; sem repositório remoto definido ainda, fica para a Fase 6.
- HTTPS dev cert (`dotnet dev-certs https --trust`) — opcional para o avaliador; documentado no README do código quando o frontend integrar.

---

## Fase 2 — Domínio, casos de uso e CRUD (concluída)

### 2.1 TDD — validadores e políticas (red → green)
**Data:** 2026-12-03

- **O que:** testes ESCRITOS PRIMEIRO (`ValidadorUsuarioTests` 9 casos, `ValidadorEnderecoTests` 8, `PoliticasDeEnderecoTests` 6); execução confirmou o **vermelho** (4 erros de compilação — classes inexistentes); depois a implementação e o **verde**.
- **Regras implementadas (Domain):**
  - `ValidadorUsuario` (RN-11/RN-12/§3.1): nome/sobrenome obrigatórios ≤100; e-mail formato+≤320; gênero definido na enum; nascimento não futura; **idade mínima 16** (limítrofe: exatamente 16 anos no dia = válido). "Hoje" vem de `RelogioLocal` (`America/Sao_Paulo`, relógio `TimeProvider` injetável — RN-05).
  - `ValidadorEndereco` (RN-14): CEP normalizado a 8 dígitos SEM máscara (máscara aceita na entrada), número somente dígitos, UF da lista fechada das 27, bairro/cidade obrigatórios, complemento opcional ≤100.
  - `PoliticasDeEndereco`: primeiro endereço → principal; novo endereço entra como NÃO principal; remover único → `RegraNegocioException` (422); remover principal → promove o mais antigo (menor Id); troca de principal desmarca o anterior.
- **Contrato de erros:** chaves = campos da API em camelCase PT (`nome`, `dataNascimento`, `enderecos[0].cep`...), agregadas num único 400 (API_CONTRACT §1).
- **Evidência:** unitários **35/35 aprovados** (3 correções de BUG DE TESTE no caminho: helper com Assert.Throws aninhado, Ids duplicados no grafo, assert sobre entidade removida — regra de produção intacta).

### 2.2 Casos de uso (Application) — contratos explícitos
**Data:** 2026-12-03

- **Abstração de persistência:** `IAniversariosDbContext` (Application) implementada pelo `AniversariosDbContext` (Infrastructure). *Porquê:* dependência aponta para dentro; Application não referencia Npgsql.
- **9 casos de uso**, todos com assinatura explícita e responsabilidade única:

  | Caso de uso | Rota | Regras-chave |
  |---|---|---|
  | `CriarUsuario` | POST /api/v1/usuarios | ≥1 endereço (RN-03); 409 e-mail duplicado (RN-01) inclusive em **corrida** (Any + catch `DbUpdateException`); política do principal |
  | `ListarUsuarios` | GET /api/v1/usuarios | paginação servidor (default 20, **clamp 100**), filtros nome/email (case-insensitive via `ToUpper`+Contains — traduzível sem provider no Application), gênero, mesAniversario 1–12; ordenação estável por Id |
  | `ObterUsuario` | GET /usuarios/{id} | 404 se ausente; inclui endereços |
  | `AtualizarUsuario` | PUT /usuarios/{id} | só dados pessoais (ADR-010); e-mail duplicado de OUTRO id → 409 |
  | `ExcluirUsuario` | DELETE /usuarios/{id} | cascade no banco (RN-15) |
  | `AdicionarEndereco` | POST /usuarios/{id}/enderecos | 404 sem usuário; entra como NÃO principal |
  | `AtualizarEndereco` | PUT .../enderecos/{id} | vínculo na query (anti-IDOR); principal não muda |
  | `DefinirEnderecoPrincipal` | PATCH .../principal | **um único SaveChanges = uma transação** (RN-04); idempotente |
  | `RemoverEndereco` | DELETE .../enderecos/{id} | 422 se único; promove mais antigo na mesma transação |

- **DTOs explícitos** (records): `UsuarioCriarRequest/AtualizarRequest/Response/ResumoResponse`, `EnderecoRequest/Response`, `PaginacaoResponse<T>`. Entidades NUNCA saem do domínio.
- **Não vazar provider:** busca case-insensitive usa `ToUpper()`+`Contains` (traduz p/ SQL padrão) em vez de `EF.Functions.ILike` (extensão Npgsql).
- **CORS/Paginação clamp:** pageSize>100 é limitado a 100 (SECURITY.md §8) — decisão registrada, não erro.

### 2.3 Controllers finos + rotas do contrato
**Data:** 2026-12-03

- `UsuariosController` + `EnderecosController` (`/api/v1/usuarios`, `/api/v1/usuarios/{usuarioId}/enderecos`, PATCH `.../principal`) — zero regra de negócio no controller (AGENTS.md §3); enums JSON como string ("Feminino").

### 2.4 Testes de integração contra PostgreSQL REAL (Testcontainers, ADR-014)
**Data:** 2026-12-03

- `PostgresFixture`: container `postgres:16` + **migrations aplicadas** (testa o esquema versionado de verdade); provider de DI com casos de uso reais.
- **Cobertura:**
  - `UnicidadeEmailTests`: dois usuários com mesmo e-mail em caixas diferentes → `DbUpdateException` na unique **case-insensitive**; **criação concorrente** (2 escopos em paralelo, mesmo e-mail) → exatamente 1 sucesso + 1 `ConflitoException`.
  - `EnderecoPrincipalTests`: 2 principais direto no banco → viola índice parcial; troca via caso de uso → **exatamente 1 principal persistido**; exclusão de usuário → 0 endereços + 0 notificações (cascade, RN-15).
  - `UsuariosApiTests` (WebApplicationFactory + ProblemDetails): 201 com CEP sem máscara; 409 com `title` PT e `traceId`; 400 sem endereço com `errors.enderecos`; 400 para idade 16 anos **menos 1 dia**; 422 no único endereço; PATCH principal atômico visível na leitura; paginação determinística por prefixo de e-mail (25 itens → 3 páginas de 10); 404 inexistente.
- **Depuração (evidência de TDD funcionando):** 3 falhas iniciais → CEP de 9 dígitos no helper de teste (**pegue pelo validador do domínio, como esperado**) e asserção de páginas com pageSize errado; corrigidos.
- **Evidência final:** `dotnet test Aniversarios.slnx` → **Aprovado: 48, Falha: 0** (35 unitários + 13 integração, 7 s).

### 2.5 Pendências conhecidas da Fase 2
- `ProducesResponseType` por endpoint no OpenAPI (documentar 400/404/409/422 por operação) — Fase 3/6, junto com o Swagger final.
- Concurrency token/lock otimista no `updated_at` — desnecessário neste escopo; troca de principal já é protegida pela unique parcial.

---

## Fase 3 — ViaCEP: proxy com cache (concluída)

### 3.1 TDD — serviço de consulta (red → green)
**Data:** 2026-12-03

- **O que:** testes PRIMEIRO (`ViaCepConsultaServicoTests`, 11 casos) com ViaCepCliente REAL + `HttpMessageHandler` stub — pilha completa menos a rede. Vermelho confirmado (2 erros de compilação), depois verde.
- **Contrato de falhas (RN-10, API_CONTRACT §3):**

  | Situação | Resultado |
  |---|---|
  | CEP com != 8 dígitos após normalização | `ErroValidacaoException` (400) — **sem chamar HTTP** (testado: 0 chamadas) |
  | ViaCEP 200 com `"erro": true` (bool OU string — histórico do serviço) | `NaoEncontradoException` (404) |
  | ViaCEP HTTP 404 | `NaoEncontradoException` (404) |
  | ViaCEP HTTP 400 | `ErroValidacaoException` (400) |
  | HTTP 5xx / timeout / JSON inválido / corpo vazio | `ServicoIndisponivelException` (**502**, nova exceção de domínio + mapeamento no TratadorGlobalExcecoes) |
  | Mesmo CEP 2× | 1 chamada HTTP (cache de SUCESSO, TTL `ViaCep__CacheMinutos`) |
  | CEP inexistente 2× | 2 chamadas — **sucesso-only cache** (decisão: reconsulta pode recuperar; repetição é evitada no cliente) |

- **Decisão de teste:** UnitTests referencia Infrastructure — é teste UNITÁRIO de classe de infraestrutura com HTTP stubado, sem banco/broker/rede. Referência documentada.

### 3.2 Adaptador e proxy (ADR-007/ADR-012)
**Data:** 2026-12-03

- `ViaCepCliente` (HttpClient tipado): BaseAddress **fixa por configuração** (`ViaCep__BaseUrl`, nunca do cliente — anti-SSRF, SECURITY.md §6), timeout `ViaCep__TimeoutSegundos` (10 s default); tradução `localidade → cidade`; CEP gravado/retornado SEM máscara.
- `ViaCepConsultaServico` (`IConsultaCepServico` em Application): valida formato antes de HTTP, cache `IMemoryCache` com TTL configurável, mapeamento de todas as falhas externas para o contrato interno.
- `CepsController`: `GET /api/v1/ceps/{cep}` → 200/400/404/502. Número/complemento NUNCA vêm do ViaCEP.
- **Depuração (evidência de proteção em camadas):** `AddMemoryCache()` faltou no DI → TODOS os testes de API falharam na validação do grafo (não só os de CEP). Corrigido; isso demonstra que a Api não sobe com DI incompleto.

### 3.3 Testes de integração da API (ViaCEP stubado)
**Data:** 2026-12-03

- `CepsApiTests`: troca do `ViaCepCliente` por stub no host de teste — prova 200 (mapeamento + CEP sem máscara), 404 ProblemDetails, 502, 400 **sem tocar HTTP** (0 chamadas). Também prova que o desenho testa sem serviço externo (ADR-007).

### 3.4 Angular — preenchimento editável no formulário (desafio §4.2/§4.3) — CONCLUÍDO
**Data:** 2026-12-03

- `features/enderecos/endereco-form.ts` + template: Reactive Forms (NonNullableFormBuilder) com o fluxo completo de CEP:
  - consulta dispara só ao completar 8 dígitos, com `distinctUntilChanged` (anti-requisição repetida + cache local do CepService);
  - **indicador de carregamento** (`consultandoCep`, `role="status"`);
  - **CEP inexistente (404)**: mensagem clara e NENHUM campo apagado (o CEP digitado permanece);
  - **indisponibilidade (502/503/0)**: mensagem DISTINTA convidando ao preenchimento manual — campos sempre habilitados (o ViaCEP é auxílio, não autoridade);
  - **campos vazios no retorno (CEP rural)** preservam o que o usuário já digitou; `patchValue` com `emitEvent: false` evita cadeias de consulta;
  - número/complemento sempre manuais (não vêm do ViaCEP).
- **Testes (vitest + HttpTestingController, sem rede)** — `endereco-form.spec.ts`, 5 casos:
  1. consulta ao completar 8 dígitos + campos preenchidos e **editáveis** (usuário corrige o retorno);
  2. 404 → mensagem "não encontrado", CEP preservado, nada inventado;
  3. 502 → mensagem distinta ("manualmente"), fallback manual funcionando;
  4. redigitar o mesmo CEP → nenhuma requisição nova (`http.verify()` prova);
  5. retorno vazio → edição manual preservada.
- **Evidência:** `npx ng test --watch=false` → **Test Files 2 passed, Tests 7 passed** (5 do formulário + 2 do scaffold); `ng build` → bundle completo OK.
- `provideHttpClient()` no `app.config.ts`; `proxy.conf.json` (`/api → http://localhost:5005`, porta real da Api).
- **Pendente Fase 5 (UI, não comportamento):** máscara visual "#####-###" no input e integração no wizard de duas etapas; os COMPORTAMENTOS exigidos (§4.3) já estão todos implementados e testados aqui.

### 3.5 Estado dos testes
- Backend: `dotnet test Aniversarios.slnx` → **Aprovado: 63, Falha: 0** (46 unitários + 17 integração).
- Frontend: `npx ng test --watch=false` → **7 passed** (vitest).

---

## Fase 4 — Aniversários e confiabilidade (o núcleo do desafio) — CONCLUÍDA

### 4.1 TDD — regras puras (red → green)
**Data:** 2026-12-03

- `CalculadoraAniversario` (RN-05/RN-06): 29/02 → 28/02 em ano não bissexto (e 29/02 no bissexto); nascidos em 28/02 continuam em 28/02; filtro testado com virada de ano.
- `EmailAniversario` (§5.3): assunto com o nome, HTML + texto simples, **nome e idade que está completando** (ano da notificação), remetente configurável; **nome escapado no HTML** (anti-XSS, SECURITY §7).
- `EventoNotificacaoAniversario` (MESSAGING §3, PT por ADR-010): payload mínimo (idMensagem/idNotificacao/idUsuario/ano/dataReferencia/ocorridoEmUtc/versaoSchema=1) — sem PII extra.

### 4.2 Rotina (mesma lógica para manual e agendada — desafio §3.2)
**Data:** 2026-12-03

- `ExecutarRotinaAniversarios`: por usuário, **notificação + mensagem Outbox na MESMA transação** (ADR-003): `BeginTransaction` → insert notificação (Id atribuído) → insert Outbox → commit. Pré-filtro por `(usuario_id, ano)` + constraint unique como última defesa; conflito em corrida = **"já processado", nunca falha global** (DATA_MODEL §5).
- `BuscarAniversariantes`: consulta FILTRADA direto no banco (§5.1), com a regra 29/02 como condição OR na query — nunca carrega todos os usuários.
- `RelogioLocal`: data de referência em `America/Sao_Paulo` (RN-05), relógio `TimeProvider` injetável.
- **Lease de processamento (ADR-015, migration `LeaseProcessamento`)**: coluna `processando_ate_utc` permite CLAIM ATÔMICO via `UPDATE` condicional — resolve concorrência entre consumers/redeliveries sem estados extras (Pendente/Enviado/Falha mantidos, ADR-010) e sem lock durante rede.

### 4.3 Outbox Publisher (Infrastructure/Mensageria)
**Data:** 2026-12-03

- Claim com **transação curta**: `SELECT ... FOR UPDATE SKIP LOCKED` + lease em `proxima_tentativa_em_utc`; **nenhum lock durante chamada de rede** (MESSAGING §9).
- **Publisher confirms** (`CreateChannelOptions(true, true)`): `MarcarPublicado` só após confirmação do broker; mensagens persistentes (`DeliveryMode.Persistent`) com MessageId/Type/ContentType.
- Falha de publicação: backoff exponencial **com jitter ±20%** (base configurável, cap 1h) em `proxima_tentativa`; crash após confirmação → republicação → consumer idempotente absorve (ADR-004).
- **RESCAN de leases expirados**: notificação Pendente com lease vencido e sem Outbox pendente recebe nova mensagem (recupera crash do consumer entre claim e envio).

### 4.4 Consumer idempotente + SMTP (Infrastructure)
**Data:** 2026-12-03

- Topologia declarada de forma **idempotente** na inicialização: exchange durável → fila durável com `x-dead-letter-exchange` → DLX → DLQ durável (nomes configuráveis, RabbitMQ__*).
- Fluxo por mensagem: **claim atômico com lease** (0 linhas = redelivery/concorrência → ACK sem reenvio) → envio SMTP → **RegistrarEnvio + persistir → ACK só depois** (ADR-008: política documentada; crash na janela SMTP aceita duplicata em troca de não perder e-mail).
- Falha transitória → `Tentativas++`/erro sanitizado → backoff → NACK requeue; **esgotadas (Rotina__MaxTentativas) → Falha persistida + NACK requeue=false → DLQ observável**. Mensagem com schema inválido → DLQ direto. Isolamento: exceção em uma mensagem nunca derruba o consumer.
- `SmtpEmailRemetente` (MailKit 5 — API nova `SendAsync` por request object, porting guide consultado): HTML + texto, TLS opcional por config, credenciais por secret.
- **Retry de conexão inicial** na `RabbitMqFabricaConexoes` (NFR §4, evidência real: porta aberta ≠ broker pronto para autenticar — eliminou flakiness de 3 runs consecutivos).

### 4.5 Agendador + endpoint manual
**Data:** 2026-12-03

- `AgendadorRotina` (ADR-013, BackgroundService sem dependência extra): horário `Rotina__Horario` (padrão 08:00) no fuso configurado; **recuperação de execução pendente na inicialização** (idempotente, nunca duplica); logs com contagens.
- `ProcessadorOutbox`: loop de publicação (`Outbox__IntervaloSegundos`), sobrevive a broker indisponível (intenção permanece no banco).
- `POST /api/v1/rotinas/aniversariantes/execucoes` → **202 Accepted** com `{dataReferencia, totalAniversariantes, novasNotificacoes, jaProcessadas}`; body opcional com data de referência (padrão: hoje SP); **mesmo caso de uso do agendador**.

### 4.6 Testes (PostgreSQL real + RabbitMQ real + Mailpit real)
**Data:** 2026-12-03

- **Rotina (PostgresFixture):** duas execuções no mesmo dia → 1 notificação + 1 Outbox (§7 do desafio); **duas instâncias paralelas** → 1 notificação por usuário (unique decide); **29/02**: nada em 27/02, parabéns em 28/02 de 2027, nada em 01/03; usuário fora da data não é notificado.
- **E2E (FluxoCompletoFixture — 3 containers):** rotina → Outbox → RabbitMQ (confirms) → consumer → **e-mail recebido no Mailpit** com assunto contendo o nome → status `Enviado` persistido → segunda rotina + segunda publicação → **nenhum e-mail duplicado** (idempotência ponta a ponta, critério de aceite 7/8).
- **DLQ (critério de aceite 11):** SMTP apontado para porta sem ouvinte → tentativas esgotadas (MaxTentativas=2, backoff curto) → notificação `Falha` com erro sanitizado + **mensagem morta observável na DLQ** (contagem via `QueueDeclarePassiveAsync`).
- **Depurações honestas:** `ExecutarRotinaAniversarios` não registrado no DI (host de API falhou — proteção funcionando); usuário `guest` do RabbitMQ recusado fora do localhost → usuário próprio no Testcontainers; asserts globais ajustados para o banco compartilhado da collection; `DateOnly(2027,2,29)` não existe (o teste aprendeu junto).
- **Evidência final (3 runs consecutivos):** `dotnet test Aniversarios.slnx` → **Aprovado: 82, Falha: 0** (59 unitários + 23 integração, ~26 s).

### 4.7 Pendências conhecidas da Fase 4
- Serviços `api`/`worker`/`frontend` no docker-compose (imagens Dockerfile) — Fase 6, junto do `docker compose up` único comando.
- Métricas de operação (OPERATIONS §4) além dos logs — avaliar na Fase 6.

---

## Fase 5 — Frontend completo e histórico de notificações — CONCLUÍDA

### 5.1 API de histórico usada pela tela
**Data:** 2026-12-03

- **O que:** `ListarNotificacoes` + `NotificacoesController`, DTO `NotificacaoResponse` e testes `NotificacoesApiTests`.
- **Contrato:** `GET /api/v1/notificacoes` com paginação no servidor (padrão 20, máximo 100), filtro opcional `status` (`Pendente`, `Enviado`, `Falha`) e intervalo `dataInicio`/`dataFim` sobre o dia UTC de `dataEnvioUtc` (`dataFim` inclusivo). Ordenação determinística por `Id` descendente; status desconhecido retorna 400 com `errors.status` em português.
- **Porquê:** a tela de histórico precisa consultar o estado persistido sem expor entidades EF nem carregar a tabela inteira no navegador.
- **Contrato de erro complementar:** `TratadorGlobalExcecoes` passou a preencher `detail` somente para `NaoEncontradoException`, `ConflitoException` e `RegraNegocioException`. Assim a UI mostra, por exemplo, o motivo do 422 ao remover o único endereço, sem expor mensagens de exceções inesperadas.

### 5.2 Base Angular, contratos e tratamento de erros
**Data:** 2026-12-03

- **Stack efetiva:** Angular 22.3, **PrimeNG 21.1.10 + `@primeng/themes` 21.0.4 (MIT)**. A tentativa com PrimeNG 22 exibiu banner de licença “Invalid PrimeUI License”; o downgrade evita introduzir dependência paga e manteve os componentes exigidos funcionais.
- **Rotas lazy:** `/usuarios`, `/usuarios/novo`, `/usuarios/:id/editar` e `/notificacoes`; navegação principal e estilos responsivos substituíram o scaffold.
- **Serviços e interfaces tipadas:** `UsuarioService`, `NotificacoesService` e `CepService`; nenhum acesso do navegador a PostgreSQL, RabbitMQ, ViaCEP ou SMTP (ADR-009/012).
- **Interceptor central:** Problem Details → `ErroApi` (`status`, `titulo`, `detail`, `errosPorCampo`). Falhas de comunicação e 5xx geram toast central; 400/404/409/422 são entregues à tela para mensagens junto aos campos/ações, evitando feedback duplicado.
- **Datas e validações:** conversão local `Date ↔ yyyy-MM-dd` sem `toISOString()` (evita deslocar o aniversário por fuso); validadores de nascimento (não futura e mínimo 16 anos), CEP, número e UF espelham o backend, que continua sendo a autoridade.

### 5.3 Telas e fluxos do desafio
**Data:** 2026-12-03

- **Listagem de usuários:** tabela lazy/paginada pelo servidor, filtros por nome, e-mail, gênero e mês; edição e exclusão com confirmação explícita de que endereços e histórico serão removidos em cascata.
- **Cadastro em duas etapas:** dados pessoais → endereço; “Avançar” condicionado à validade; formulário de endereço reutilizado com máscara visual de CEP, loading, anti-repetição e fallback manual; janela de confirmação com resumo completo antes do POST; erros `enderecos[0].campo` são roteados ao campo correto.
- **Edição:** PUT apenas dos dados pessoais; diálogos para adicionar/editar endereço; remoção confirmada; troca do principal exclusivamente pelo PATCH atômico; recarregamento do agregado após cada operação.
- **Notificações:** histórico paginado com filtros por status/data, tentativas, erro e data de envio; disparo manual confirmado da mesma rotina do agendador, exibindo as contagens retornadas pelo 202.
- **Correções encontradas na verificação real:** proxy `/api` registrado em `angular.json` (o dev server sem essa opção devolvia `index.html` para `/api/v1/ceps`); `viewChild` do endereço no wizard tornado opcional porque o componente só existe na etapa 2 (elimina `NG0951`); Worker recebeu `AddAplicacao()` para resolver casos de uso e `TimeProvider` em runtime.

### 5.4 Validação ponta a ponta no navegador e Mailpit
**Data:** 2026-12-03

- Navegador real em `http://localhost:4200`, API em `http://localhost:5005` e Worker em execução, usando a infraestrutura do Compose.
- CEP `01001000` preencheu pelo proxy/ViaCEP real: **Praça da Sé, Sé, São Paulo/SP**. O wizard criou o usuário fictício de teste e a edição alterou seu nascimento para `1996-12-03`.
- O disparo pela tela retornou: **“1 nova(s) notificação(ões) de 1 aniversariante(s) em 2026-12-03 (0 já processadas)”**.
- Após publicação/consumo reais, a tabela apresentou status **Enviado**, 1 tentativa; a API do Mailpit confirmou `total: 1`, destinatário `josiel.teste@example.com` e assunto **“Feliz aniversário, Josiel Teste da Silva!”**.

### 5.5 Verificação final automatizada
**Data:** 2026-12-03

- `npx ng test --watch=false` → **4 arquivos, 20/20 testes aprovados** (formulário de CEP, validadores de domínio na UI, contratos HTTP e navegação).
- `npx ng build` → **sucesso**, saída em `dist/frontend`; bundle inicial de 669,57 kB (144,50 kB estimados de transferência), demais telas separadas em chunks lazy. Os budgets iniciais foram ajustados para 1,5 MB/2 MB para comportar o tema/componentes PrimeNG sem ampliar escopo com otimização prematura.
- `dotnet test Aniversarios.slnx --no-restore`: na primeira repetição deste fechamento, dois testes de concorrência falharam ao ABRIR conexão com o PostgreSQL (`NpgsqlException`/timeout de 15 s), sem falha de asserção; nenhum teste foi removido ou enfraquecido. A repetição completa, sem o build do frontend concorrente, passou: **59/59 unitários + 25/25 integração = 84/84, 0 falhas**. O evento fica registrado como instabilidade de infraestrutura a observar na Fase 6, não como prova de bug de concorrência nem como falha ocultada.

### 5.6 Pendências deliberadamente adiadas para a Fase 6
- Dockerfiles/imagens de API, Worker e frontend no Compose e seed com aniversariante do dia.
- Revisão final de OpenAPI/códigos de resposta, README de instalação do zero, segurança/dependências e CI.
- Investigar o timeout transitório de abertura de conexão caso volte a ocorrer; os testes devem continuar íntegros e contra PostgreSQL real.

---

## Fase 6 — Verificação, Compose completo e segurança — CONCLUÍDA

### 6.1 Imagens e inicialização do banco
**Data:** 2026-12-04

- Dockerfiles multi-stage para API e Worker (SDK 10.0 → ASP.NET 10.0) e para o frontend (Node 22 → Nginx 1.27 Alpine); `.dockerignore` veda bin/obj/node_modules/dist.
- A API aplica migrations antes do readiness quando `Inicializacao__AplicarMigracoes=true`. `pg_advisory_lock` serializa réplicas; o Worker depende do health check da API. Seed é opt-in, atualiza apenas o usuário reservado e mantém um aniversariante do dia.
- TDD: `InicializadorBancoDadosTests` confirmou seed repetido e **duas inicializações concorrentes sem duplicar** o usuário (constraint + advisory lock).

### 6.2 Contratos HTTP, OpenAPI e segurança
**Data:** 2026-12-04

- OpenAPI mapeia as **12 operações** com `ProducesResponseType` por código; testado contra `/openapi/v1.json` e `/scalar`, incluindo exemplos concretos de request/response. Scalar fica ativado por `OpenApi__Expor` (default true no Compose para avaliação).
- `TratadorGlobalExcecoes` passou a retornar `application/problem+json; charset=utf-8` com mensagens em português não escapadas e mapeou `BadHttpRequestException(413)` para **413 Problem Details sem detalhe interno** (regressão direta no middleware).
- Rate limit no disparo manual: janela fixa configurável, por IP, **429 ProblemDetails** com `Retry-After`. A chave por IP limita abuso acidental, mas não é autenticação. Teste de integração confirma 202 → 429.
- Limite de corpo de **1 MiB** no Kestrel; metadados 413 nos endpoints com corpo. Paginação continuou clampada em 100.
- Teste anti-IDOR de integração: um endereço de outro usuário retorna 404 e permanece intacto.
- Compose publica as portas apenas em `127.0.0.1` (não na LAN); Nginx adiciona `X-Content-Type-Options`, `X-Frame-Options` e `Referrer-Policy`, escuta IPv4+IPv6 e usa `/api` same-origin (evita necessidade de CORS na produção do avaliador).

### 6.3 Smoke do zero em projeto Compose isolado
**Data:** 2026-12-04 (executado às 01:32 America/Sao_Paulo)

- Para não apagar o banco de desenvolvimento, a verificação usou `-p aniversarios-check`, volumes próprios e portas separadas (API 5105, frontend 4300, Postgres 54321, RabbitMQ 5673/15673, Mailpit 11025/18025). As portas 55432/55672 estavam em faixas reservadas do Windows (`netsh interface ipv4 show excludedportrange`); a correção foi escolher faixas livres, sem alterar a aplicação.
- `docker compose up -d --build` subiu **api, worker, frontend, postgres, rabbitmq e mailpit todos healthy**.
- Fluxo real através do Nginx (`127.0.0.1:4300`):
  - seed `aniversariante.seed@example.com`, nascimento **1996-12-04**;
  - primeira rotina → `novasNotificacoes: 1`; repetição → `novasNotificacoes: 0, jaProcessadas: 1`;
  - notificação persistida **Enviado**, 1 tentativa; Mailpit antes=1/depois=1;
  - assunto continha "Feliz anivers..." e "Aniversariante";
  - query no PostgreSQL mostrou 1 usuário seed e 1 notificação `(ano=2026, status=2, tentativas=1)`.
- Frontend de produção no Chromium: listagem e notificações renderizaram o seed e o status `Enviado`, **sem erros de console**.
- Payload de 1.100.011 bytes em `/api/v1/usuarios` retornou `HTTP/1.1 413`, `Content-Type: application/problem+json; charset=utf-8` e título "Payload maior que o permitido."
- Ao final, o projeto isolado foi removido com `docker compose -p aniversarios-check down -v`.

### 6.4 Ambiente padrão com o banco de desenvolvimento preservado
**Data:** 2026-12-04

- `docker compose down` removeu apenas os contêineres antigos da infra; os volumes persistiram.
- `docker compose up -d --build` subiu os **6 serviços healthy** nas portas padrão, publicadas em `127.0.0.1`: API 5005, frontend 4200, Postgres 5432, RabbitMQ 5672/15672, Mailpit 1025/8025.
- `/health/ready` retornou **Healthy**, frontend HTTP 200, OpenAPI 12 operações.
- Seed adicionado como `UsuarioId 2` (o usuário fictício anterior, `Josiel Teste da Silva`, permaneceu no volume), nascimento **1996-12-04**.
- O **agendador identificou a execução pendente do dia na inicialização** ("Horário de hoje já passou... executando rotina pendente") e registrou **1 aniversariante, 1 nova notificação, 0 já processadas**. O consumer entregou ao Mailpit: `total: 1`, assunto "Feliz anivers... Aniversariante".
- Frontend de produção em `127.0.0.1:4200` exibiu o usuário preservado e o seed; a tela de notificações mostrou as duas entradas `Enviado` (dados antigos + seed de hoje), **sem erros de console**.

### 6.6 Auditoria, dependências e testes finais
**Data:** 2026-12-04

- `dotnet list Aniversarios.slnx package --vulnerable --include-transitive`: **nenhum pacote vulnerável**.
- `npm audit`: **0 vulnerabilidades** após atualização do Vitest dev-dependency de 5.0.0 para **5.1.2** (advisories GHSA-qxg6-89mg-rqv8/GHSA-xp26-3454-mjgp); `npm audit --omit=dev` já estava 0.
- Busca por padrões de secret/key/token privado no código versionado não encontrou correspondências; `.env` confirmado fora do índice (`git ls-files`).
- `.npmrc` com `legacy-peer-deps=true` documenta a exceção PrimeNG 21 (MIT) + CDK 22; `npm ci` sem flags passou na imagem do Docker. Aviso de deprecação de `@primeng/themes`/`@angular/animations` ficou registrado como dívida técnica, não falha de build.
- Corrigidos durante a verificação: peer dependency do `npm ci` na imagem; health check do Nginx em `127.0.0.1` + listen IPv6; mapeamento 413; serialização ProblemDetails; aviso obsoleto `RabbitMqBuilder()` no Testcontainers.
- Suíte completa: as primeiras execuções da Fase 6 revelaram **timeouts transitórios de conexão** em fixtures paralelas (sem falha de asserção). Sem alterar testes de negócio, os fixtures foram serializados (`DisableTestParallelization`) e o timeout de conexão/comando Testcontainers definido em 60s. Execução final: **59/59 unitários + 31/31 integração = 90/90**; frontend **20/20** e `ng build` OK (669,57 kB inicial).
- `docker compose config --quiet` válido; `.github/workflows/ci.yml` validado como YAML com jobs `backend`, `frontend` e `imagens`.

### 6.7 Documentação final
**Data:** 2026-12-04

- README reescrito: subida de tudo com um comando, verificação do fluxo, reinício/reset, desenvolvimento local com helper `scripts/Carregar-Env-Local.ps1`, testes/auditoria, arquitetura, confiabilidade e limites de segurança.
- ADRs 015–017 registradas (lease, PrimeNG 21/Angular 22, inicialização com advisory lock); pendências de versões removidas do DECISIONS.
- Pipeline CI adicionada: backend com Testcontainers, frontend e build das imagens. Sem repositório remoto configurado, a execução no GitHub Actions não pode ser afirmada.

### 6.8 Limitações conhecidas
- Sem autenticação/autorização: aplicação para demonstração local; o rate limit não substitui auth.
- Sem métricas dedicadas nem tabela de execuções; auditoria durável usa notificação/Outbox + logs.
- DLQ exige revisão manual antes de reprocessar; não há endpoint automático.
- OpenAPI/Scalar exposto no Compose por decisão de avaliação; desligável com `OPENAPI_EXPOR=false`.

---

## Fase 7 — Autenticação JWT (diferencial §9.2) — CONCLUÍDA

### 7.1 TDD — login e proteção de rotas (vermelho → verde)
**Data:** 2026-12-04

- **Vermelho confirmado:** `AuthApiTests` criado primeiro; compilou com erro de
  pacote/namespace inexistente (`System.IdentityModel.Tokens.Jwt` ausente).
- **Cenários:** login válido → 200 com `token`/`expiraEmUtc`; senha errada e e-mail
  desconhecido → **401 GENÉRICO** ("Credenciais inválidas." — anti-enumeração);
  campos ausentes → 400 com `errors.email`/`errors.senha`; rota protegida sem
  token/adulterado/expirado → **401 ProblemDetails**; token válido → 200; login
  excedendo limite → **429 ProblemDetails**.
- **Contratos:**
  - `POST /api/v1/auth/login` `{email, senha}` → `{token, expiraEmUtc}`;
  - todas as rotas `/api/v1` exigem `Authorization: Bearer` (política Fallback —
    exceções são `[AllowAnonymous]` explícito: login, health, OpenAPI/Scalar);
  - JWT HMAC-SHA256 **algoritmo fixo** (`ValidAlgorithms`), issuer/audience/
    expiração validados, clock skew 5s, segredo ≥32 caracteres com fail-fast;
  - 401/403 do middleware também em `application/problem+json` em português.
- **Domínio/aplicação:** entidade `Administrador` (e-mail normalizado único,
  senha APENAS como hash) + `AutenticacaoException` (401) no Domain; caso de uso
  `AutenticarAdministrador` na Application com `IVerificadorSenha` (BCrypt na
  Infrastructure) e `IGeradorTokenAcesso` (implementado na Api) — dependências
  apontam para dentro (ADR-001/ADR-007).
- **Persistência:** migration `AdicionaAdministradores` com unique
  `ix_administradores_email_normalizado_unico`; o admin inicial é sincronizado na
  subida a partir de `Auth:AdminEmail`/`Auth:AdminSenha` (re-hash a cada boot;
  trocar a env atualiza a senha; valor em claro nunca é persistido).
- **Verde:** suíte completa **59/59 unitários + 40/40 integração = 99/99**.

### 7.2 Frontend — login, guard e sessão
**Data:** 2026-12-04

- `AuthService` (token em **sessionStorage** — expira com a aba; nunca
  localStorage), `tokenInterceptor` (anexa `Bearer`; 401 fora do login limpa a
  sessão e redireciona para `/login` com `returnUrl`) e `authGuard` nas rotas
  protegidas.
- Tela **Entrar** com mensagem genérica "E-mail ou senha inválidos." e shell com
  botão **Sair**; navegação principal escondida sem sessão.
- **Testes (vitest):** 9 novos (login/interceptor/guard/tela) — **33/33**; build de
  produção OK com chunk `login` lazy.

### 7.3 OpenAPI e avaliador
**Data:** 2026-12-04

- Documento OpenAPI agora tem **13 operações** com esquema Bearer no nível do
  documento (Scalar ganha botão **Authorize**); `/api/v1/auth/login` é anônima
  por sobrescrita explícita. Teste de documentação atualizado e aprovado.
- README documenta o fluxo do avaliador: login via UI ou `curl`, e uso de
  `Authorization: Bearer`/`Authorize` nas demais chamadas.

### 7.4 Verificação ponta a ponta no Compose
**Data:** 2026-12-04

- `docker compose up -d --build` subiu os 6 serviços healthy com as novas imagens.
- Navegador real em `127.0.0.1:4200`: `/usuarios` sem sessão redirecionou para
  `/login?returnUrl=%2Fusuarios`; senha errada exibiu a mensagem genérica; login
  correto navegou para `/usuarios` com seed e botão Sair; **Sair** voltou ao login
  com navegação escondida.
- API direta: sem token → **401**; login → 200 com token; com token → **200**.
- Durante uma das execuções da suíte com o Compose no ar, o fixture de E2E
  (Testcontainers) sofreu timeout de conexão por contenção de recursos; com o
  Compose parado, a suíte completa passou 99/99. O Compose foi reerguido depois.

---

## Fase 8 — Reprocessamento da DLQ (política operacional) — CONCLUÍDA

### 8.1 TDD — contrato e idempotência
**Data:** 2026-12-04

- **Vermelho confirmado:** testes escritos primeiro referenciavam
  `ReprocessadoPor`, `ReprocessadoEmUtc` e `ReprocessarNotificacaoAniversario`
  inexistentes (erros de compilação).
- **Contratos:** `POST /api/v1/notificacoes/{id}/reprocessar` (JWT obrigatório) →
  **202** `{notificacaoId, mensagemId, reprocessadoEmUtc}`; ausente → **404**;
  status diferente de `Falha` → **422** ProblemDetails.
- **Testes API (4):** Falha → status `Pendente`, `tentativas=0`, `erro=null`,
  auditoria com o id do admin do claim `sub` e 1 Outbox pendente; Enviado → 422;
  id ausente → 404; **duas chamadas concorrentes → uma única reinserção**.
- **Teste E2E (Rabbit/Mailpit):** notificação Falha com mensagem antiga publicada
  (equivalente à DLQ) → reprocesso com SMTP disponível → publisher → consumer →
  e-mail recebido, status `Enviado`, `reprocessado_por` registrado e **nenhum
  e-mail duplicado** após a janela de observação.

### 8.2 Implementação
**Data:** 2026-12-04

- Novo caso de uso `ReprocessarNotificacaoAniversario` (Application): `UPDATE`
  condicional atômico (claim já elegível ao consumer) + **nova MensagemOutbox na
  mesma transação** (ADR-003) com novo `IdMensagem` e `dataReferencia` = dia local
  atual; a mensagem morta original **permanece na DLQ** como evidência (ADR-019).
- Migration `AdicionaReprocessamentoNotificacao`: `reprocessado_em_utc`
  (timestamptz) e `reprocessado_por` (long, nullable) em notificacoes_aniversario.
- Frontend: `NotificacoesService.reprocessar(id)`, botão **Reprocessar** somente
  em linhas `Falha`, confirmação e toast; 2 testes novos de contrato HTTP.
- OpenAPI passou a **14 operações** (teste de documentação com 202/422 do novo endpoint).
- Suíte: **59/59 unitários + 45/45 integração = 104/104**; frontend **35/35**.

### 8.3 Verificação na aplicação em execução
**Data:** 2026-12-04

- Compose rebuild/subida dos 6 serviços healthy; migration aplicada na inicialização.
- Usuário `dlq.teste@example.com` via API (com JWT) e notificação `Falha` (ano 2030,
  tentativas 2, erro "Falha SMTP simulada.") inserida no banco.
- No navegador: login admin → **Notificações** → botão **Reprocessar** visível APENAS
  na linha Falha → confirmação → toast "Reprocessamento enfileirado" → linha passou
  a **Enviado**.
- Query no PostgreSQL: `status=2`, `tentativas=1`, `erro` vazio,
  `reprocessado_por=1` (id do admin do claim JWT) e `reprocessado_em_utc` preenchido.
- Mailpit recebeu o assunto **"Feliz aniversário, DLQ Teste!"** — novo evento
  publicado, consumido e entregue sem duplicidade.

---

## Fase 9 — Métricas operacionais — CONCLUÍDA

### 9.1 Contrato e verificação
**Data:** 2026-12-04

- `GET /api/v1/metricas` (JWT obrigatório) → `{geradoEmUtc, notificacoesPendentes,
  notificacoesEnviadas, notificacoesFalhas, notificacoesAnoAtual, tentativasTotais,
  outboxPendentes, idadeOutboxMaisAntigaSegundos, filaEnvio, filaDlq}` — nenhum
  dado pessoal é exposto (OPERATIONS.md §4).
- **Vermelho confirmado:** testes escritos antes da existência de
  `IMetricasMensageria`/`ProfundidadesFilas`.
- **Testes:** contagens do banco/Outbox + idade do evento mais antigo (12 min) e
  profundidades stubadas 7/2; sem token → 401; integração com **RabbitMQ real** →
  profundidades disponíveis e timestamp recente; OpenAPI passou a **15 operações**.
- **Implementação:** `ObterMetricas` na Application com `IMetricasMensageria`
  (DIP); `MetricasMensageria` na Infrastructure usa `QueueDeclarePassiveAsync`
  (não cria filas nem consome mensagens) e falha com 502 se o broker estiver fora.
- Suíte backend: **59/59 unitários + 48/48 integração = 107/107**; frontend
  inalterado **35/35**.
- Runtime no Compose rebuildado: sem token → **401**; com token → **200** com
  `geradoEmUtc`, 3 notificações `Enviado`, Outbox 0, filas `envio=0`/`dlq=0`;
  `/openapi/v1.json` com **15 operações**.

---

## Fase 10 — Correlação ponta a ponta — CONCLUÍDA

> **Nota:** esta entrada foi reconstruída a partir do commit `e7615f5`
> (2026-12-04) e do código, porque o log original terminava na Fase 9 e não
> a tinha. Nenhuma evidência abaixo foi inventada: os números de testes são
> os da mensagem do commit e não foram re-executados nesta reconstrução.

### 10.1 Contrato e verificação
**Data:** 2026-12-04

- **O que:** identificador de correlação ponta a ponta API → RabbitMQ →
  consumer, com `X-Correlation-Id`, evento v1 compatível, logs e
  ProblemDetails (diferencial §9.2).
- **Contratos:**
  - `CorrelacaoMiddleware` reaproveita o `X-Correlation-Id` recebido (opaco,
    até 128 caracteres) ou gera um GUID; o valor fica em `HttpContext.Items`,
    é devolvido no header da resposta e incluído como extensão
    `correlationId` do ProblemDetails (`TratadorGlobalExcecoes`).
  - O caso de uso `ExecutarRotinaAniversarios` recebe a correlação e a
    grava no evento da Outbox; o evento `EventoNotificacaoAniversario`
    ganhou o campo opcional `correlacaoId` (default `null`), mantendo
    `versaoSchema = 1` — mensagens v1 antigas, sem correlação, continuam
    válidas.
  - O agendador, fora do HTTP, gera a própria correlação por execução e a
    registra no log; o consumer registra a correlação do evento em cada
    mensagem processada (ou `sem-correlacao` quando ausente).
- **Porquê:** ligar uma requisição HTTP à mensagem da fila e ao e-mail
  enviado, sem expor dados pessoais, para depurar o fluxo completo com um
  único identificador.
- **Evidência:** `CorrelacaoApiTests` (2 testes de integração): com header,
  a correlação aparece na resposta **e** no payload da Outbox; sem header,
  a API gera uma. `EventoNotificacaoAniversarioTests` (2 testes unitários)
  cobrem o contrato do evento. Segundo a mensagem do commit, a suíte
  estava em **111 testes backend e 35 frontend**.

---

## Fase 11 — Ajustes finais de cor — CONCLUÍDA

> **Nota:** esta entrada foi reconstruída a partir do commit `8c4513b`
> (2026-12-04) e do código, porque o log original terminava na Fase 9 e não
> a tinha. Nenhuma evidência abaixo foi inventada: o número de testes é o
> da mensagem do commit e não foi re-executado nesta reconstrução.

### 11.1 Contrato e verificação
**Data:** 2026-12-04

- **O que:** ajustes finais de cor no frontend com a paleta
  `#DAF1DE`/`#051F20`/`#235347` em todos os estilos, login atualizado,
  tabelas claras e trilha de etapas.
- **Contratos:**
  - Fundo da aplicação `#DAF1DE`, texto/rail `#051F20` e acento `#235347`
    como base comum dos estilos globais (`styles.css`), do login (fundo
    escuro `#051f20`, cartão claro) e das tabelas (cabeçalho e linhas
    claras, sem fundo escuro).
  - A trilha de etapas do wizard e os estados de notificação passam a usar
    o mesmo vocabulário visual de passos (etapa ativa escura sobre claro).
  - Aviso `NG0318` (`[style.bottom]`) em `app.spec.ts` é pré-existente e
    não relacionado a cores.
- **Porquê:** consistência visual da primeira versão entregue do frontend
  antes da padronização completa da paleta (Fase 12), que depois estendeu
  os 3 tons para os 6 tons de referência.
- **Evidência:** segundo a mensagem do commit, **35 testes frontend
  verdes**. Os estilos atuais confirmam os 3 tons como base
  (`--p-bg: #DAF1DE`, `--p-ink: #051F20`, `--p-accent: #235347` em
  `styles.css`, antes da Fase 12).

---

## Fase 12 — Padronização de cores (paleta completa) — CONCLUÍDA

### 12.1 Contrato e verificação
**Data:** 2026-12-04

- **O que:** padronização das cores do frontend com os 6 tons de referência
  `#051F20`, `#0B2B26`, `#163832`, `#235347`, `#8EB69B` e `#DAF1DE`. A Fase 11
  tinha usado só 3 deles (`#DAF1DE`/`#051F20`/`#235347`); o restante do
  frontend ainda usava verde-limão `#9ac763`, azul-acinzentados (`#222837`,
  `#2d3548`, `#333b4e`, `#3c4458`, `#59637a`, `#c6cbd6`, `#aeb5c4`, `#e3e6ed`),
  bege (`#fbf3e6`, `#f5d9ae`, `#fbf8f2`, `#f8f8f6`), cinzas frios (`#dfe2e7`,
  `#eceef1`, `#b9c0cc`) e `theme-color #f6f5f1`. Todos foram removidos ou
  remapeados para tokens da paleta.
- **Contratos:**
  - **Só os 6 hex + branco `#FFFFFF` para superfícies.** Qualquer outro valor
    é mistura (`color-mix()`/opacidade) dos 6 tons — nunca um matiz novo.
  - **Fonte de verdade:** `frontend/src/styles.css` (tokens `--cor-*` e
    `--p-*` semânticos) espelhada em `frontend/src/app/core/theme/paleta.ts`
    (`PALETA`, `ESCALA_PRIMARIA`, `contraste()`, `EXCECOES_SEMANTICAS`).
  - **PrimeNG Aura:** `definePreset` em `app.config.ts` — `primary` e `green`
    (sucesso) usam a escala da paleta; `surface` usa tintas da paleta;
    `red` usa tintas do vermelho de erro. Tema claro fixo
    (`darkModeSelector: false`) mantido.
  - **Exceções semânticas explícitas e restritas (só estados, nunca marca):**
    erro `#B42318` é a única cor fora da paleta — erro precisa ser
    inconfundível; verde-escuro para erro seria ambíguo com sucesso.
    Sucesso usa a paleta (`#235347`). Atenção/info ficam no âmbar/azul
    padrão do Aura, só em tags/toasts de estado — o âmbar distingue
    "Pendente" de "Enviado" (verde da paleta); mapear "Pendente" para
    sálvia/musgo confundiria com sucesso.
  - **Contraste (WCAG, medido):** `#DAF1DE` sobre `#051F20` 14,4 · sobre
    `#0B2B26` 12,7 · sobre `#163832` 10,7 · sobre `#235347` 7,3; `#051F20`
    sobre `#DAF1DE` 14,4; `#235347` sobre `#DAF1DE` 7,3. `#8EB69B` sobre
    `#051F20` 7,6, mas sobre `#DAF1DE` só 1,9 — por isso a sálvia nunca é
    texto pequeno sobre claro.
  - **`theme-color`:** `#051F20` — a primeira tela é o login escuro.
    Branco `#FFFFFF` mantido nas superfícies porque dá contraste com o
    fundo `#DAF1DE`.
- **Porquê:**
  - A direção antiga (`.impeccable/direction-body.md`) falava em rail índigo,
    canvas claro quente e acento âmbar; a paleta verde do Josiel substitui
    índigo/âmbar/lilás como cor de marca, mas a estrutura é mantida
    (densidade, hierarquia, cantos 12–16px, numerais tabulares, trilha de
    etapas) — padronização de cor, não redesign.
  - Tokens centralizados acabam com hex espalhado: depois desta fase, nenhum
    arquivo de estilo fora de `styles.css`/`paleta.ts`/`app.config.ts`
    contém cor literal (auditoria por `grep` em `frontend/src`).
  - O teste de paleta foi escrito antes da implementação (vermelho
    confirmado: módulo `./paleta` inexistente → verde com 5 testes).
- **Evidência:** `npx ng test --watch=false` → **40/40** (35 existentes +
  5 novos de `paleta.spec.ts`, 10 arquivos); `npx ng build` OK. Nenhum
  teste existente foi enfraquecido ou removido. Aviso `NG0318`
  (`[style.bottom]`) em `app.spec.ts` é pré-existente e não relacionado a
  cores. Layout, copy, comportamento, rotas, lógica e backend inalterados.
- **Documentação:** decisões de paleta, tokens, contraste e exceções
  registradas em `DESIGN.md` (criado na raiz, conforme o finish do
  Impeccable: "unreviewed and undocumented is unfinished").
- **Registro das fases anteriores:** o log terminava na Fase 9 — as Fases 10
  e 11 existiam só como commits, sem entrada neste arquivo. A lacuna foi
  preenchida depois, com as entradas 10 e 11 reconstruídas a partir dos
  commits e do código (marcadas como reconstruídas).
- **Commit:** `style: padronizar cores do frontend com a paleta verde`
  (Conventional Commits puro, branch local `padronizar-cores-paleta`, sem
  push/PR). A renomeação dos 13 commits da master para Conventional
  Commits fica para depois desta fase, sem reescrever o histórico agora e
  sem escopo `(fase-N)` em nenhum commit — só o padrão puro
  (ex.: `feat: ...`, `fix: ...`, `style: ...`); o mapeamento exato será
  confirmado antes de executar.

### 12.2 Correção dos formulários — bug do "true" e layout (mesma branch/PR)
**Data:** 2026-12-04

- **O que:** o "Novo usuário" mostrava um "true" perdido ao lado de cada
  campo e label/input/erro na mesma linha, com o input estreito; o e-mail
  quebrava no meio da palavra nas listagens de usuários e de notificações.
- **Causa raiz 1:** `erroPessoal()`/`erroDe()` devolviam o valor cru do
  erro do Angular — `Validators.required`/`email` retornam `true` e
  `maxlength` retorna um objeto — e o template renderizava "true" (ou
  "[object Object]"). Além disso o erro aparecia ao abrir o formulário
  vazio, sem checar `touched`.
- **Causa raiz 2:** `.campo`, `.erro-texto`, `.filtros`, `.acoes-pagina`
  e `.tabela-responsiva` estavam em `app.css`, CSS encapsulado do
  AppComponent, que não alcança os filhos; e `.rodape-etapa`, `.resumo`,
  `.endereco`, `.carregando` e `.mensagem` não existiam em lugar nenhum.
- **Contratos:** erro sempre string em PT (`mensagemErroValidacao` em
  `shared/mensagens-erro.ts`: required → "X é obrigatório.", email →
  "Informe um e-mail válido.", maxlength → "Máximo de N caracteres.",
  validador customizado → a string que ele já devolve); erro local só
  após `touched`, erro do servidor sempre; classes compartilhadas só em
  `styles.css` (global), paleta da Fase 12 mantida; e-mail quebra só em
  pontos naturais, datas `.mono` sem quebrar, larguras por tabela
  (usuários: e-mail 26%; notificações: e-mail 22%, Enviado em 14%,
  Ações 13%).
- **Evidência:** `npx ng test --watch=false` → **60/60** (40 anteriores +
  20 novos: 6 de `mensagens-erro.spec.ts`, 7 de `cadastro-usuario.spec.ts`,
  6 de `erroDe` em `endereco-form.spec.ts`, 1 de `notificacoes.spec.ts`,
  13 arquivos); `npx ng build` OK. O CSS compilado contém `.campo`
  global em `display:flex; flex-direction:column`.
- **Não verificado sem navegador:** o layout final em pixels (larguras
  exatas das colunas e o alinhamento visual dos filtros) foi validado só
  por código/build — conferir no `localhost:4200` antes de fechar o PR.

### 12.3 Correção dos bugs visuais restantes — select/datepicker e tabelas
**Data:** 2026-12-04

- **O que:** depois da 12.2 o Josiel conferiu nos prints e ainda havia:
  select de Gênero mostrando só "S" com a seta embaixo, datepicker
  colapsado (~30px, sem placeholder), tabelas estourando a página e
  cortando a coluna de ações e o topbar, cabeçalho "TENTATIVAS" cortado
  no S final e e-mail longo de notificações quebrando depois do ponto.
- **Causa raiz 1 (select/datepicker):** `.campo p-select` e
  `.campo p-datepicker` usavam `display: block` — mas o host do PrimeNG
  *é* o `.p-select`/`.p-datepicker`, que no Aura é `display:
  inline-flex` em linha, com label/input interno de `flex: 1 1 auto;
  width: 1%` e a seta/botão à direita. Com `block`, o label/input
  colapsava para 1% de largura. Confirmado no CSS do Aura em
  `node_modules/@primeuix/styles/dist/{select,datepicker}/index.mjs`.
- **Causa raiz 2 (overflow da página):** a cadeia `.conteudo` (flex item
  com `min-width: auto`), `.tabela-responsiva`, `p-table` e
  `.p-datatable` não podia encolher abaixo do `min-content` da tabela
  (cabeçalhos e datas com `nowrap` + e-mail longo + botões de ação), e o
  host raiz `app-root` (inline por padrão no Angular) deixava a largura
  da página ser a do conteúdo em vez da viewport. A correção é conter
  na origem (`min-inline-size: 0` na cadeia + `app-root` block + scroll
  interno em `.tabela-responsiva`), nunca `overflow-x: hidden` no body.
- **Causa raiz 3 (cabeçalho/e-mail):** `th` com `white-space: nowrap`
  numa coluna de 8% cortava "TENTATIVAS"; e-mail de notificações com
  22% não cabia "aniversariante.seed@example.com" (31 caracteres) numa
  linha. O comentário antigo ("quebra só em pontos naturais") estava
  errado: `overflow-wrap: break-word` parte a palavra quando não cabe —
  o que mantém o e-mail inteiro é a largura da coluna.
- **Contratos:** host de select/datepicker em `.campo` é `display: flex`
  (linha do Aura, 44px, paleta mantida), label/input com `flex: 1 1 auto;
  min-inline-size: 0`, seta/botão com `flex-shrink: 0`; larguras por
  tabela somando 100% — usuários Nome 17 · E-mail 26 · Gênero 11 ·
  Nascimento 11 · Cadastrado em 17 · Ações 18; notificações Usuário 13 ·
  E-mail 26 · Ano 5 · Status 10 · Tentativas 10 · Enviado em 17 · Erro 7 ·
  Ações 12 (botão Reprocessar `size="small"`); endereços da edição
  Principal 15 · Logradouro 19 · Número 9 · Bairro 14 · Cidade/UF 14 ·
  CEP 11 · Ações 18; `th` pode quebrar entre palavras, datas `.mono`
  sem quebrar, padding lateral das células 0.75rem; regra de esconder a
  6ª coluna de notificações (e a 5ª de usuários) abaixo de 1180px
  mantida. A tela de edição usa os mesmos componentes e foi conferida.
- **Evidência:** `npx ng test --watch=false` → **69/69** (60 anteriores +
  9 novos de `layout.spec.ts`: 6 guardas de CSS + 3 TestBed, incluindo
  estilo computado `display: flex` dos hosts com o CSS global injetado);
  `npx ng build` OK, CSS compilado com `app-root{display:block}`,
  `.campo>p-select,.campo>p-datepicker{display:flex}` e e-mail de
  notificações em 26%. Nenhum teste existente foi enfraquecido.
  `vite-env.d.ts` criado com declarações mínimas de `node:fs`/`node:path`
  só para o spec ler o CSS-fonte (sem instalar `@types/node`); o import
  `?raw` do Vite não devolve string neste builder e foi descartado.
- **Não verificado sem navegador:** o layout final em pixels (select e
  datepicker lado a lado, tabelas dentro do `.conteudo` sem rolagem
  horizontal da página) foi validado por código, testes e build — conferir
  no `localhost:4200/usuarios/novo`, `/usuarios`, `/notificacoes` e na
  edição de usuário antes de fechar o PR.


### 12.4 Documentação de system design
**Data:** 2026-12-04

- **O que:** criação de `docs/SYSTEM_DESIGN.md` — visão geral com diagrama
  de arquitetura (Mermaid), fluxo da rotina das 08:00 (sequenceDiagram),
  fluxo de cadastro em 2 etapas, uma seção risco → solução → como resolve
  por tema (dual write/Outbox, entrega duplicada/lease, crash entre claim
  e envio, retry/DLQ, concorrência, 29/02 e fuso fixo, CEP, segurança,
  frontend), trade-offs assumidos e pendências/riscos conhecidos.
- **Porquê:** material para a conversa técnica de ~60 minutos do desafio
  Vertrau: mostrar que as decisões foram pensadas, não só implementadas.
- **Contratos:** só entram números, portas, nomes de filas/tabelas e
  decisões conferidos no código ou nas fontes (`DECISOES.md`,
  `PROGRESSO.md`, `PRODUCT.md`, `README.md`, `docker-compose.yml`,
  `.env.example`); ADRs citados não existem como arquivos — a doc diz
  isso explicitamente; pendências escritas como pendências (mensagem de
  schema inválido sem rastro, Outbox sem retenção, lease de 2 min vs.
  SMTP lento, reprocessamento da DLQ sem limite, relógio do contêiner,
  RabbitMQ fora na subida, E2E de frontend ausente), com a ressalva de
  que parte delas tem trabalho em andamento numa branch paralela e nada
  disso estava mergeado na master na escrita da doc.
- **Evidência:** doc nova em `docs/SYSTEM_DESIGN.md` (3 diagramas Mermaid:
  1 flowchart de arquitetura, 1 sequenceDiagram da rotina, 1 flowchart
  de cadastro); link de uma linha no README (seção de decisões);
  nenhum arquivo de código alterado (`git status` só com a doc, o README
  e o PROGRESSO).


## Fase 13 — Correção de confiabilidade (problemas não previstos)

**Data:** 2026-12-04

Seis problemas que o desenho original não tinha previsto, todos na fronteira
entre código e operação (o que acontece quando SMTP, broker ou DLQ falham de
um jeito que o caminho feliz nunca exercita). Itens 1–5 corrigidos em código
nesta fase; o item 6 ficou como pendência operacional documentada (13.6).
Branch `fix/problemas-nao-previstos-confiabilidade`, um commit por item,
Conventional Commits puros.

### 13.1 Mensagens mortas com rastro (item 1)
**Data:** 2026-12-04

- **O que:** mensagem com JSON/schema inválido ou erro inesperado no consumer
  era descartada para a DLQ só com log: nada ficava no banco e nada aparecia
  nas métricas. Agora o consumer registra a mensagem em `mensagens_mortas`
  (payload truncado em 4000 caracteres, motivo e correlação) ANTES do NACK,
  nos dois caminhos (schema inválido e catch-all); se a persistência falhar,
  apenas loga e segue com o NACK. Novo valor `MensagemInvalida` em
  `ResultadoProcessamento` corrige também o NACK que faltava quando o schema
  era incompatível (o retorno null anterior não casava nenhum case do switch
  e a mensagem ficava sem ACK/NACK). `GET /api/v1/metricas` ganha o campo
  `mensagensMortas` e `GET /api/v1/mensagens-mortas` lista o histórico
  paginado (payload truncado em 500 caracteres), autenticado por JWT.
- **Contratos:** registro antes do NACK (nada some sem rastro); falha ao
  registrar não bloqueia o NACK nem derruba o consumer; mensagem morta
  original permanece como evidência.
- **Porquê:** sem rastro no banco, uma causa determinística (produtor com
  schema errado) era invisível — só aparecia como volume na DLQ.
- **Evidência:** testes `MensagensMortasTests` (integração, PostgreSQL +
  RabbitMQ reais) e `MensagensMortasApiTests`; `MetricasApiTests` atualizado.
- **Commit:** `c9f87d5 feat: registrar mensagens mortas e expor em metricas e listagem`
  (SHA após o rebase sobre a master `09c3553`, que incluiu o merge da PR #3;
  conteúdo idêntico ao commit original `b7aa350`).

### 13.2 Retenção da Outbox (item 2)
**Data:** 2026-12-04

- **O que:** mensagens da Outbox marcadas como publicadas nunca eram
  removidas e a tabela crescia sem limite. Nova opção `Outbox__RetencaoDias`
  (default 30, documentada no `.env.example`):
  `LimparPublicadasAntigasAsync` remove em lote (`ExecuteDeleteAsync`)
  SOMENTE publicadas com `PublicadoEmUtc` mais antigo que N dias; pendentes
  (`PublicadoEmUtc == null`) nunca entram no filtro, mesmo que antigas.
  A limpeza roda em BackgroundService próprio (`LimpadorOutbox`, 1x/hora com
  uma passada na inicialização), separado do `ProcessadorOutbox`: cadência
  muito diferente e falha na limpeza não deve poluir o ciclo de publicação;
  segue o padrão do Worker de um serviço por responsabilidade.
- **Contratos:** só publicadas antigas saem; pendente antiga NUNCA é removida.
- **Porquê:** retenção infinita é vazamento de disco lento; a limpeza não pode
  competir com o publisher nem apagar o que ainda não foi publicado.
- **Evidência:** `LimpezaOutboxTests` (integração, PostgreSQL real).
- **Commit:** `68082d8 feat: limpar Outbox publicada antiga com retencao configuravel`
  (SHA após o rebase sobre a master `09c3553`; conteúdo idêntico ao commit
  original `67bd16b`).

### 13.3 Timeout explícito no SMTP (item 3)
**Data:** 2026-12-04

- **O que:** `Rotina__LeaseMinutos=2` e nenhum timeout explícito no
  `SmtpClient` — o default do MailKit é 120s, exatamente o lease. Um SMTP
  lento travava o consumer até o lease expirar e outro consumer reclamar a
  notificação. Agora `Smtp__TimeoutSegundos` (default 60, documentado no
  `.env.example`) é aplicado a `SmtpClient.Timeout` (milissegundos), menor
  que o lease: o envio lento vira falha transitória (exceção do remetente,
  absorvida pela política de retry/backoff do consumer) em vez de travar o
  consumer. A desconexão no `finally` não mascara mais a falha original
  (ex.: timeout no envio): se `DisconnectAsync` falhar, a exceção é
  ignorada de propósito — o resultado do envio já está decidido.
- **Contratos:** timeout configurável, default 60s < lease de 2 min; falha =
  exceção (política de retry continua sendo do consumer, não do remetente).
- **Porquê:** o lease existe para recuperar crash, não para cobrir SMTP
  lento; com timeout igual ao lease, a recuperação e a falha competiam na
  mesma janela.
- **Limitação registrada:** o `Timeout` do MailKit vale para as operações de
  rede APÓS o socket conectar — greeting, autenticação, envio e desconexão.
  O connect TCP em si (SYN sem resposta) NÃO é interrompido por ele, porque
  o `Socket.Connect` não o respeita (FAQ do MailKit); nesse caso quem
  interrompe é o `CancellationToken`.
- **Evidência:** `SmtpEmailRemetenteTests` (unitário, sem container):
  servidor "buraco negro" em `TcpListener` local que aceita o TCP e nunca
  envia o greeting 220 — com `TimeoutSegundos=2` o envio falha em segundos,
  não em 120s; teto de 30s no teste para não travar o CI se o timeout não
  for aplicado. Validação de testes/build pelo CI (ver 13.7).
- **Commit:** `82ff44d feat: timeout explicito no SMTP para envio lento nao travar o consumer`.

### 13.4 Limite de reprocessamentos da DLQ (item 4)
**Data:** 2026-12-04

- **O que:** `ReprocessarNotificacaoAniversario` recriava o evento sem
  limite; causa determinística gerava loop DLQ → reprocessa → falha → DLQ.
  Novo campo `Reprocessamentos` (int, default 0) em `NotificacaoAniversario`,
  com migration `20261204211500_AdicionaContadorReprocessamentos` escrita à
  mão (sem `dotnet ef` nesta VM) + Designer + ModelSnapshot + mapeamento em
  `NotificacaoAniversarioConfiguracao` (coluna `reprocessamentos`). O
  contador é incrementado no mesmo claim atômico do reprocessamento e NÃO é
  zerado — só `Tentativas` é. O limite (máximo 3,
  `MaximoReprocessamentos`) é imposto no WHERE do claim, para duas chamadas
  concorrentes não furarem o teto; acima dele o endpoint recusa com 422
  (`RegraNegocioException`, mapeamento já existente no tratador global) e
  mensagem em português: "Esta notificação já foi reprocessada 3 vezes. O
  reprocessamento manual está esgotado."
- **Contratos:** 1º, 2º e 3º reprocessamentos OK (novo evento, `Tentativas`
  zeradas, contador 1/2/3); 4º recusado com 422 sem criar evento nem mexer
  no contador; o contador sobrevive ao ciclo.
- **Porquê:** reprocessamento manual é intervenção operacional, não retry
  automático — sem teto, um operador (ou um script) reenfileira a mesma
  causa determinística para sempre. O teto no WHERE (e não só numa leitura
  prévia) é o que torna o limite correto sob concorrência.
- **Evidência:** `ReprocessamentoApiTests`: teste novo com 3 reprocessamentos
  seguidos (re-falhando a notificação entre eles, como o consumer faria) e
  4º recusado com 422; o teste 202 existente passa a assertar
  `Reprocessamentos=1`. Validação de testes/build e da migration pelo CI
  (ver 13.7).
- **Commit:** `06b8341 feat: limitar reprocessamento manual da DLQ a 3 vezes por notificacao`.

### 13.5 Retry da conexão RabbitMQ até o cancelamento (item 5)
**Data:** 2026-12-04

- **O que:** `CriarConexaoAsync` tentava 6 vezes e lançava exceção; com o
  broker ainda subindo, o Compose reiniciava o processo em loop. Agora
  `RabbitMQ__TentativasConexao=0` (default) significa retentar
  `BrokerUnreachableException` até o `cancellationToken` cancelar, com
  backoff exponencial (base `RabbitMQ__IntervaloConexaoSegundos=2s`, teto
  `RabbitMQ__IntervaloMaximoConexaoSegundos=30s`: 2s, 4s, 8s, 16s, 30s,
  30s...); valor > 0 mantém o modo finito antigo. Fail-fast para erro de
  autenticação/autorização ou de configuração: a decisão percorre a cadeia
  inteira de `InnerException`, porque senha errada e vhost sem permissão
  (403 ACCESS_REFUSED / 530 NOT_ALLOWED) chegam embrulhados em
  `BrokerUnreachableException` — olhar só o tipo externo retentaria senha
  errada para sempre. Erro de configuração do `ConnectionFactory` lança
  antes do loop, sem retentar.
- **Contratos:** broker inalcançável → retenta até o cancelamento (shutdown
  gracioso continua funcionando: consumer e publisher passam o token de
  shutdown); credencial/vhost errado → falha rápida, sem loop; modo finito
  preservado para quem configurar `TentativasConexao > 0`.
- **Porquê:** subir junto com o broker é o caso normal no Compose, não uma
  exceção; desistir cedo transforma um atraso de segundos num loop de
  restarts. O fail-fast existe porque retentar credencial errada não tem
  nenhuma chance de sucesso — só queima log e atrasa o diagnóstico.
- **Consequência tratada:** com retry infinito por default, chamadores de
  request não podem usar a fábrica com o token da requisição — o health
  check (`RabbitMqHealthCheck`) e as métricas (`MetricasMensageria`)
  limitam o token a 10s (linked CTS): `/health/ready` responde Unhealthy e
  `GET /api/v1/metricas` responde 502 em vez de travar com o broker fora.
- **Evidência:** `RabbitMqFabricaConexoesTests` (integração): porta fechada
  retenta além de 3,5s sem completar e respeita o cancelamento
  (`OperationCanceledException`); modo finito lança `BrokerUnreachableException`
  após N tentativas; credencial errada e vhost sem permissão, contra RabbitMQ
  real (Testcontainers), falham em < 10s sem retentar (com intervalo de 5s e
  6 tentativas, retentar levaria 25s+). Nenhum dublê/mock: o projeto não usa
  esse padrão para a fábrica — os testes usam broker real e porta fechada.
  Validação de testes/build pelo CI (ver 13.7).
- **Commit:** `148b741 feat: retry de conexao RabbitMQ ate o cancelamento com fail-fast de autenticacao`.

### 13.6 Pendência operacional — relógio do host (item 6, NÃO corrigido em código)
**Data:** 2026-12-04

- **O que ficou:** leases, backoff e o "hoje" da rotina dependem do relógio
  da máquina; não há proteção contra skew em código. O host (e os
  contêineres) precisa de NTP sincronizado — sem isso, um relógio adiantado
  ou atrasado desloca o lease de 2 min, o backoff e a data de referência dos
  aniversariantes. Item operacional, fora do escopo desta fase: documentado
  aqui e no README, sem código.
- **Porquê não foi feito em código:** skew de relógio não se corrige com
  retry nem com lock — a correção é operacional (NTP no host). Detectar
  skew em código (ex.: comparar com o relógio do banco) adicionaria uma
  dependência de tempo externa ao fluxo e não estava no escopo do desafio.

### 13.7 Validação — o que NÃO rodou localmente
**Data:** 2026-12-04

- **O que:** nesta VM não há .NET SDK nem Docker, então `dotnet test`,
  `dotnet build` e `dotnet ef` NÃO rodaram localmente para nenhum item
  desta fase. Os testes foram escritos no padrão do projeto (TDD: teste
  antes do código, nos arquivos de teste do item) e a migration do item 4
  foi escrita à mão seguindo o padrão das existentes.
- **O que o CI precisa validar:** build + `dotnet test` (backend e frontend
  inalterado); aplicar as migrations do zero (`20261204211500` após
  `20261204210000`) e conferir que `reprocessamentos` é criado com default 0;
  os testes novos — `SmtpEmailRemetenteTests` (unitário),
  `ReprocessamentoApiTests` (limite 3 + 422), `RabbitMqFabricaConexoesTests`
  (retry até cancelamento, fail-fast de autenticação) — e que nenhum teste
  existente foi enfraquecido.

### 13.8 Correção do CI — contagem de operações OpenAPI 15 → 16
**Data:** 2026-12-04

- **O que:** o CI da PR #4 falhou com 63/64 testes de integração passando e
  1 falhando: `DocumentacaoApiTests.OpenApi_ContemOperacoesCodigosEExemplos`
  esperava 15 operações no OpenAPI e encontrou 16. A Fase 13 tinha
  adicionado `GET /api/v1/mensagens-mortas` (item 13.1) sem atualizar o
  teste de contrato nem as contagens citadas nas docs. Nenhum teste novo
  da Fase 13 falhou — todos os testes de mensagens mortas, limpeza,
  SMTP, reprocessamento e RabbitMQ passaram.
- **Contratos:** o teste de contrato passa a assertar 16 operações e a
  existência do path `/api/v1/mensagens-mortas` com respostas 200 e 401;
  README, `DECISOES.md` e `SYSTEM_DESIGN.md` passam a citar 16 operações.
  As menções históricas a 15 operações nas entradas de fases anteriores
  ficam como estão — descrevem o estado da API naquela fase.
- **Porquê:** a contagem de operações é um contrato deliberado (o teste
  existe para flagrar endpoint novo sem documentação); quando o endpoint
  é intencional, o número deve acompanhar — e a doc também.
- **Evidência:** log do CI run 47424650691 (job backend, step de testes
  com Testcontainers): `Assert.Equal() Failure: Expected: 15, Actual: 16`
  em `DocumentacaoApiTests.cs:30`; demais 63 testes de integração verdes.
  Validação da correção pelo CI da PR #4 (nesta VM não há .NET SDK nem
  Docker — ver 13.7).

### 13.9 Atualização da doc de system design após a Fase 13
**Data:** 2026-12-04

- **O que:** a seção 6 de `docs/SYSTEM_DESIGN.md` listava como pendências
  os 5 itens resolvidos na Fase 13. Atualizada: §4.1 (retenção da Outbox,
  30 dias), §4.4 (registro de mensagens mortas, timeout SMTP de 60s,
  limite de 3 reprocessamentos, retry da conexão RabbitMQ) e §5 (métricas
  passam a incluir mensagens mortas); §6 mantém como pendências só o
  relógio/NTP, o E2E de frontend, a tela de mensagens mortas e o aviso
  `NG0318`, e lista os 5 itens da Fase 13 como resolvidos.
- **Contratos:** nenhum contrato de código muda — só documentação.
- **Porquê:** a doc é o material da conversa técnica do desafio; uma
  pendência já resolvida nela faria o avaliador perguntar por algo que
  já está pronto.
- **Evidência:** diff só em `docs/SYSTEM_DESIGN.md` + este registro;
  conferido contra a master `8ebe6fa` (PR #4 mergeada).

## Fase 14 — Teste E2E de frontend com Playwright (diferencial §9.2)

### 14.1 Fluxo completo login → aniversariante → rotina → e-mail
**Data:** 2026-12-04

- **O que:** teste E2E com Playwright (`frontend/e2e/fluxo-aniversario.spec.ts`,
  1 teste, navegador Chromium) cobrindo o caminho que até aqui só era
  verificado manualmente: login com o admin demo → criar usuário
  aniversariante do dia pela UI (duas etapas + confirmação) → "Executar
  rotina agora" na tela de notificações → status "Enviado" na tabela →
  e-mail no Mailpit com o assunto "Feliz aniversário, {nome}!".
- **Contratos:** o teste usa só a UI e a API pública do Mailpit
  (`GET /api/v1/messages`); nenhum endpoint novo e nenhuma mudança de
  comportamento do backend ou do frontend. Configuração em
  `frontend/playwright.config.ts` (timeout 180s por teste, 1 worker,
  retry 1 no CI, `webServer` com `npm start`).
- **Porquê:** último diferencial §9.2 que faltava — Outbox, correlation-id,
  JWT, CI e CEP com cache já estavam feitos. O E2E é a prova automatizada
  do fluxo que o avaliador vai percorrer à mão.
- **Evidência:** `npx playwright test --list` lista 1 teste; execução local
  falhou no passo esperado sem o stack (login sem API — ver 14.3);
  validação final pelo CI da PR (job `e2e`).

### 14.2 Decisões do teste
**Data:** 2026-12-04

- **Aniversariante com 30 anos, não nascido hoje.** O usuário nasce no
  mesmo dia/mês de hoje, mas 30 anos atrás: a rotina casa por dia/mês
  (RN-06) e a idade mínima de 16 anos (RN-11) continua valendo no
  frontend e no backend — nascido hoje seria recusado. 29/02 vira 28/02
  quando o ano-alvo não é bissexto (mesma regra da RN-06).
- **"Hoje" em America/Sao_Paulo.** O teste calcula a data no fuso da
  rotina (`Intl.DateTimeFormat` com `timeZone: 'America/Sao_Paulo'`): o
  relógio do runner de CI é UTC e, perto da meia-noite, os dois dias
  divergem.
- **E-mail único por execução** (`e2e<timestamp>@exemplo.local`): o teste
  não depende do estado do banco nem da caixa do Mailpit e pode rodar de
  novo sem limpar nada.
- **CEP com fallback manual.** O endereço usa CEP `01001000` (ViaCEP
  preenche o resto); se o ViaCEP estiver fora, o teste preenche
  logradouro/bairro/cidade/UF à mão — o mesmo fallback que a UI oferece
  (502 → preenchimento manual).
- **Polling, não espera fixa.** A rotina é assíncrona (Outbox → RabbitMQ →
  consumer → SMTP): o teste recarrega a tabela até o status virar
  "Enviado" e consulta o Mailpit até o e-mail aparecer (até 120s cada).
- **CI: job `e2e` próprio, após `backend` e `frontend`.** Sobe só API e
  Worker com o Compose (`docker compose up -d --build --wait api worker`):
  o serviço `frontend` do Compose ocuparia a porta 4200, que o `ng serve`
  do Playwright precisa. Roda em todo push e PR, como os demais jobs;
  em caso de falha, o relatório HTML é enviado como artefato.

### 14.3 Validação — o que NÃO rodou localmente
**Data:** 2026-12-04

- **O fluxo completo não rodou nesta VM** (sem .NET SDK nem Docker):
  sem API, Worker, PostgreSQL, RabbitMQ e Mailpit, o teste parou no
  login — `expect(page).toHaveURL(/\/usuarios$/)` falhou com a página
  ainda em `/login`, que é o vermelho esperado do TDD (seletores de
  login validados: preenchimento e clique funcionaram; a falha é a
  chamada à API indisponível). O verde depende do CI da PR.
- **Rodou localmente:** `npx playwright test --list` (1 teste listado),
  instalação do Chromium headless e o `ng serve` subido pelo `webServer`
  do Playwright (a página de login abriu em `http://localhost:4200`).

### 14.4 Correção do CI — data digitada no datepicker não confirmava (Tab não basta)
**Data:** 2026-12-06

- **O que:** o job `e2e` falhou nos dois runs da PR #6 (47515528915 e
  47515525443) no mesmo ponto: `locator.click: Test timeout of 180000ms
  exceeded` em `fluxo-aniversario.spec.ts:84` (linha 108), clique no
  botão "Avançar". O artefato `relatorio-playwright` mostrou nome,
  sobrenome, e-mail, gênero e nascimento ("05/12/1996") preenchidos, mas
  o botão `[disabled]` e o calendário aberto em dezembro de 2026 (mês
  atual, nenhum dia selecionado).
- **Causa raiz (lida no código do PrimeNG 21 instalado):** o `onUserInput`
  do datepicker só converte o texto digitado em data quando o evento
  `input` vem após um `keydown` real (`isKeydown`, setado em
  `onInputKeydown`). O `fill()` do Playwright dispara só o `input` — o
  modelo fica nulo — e o `blur` chama `updateInputfield()`, que reescreve
  o campo a partir do modelo nulo e apaga o texto. Por isso o Tab após o
  `fill()` não resolveria: a correção é digitar tecla a tecla com
  `pressSequentially` (keydown + input por caractere), depois `Tab` para
  fechar o calendário, e assertar `toBeEnabled()` no "Avançar" antes do
  clique. É problema do teste, não do app — nenhum código da aplicação
  foi tocado.
- **Contratos:** o teste continua cobrindo o mesmo fluxo; a única mudança
  é como a data é digitada. O teste nunca tinha chegado às etapas de
  rotina, "Enviado" e Mailpit — ViaCEP, RabbitMQ, Outbox e SMTP não
  estão implicados na falha.
- **Porquê:** o `fill()` é o padrão do Playwright para campos comuns,
  mas componentes que validam a cada tecla (como o datepicker) precisam
  de eventos de teclado reais; a asserção de habilitado antes do clique
  transforma um travamento de 180s num erro imediato e legível se o
  comportamento do componente mudar de novo.
- **Evidência:** log do CI runs 47515528915/47515525443 (job `e2e`,
  `Test timeout of 180000ms exceeded`) + screenshot do artefato
  `relatorio-playwright`; validação da correção pelo CI da PR #6 (nesta
  VM não há .NET SDK nem Docker — ver 14.3).
