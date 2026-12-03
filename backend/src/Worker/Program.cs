using Aniversarios.Infrastructure;
using Aniversarios.Worker.Trabalhos;

var builder = Host.CreateApplicationBuilder(args);

builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddHostedService<TrabalhoFase1>();

var host = builder.Build();
host.Run();
