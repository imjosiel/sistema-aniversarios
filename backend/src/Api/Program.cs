using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using Aniversarios.Api.Documentacao;
using Aniversarios.Api.Health;
using Aniversarios.Api.Middleware;
using Aniversarios.Application;
using Aniversarios.Application.Comum;
using Aniversarios.Infrastructure;
using Aniversarios.Infrastructure.Persistencia;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.Mvc;
using Scalar.AspNetCore;

var builder = WebApplication.CreateBuilder(args);

// Entradas pequenas e JSON; 1 MiB é folga para usuário + endereços, sem aceitar
// payloads arbitrariamente grandes (SECURITY.md §2/§8).
builder.WebHost.ConfigureKestrel(opcoes => opcoes.Limits.MaxRequestBodySize = 1_048_576);

// Casos de uso + relógio injetável (Application) — antes da infraestrutura,
// que fornece a implementação de IAniversariosDbContext.

// Controllers finos (ADR-001); enums serializados como string no contrato JSON
// ("genero": "Feminino" — API_CONTRACT.md §1).
builder.Services
    .AddControllers(opcoes => opcoes.Filters.Add(
        new ProducesResponseTypeAttribute(typeof(ProblemDetails), StatusCodes.Status500InternalServerError)))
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

// OpenAPI + UI Scalar (desafio §3.5 — documentação com códigos e exemplos).
builder.Services.AddOpenApi(opcoes => opcoes.AddOperationTransformer<ExemplosOpenApi>());

// Sem autenticação no desafio, o disparo manual recebe rate limit. A chave por IP
// limita abuso acidental, mas NÃO é usada como identidade/autenticação (SECURITY §3/§8).
builder.Services.AddRateLimiter(opcoes =>
{
    opcoes.AddPolicy("rotina-manual", context =>
        RateLimitPartition.GetFixedWindowLimiter(
            context.Connection.RemoteIpAddress?.ToString() ?? "desconhecido",
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = builder.Configuration.GetValue("RateLimit:RotinaPermitLimit", 5),
                Window = TimeSpan.FromSeconds(builder.Configuration.GetValue("RateLimit:RotinaJanelaSegundos", 60)),
                QueueLimit = 0,
                QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
                AutoReplenishment = true,
            }));

    opcoes.OnRejected = async (contexto, cancellationToken) =>
    {
        var resposta = contexto.HttpContext.Response;
        resposta.StatusCode = StatusCodes.Status429TooManyRequests;
        if (contexto.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter))
            resposta.Headers.RetryAfter = Math.Max(1, (int)retryAfter.TotalSeconds).ToString();

        var problema = new ProblemDetails
        {
            Status = StatusCodes.Status429TooManyRequests,
            Title = "Limite de execuções atingido.",
            Detail = "Aguarde a janela de limitação antes de executar a rotina novamente.",
            Instance = contexto.HttpContext.Request.Path,
        };
        problema.Extensions["traceId"] = contexto.HttpContext.TraceIdentifier;
        resposta.ContentType = "application/problem+json; charset=utf-8";
        await resposta.WriteAsync(TratadorGlobalExcecoes.Serializar(problema), cancellationToken);
    };
});

// CORS restrito às origens configuradas (SECURITY.md §4); padrão vazio = nenhuma origem.
var origensPermitidas = builder.Configuration["Cors:OrigensPermitidas"]?
    .Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries) ?? [];
builder.Services.AddCors(opcoes => opcoes.AddDefaultPolicy(politica =>
    politica.WithOrigins(origensPermitidas).AllowAnyHeader().AllowAnyMethod()));

builder.Services.AddAplicacao();
builder.Services.AddInfrastructure(builder.Configuration);

var app = builder.Build();

// Compose: migrations + seed antes de abrir a porta. O Worker depende do health
// check da API, portanto nunca consome um banco ainda não migrado.
if (app.Configuration.GetValue<bool>("Inicializacao:AplicarMigracoes"))
{
    await using var escopo = app.Services.CreateAsyncScope();
    var db = escopo.ServiceProvider.GetRequiredService<AniversariosDbContext>();
    var relogio = escopo.ServiceProvider.GetRequiredService<TimeProvider>();
    var connectionString = app.Configuration.GetConnectionString("Postgres")
        ?? throw new InvalidOperationException("ConnectionStrings:Postgres não configurada.");

    await InicializadorBancoDados.InicializarAsync(
        db,
        connectionString,
        app.Configuration.GetValue<bool>("Inicializacao:SemearDadosDemonstracao"),
        RelogioLocal.DataLocalDeHoje(relogio),
        app.Logger,
        CancellationToken.None);
}

app.UseExceptionHandler();
app.UseCors();
app.UseRateLimiter();

if (app.Environment.IsDevelopment() || app.Configuration.GetValue<bool>("OpenApi:Expor"))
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
