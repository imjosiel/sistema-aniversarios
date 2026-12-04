using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using Aniversarios.Infrastructure.Mensageria;
using Microsoft.Extensions.Options;
using RabbitMQ.Client.Exceptions;
using Testcontainers.RabbitMq;
using Xunit;

namespace Aniversarios.IntegrationTests.Mensageria;

/// <summary>
/// TDD item 5 — RabbitMQ fora na subida: a fábrica retenta
/// <see cref="BrokerUnreachableException"/> até o cancelamento (backoff com
/// teto), em vez de desistir após 6 tentativas e deixar o Compose reiniciar
/// o processo em loop. Erro de autenticação/configuração continua fail-fast.
///
/// Porta fechada (sem broker): não precisa de container. Credencial/vhost
/// errados: precisam do broker REAL (Testcontainers) — é o único jeito de
/// provocar a falha de autenticação que o cliente devolve, inclusive
/// embrulhada em BrokerUnreachableException (caso do vhost sem permissão,
/// código 530).
/// </summary>
[Collection("rabbitmq-fabrica")]
public class RabbitMqFabricaConexoesTests(RabbitMqFabricaFixture fixture)
{
    private static RabbitMqFabricaConexoes Fabrica(Dictionary<string, string?> valores) =>
        new(Options.Create(new RabbitMqOpcoes
        {
            Host = valores["Host"]!,
            Port = int.Parse(valores["Port"]!),
            UserName = valores["UserName"]!,
            Password = valores["Password"]!,
            VirtualHost = valores["VirtualHost"]!,
            TentativasConexao = int.Parse(valores["TentativasConexao"]!),
            IntervaloConexaoSegundos = int.Parse(valores["IntervaloConexaoSegundos"]!),
            IntervaloMaximoConexaoSegundos = int.Parse(valores["IntervaloMaximoConexaoSegundos"]!),
        }));

    /// <summary>Porta local sem ouvinte (nada escutando — "broker inalcançável").</summary>
    private static int PortaFechada()
    {
        var ouvinte = new TcpListener(IPAddress.Loopback, 0);
        ouvinte.Start();
        var porta = ((IPEndPoint)ouvinte.LocalEndpoint).Port;
        ouvinte.Stop();
        return porta;
    }

    private static Dictionary<string, string?> Base(string host, int porta) => new()
    {
        ["Host"] = host,
        ["Port"] = porta.ToString(),
        ["UserName"] = "guest",
        ["Password"] = "guest",
        ["VirtualHost"] = "/",
        ["TentativasConexao"] = "0",
        ["IntervaloConexaoSegundos"] = "1",
        ["IntervaloMaximoConexaoSegundos"] = "30",
    };

    [Fact]
    public async Task BrokerInalcancavel_TentativasZero_RetentaAteCancelamento()
    {
        var fabrica = Fabrica(Base("127.0.0.1", PortaFechada()));
        using var cts = new CancellationTokenSource();

        var tarefa = fabrica.CriarConexaoAsync(cts.Token);

        // Em ~3,5s (intervalo 1s) já teria desistido no comportamento antigo
        // (6 tentativas): ainda retentando = tarefa não completou nem falhou.
        await Task.Delay(TimeSpan.FromSeconds(3.5));
        Assert.False(tarefa.IsCompleted, "A fábrica desistiu antes do cancelamento.");

        // O cancelamento encerra o retry (shutdown gracioso continua funcionando).
        cts.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => tarefa);
    }

    [Fact]
    public async Task BrokerInalcancavel_TentativasFinitas_LancaBrokerUnreachable()
    {
        var valores = Base("127.0.0.1", PortaFechada());
        valores["TentativasConexao"] = "2";
        var fabrica = Fabrica(valores);

        var relogio = Stopwatch.StartNew();
        var excecao = await Assert.ThrowsAsync<BrokerUnreachableException>(
            () => fabrica.CriarConexaoAsync(CancellationToken.None));
        relogio.Stop();

        // 2 tentativas com 1s de intervalo: ~1s de espera, não desistência imediata.
        Assert.True(relogio.Elapsed >= TimeSpan.FromSeconds(1),
            $"Desistiu rápido demais ({relogio.Elapsed}): o retry finito não aconteceu.");
        Assert.DoesNotContain("autenticação", excecao.Message.ToLowerInvariant());
    }

    [Fact]
    public async Task CredencialErrada_FalhaRapidoSemRetentarEmLoop()
    {
        // Intervalo de 5s e 6 tentativas: se retentasse, demoraria 25s+.
        var valores = Base(fixture.Host, fixture.Porta);
        valores["UserName"] = "teste_app";
        valores["Password"] = "senha_errada";
        valores["TentativasConexao"] = "6";
        valores["IntervaloConexaoSegundos"] = "5";
        var fabrica = Fabrica(valores);

        var relogio = Stopwatch.StartNew();
        var excecao = await Assert.ThrowsAnyAsync<Exception>(
            () => fabrica.CriarConexaoAsync(CancellationToken.None));
        relogio.Stop();

        Assert.True(relogio.Elapsed < TimeSpan.FromSeconds(10),
            $"Demorou {relogio.Elapsed} — a falha de autenticação entrou no loop de retry.");
        Assert.True(ContemFalhaAutenticacao(excecao),
            $"Esperava falha de autenticação, mas veio {excecao.GetType().Name}: {excecao.Message}");
    }

    [Fact]
    public async Task VhostSemPermissao_FalhaRapidoSemRetentarEmLoop()
    {
        // 530 NOT_ALLOWED vem embrulhado em BrokerUnreachableException: o
        // fail-fast precisa olhar a cadeia de exceções, não só o tipo externo.
        var valores = Base(fixture.Host, fixture.Porta);
        valores["UserName"] = "teste_app";
        valores["Password"] = "senha_teste";
        valores["VirtualHost"] = "/vhost-inexistente";
        valores["TentativasConexao"] = "6";
        valores["IntervaloConexaoSegundos"] = "5";
        var fabrica = Fabrica(valores);

        var relogio = Stopwatch.StartNew();
        var excecao = await Assert.ThrowsAnyAsync<Exception>(
            () => fabrica.CriarConexaoAsync(CancellationToken.None));
        relogio.Stop();

        Assert.True(relogio.Elapsed < TimeSpan.FromSeconds(10),
            $"Demorou {relogio.Elapsed} — a recusa do vhost entrou no loop de retry.");
        Assert.True(ContemFalhaAutenticacao(excecao),
            $"Esperava recusa de acesso (403/530), mas veio {excecao.GetType().Name}: {excecao.Message}");
    }

    /// <summary>
    /// Falha de autenticação/autorização em qualquer nível da cadeia:
    /// AuthenticationFailureException direta, ou OperationInterruptedException
    /// 403/530 (ACCESS_REFUSED / NOT_ALLOWED) embrulhada em BrokerUnreachable.
    /// </summary>
    private static bool ContemFalhaAutenticacao(Exception? excecao)
    {
        for (var atual = excecao; atual is not null; atual = atual.InnerException)
        {
            if (atual is AuthenticationFailureException)
                return true;
            if (atual is OperationInterruptedException interrompida
                && (interrompida.ShutdownReason?.ReplyCode is 403 or 530
                    || (interrompida.ShutdownReason?.ReplyText?.Contains(
                        "ACCESS_REFUSED", StringComparison.OrdinalIgnoreCase) ?? false)))
                return true;
        }
        return false;
    }
}

/// <summary>Broker REAL (Testcontainers) só para os testes de falha de autenticação.</summary>
public sealed class RabbitMqFabricaFixture : IAsyncLifetime
{
    private readonly RabbitMqContainer _rabbit = new RabbitMqBuilder("rabbitmq:3-management")
        .WithUsername("teste_app") // guest é recusado fora do localhost
        .WithPassword("senha_teste")
        .Build();

    public string Host => _rabbit.Hostname;
    public int Porta => _rabbit.GetMappedPublicPort(5672);

    public Task InitializeAsync() => _rabbit.StartAsync();
    public Task DisposeAsync() => _rabbit.DisposeAsync().AsTask();
}

[CollectionDefinition("rabbitmq-fabrica")]
public sealed class RabbitMqFabricaCollection : ICollectionFixture<RabbitMqFabricaFixture>;
