using Aniversarios.Infrastructure.Mensageria;
using Aniversarios.Infrastructure.Persistencia;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace Aniversarios.Api.Health;

/// <summary>
/// Readiness do banco (OPERATIONS.md §5). Respostas genéricas — health check não
/// expõe connection string nem detalhes internos (SECURITY.md §8).
/// </summary>
public sealed class PostgresHealthCheck(AniversariosDbContext contexto) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        try
        {
            var acessivel = await contexto.Database.CanConnectAsync(cancellationToken);
            return acessivel
                ? HealthCheckResult.Healthy("PostgreSQL acessível")
                : HealthCheckResult.Unhealthy("PostgreSQL não acessível");
        }
        catch (Exception ex)
        {
            return HealthCheckResult.Unhealthy("PostgreSQL falhou na verificação", ex);
        }
    }
}

/// <summary>
/// Readiness do broker: abre e fecha uma conexão AMQP (sem declarar topologia).
/// A fábrica retenta até o cancelamento quando o broker está fora (0 = infinito),
/// mas um health check não pode esperar para sempre: o token aqui é limitado a
/// 10s, para o /health/ready responder Unhealthy em vez de travar.
/// </summary>
public sealed class RabbitMqHealthCheck(IRabbitMqFabricaConexoes fabrica) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        try
        {
            using var limite = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            limite.CancelAfter(TimeSpan.FromSeconds(10));
            await using var conexao = await fabrica.CriarConexaoAsync(limite.Token);
            return conexao.IsOpen
                ? HealthCheckResult.Healthy("RabbitMQ acessível")
                : HealthCheckResult.Unhealthy("RabbitMQ recusou a conexão");
        }
        catch (Exception ex)
        {
            return HealthCheckResult.Unhealthy("RabbitMQ inacessível", ex);
        }
    }
}
