# System Design — Usuários e Notificações de Aniversário

Documento de desenho do sistema: o que foi construído, por que foi construído
assim, que riscos cada pedaço cobre e o que ficou assumido como trade-off.
Material de apoio para a conversa técnica do desafio Vertrau
(Desenvolvedor Fullstack Pleno, .NET + Angular).

> **Honestidade deste documento:** as decisões citadas como ADR-001…ADR-019
> são referências que aparecem no `PROGRESSO.md` e em comentários do código,
> mas **não existem como arquivos no repositório** — assim como
> `DATA_MODEL.md`, `API_CONTRACT.md`, `MESSAGING_AND_RELIABILITY.md` e os
> demais documentos citados em `docs/DECISOES.md`. Nada aqui afirma que
> esses arquivos existem. Onde uma afirmação não pôde ser confirmada no
> código ou nas fontes do repo, isso está marcado como pendente de
> confirmação. Números, portas e nomes de filas/tabelas foram conferidos
> no `docker-compose.yml`, no `.env.example` e no código.

Leitura complementar:

- Decisões consolidadas (com alternativas descartadas): [`DECISOES.md`](DECISOES.md)
- Histórico por fase, com contratos e evidências: [`PROGRESSO.md`](PROGRESSO.md)
- Produto (usuários, propósito, princípios): [`../PRODUCT.md`](../PRODUCT.md)
- Setup e operação: [`../README.md`](../README.md)
- Design do frontend (paleta, tokens, contraste): [`../DESIGN.md`](../DESIGN.md)

## 1. Visão geral

O sistema é um **monólito modular em camadas** (ADR-001), não microsserviços:
um único backend .NET dividido em projetos (`Api`, `Application`, `Domain`,
`Infrastructure`, `Worker`), com o `Domain` sem dependências de infraestrutura
e as dependências apontando para dentro. Um comando sobe tudo:
`docker compose up` (6 serviços).

```mermaid
flowchart TB
    U["Administrador / Avaliador\n(navegador)"]
    FE["Frontend Angular 22 + PrimeNG 21\nNginx :80 → proxy /api\nlocalhost:4200"]
    API["API ASP.NET Core 10\n:8080 (localhost:5005)\nJWT · Problem Details · rate limit"]
    W["Worker .NET\nAgendador 08:00 · Publisher Outbox · Consumer"]
    PG[("PostgreSQL 16\nusuarios · enderecos ·\nnotificacoes_aniversario ·\noutbox · administradores")]
    RMQ["RabbitMQ 3\nExchange aniversarios.notificacoes\nFila notificacoes.aniversario.envio\nDLQ notificacoes.aniversario.dlq"]
    MP["Mailpit\nSMTP :1025 · UI :8025\n(e-mail simulado)"]
    VC["ViaCEP\n(api pública, via proxy da API)"]

    U --> FE
    FE --> API
    FE -. "GET /api/v1/ceps/{cep}\n(via API, nunca direto)" .-> VC
    API --> PG
    API -. "notificação + Outbox\nmesma transação" .-> PG
    API -. "disparo manual da rotina" .-> W
    W --> PG
    W -->|"publica evento"| RMQ
    W -->|"consome · envia e-mail"| MP
    API --> VC
```

| Peça | Papel | Porta local |
|---|---|---|
| Frontend (Angular 22.3 + PrimeNG 21.1.10 MIT, Nginx) | Interface do administrador: login, usuários, endereços, notificações, disparo manual da rotina | 4200 |
| API (ASP.NET Core 10) | Endpoints `/api/v1`, JWT, validação, Problem Details, OpenAPI (15 operações), métricas | 5005 |
| Worker (.NET) | Agendador diário, publisher da Outbox e consumer idempotente | — (sem porta) |
| PostgreSQL 16 | Fonte de verdade: usuários, endereços, notificações, Outbox, administradores | 5432 |
| RabbitMQ 3 (+ Management) | Fila de envio e DLQ; publisher confirms; mensagens persistentes | 5672 / 15672 |
| Mailpit | SMTP simulado; nenhum e-mail sai para provedor externo | 1025 / 8025 |
| ViaCEP | Consulta de CEP, sempre através do proxy da API | — |

Todas as portas são publicadas só em `127.0.0.1`. O `docker-compose.yml`
define `restart: unless-stopped` para API, Worker e frontend.

### Por que monólito modular e não microsserviços

O escopo é um único domínio (usuários → aniversário → e-mail) com um time de
uma pessoa e prazo de 7 dias. Microsserviços trariam custo de rede, deploy e
observabilidade sem nenhum benefício de escala ou de times independentes. A
separação que importa já existe: API e Worker são **processos separados** (o
desafio exige), então a rotina continua mesmo que a API caia — e vice-versa.
Se o volume crescer, o primeiro corte natural é escalar o Worker
horizontalmente (o desenho já suporta: claim com `SKIP LOCKED` + lease).

## 2. Fluxo principal: a rotina de aniversário das 08:00

Horário configurável (`Rotina__Horario`, padrão 08:00), sempre no fuso fixo
`America/Sao_Paulo` (RN-05/ADR-006) — nunca o fuso do host ou do contêiner.
Na inicialização, o agendador recupera execuções pendentes; a execução é
idempotente, então "recuperar" nunca duplica e-mail.

```mermaid
sequenceDiagram
    autonumber
    participant A as Agendador (Worker)
    participant C as Caso de uso<br/>ExecutarRotina
    participant PG as PostgreSQL
    participant OB as Tabela outbox
    participant PB as Publisher Outbox
    participant RMQ as RabbitMQ
    participant CS as Consumer
    participant ST as SMTP (Mailpit)

    A->>C: 08:00 America/Sao_Paulo<br/>(ou disparo manual / recuperação)
    C->>PG: buscar aniversariantes do dia<br/>(RN-06: 29/02 casa com 28/02)
    C->>PG: INSERT notificacao + INSERT outbox<br/>NA MESMA TRANSAÇÃO
    PB->>PG: claim: SELECT ... FOR UPDATE SKIP LOCKED
    PB->>RMQ: publica evento (publisher confirms)
    PB->>PG: marca PublicadoEmUtc (só após confirmação)
    RMQ->>CS: entrega mensagem
    CS->>PG: claim atômico com lease (UPDATE condicional)
    CS->>ST: envia e-mail (HTML + texto, nome e idade)
    CS->>PG: persiste Enviada e encerra o lease
    CS->>RMQ: ACK (só depois de persistir)
```

O ponto central do desenho está no passo 3: a **notificação e a mensagem da
Outbox nascem na mesma transação**. Sem isso, existiria o problema do dual
write (ver §4.1): o banco confirmar e a publicação falhar — ou o inverso.

O evento na fila é mínimo (ids, ano, data de referência, versão de schema
`v1`, correlação `X-Correlation-Id`): o consumer busca o restante no banco.
Sem PII além do necessário no payload.

## 3. Fluxo de cadastro

Wizard em duas etapas, com confirmação e resumo antes do POST, e volta sem
perder o que foi digitado (desafio §4.2):

```mermaid
flowchart LR
    L["Login (JWT)"] --> E1["Etapa 1: dados pessoais\nnome · sobrenome · e-mail ·\ngênero · nascimento"]
    E1 -->|"Avançar (só se válido)"| E2["Etapa 2: endereço principal\nCEP · logradouro · número ·\nbairro · cidade · UF"]
    E2 -->|"Salvar"| CF["Confirmação\nresumo dos dados"]
    CF -->|"Confirmar"| API2["POST /api/v1/usuarios\n201 + usuário criado"]
```

Regras que o fluxo impõe, com validação nos dois lados (frontend e backend):

- E-mail único, case-insensitive (unique de e-mail normalizado no banco).
- Nascimento não futuro e idade mínima de 16 anos.
- CEP com exatamente 8 dígitos (gravado sem máscara), número só dígitos,
  UF válida, exatamente um endereço principal (índice parcial único no
  banco). Remover o único endereço retorna 422.
- **CEP no 8º dígito:** ao completar 8 dígitos, o frontend consulta
  `GET /api/v1/ceps/{cep}`. Se o CEP não existe (404), nada do que o
  usuário digitou é apagado. Se o ViaCEP está fora (502), o preenchimento
  manual continua habilitado. Campos vazios no retorno (CEPs rurais)
  preservam o que já foi digitado.

## 4. Risco → solução → como resolve

### 4.1 Dual write → Transactional Outbox (ADR-003)

| | |
|---|---|
| **Risco** | Gravar no banco e publicar no broker são duas escritas sem atomicidade conjunta: o banco confirma e a publicação falha (evento perdido, aniversariante sem e-mail), ou a publicação vai e o banco dá rollback (evento fantasma). Retry simples não resolve, porque não se sabe em qual lado falhou. |
| **Solução** | Transactional Outbox: a notificação e a mensagem nascem na mesma transação, na tabela `outbox`. Um publisher separado lê a tabela e publica no RabbitMQ. |
| **Como resolve** | A intenção de notificar nunca se perde se o processo cair: ela está no banco, e o publisher retenta com backoff até confirmar. Publicar fora da transação foi a alternativa descartada. |

### 4.2 Entrega duplicada e redelivery → at-least-once + lease + unique (ADR-004, ADR-015, ADR-008)

| | |
|---|---|
| **Risco** | O broker entrega **pelo menos uma vez**: a mesma mensagem pode chegar duas vezes, e duas execuções da rotina no mesmo dia podem gerar o mesmo envio. |
| **Solução** | Idempotência em três camadas: unique `(usuario_id, ano)` no banco como última defesa; claim atômico com lease (`processando_ate_utc`, `UPDATE` condicional) entre consumers; ACK só depois da persistência (ADR-008). |
| **Como resolve** | A segunda entrega encontra a notificação já processada (ou com lease ativo) e vira "já processado", nunca um segundo e-mail. Conflito em corrida não é falha global. A promessa de exactly-once no SMTP foi descartada como impossível — ver §5. |

### 4.3 Crash entre claim e envio, e entre envio e ACK → lease expira, rescan reenfileira

| | |
|---|---|
| **Risco** | O publisher cai depois do claim e antes de publicar (a mensagem some), ou o consumer cai depois de enviar o e-mail e antes de persistir/confirmar (o envio não fica registrado). |
| **Solução** | Lease com expiração (padrão 2 minutos) + rescan do publisher: notificações `Pendente` com lease expirado e sem mensagem pendente são reenfileiradas com nova Outbox. |
| **Como resolve** | Nenhum dos dois crashes perde a intenção: o lease expira e o trabalho volta para a fila. A republicação que daí decorre é absorvida pelo consumer idempotente (§4.2). O preço é a janela ambígua do §5: um crash entre a aceitação SMTP e a persistência pode reenviar o e-mail. |

### 4.4 Falha transitória e mensagem inválida → retry, DLQ e reprocessamento (ADR-019)

| | |
|---|---|
| **Risco** | SMTP fora do ar, RabbitMQ instável ou mensagem malformada derrubam o processamento — ou, pior, derrubam o consumer inteiro e travam a fila para todos os usuários. |
| **Solução** | Retry com backoff exponencial e jitter de ±20% (cap de 1h) no publisher; no consumer, falha transitória volta para a fila com atraso limitado por `MaxTentativas` (padrão 5); esgotadas as tentativas, a mensagem vai para a DLQ (`notificacoes.aniversario.dlq`); mensagem com schema inválido vai direto para a DLQ. Isolamento por mensagem: uma falha nunca derruba o consumer. |
| **Como resolve** | Falhas transitórias se resolvem sozinhas com o tempo; falhas persistentes ficam observáveis na DLQ em vez de sumirem. O reprocessamento (botão na tela ou `POST /api/v1/notificacoes/{id}/reprocessar`) cria um **novo evento** na Outbox, com auditoria de quem e quando reenfileirou — a mensagem morta original permanece na DLQ como evidência, nada é apagado ou movido. |

### 4.5 Concorrência → claim atômico, SKIP LOCKED, advisory lock

| | |
|---|---|
| **Risco** | Rotina agendada e disparo manual ao mesmo tempo; dois consumers; duas instâncias do Worker; duas réplicas aplicando migrations/seed na subida. |
| **Solução** | Claim atômico com `UPDATE` condicional + lease (sem lock durante a chamada de rede); publisher com `SELECT ... FOR UPDATE SKIP LOCKED` e transação curta de claim (o commit libera os locks **antes** de publicar); migrations e seed com `pg_advisory_lock` de sessão. |
| **Como resolve** | Cada unidade de trabalho tem exatamente um dono por vez, sem travar o banco durante I/O. A segunda execução da rotina no mesmo dia encontra as notificações já criadas (unique) e informa que já foi processada. |

### 4.6 29/02 e fuso fixo (RN-06, RN-05/ADR-006)

| | |
|---|---|
| **Risco** | Nascidos em 29/02 não fazem aniversário em ano não bissexto; e "hoje" calculado no fuso do host/contêiner muda conforme onde o sistema roda. |
| **Solução** | RN-06: nascidos em 29/02 recebem o parabéns em 28/02 nos anos não bissextos, como condição na própria consulta. RN-05: "hoje" é sempre `America/Sao_Paulo`, via `RelogioLocal` com `TimeProvider` injetável (determinístico e testável). |
| **Como resolve** | A data de referência é a mesma em qualquer ambiente. A variável `Rotina__Timezone` existe na configuração e é registrada em log, mas é **apenas informativa**: o fuso é fixo por decisão de produto, porque torná-lo configurável exigiria atravessá-lo por todos os casos de uso que calculam "hoje" — um agendador num fuso diferente do cálculo produziria os aniversariantes do dia errado. |

### 4.7 CEP: 404 não apaga, 502 tem fallback, cache só de sucessos, anti-SSRF (ADR-012)

| | |
|---|---|
| **Risco** | ViaCEP fora do ar derruba o cadastro; CEP inexistente apaga o que o usuário digitou; cache guarda erro e o CEP "nunca passa a existir"; o navegador chama a API pública direto, abrindo SSRF. |
| **Solução** | O navegador nunca chama o ViaCEP: só o proxy `GET /api/v1/ceps/{cep}`, com `BaseAddress` fixa por configuração e timeout de 10s. Cache em memória só de sucessos (um CEP inexistente pode passar a existir). 404 preserva os campos; 502/503 liberam o preenchimento manual. |
| **Como resolve** | Indisponibilidade externa vira degradação do cadastro, nunca bloqueio. O frontend chamando o ViaCEP direto foi a alternativa descartada. |

### 4.8 Segurança: JWT com fail-fast, rate limit, CORS fechado, corpo limitado

| | |
|---|---|
| **Risco** | Segredo fraco ou padrão versionado; força bruta no login; CORS aberto; corpo gigante; erro que vaza stack trace, SQL ou segredo. |
| **Solução** | JWT HMAC-SHA256 com issuer/audience/expiração (60 min) validados; segredo com ao menos 32 caracteres e **fail-fast** na subida — o Compose nem interpola sem `JWT_SECRET` no `.env`; token em `sessionStorage` (expira com a aba); 401 genérico anti-enumeração; rate limit por IP no login e no disparo manual (429 com `Retry-After`); CORS fechado por padrão (`Cors__OrigensPermitidas`, vazio = nenhuma origem) com proxy same-origin `/api` no Nginx; corpo limitado a 1 MiB (413); paginação com clamp em 100; erros em Problem Details (RFC 9457) em português, 500 genérico com detalhes só no log. |
| **Como resolve** | O sistema recusa subir inseguro em vez de subir com segredo fraco, e falha fechado (fail-closed) por padrão. Um segredo padrão válido no Compose foi removido na Fase 12 por ser uma chave versionada. |

### 4.9 Frontend: Reactive Forms, erro junto ao campo, datas sem toISOString

| | |
|---|---|
| **Risco** | Erro de validação longe do campo ou em formato técnico ("true", "[object Object]"); data de aniversário deslocada por fuso na conversão para ISO. |
| **Solução** | Reactive Forms com validadores customizados que devolvem mensagens em português; o erro aparece junto ao campo, só após `touched` (ou tentativa de avançar/salvar); datas convertidas localmente (`Date ↔ yyyy-MM-dd`), nunca `toISOString()`; classes de layout compartilhadas no CSS global (`styles.css`), porque o CSS do `AppComponent` é encapsulado e não alcança os componentes filhos. |
| **Como resolve** | O usuário vê "Nome é obrigatório." no campo certo, no momento certo; e a data que ele digitou é a data que chega ao backend. Os bugs de "true" e de layout da Fase 12 estão documentados no `PROGRESSO.md` (§12.2 e §12.3). |

## 5. Trade-offs assumidos

Decisões conscientes, com o custo aceito de propósito:

- **Pelo menos uma vez, nunca exatamente uma vez, no SMTP.** Não existe exactly-once entre aceitar o e-mail no SMTP e persistir o envio: se o processo cai nessa janela, o e-mail pode ser reenviado. O desenho aceita a duplicata rara em troca de nunca perder um aniversariante. É o trade-off central do sistema.
- **Outbox em vez de publicar direto.** Custa uma tabela, um publisher e latência de polling, em troca de nunca perder a intenção. Publicar fora da transação seria mais simples e mais rápido — e errado.
- **Lease em vez de lock durante a rede.** Um lock segurado durante a chamada SMTP travaria o banco; o lease permite que outro worker assuma se o primeiro morrer, ao preço da janela de duplicata acima.
- **Agendador como `BackgroundService`, sem Hangfire/Quartz.** Menos dependências para um único job diário; o custo é não ter dashboard de jobs nem retries sofisticados do scheduler — a idempotência cobre a recuperação.
- **Métricas como snapshot sob demanda** (`GET /api/v1/metricas`): contagens de notificações, Outbox pendente/idade e profundidade das filas, sem PII. Não há série temporal nem exportação Prometheus: a auditoria durável é por notificação/Outbox, complementada pelos logs estruturados.
- **Token em `sessionStorage`, sem refresh token nem cookies httpOnly.** Adequado para demonstração local; para uso real, o README registra que é preciso avaliar cookies httpOnly/refresh tokens e autorização por função (o rate limit por IP não identifica usuários).
- **Cache ViaCEP em memória por réplica.** Simples e suficiente para um nó; duas réplicas teriam caches independentes. Não é um problema no Compose de um nó.

## 6. Pendências e riscos conhecidos

O que ficou aberto — escrito como pendência, não como resolvido:

- **Mensagem de schema inválido sem rastro no banco.** Hoje ela vai para a DLQ só com log: não aparece na tela de notificações nem nas métricas. Há trabalho em andamento numa branch paralela para persistir o registro da mensagem morta e expô-lo nas métricas; até a escrita desta doc, nada disso estava mergeado na master.
- **Outbox sem retenção.** Mensagens publicadas ficam na tabela para sempre. Há trabalho em andamento para limpeza periódica com retenção configurável; até a escrita desta doc, nada disso estava mergeado na master.
- **Lease de 2 minutos vs. SMTP lento.** Não há timeout explícito configurado no remetente SMTP: se o servidor travar além do lease, outro consumer pode assumir e duplicar o envio. Há trabalho em andamento para um timeout menor que o lease; até a escrita desta doc, nada disso estava mergeado na master.
- **Reprocessamento da DLQ sem limite.** Causa determinística gera loop DLQ → reprocessa → falha → DLQ. Há trabalho em andamento para um limite de reprocessamentos; até a escrita desta doc, nada disso estava mergeado na master.
- **Relógio do contêiner.** Leases, backoff e o "hoje" dependem do relógio da máquina; não há proteção contra skew. Pendência operacional: o host precisa de NTP sincronizado.
- **RabbitMQ fora na subida.** A fábrica de conexão tenta 6 vezes e desiste com exceção; o Compose reinicia o processo (`restart: unless-stopped`), então a recuperação é por restart em loop. Há trabalho em andamento para retry com backoff até o cancelamento (mantendo fail-fast para erro de autenticação); até a escrita desta doc, nada disso estava mergeado na master.
- **Teste E2E de frontend ausente.** Não há fluxo Playwright/Cypress (diferencial §9.2): o caminho login → criar usuário → rotina → "Enviado" só é verificado manualmente e pelos testes unitários/de integração.
- **Aviso `NG0318` (`[style.bottom]`) em `app.spec.ts`.** Pré-existente, sem relação com as decisões acima.

Pendências já resolvidas e que **não** constam mais aqui: renomeação dos 13
commits antigos para Conventional Commits (feita após a Fase 12, com force
push e backup local) e remoção do placeholder `TrabalhoFase1.cs`.

## 7. Decisões e referências

- [`DECISOES.md`](DECISOES.md) — decisões ADR-001…ADR-019 consolidadas, com o porquê e as alternativas descartadas. Nota de honestidade: os ADRs são citados no `PROGRESSO.md` e no código, mas não existem como arquivos; este documento e o `DECISOES.md` consolidam o que as fontes afirmam.
- [`PROGRESSO.md`](PROGRESSO.md) — histórico por fase (o que foi feito, contratos, porquê, evidência), incluindo as Fases 10 e 11 reconstruídas a partir dos commits e do código (marcadas como reconstruídas no próprio arquivo).
- [`../PRODUCT.md`](../PRODUCT.md) — usuários, propósito, capacidades e princípios do produto.
- [`../DESIGN.md`](../DESIGN.md) — decisões de design do frontend (paleta de 6 tons, tokens, contraste medido, exceções semânticas).
- [`../README.md`](../README.md) — setup (`docker compose up`), acessos, verificação do fluxo principal, limites de segurança e pendências.
