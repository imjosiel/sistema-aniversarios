using Aniversarios.Application;
using Aniversarios.Infrastructure;
using Aniversarios.Infrastructure.Persistencia;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Testcontainers.PostgreSql;
using Xunit;

namespace Aniversarios.IntegrationTests.Infraestrutura;

/// <summary>
/// Fixture compartilhada: um PostgreSQL 16 REAL (Testcontainers, ADR-014) com as
/// MIGRATIONS aplicadas — os testes validam o esquema versionado, não EnsureCreated.
/// </summary>
public sealed class PostgresFixture : IAsyncLifetime
{
    private readonly PostgreSqlContainer _container = new PostgreSqlBuilder("postgres:16").Build();

    public string ConnectionString => ConexoesTeste.ComTempoTolerante(_container.GetConnectionString());

    public async Task InitializeAsync()
    {
        await _container.StartAsync();

        var opcoes = new DbContextOptionsBuilder<AniversariosDbContext>()
            .UseNpgsql(ConnectionString)
            .Options;
        await using var contexto = new AniversariosDbContext(opcoes);
        await contexto.Database.MigrateAsync();
    }

    public async Task DisposeAsync() => await _container.DisposeAsync();

    /// <summary>Cria um contexto novo (cada teste/fase usa o próprio — DbContext não é thread-safe).</summary>
    public AniversariosDbContext CriarContexto()
    {
        var opcoes = new DbContextOptionsBuilder<AniversariosDbContext>()
            .UseNpgsql(ConnectionString)
            .Options;
        return new AniversariosDbContext(opcoes);
    }

    /// <summary>
    /// Provedor de DI completo (Application + Infrastructure) apontando para o
    /// container — resolve casos de uso reais nos testes de integração.
    /// </summary>
    public Microsoft.Extensions.DependencyInjection.ServiceProvider CriarProvedor()
    {
        var configuracao = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:Postgres"] = ConnectionString,
            })
            .Build();

        return new ServiceCollection()
            .AddAplicacao()
            .AddInfrastructure(configuracao)
            .BuildServiceProvider();
    }
}

[CollectionDefinition("postgres")]
public sealed class PostgresCollection : ICollectionFixture<PostgresFixture>;
