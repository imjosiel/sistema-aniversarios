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
    ///
    /// Semântica: <c>0 = retenta até o cancelamento</c> (default). Broker fora na
    /// subida não desiste mais após N tentativas — o processo não entra em loop
    /// de restart do Compose esperando o broker. O intervalo cresce (backoff
    /// exponencial) até <see cref="IntervaloMaximoConexaoSegundos"/> (teto 30s).
    /// Valor &gt; 0 mantém o comportamento antigo: no máximo N tentativas.
    /// Só <c>BrokerUnreachableException</c> (e falhas de rede) retentam; erro de
    /// autenticação/autorização ou de configuração lança imediatamente
    /// (fail-fast) — retentar senha errada seria loop infinito sem sentido.
    /// Chamadores de request (health check, métricas) limitam o token por conta
    /// própria; os BackgroundServices passam o token de shutdown.
    /// </summary>
    public int TentativasConexao { get; set; } = 0;
    public int IntervaloConexaoSegundos { get; set; } = 2;
    public int IntervaloMaximoConexaoSegundos { get; set; } = 30;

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

        // Erro de CONFIGURAÇÃO (ex.: VirtualHost inválido) lança aqui, fora do
        // loop — nunca entra no retry.
        var fabrica = new ConnectionFactory
        {
            HostName = o.Host,
            Port = o.Port,
            UserName = o.UserName,
            Password = o.Password,
            VirtualHost = o.VirtualHost,
            AutomaticRecoveryEnabled = true, // recuperação após quedas transitórias de rede
        };

        var ilimitado = o.TentativasConexao <= 0;
        var maximoTentativas = Math.Max(o.TentativasConexao, 1);
        var tentativa = 0;

        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();
            tentativa++;

            try
            {
                return await fabrica.CreateConnectionAsync(cancellationToken);
            }
            catch (Exception ex) when (EhFalhaTransitoriaDeConexao(ex))
            {
                // Cancelamento durante a tentativa pode vir embrulhado em
                // BrokerUnreachableException: converte para OCE para o
                // shutdown gracioso não virar erro no BackgroundService.
                cancellationToken.ThrowIfCancellationRequested();

                if (!ilimitado && tentativa >= maximoTentativas)
                    throw;

                // Backoff exponencial com teto: 2s, 4s, 8s, 16s, 30s, 30s...
                var baseSegundos = Math.Max(o.IntervaloConexaoSegundos, 1);
                var tetoSegundos = Math.Max(o.IntervaloMaximoConexaoSegundos, baseSegundos);
                var atrasoSegundos = Math.Min(baseSegundos * Math.Pow(2, tentativa - 1), tetoSegundos);
                await Task.Delay(TimeSpan.FromSeconds(atrasoSegundos), cancellationToken);
            }
        }
    }

    /// <summary>
    /// Só falha de REDE/broker inalcançável retenta. Fail-fast (nunca entram no
    /// loop): cancelamento, autenticação/autorização e configuração.
    ///
    /// Armadilha: o cliente embrulha a recusa do broker em
    /// <c>BrokerUnreachableException</c> — senha errada e vhost sem permissão
    /// (403 ACCESS_REFUSED / 530 NOT_ALLOWED) chegam embrulhadas. Por isso a
    /// decisão olha a cadeia inteira de InnerExceptions, não só o tipo externo.
    /// </summary>
    private static bool EhFalhaTransitoriaDeConexao(Exception excecao)
    {
        for (var atual = excecao; atual is not null; atual = atual.InnerException)
        {
            if (atual is OperationCanceledException
                or AuthenticationFailureException
                or ArgumentException)
                return false;

            if (atual is OperationInterruptedException interrompida
                && (interrompida.ShutdownReason?.ReplyCode is 403 or 530
                    || (interrompida.ShutdownReason?.ReplyText?.Contains(
                        "ACCESS_REFUSED", StringComparison.OrdinalIgnoreCase) ?? false)))
                return false;
        }

        return excecao is BrokerUnreachableException
            or IOException
            or TimeoutException;
    }
}
