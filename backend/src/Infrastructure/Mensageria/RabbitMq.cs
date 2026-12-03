using Microsoft.Extensions.Options;
using RabbitMQ.Client;

namespace Aniversarios.Infrastructure.Mensageria;

/// <summary>
/// Opções de conexão ao RabbitMQ, lidas da seção "RabbitMQ" (variáveis RabbitMQ__* —
/// ver .env.example). Nada fixo no código (desafio §5.2).
/// </summary>
public sealed class RabbitMqOpcoes
{
    public const string Secao = "RabbitMQ";
    public string Host { get; set; } = "localhost";
    public int Port { get; set; } = 5672;
    public string UserName { get; set; } = "guest";
    public string Password { get; set; } = "guest";
    public string VirtualHost { get; set; } = "/";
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

        return await fabrica.CreateConnectionAsync(cancellationToken);
    }
}
