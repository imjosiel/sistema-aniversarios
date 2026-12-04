using Aniversarios.Application.Aniversarios;
using Aniversarios.Domain.Comum;
using Microsoft.Extensions.Options;
using RabbitMQ.Client;

namespace Aniversarios.Infrastructure.Mensageria;

/// <summary>
/// Profundidade das filas via QueueDeclarePassive (não cria filas, não consome
/// mensagens). Falha do broker vira 502 ProblemDetails no endpoint de métricas.
/// </summary>
public sealed class MetricasMensageria(
    IRabbitMqFabricaConexoes fabrica,
    IOptions<RabbitMqOpcoes> opcoes) : IMetricasMensageria
{
    public async Task<ProfundidadesFilas> ObterProfundidadesAsync(CancellationToken cancellationToken)
    {
        try
        {
            await using var conexao = await fabrica.CriarConexaoAsync(cancellationToken);
            await using var canal = await conexao.CreateChannelAsync(
                new CreateChannelOptions(false, false), cancellationToken);

            var envio = await canal.QueueDeclarePassiveAsync(opcoes.Value.FilaEnvio, cancellationToken);
            var dlq = await canal.QueueDeclarePassiveAsync(opcoes.Value.FilaDlq, cancellationToken);
            return new(envio.MessageCount, dlq.MessageCount);
        }
        catch (Exception ex)
        {
            throw new ServicoIndisponivelException("RabbitMQ indisponível para consultar métricas.", ex);
        }
    }
}
