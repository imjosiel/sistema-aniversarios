using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Aniversarios.Worker.Trabalhos;

/// <summary>
/// Placeholder da Fase 1: mantém o Worker vivo e evidencia o pipeline de hospedagem.
/// *Porquê existir:* o desafio exige API e Worker como processos/serviços separados
/// (ADR-011); o esqueleto permite validar o Compose antes da Fase 4.
/// Na Fase 4 este serviço é substituído por: Scheduler (08:00 America/Sao_Paulo,
/// ADR-013), Outbox Publisher (claim SKIP LOCKED + publisher confirms) e Consumer
/// idempotente (MESSAGING_AND_RELIABILITY.md).
/// </summary>
public sealed class TrabalhoFase1(ILogger<TrabalhoFase1> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        logger.LogInformation("Worker iniciado — agendador/publisher/consumer entram na Fase 4 (ADR-011/013).");

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await Task.Delay(TimeSpan.FromMinutes(5), stoppingToken);
            }
            catch (OperationCanceledException)
            {
                // Graceful shutdown: encerra sem erro (PRODUCT_SPEC.md §4).
            }
        }
    }
}
