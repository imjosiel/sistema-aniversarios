using Npgsql;
using Testcontainers.PostgreSql;
using Xunit;

namespace Aniversarios.IntegrationTests.Infraestrutura;

/// <summary>
/// Smoke test do pipeline de integração (ADR-014): sobe um PostgreSQL REAL em
/// container e executa um SELECT. *Porquê:* as garantias do projeto (constraints,
/// índices parciais, concorrência) só valem contra PostgreSQL real — nunca provider
/// InMemory (AGENTS.md §4). Testes de constraints entram na Fase 2.
/// </summary>
public class TestcontainersSmokeTests
{
    [Fact]
    public async Task PostgreSQL_Real_DeveResponderASelect1()
    {
        var container = new PostgreSqlBuilder("postgres:16")
            .Build();

        await container.StartAsync();

        await using var conexao = new NpgsqlConnection(container.GetConnectionString());
        await conexao.OpenAsync();

        await using var comando = new NpgsqlCommand("SELECT 1", conexao);
        var resultado = await comando.ExecuteScalarAsync();

        Assert.Equal(1, Convert.ToInt32(resultado));
    }
}
