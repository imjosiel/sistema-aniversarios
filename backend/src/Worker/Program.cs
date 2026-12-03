using Aniversarios.Infrastructure;
using Aniversarios.Infrastructure.Mensageria;
using Aniversarios.Worker.Trabalhos;

var builder = Host.CreateApplicationBuilder(args);

builder.Services.AddInfrastructure(builder.Configuration);

// ADR-011: agendador, publisher da Outbox e consumer no MESMO processo Worker
// (podem ser separados depois sem mudar a lógica — tudo vem de AddInfrastructure).
builder.Services.AddHostedService<AgendadorRotina>();
builder.Services.AddHostedService<ProcessadorOutbox>();
builder.Services.AddHostedService<ConsumidorNotificacoes>();

var host = builder.Build();
host.Run();
