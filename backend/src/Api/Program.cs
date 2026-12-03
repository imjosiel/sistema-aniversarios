using System.Text.Json.Serialization;
using Aniversarios.Api.Health;
using Aniversarios.Api.Middleware;
using Aniversarios.Application;
using Aniversarios.Infrastructure;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Scalar.AspNetCore;

var builder = WebApplication.CreateBuilder(args);

// Casos de uso + relógio injetável (Application) — antes da infraestrutura,
// que fornece a implementação de IAniversariosDbContext.

// Controllers finos (ADR-001); enums serializados como string no contrato JSON
// ("genero": "Feminino" — API_CONTRACT.md §1).
builder.Services
    .AddControllers()
    .AddJsonOptions(o =>
    {
        o.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter());
    });

// Contrato de erros único: ProblemDetails + mapeamento por tipo de exceção (RFC 9457).
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<TratadorGlobalExcecoes>();

// Health checks (OPERATIONS.md §5): liveness = processo vivo; readiness = dependências prontas.
builder.Services
    .AddHealthChecks()
    .AddCheck<PostgresHealthCheck>("postgres", tags: ["ready"])
    .AddCheck<RabbitMqHealthCheck>("rabbitmq", tags: ["ready"]);

// OpenAPI + UI Scalar em desenvolvimento (desafio §3.5 — documentação com códigos de retorno).
builder.Services.AddOpenApi();

// CORS restrito às origens configuradas (SECURITY.md §4); padrão vazio = nenhuma origem.
var origensPermitidas = builder.Configuration["Cors:OrigensPermitidas"]?
    .Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries) ?? [];
builder.Services.AddCors(opcoes => opcoes.AddDefaultPolicy(politica =>
    politica.WithOrigins(origensPermitidas).AllowAnyHeader().AllowAnyMethod()));

builder.Services.AddAplicacao();
builder.Services.AddInfrastructure(builder.Configuration);

var app = builder.Build();

app.UseExceptionHandler();
app.UseCors();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();                                  // /openapi/v1.json
    app.MapScalarApiReference();                       // UI interativa em /scalar
}

app.MapControllers();

app.MapHealthChecks("/health/live");
app.MapHealthChecks("/health/ready", new HealthCheckOptions
{
    Predicate = registro => registro.Tags.Contains("ready"),
});

app.Run();

/// <summary>Expõe Program para WebApplicationFactory nos testes de integração.</summary>
public partial class Program;
