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
            // A fábrica retenta até o cancelamento quando o broker está fora
            // (0 = infinito), mas uma requisição de métricas não pode esperar
            // para sempre: o token aqui é limitado a 10s, para o endpoint
            // responder 502 em vez de travar.
            using var limite = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            limite.CancelAfter(TimeSpan.FromSeconds(10));
            await using var conexao = await fabrica.CriarConexaoAsync(limite.Token);
            await using var canal = await conexao.CreateChannelAsync(
                new CreateChannelOptions(false, false), limite.Token);

            var envio = await canal.QueueDeclarePassiveAsync(opcoes.Value.FilaEnvio, limite.Token);
            var dlq = await canal.QueueDeclarePassiveAsync(opcoes.Value.FilaDlq, limite.Token);
            return new(envio.MessageCount, dlq.MessageCount);
        }
        catch (Exception ex)
        {
            throw new ServicoIndisponivelException("RabbitMQ indisponível para consultar métricas.", ex);
        }
    }
}
