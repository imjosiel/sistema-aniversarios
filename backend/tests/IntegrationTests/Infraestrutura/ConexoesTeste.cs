using Npgsql;

namespace Aniversarios.IntegrationTests.Infraestrutura;

/// <summary>
/// A suíte sobe múltiplos contêineres reais; a rede Docker pode ser lenta em
/// máquinas limitadas. 60s para CONECTAR/COMANDO dá margem determinística sem
/// afetar nenhuma asserção.
/// </summary>
public static class ConexoesTeste
{
    public static string ComTempoTolerante(string connectionString)
    {
        var builder = new NpgsqlConnectionStringBuilder(connectionString)
        {
            Timeout = 60,
            CommandTimeout = 60,
        };
        return builder.ConnectionString;
    }
}
