using Aniversarios.Application;
using Aniversarios.Infrastructure;
using Aniversarios.Infrastructure.Mensageria;
using Aniversarios.Worker.Trabalhos;

var builder = Host.CreateApplicationBuilder(args);

// Casos de uso + TimeProvider (Application) — o agendador usa o MESMO caso de uso
// do endpoint manual (desafio §5.1), e o consumer o processador idempotente.
builder.Services.AddAplicacao();
builder.Services.AddInfrastructure(builder.Configuration);

// ADR-011: agendador, publisher da Outbox e consumer no MESMO processo Worker
// (podem ser separados depois sem mudar a lógica — tudo vem de AddInfrastructure).
builder.Services.AddHostedService<AgendadorRotina>();
builder.Services.AddHostedService<ProcessadorOutbox>();
builder.Services.AddHostedService<LimpadorOutbox>();
builder.Services.AddHostedService<ConsumidorNotificacoes>();

var host = builder.Build();
host.Run();
