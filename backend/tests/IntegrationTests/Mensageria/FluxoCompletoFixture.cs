using Aniversarios.Application;
using Aniversarios.Infrastructure;
using Aniversarios.Infrastructure.Persistencia;
using Aniversarios.IntegrationTests.Infraestrutura;
using DotNet.Testcontainers.Builders;
using DotNet.Testcontainers.Containers;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Testcontainers.PostgreSql;
using Testcontainers.RabbitMq;
using Xunit;

namespace Aniversarios.IntegrationTests.Mensageria;

/// <summary>
/// Fixture do fluxo completo (desafio §9 E2E): PostgreSQL 16 + RabbitMQ 3 + Mailpit
/// REAIS em containers. Serve tanto ao teste de idempotência ponta a ponta quanto
/// ao teste de DLQ (SMTP propositalmente inacessível).
/// </summary>
public sealed class FluxoCompletoFixture : IAsyncLifetime
{
    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:16").Build();
    private readonly RabbitMqContainer _rabbit = new RabbitMqBuilder("rabbitmq:3-management")
        .WithUsername("teste_app") // guest é recusado fora do localhost
        .WithPassword("senha_teste")
        .Build();
    private readonly IContainer _mailpit = new ContainerBuilder("axllent/mailpit")
        .WithPortBinding(1025, true)
        .WithPortBinding(8025, true)
        .WithWaitStrategy(Wait.ForUnixContainer().UntilHttpRequestIsSucceeded(r => r.ForPort(8025).ForPath("/livez")))
        .Build();

    public string MailpitBaseUrl =>
        $"http://{_mailpit.Hostname}:{_mailpit.GetMappedPublicPort(8025)}/";

    private string ConnectionString => ConexoesTeste.ComTempoTolerante(_postgres.GetConnectionString());

    public async Task InitializeAsync()
    {
        await _postgres.StartAsync();
        await _rabbit.StartAsync();
        await _mailpit.StartAsync();

        var opcoes = new DbContextOptionsBuilder<AniversariosDbContext>()
            .UseNpgsql(ConnectionString)
            .Options;
        await using var contexto = new AniversariosDbContext(opcoes);
        await contexto.Database.MigrateAsync();
    }

    public async Task DisposeAsync()
    {
        await _mailpit.DisposeAsync();
        await _rabbit.DisposeAsync();
        await _postgres.DisposeAsync();
    }

    public AniversariosDbContext CriarContexto()
    {
        var opcoes = new DbContextOptionsBuilder<AniversariosDbContext>()
            .UseNpgsql(ConnectionString)
            .Options;
        return new AniversariosDbContext(opcoes);
    }

    /// <summary>
    /// Provedor completo (Application + Infrastructure) apontando para os containers.
    /// smtpInacessivel=true desloca a porta SMTP para simular falha persistente (DLQ).
    /// </summary>
    public ServiceProvider CriarProvedor(bool smtpInacessivel = false)
    {
        var valores = new Dictionary<string, string?>
        {
            ["ConnectionStrings:Postgres"] = ConnectionString,
            ["RabbitMQ:Host"] = _rabbit.Hostname,
            ["RabbitMQ:Port"] = _rabbit.GetMappedPublicPort(5672).ToString(),
            ["RabbitMQ:UserName"] = "teste_app",
            ["RabbitMQ:Password"] = "senha_teste",
            ["Smtp:Host"] = _mailpit.Hostname,
            ["Smtp:Port"] = smtpInacessivel
                ? (_mailpit.GetMappedPublicPort(1025) + 7).ToString() // porta sem ouvinte
                : _mailpit.GetMappedPublicPort(1025).ToString(),
            ["Email:Remetente"] = "nao-responder@teste.local",
            ["Email:NomeRemetente"] = "Sistema (teste)",
            ["Rotina:MaxTentativas"] = "2",
            ["Rotina:RetryBaseSegundos"] = "1",
            ["Rotina:LeaseMinutos"] = "1",
            ["Outbox:IntervaloSegundos"] = "1",
            ["Consumidor:BackoffMaxSegundos"] = "2",
        };

        var config = new ConfigurationBuilder().AddInMemoryCollection(valores).Build();

        return new ServiceCollection()
            .AddLogging()
            .AddAplicacao()
            .AddInfrastructure(config)
            .BuildServiceProvider();
    }
}

[CollectionDefinition("fluxo-completo")]
public sealed class FluxoCompletoCollection : ICollectionFixture<FluxoCompletoFixture>;

/// <summary>Auxiliares de espera (consumer é assíncrono — nada de sleeps fixos longos).</summary>
public static class Espera
{
    public static async Task<T> AtéAsync<T>(TimeSpan tempoLimite, Func<Task<T>> tentativa, Func<T, bool> condicao, string descricao)
    {
        var inicio = DateTime.UtcNow;
        var ultimo = await tentativa();
        while (!condicao(ultimo) && DateTime.UtcNow - inicio < tempoLimite)
        {
            await Task.Delay(500);
            ultimo = await tentativa();
        }

        if (!condicao(ultimo))
            throw new TimeoutException(
                $"Condição não atingida em {tempoLimite.TotalSeconds}s: {descricao}. Último estado: {ultimo}");

        return ultimo;
    }
}
