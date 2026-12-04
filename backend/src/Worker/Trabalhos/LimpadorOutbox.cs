using Aniversarios.Infrastructure.Mensageria;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Aniversarios.Worker.Trabalhos;

/// <summary>
/// Limpeza periódica da Outbox publicada (retenção Outbox__RetencaoDias).
///
/// Serviço PRÓPRIO, separado do ProcessadorOutbox: a cadência é muito diferente
/// (1x/hora, com uma passada logo na inicialização, vs. varredura de segundos do
/// publisher) e uma falha na limpeza não deve poluir o ciclo de publicação —
/// segue o padrão do Worker de um BackgroundService por responsabilidade
/// (AgendadorRotina, ProcessadorOutbox, ConsumidorNotificacoes). A remoção em
/// si vive no OutboxPublicador (dono do acesso à tabela outbox); aqui só o agendamento.
/// </summary>
public sealed class LimpadorOutbox(
    IServiceScopeFactory escopos,
    ILogger<LimpadorOutbox> logger) : BackgroundService
{
    /// <summary>Intervalo entre limpezas; a primeira passada ocorre na inicialização.</summary>
    public static readonly TimeSpan IntervaloLimpeza = TimeSpan.FromHours(1);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        logger.LogInformation("Limpador da Outbox iniciado (limpeza a cada {Intervalo}h)",
            IntervaloLimpeza.TotalHours);

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                using var escopo = escopos.CreateScope();
                var publicador = escopo.ServiceProvider.GetRequiredService<IOutboxPublicador>();
                await publicador.LimparPublicadasAntigasAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break; // graceful shutdown
            }
            catch (Exception ex)
            {
                // Banco indisponível etc.: mantém o loop vivo; a próxima execução tenta de novo.
                logger.LogWarning(ex, "Falha ao limpar Outbox publicada; tentando novamente no próximo ciclo");
            }

            try
            {
                await Task.Delay(IntervaloLimpeza, stoppingToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }
    }
}
