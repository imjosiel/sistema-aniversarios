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

