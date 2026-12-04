using System.IdentityModel.Tokens.Jwt;
using System.Text;
using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using Aniversarios.Api.Auth;
using Aniversarios.Api.Documentacao;
using Aniversarios.Api.Health;
using Aniversarios.Api.Middleware;
using Aniversarios.Application;
using Aniversarios.Application.Auth;
using Aniversarios.Application.Comum;
using Aniversarios.Infrastructure;
using Aniversarios.Infrastructure.Persistencia;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.Mvc;
using Microsoft.IdentityModel.Tokens;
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

// OpenAPI + UI Scalar (desafio §3.5 — documentação com códigos e exemplos),
// com esquema Bearer para o avaliador autenticar na UI.
builder.Services.AddOpenApi(opcoes =>
{
    opcoes.AddOperationTransformer<ExemplosOpenApi>();
    opcoes.AddDocumentTransformer<EsquemaBearerOpenApi>();
});

// JWT (diferencial §9.2): assinatura HMAC fixa, issuer/audience/expiração validados,
// clock skew pequeno. Falta de segredo forte derruba a subida (fail-fast, sem default).
var jwt = builder.Configuration.GetSection(JwtOpcoes.Secao).Get<JwtOpcoes>() ?? new JwtOpcoes();
if (string.IsNullOrWhiteSpace(jwt.Secret) || jwt.Secret.Length < 32)
    throw new InvalidOperationException(
        "Jwt:Secret ausente ou menor que 32 caracteres. Configure via variável de ambiente (Jwt__Secret).");
builder.Services.AddSingleton(jwt);
builder.Services.AddSingleton<IGeradorTokenAcesso, GeradorTokenAcesso>();

builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(opcoes =>
    {
        opcoes.MapInboundClaims = false;
        opcoes.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwt.Secret)),
            ValidateIssuer = true,
            ValidIssuer = jwt.Issuer,
            ValidateAudience = true,
            ValidAudience = jwt.Audience,
            ValidateLifetime = true,
            ClockSkew = TimeSpan.FromSeconds(5),
            ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
        };

        // 401/403 também em ProblemDetails em português (mesmo contrato do Tratador).
        opcoes.Events = new JwtBearerEvents
        {
            OnChallenge = async contexto =>
            {
                contexto.HandleResponse();
                if (contexto.Response.HasStarted)
                    return;

                var resposta = contexto.Response;
                resposta.StatusCode = StatusCodes.Status401Unauthorized;
                resposta.ContentType = "application/problem+json; charset=utf-8";
                var problema = new ProblemDetails
                {
                    Status = StatusCodes.Status401Unauthorized,
                    Title = "Credenciais inválidas.",
                    Instance = contexto.Request.Path,
                };
                problema.Extensions["traceId"] = contexto.HttpContext.TraceIdentifier;
        problema.Extensions["correlationId"] = contexto.HttpContext.ObterCorrelacaoId();
                await resposta.WriteAsync(TratadorGlobalExcecoes.Serializar(problema), contexto.HttpContext.RequestAborted);
            },
            OnForbidden = async contexto =>
            {
                if (contexto.Response.HasStarted)
                    return;

                var resposta = contexto.Response;
                resposta.StatusCode = StatusCodes.Status403Forbidden;
                resposta.ContentType = "application/problem+json; charset=utf-8";
                var problema = new ProblemDetails
                {
                    Status = StatusCodes.Status403Forbidden,
                    Title = "Acesso não permitido.",
                    Instance = contexto.Request.Path,
                };
                problema.Extensions["traceId"] = contexto.HttpContext.TraceIdentifier;
        problema.Extensions["correlationId"] = contexto.HttpContext.ObterCorrelacaoId();
                await resposta.WriteAsync(TratadorGlobalExcecoes.Serializar(problema), contexto.HttpContext.RequestAborted);
            },
        };
    });

// Fallback: TODA rota exige token por padrão; login/health/OpenAPI abrem com
// [AllowAnonymous] explícito — a exceção fica visível, não o padrão.
builder.Services.AddAuthorization(opcoes =>
    opcoes.FallbackPolicy = new AuthorizationPolicyBuilder(JwtBearerDefaults.AuthenticationScheme)
        .RequireAuthenticatedUser()
        .Build());

// Rate limit por IP: disparo manual e LOGIN (anti-força bruta). A chave por IP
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

    opcoes.AddPolicy("login", context =>
        RateLimitPartition.GetFixedWindowLimiter(
            context.Connection.RemoteIpAddress?.ToString() ?? "desconhecido",
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = builder.Configuration.GetValue("RateLimit:LoginPermitLimit", 10),
                Window = TimeSpan.FromSeconds(builder.Configuration.GetValue("RateLimit:LoginJanelaSegundos", 60)),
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
            Title = "Limite de requisições atingido.",
            Detail = "Aguarde a janela de limitação antes de tentar novamente.",
            Instance = contexto.HttpContext.Request.Path,
        };
        problema.Extensions["traceId"] = contexto.HttpContext.TraceIdentifier;
        problema.Extensions["correlationId"] = contexto.HttpContext.ObterCorrelacaoId();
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
        app.Configuration["Auth:AdminEmail"],
        app.Configuration["Auth:AdminSenha"],
        escopo.ServiceProvider.GetRequiredService<IVerificadorSenha>(),
        CancellationToken.None);
}

// Correlação ANTES do handler de exceções: até erros 401/429 carregam o mesmo ID.
app.UseMiddleware<CorrelacaoMiddleware>();
app.UseExceptionHandler();
app.UseCors();
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();

if (app.Environment.IsDevelopment() || app.Configuration.GetValue<bool>("OpenApi:Expor"))
{
    app.MapOpenApi().AllowAnonymous();                  // /openapi/v1.json
    app.MapScalarApiReference().AllowAnonymous();       // UI interativa em /scalar
}

app.MapControllers();

app.MapHealthChecks("/health/live").AllowAnonymous();
app.MapHealthChecks("/health/ready", new HealthCheckOptions
{
    Predicate = registro => registro.Tags.Contains("ready"),
}).AllowAnonymous();

app.Run();

/// <summary>Expõe Program para WebApplicationFactory nos testes de integração.</summary>
public partial class Program;
