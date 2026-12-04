using Microsoft.Extensions.Options;
using RabbitMQ.Client;
using RabbitMQ.Client.Exceptions;

namespace Aniversarios.Infrastructure.Mensageria;

/// <summary>
/// Opções de conexão e TOPOLOGIA do RabbitMQ, lidas da seção "RabbitMQ"
/// (variáveis RabbitMQ__* — ver .env.example). Nada fixo no código (desafio §5.2).
/// </summary>
public sealed class RabbitMqOpcoes
{
    public const string Secao = "RabbitMQ";
    public string Host { get; set; } = "localhost";
    public int Port { get; set; } = 5672;
    public string UserName { get; set; } = "guest";
    public string Password { get; set; } = "guest";
    public string VirtualHost { get; set; } = "/";

    /// <summary>
    /// Retry da CONEXÃO inicial (NFR: resiliência a falhas transitórias — PRODUCT_SPEC §4).
    /// *Porquê:* o broker pode aceitar TCP antes de estar pronto para autenticar
    /// (subida de container / recuperação); Porta aberta ≠ broker pronto.
    /// </summary>
    public int TentativasConexao { get; set; } = 6;
    public int IntervaloConexaoSegundos { get; set; } = 2;

    public string Exchange { get; set; } = "aniversarios.notificacoes";
    public string RoutingKey { get; set; } = "notificacao.aniversario.v1";
    public string FilaEnvio { get; set; } = "notificacoes.aniversario.envio";

    public string ExchangeDlx { get; set; } = "aniversarios.notificacoes.dlx";
    public string RoutingKeyDlq { get; set; } = "notificacao.aniversario.dlq";
    public string FilaDlq { get; set; } = "notificacoes.aniversario.dlq";
}

/// <summary>Configuração do publisher da Outbox (Outbox__*).</summary>
public sealed class OutboxOpcoes
{
    public const string Secao = "Outbox";
    public int IntervaloSegundos { get; set; } = 5;
    public int TamanhoLote { get; set; } = 20;
    public int LeaseMinutos { get; set; } = 2;

    /// <summary>
    /// Retenção das mensagens JÁ PUBLICADAS (Outbox__RetencaoDias, em dias).
    /// A limpeza remove só publicadas mais antigas que isso; pendentes NUNCA
    /// são removidas, mesmo que antigas.
    /// </summary>
    public int RetencaoDias { get; set; } = 30;
}

/// <summary>Configuração do consumer (Consumidor__*).</summary>
public sealed class ConsumidorOpcoes
{
    public const string Secao = "Consumidor";
    public int Prefetch { get; set; } = 10;
    public int BackoffMaxSegundos { get; set; } = 60;
}

/// <summary>
/// Abstração mínima para criar conexões (usada pelo health check da Fase 1 e,
/// na Fase 4, pelo publisher/consumer). *Porquê interface:* testes substituem
/// por dublês sem broker real (ADR-007).
/// </summary>
public interface IRabbitMqFabricaConexoes
{
    Task<IConnection> CriarConexaoAsync(CancellationToken cancellationToken);
}

public sealed class RabbitMqFabricaConexoes(IOptions<RabbitMqOpcoes> opcoes) : IRabbitMqFabricaConexoes
{
    public async Task<IConnection> CriarConexaoAsync(CancellationToken cancellationToken)
    {
        var o = opcoes.Value;
        var fabrica = new ConnectionFactory
        {
            HostName = o.Host,
            Port = o.Port,
            UserName = o.UserName,
            Password = o.Password,
            VirtualHost = o.VirtualHost,
            AutomaticRecoveryEnabled = true, // recuperação após quedas transitórias de rede
        };

        Exception? ultimaFalha = null;
        for (var tentativa = 1; tentativa <= Math.Max(o.TentativasConexao, 1); tentativa++)
        {
            try
            {
                return await fabrica.CreateConnectionAsync(cancellationToken);
            }
            catch (BrokerUnreachableException ex) when (tentativa < o.TentativasConexao
                                                        && !cancellationToken.IsCancellationRequested)
            {
                ultimaFalha = ex;
                await Task.Delay(TimeSpan.FromSeconds(Math.Max(o.IntervaloConexaoSegundos, 1)), cancellationToken);
            }
        }

        if (ultimaFalha is not null)
            throw ultimaFalha;

        throw new InvalidOperationException("Não foi possível conectar ao RabbitMQ.");
    }
}
