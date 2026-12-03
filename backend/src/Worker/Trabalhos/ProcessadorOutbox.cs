using Aniversarios.Infrastructure.Mensageria;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Aniversarios.Worker.Trabalhos;

/// <summary>
/// Loop do publisher da Outbox (ADR-003): varre pendentes em intervalos curtos
/// (Outbox__IntervaloSegundos) e publica com confirms. O caso de uso da rotina
/// apenas REGISTRA a intenção; este serviço leva ao broker — se o RabbitMQ cair,
/// a intenção permanece no banco e é retentada com backoff (nada se perde).
/// </summary>
public sealed class ProcessadorOutbox(
    IServiceScopeFactory escopos,
    IOptions<OutboxOpcoes> opcoes,
    ILogger<ProcessadorOutbox> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        logger.LogInformation("Processador da Outbox iniciado (intervalo: {Intervalo}s, lote: {Lote})",
            opcoes.Value.IntervaloSegundos, opcoes.Value.TamanhoLote);

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                using var escopo = escopos.CreateScope();
                var publicador = escopo.ServiceProvider.GetRequiredService<IOutboxPublicador>();
                var publicadas = await publicador.PublicarPendentesAsync(stoppingToken);
                if (publicadas > 0)
                    logger.LogInformation("Outbox: {Publicadas} mensagem(ns) publicada(s)", publicadas);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break; // graceful shutdown
            }
            catch (Exception ex)
            {
                // Broker indisponível etc.: mantém o loop vivo; a Outbox preserva a intenção.
                logger.LogWarning(ex, "Falha ao publicar lote da Outbox; tentando novamente no próximo ciclo");
            }

            try
            {
                await Task.Delay(TimeSpan.FromSeconds(Math.Max(opcoes.Value.IntervaloSegundos, 1)), stoppingToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }
    }
}
