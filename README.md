# Sistema de Usuários e Notificações de Aniversário

Implementação do desafio técnico (Desenvolvedor Fullstack Pleno — .NET + Angular),
guiada pela especificação na pasta raiz do repositório (`PRODUCT_SPEC.md`,
`API_CONTRACT.md`, `DATA_MODEL.md`, `DECISIONS.md`, etc.). O registro do que foi
feito, com o "como" e o "porquê", está em [`docs/PROGRESSO.md`](docs/PROGRESSO.md).

## Estrutura (monorepo)

```
Projeto/
├── backend/            # solução .NET (API + Worker + testes)
│   ├── src/
│   │   ├── Api/            # endpoints HTTP (controllers finos, ProblemDetails)
│   │   ├── Application/    # casos de uso
│   │   ├── Domain/         # entidades e regras de negócio (sem dependências de infra)
│   │   ├── Infrastructure/ # EF Core, PostgreSQL, RabbitMQ, SMTP, ViaCEP
│   │   └── Worker/         # agendador + Outbox publisher + consumer
│   └── tests/
│       ├── UnitTests/      # regras de domínio (TDD)
│       └── IntegrationTests/ # PostgreSQL real (Testcontainers), API, mensageria
├── frontend/           # Angular 17+ com PrimeNG
├── docker-compose.yml  # PostgreSQL 16, RabbitMQ 3, Mailpit (+ app nas próximas fases)
└── .env.example        # variáveis de ambiente, sem segredos
```

## Como subir a infraestrutura

```bash
cd Projeto
copy .env.example .env     # Linux/macOS: cp .env.example .env
docker compose up -d
```

| Serviço | Endereço |
|---|---|
| PostgreSQL | `localhost:5432` (db `aniversarios`) |
| RabbitMQ Management | http://localhost:15672 (usuário/senha do `.env`) |
| Mailpit (caixa de e-mail simulada) | http://localhost:8025 (SMTP em `localhost:1025`) |

Nesta etapa, API, Worker e frontend são executados localmente, fora do Compose;
as imagens desses três processos e o seed entram na Fase 6. Com a API em
Development, o OpenAPI fica em `/openapi/v1.json` e a UI Scalar em `/scalar`.
O histórico de implementação e os comandos já verificados estão em
`docs/PROGRESSO.md`.

## Como rodar os testes

```bash
cd Projeto/backend
dotnet test Aniversarios.slnx

cd ../frontend
npm ci
npx ng test --watch=false
npx ng build
```

## Versões efetivamente utilizadas

- .NET SDK 10 (LTS — atende ao mínimo ".NET 8 ou superior" do desafio)
- Node.js v22 / npm 10; Angular 22.3; PrimeNG 21.1.10 (MIT)
- Docker 29 / Compose v5
- Imagens: `postgres:16`, `rabbitmq:3-management`, `axllent/mailpit`

## Regras do repositório

- Commits pequenos e descritivos, por fase/atividade.
- Nenhum segredo versionado: `.env` está no `.gitignore`; apenas `.env.example` é commitado.
- Erros da API em Problem Details (RFC 9457), com mensagens por campo em português.
