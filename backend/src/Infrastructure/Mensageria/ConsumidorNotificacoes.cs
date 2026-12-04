using System.Text;
using System.Text.Json;
using Aniversarios.Application.Aniversarios;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace Aniversarios.Infrastructure.Mensageria;

/// <summary>
/// Consumer das mensagens de notificação (desafio §5.1, MESSAGING §5/§6):
/// - topologia declarada de forma idempotente na inicialização;
/// - prefetch limita mensagens em voo (Consumidor__Prefetch);
/// - ACK somente APÓS o efeito e o estado persistido no banco;
/// - mensagem inválida (schema) → NACK requeue=false → DLQ;
/// - falha transitória → backoff e requeue (limitado por MaxTentativas na claim);
/// - esgotadas → Falha persistida + NACK requeue=false → DLQ;
/// - JaReclamadaOuFinalizada → ACK sem reenvio (idempotência de redelivery).
/// Isolamento: exceção em uma mensagem NÃO afeta as demais (handler por mensagem).
/// </summary>
public sealed class ConsumidorNotificacoes(
    IRabbitMqFabricaConexoes fabrica,
    IServiceScopeFactory escopos,
    IOptions<RabbitMqOpcoes> rabbit,
    IOptions<ConsumidorOpcoes> consumidor,
    IOptions<RotinaOpcoes> rotina,
    ILogger<ConsumidorNotificacoes> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await using var conexao = await fabrica.CriarConexaoAsync(stoppingToken);
        await using var canal = await conexao.CreateChannelAsync(
            new CreateChannelOptions(publisherConfirmationsEnabled: false, publisherConfirmationTrackingEnabled: false),
            stoppingToken);

        await TopologiaRabbit.DeclararAsync(canal, rabbit.Value, stoppingToken);
        await canal.BasicQosAsync(0, (ushort)Math.Clamp(consumidor.Value.Prefetch, 1, 1000), false, stoppingToken);

        var consumidorFila = new AsyncEventingBasicConsumer(canal);
        consumidorFila.ReceivedAsync += async (_, ea) =>
        {
            try
            {
                var resultado = await ProcessarMensagemAsync(ea, stoppingToken);
                switch (resultado)
                {
                    case ResultadoProcessamento.Enviada:
                    case ResultadoProcessamento.JaReclamadaOuFinalizada:
                        await canal.BasicAckAsync(ea.DeliveryTag, false);
                        break;
                    case ResultadoProcessamento.FalhaTransitoria:
                        await Task.Delay(CalcularAtrasoRetry(ea.Redelivered), stoppingToken);
                        await canal.BasicNackAsync(ea.DeliveryTag, false, requeue: true);
                        break;
                    case ResultadoProcessamento.Esgotada:
                        await canal.BasicNackAsync(ea.DeliveryTag, false, requeue: false); // → DLQ
                        logger.LogWarning("Notificação com tentativas esgotadas encaminhada à DLQ");
                        break;
                }
            }
            catch (Exception ex)
            {
                // Nunca derruba o consumer por uma mensagem ruim (isolamento de falhas).
                logger.LogError(ex, "Erro inesperado ao processar mensagem; encaminhando à DLQ");
                await canal.BasicNackAsync(ea.DeliveryTag, false, requeue: false);
            }
        };

        await canal.BasicConsumeAsync(rabbit.Value.FilaEnvio, autoAck: false, consumidorFila, stoppingToken);
        logger.LogInformation("Consumer iniciado na fila {Fila}", rabbit.Value.FilaEnvio);

        await Task.Delay(Timeout.Infinite, stoppingToken);
    }

    /// <summary>Parse + validação de schema; mensagem inválida → null → DLQ.</summary>
    private async Task<ResultadoProcessamento?> ProcessarMensagemAsync(BasicDeliverEventArgs ea, CancellationToken stoppingToken)
    {
        var json = Encoding.UTF8.GetString(ea.Body.ToArray());
        var evento = JsonSerializer.Deserialize<EventoNotificacaoAniversario>(json);

        if (evento is null || evento.VersaoSchema != EventoNotificacaoAniversario.VersaoAtual || evento.IdNotificacao <= 0)
        {
            logger.LogError("Mensagem inválida ou schema incompatível; enviando à DLQ");
            return null;
        }

        DateOnly dataReferencia = DateOnly.TryParse(evento.DataReferencia, out var data) ? data : default;

        using var escopo = escopos.CreateScope();
        var processador = escopo.ServiceProvider.GetRequiredService<ProcessarNotificacaoPendente>();
        var resultado = await processador.ProcessarAsync(evento.IdNotificacao, dataReferencia, stoppingToken);
        logger.LogInformation(
            "Mensagem {Mensagem} → {Resultado} (correlação {Correlacao})",
            ea.BasicProperties.MessageId, resultado, evento.CorrelacaoId ?? "sem-correlacao");
        return resultado;
    }

    private TimeSpan CalcularAtrasoRetry(bool redeliver)
    {
        var baseSegundos = Math.Max(rotina.Value.RetryBaseSegundos, 1);
        var segundos = Math.Min(baseSegundos * (redeliver ? 4 : 2), consumidor.Value.BackoffMaxSegundos);
        return TimeSpan.FromSeconds(segundos);
    }
}
