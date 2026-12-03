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

### 1.4 Próximos passos da Fase 1
- Solução .NET + projetos (Api/Application/Domain/Infrastructure/Worker/UnitTests/IntegrationTests).
- EF Core + Npgsql + entidades + configurações + migration inicial.
- Health checks (banco e broker) e tratamento global de erros (ProblemDetails).
- Pipeline de build/teste local; primeiro commit de cada etapa.
