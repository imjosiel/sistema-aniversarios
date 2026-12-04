# Product

<!-- impeccable:product-schema 1 -->

## Platform

web

## Users

- **Administrador/operador** do sistema em ambiente local ou interno: cadastra e edita usuários e endereços, configura o endereço principal, consulta o histórico de notificações e dispara a rotina sob demanda.
- **Avaliador técnico** do desafio: sobe o Compose, entra com as credenciais de demonstração e verifica o fluxo completo de cadastro → notificação → e-mail no Mailpit.

## Product Purpose

Manter o cadastro de usuários com seus endereços e enviar, todos os dias, um e-mail de parabéns a quem faz aniversário na data local (`America/Sao_Paulo`). O sucesso é a notificação entregue uma única vez por usuário/ano, com histórico e status auditáveis.

## Positioning

Diferente de um CRUD isolado, o mecanismo combina Outbox transacional, RabbitMQ e consumer idempotente: a intenção de notificar nunca se perde se o processo cair, e redelivery não duplica o e-mail. JWT protege as operações administrativas.

## Operating Context

- Fluxos: login → listar/filtrar usuários → cadastrar em duas etapas → editar/gerenciar endereços → trocar principal → notificações → disparar rotina ou reprocessar falha.
- Rotina automática às 08:00 em `America/Sao_Paulo`, com recuperação pendente na inicialização.
- E-mails simulados no Mailpit, inspecionáveis pelo navegador; RabbitMQ Management para filas/DLQ.
- Idioma da interface: português. Datas e mensagens em português.

## Capabilities and Constraints

- Usuário: nome, sobrenome, e-mail único (case-insensitive), gênero enumerado, nascimento não futuro e idade mínima de 16 anos.
- Endereço: CEP de 8 dígitos sem máscara, número somente dígitos, UF válida, exatamente um principal; remover o único endereço retorna 422.
- IDs `long` gerados pelo banco; constraints no PostgreSQL.
- Autenticação JWT obrigatória em `/api/v1`; login rate-limited; credenciais e segredo por ambiente.
- Inicialização com migration + seed idempotente: sempre existe um aniversariante do dia para demonstração.
- Métricas operacionais e reprocessamento de DLQ disponíveis para operação.
- Stack existente: Angular 22 + PrimeNG 21 (MIT), ASP.NET Core 10, EF Core, PostgreSQL 16, RabbitMQ 3, Mailpit, Docker Compose.

## Evidence on Hand

- `README.md` com setup e comandos; `docs/PROGRESSO.md` com decisões, contratos e evidências das fases 1–10.
- Repositório público: `https://github.com/imjosiel/sistema-aniversarios`.
- Não há logotipo, fotografias de produto, depoimentos ou números de negócio fornecidos — não devem ser inventados.

## Product Principles

- Fazer o fluxo funcional e verificável prevalecer sobre sofisticação visual.
- Proteger dados pessoais: autenticação, validação no backend e mensagens de erro sem detalhes internos.
- Tratar falhas como parte do produto: retry, DLQ, reprocessamento e idempotência.
- Explicar decisões e limitações na documentação, em português.
