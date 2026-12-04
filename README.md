# Usuários e Notificações de Aniversário

Desafio fullstack .NET + Angular: CRUD de usuários/endereços, consulta ViaCEP e
notificações diárias de aniversário por e-mail com RabbitMQ, Outbox e idempotência.
A descrição do produto está em [`PRODUCT.md`](PRODUCT.md); decisões e o histórico
“como/porquê” estão em [`docs/PROGRESSO.md`](docs/PROGRESSO.md).

## Subir tudo com um comando

### Pré-requisitos

- Docker Desktop/Engine com Compose v2;
- portas locais 4200, 5005, 5432, 5672, 1025, 8025 e 15672 livres;
- não é necessário instalar .NET, Node, PostgreSQL, RabbitMQ ou Mailpit no host.

```bash
cp .env.example .env       # Windows: copy .env.example .env
docker compose up --build  # ou acrescente -d para segundo plano
```

Na primeira subida, a API aguarda PostgreSQL/RabbitMQ saudáveis, aplica as
migrations e cria um usuário fictício de demonstração. O Worker só inicia depois
que `/health/ready` da API responde com sucesso. As senhas do exemplo são apenas
para desenvolvimento local.

### Acessos

| Recurso | Endereço |
|---|---|
| Frontend | http://localhost:4200 |
| API | http://localhost:5005 |
| OpenAPI JSON | http://localhost:5005/openapi/v1.json |
| Scalar/Swagger UI | http://localhost:5005/scalar |
| Health (liveness/readiness) | http://localhost:5005/health/live · `/health/ready` |
| Mailpit | http://localhost:8025 |
| RabbitMQ Management | http://localhost:15672 |

RabbitMQ usa `RABBITMQ_USER`/`RABBITMQ_PASSWORD` do `.env`. O Mailpit captura os
e-mails; nenhuma mensagem é enviada a um provedor externo.

### Verificar o fluxo principal

1. Abra o frontend: a tela de **Entrar** aparece primeiro (JWT, diferencial §9.2).
   Use as credenciais de demonstração do `.env`:
   `admin@exemplo.local` / `senha_admin_local`.
2. Abra o **Usuários** e confira o usuário **Aniversariante da Demonstração**,
   nascido há 30 anos no dia atual de `America/Sao_Paulo`.
3. Em **Notificações**, clique em **Executar rotina agora** e confirme.
4. Acompanhe o status na tabela e o e-mail no Mailpit. O assunto contém o nome.
5. Execute novamente: a resposta informa que já foi processado, sem duplicar a
   notificação ou o e-mail. O botão **Sair** encerra a sessão.

Pela API, obtenha o token e use `Authorization: Bearer <token>` em qualquer
endpoint `/api/v1` (Swagger/Scalar também tem o botão **Authorize**):

```bash
curl -X POST http://localhost:5005/api/v1/auth/login \
  -H 'Content-Type: application/json' \
  -d '{"email":"admin@exemplo.local","senha":"senha_admin_local"}'

curl -X POST http://localhost:5005/api/v1/rotinas/aniversariantes/execucoes \
  -H 'Content-Type: application/json' -H "Authorization: Bearer $TOKEN" -d '{}'
```

As credenciais acima são **apenas de demonstração local** (`AUTH_ADMIN_EMAIL`/
`AUTH_ADMIN_PASSWORD`): troque-as em qualquer uso real. Falhas de login dão 401
genérico (sem revelar o campo) e o login é rate-limited (anti-força bruta).

O seed é reservado para demonstração (`aniversariante.seed@example.com`) e sua
data é realinhada ao dia da inicialização da API. Desligue-o com
`SEED_DADOS_DEMONSTRACAO=false` antes de inserir dados que queira preservar.

### Parar ou reiniciar

```bash
docker compose down          # preserva os volumes
# Recriar do zero (APAGA os dados deste projeto Compose):
docker compose down -v
docker compose up --build
```

As portas podem ser trocadas no `.env` (`API_PORT`, `FRONTEND_PORT`,
`POSTGRES_PORT`, `RABBITMQ_PORT`, `RABBITMQ_MANAGEMENT_PORT`, `SMTP_PORT`,
`MAILPIT_UI_PORT`). Todas são publicadas somente em `127.0.0.1` por padrão (não na
LAN). `OPENAPI_EXPOR=false` desativa OpenAPI/Scalar no ambiente Production do Compose.

## Desenvolvimento local (opcional)

Pré-requisitos adicionais: **.NET SDK 10.0.404+**, **Node 22/npm 10** e
`dotnet-ef` (a implementação usou 11.0.0).

```bash
docker compose up -d postgres rabbitmq mailpit
cd backend
# Carrega o .env no PowerShell e troca os hosts dos serviços por localhost:
. ../scripts/Carregar-Env-Local.ps1

dotnet ef database update --project src/Infrastructure --startup-project src/Infrastructure
dotnet run --project src/Api
```

Em outro terminal, repita o carregamento do ambiente e execute o Worker:

```powershell
cd backend
. ../scripts/Carregar-Env-Local.ps1
dotnet run --project src/Worker
```

Frontend:

```bash
cd frontend
npm ci
npx ng serve
```

O `.npmrc` versionado usa `legacy-peer-deps=true`: PrimeNG 21 MIT declara peer do
CDK 21, enquanto o projeto usa Angular/CDK 22. Essa combinação é deliberada e
validada por testes e builds; não usar `--force`.

## Testes e build

Docker precisa estar ativo: os testes de integração sobem **PostgreSQL, RabbitMQ e
Mailpit reais via Testcontainers**, não EF InMemory.

```bash
cd backend
dotnet test Aniversarios.slnx

cd ../frontend
npm ci
npx ng test --watch=false
npx ng build

# E2E com Playwright (diferencial §9.2): fluxo login → criar aniversariante
# do dia → "Executar rotina agora" → "Enviado" + e-mail no Mailpit.
# Precisa do stack no ar (`docker compose up -d` na raiz); o teste sobe o
# `ng serve` sozinho e usa um e-mail único por execução.
npx playwright test

# Auditorias executadas na revisão final:
npm audit
cd ../backend
dotnet list Aniversarios.slnx package --vulnerable --include-transitive
```

A pipeline [`.github/workflows/ci.yml`](.github/workflows/ci.yml) prevê os mesmos
passos e o build das imagens. O estado de execuções locais fica registrado em
`docs/PROGRESSO.md`; não se presume execução em um remoto inexistente.

## Arquitetura e contratos

```
Angular + PrimeNG ── HTTP ──> ASP.NET Core API ──> PostgreSQL
                                  │
                         notificação + Outbox
                         (mesma transação)
                                  │
Worker: publisher ──> RabbitMQ ──> consumer idempotente ──> SMTP/Mailpit
   └─ scheduler diário (08:00, America/Sao_Paulo)
```

- Backend: .NET 10, EF Core/Npgsql, Domain sem infraestrutura, DTOs explícitos.
- Frontend: Angular 22.3, PrimeNG 21.1.10 MIT, Reactive Forms e Nginx no container.
- Infra: PostgreSQL 16, RabbitMQ 3 Management, Mailpit; migrations versionadas.
- E-mail: HTML + texto, nome e idade; remetente e SMTP configuráveis.
- ViaCEP: somente via proxy da API, timeout, cache de sucessos e fallback manual.
- OpenAPI: 16 operações, parâmetros, códigos e exemplos de request/response.
- Métricas: `GET /api/v1/metricas` (JWT) expõe contagens de notificações, Outbox
  pendente/idade e profundidade das filas — sem dados pessoais.

Principais endpoints: `/api/v1/usuarios`, endereços aninhados,
`/api/v1/ceps/{cep}`, `/api/v1/notificacoes` e
`/api/v1/rotinas/aniversariantes/execucoes`. Erros usam Problem Details em
português, inclusive 429 do disparo manual. O corpo das requisições é limitado a
1 MiB e a paginação a 100 itens.

## Confiabilidade e operação

- Unique `(usuario_id, ano)` + Outbox transacional impedem dual write e duplicidade
  entre execução manual, agendada e concorrente.
- Publisher usa `FOR UPDATE SKIP LOCKED`, publisher confirms, backoff e rescan.
- Consumer usa lease, ACK após persistência, retry e DLQ após esgotar tentativas.
- A entrega é **pelo menos uma vez**. Na janela ambígua entre aceitação SMTP e
  persistência, um crash pode reenviar o e-mail; não se promete exactly-once SMTP.
- Logs contêm IDs técnicos e resultados, sem corpo de e-mail ou connection string.
- DLQ é observável no RabbitMQ Management. Após revisar a causa, o botão **Reprocessar**
  na tela de notificações (ou `POST /api/v1/notificacoes/{id}/reprocessar`, somente
  com JWT) cria um **novo evento** na Outbox e registra quem reenfileirou. A mensagem
  morta original permanece na DLQ como evidência — nada é apagado ou movido.

## Limites de segurança e escopo

- **Aplicação de demonstração local.** Autenticação JWT está ativa (login
  obrigatório; admin de demonstração em `AUTH_ADMIN_EMAIL`/`AUTH_ADMIN_PASSWORD`),
  mas o ambiente NÃO é configuração de produção: troque `JWT_SECRET` e as
  credenciais do admin, e avalie cookies httpOnly/refresh tokens para uso real.
  O `docker-compose.yml` não define um segredo JWT padrão: `JWT_SECRET` precisa
  estar no `.env` (o `.env.example` traz um valor apenas de demonstração local,
  com ao menos 32 caracteres); sem ele, a API recusa subir (fail-fast).
- O rate limit por IP (login e disparo manual) reduz abuso, mas NÃO identifica
  usuários nem substitui autorização por função.
- CORS é fechado por padrão e restrito por `Cors__OrigensPermitidas`; no Compose o
  Nginx faz proxy same-origin de `/api` para a API.
- Credenciais vêm de `.env`/ambiente, nunca de `appsettings.json`. Os defaults do
  `.env.example` não são segredos nem configuração de produção.
- Métricas são um snapshot sob demanda (`/api/v1/metricas`), não série temporal:
  não há tabela separada de execuções nem exportação Prometheus. A auditoria durável
  é feita por notificação/Outbox, complementada pelos logs estruturados.
- O cache ViaCEP é em memória por réplica e guarda somente sucessos.

## Decisões, alternativas e pendências

As decisões técnicas, com o porquê e as alternativas descartadas, estão
consolidadas em [`docs/DECISOES.md`](docs/DECISOES.md). O histórico
“como/porquê” de cada fase está em [`docs/PROGRESSO.md`](docs/PROGRESSO.md),
e as decisões de design do frontend (paleta, tokens, contraste e exceções
semânticas) estão em [`DESIGN.md`](DESIGN.md). O desenho do sistema, com
diagramas, fluxos e o risco→solução de cada pedaço, está em
[`docs/SYSTEM_DESIGN.md`](docs/SYSTEM_DESIGN.md).

Correção de confiabilidade (Fase 13, detalhes em
[`docs/PROGRESSO.md`](docs/PROGRESSO.md) §13): mensagens mortas com rastro
e listagem (`GET /api/v1/mensagens-mortas`), retenção da Outbox
(`Outbox__RetencaoDias`), timeout explícito no SMTP (`Smtp__TimeoutSegundos`),
limite de 3 reprocessamentos manuais da DLQ (4º recusado com 422) e retry
da conexão RabbitMQ até o cancelamento (0 = infinito, com fail-fast de
autenticação).

Pendências conhecidas (§8 do desafio — o que ficaria para mais tempo):

- **Teste E2E de frontend (diferencial §9.2, Fase 14).** Fluxo Playwright
  em `frontend/e2e/fluxo-aniversario.spec.ts`: login → criar usuário
  aniversariante do dia → “Executar rotina agora” → “Enviado” + e-mail no
  Mailpit; job `e2e` no CI, contra API e Worker subidos com o Compose.
- **Renomear os commits da master para Conventional Commits.** Os 13 commits
  “Fase N” serão renomeados depois da Fase 12, sem reescrever o histórico
  antes disso e sem escopo `(fase-N)` em nenhum commit.
- **Aviso `NG0318` (`[style.bottom]`) em `app.spec.ts`.** Pré-existente, sem
  relação com cores, registrado nas Fases 11 e 12.
- **Limites que continuam valendo** (detalhes na seção anterior): sem
  autorização por função, métricas apenas como snapshot sob demanda (sem
  série temporal nem Prometheus) e DLQ com revisão manual antes do
  reprocessamento.
- **Relógio do host (NTP) — pendência operacional (Fase 13, item 6).**
  Leases, backoff e o “hoje” da rotina dependem do relógio da máquina, sem
  proteção contra skew em código; o host precisa de NTP sincronizado.
- **Tela de mensagens mortas ausente.** O endpoint
  `GET /api/v1/mensagens-mortas` existe (Fase 13, item 1), sem UI no
  frontend para listar as mensagens mortas.
