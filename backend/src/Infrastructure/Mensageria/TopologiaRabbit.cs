using RabbitMQ.Client;

namespace Aniversarios.Infrastructure.Mensageria;

/// <summary>
/// Declaração IDEMPOTENTE da topologia (MESSAGING_AND_RELIABILITY.md §4):
/// exchange durável → fila durável de envio com dead-lettering → exchange DLX → DLQ.
/// Chamada na inicialização do consumer/publisher; reexecutar é seguro.
/// </summary>
public static class TopologiaRabbit
{
    public static async Task DeclararAsync(IChannel canal, RabbitMqOpcoes opcoes, CancellationToken cancellationToken)
    {
        await canal.ExchangeDeclareAsync(opcoes.Exchange, ExchangeType.Topic, durable: true, autoDelete: false, cancellationToken: cancellationToken);
        await canal.ExchangeDeclareAsync(opcoes.ExchangeDlx, ExchangeType.Topic, durable: true, autoDelete: false, cancellationToken: cancellationToken);

        await canal.QueueDeclareAsync(
            opcoes.FilaEnvio,
            durable: true,
            exclusive: false,
            autoDelete: false,
            arguments: new Dictionary<string, object?>
            {
                ["x-dead-letter-exchange"] = opcoes.ExchangeDlx,
                ["x-dead-letter-routing-key"] = opcoes.RoutingKeyDlq,
            },
            cancellationToken: cancellationToken);

        await canal.QueueDeclareAsync(opcoes.FilaDlq, durable: true, exclusive: false, autoDelete: false, cancellationToken: cancellationToken);

        await canal.QueueBindAsync(opcoes.FilaEnvio, opcoes.Exchange, opcoes.RoutingKey, cancellationToken: cancellationToken);
        await canal.QueueBindAsync(opcoes.FilaDlq, opcoes.ExchangeDlx, opcoes.RoutingKeyDlq, cancellationToken: cancellationToken);
    }
}
