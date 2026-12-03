using Aniversarios.Infrastructure.Mensageria;
using Aniversarios.Infrastructure.Persistencia;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Aniversarios.Infrastructure;

/// <summary>
/// Ponto único de registro da infraestrutura (DbContext, RabbitMQ).
/// *Porquê:* Api e Worker compartilham exatamente a mesma configuração (ADR-011),
/// sem duplicar strings de conexão.
/// </summary>
public static class InfraDependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("Postgres")
            ?? throw new InvalidOperationException(
                "ConnectionStrings:Postgres não configurada. Copie .env.example para .env e suba pelo Docker Compose.");

        services.AddDbContext<AniversariosDbContext>(options => options.UseNpgsql(connectionString));

        services.Configure<RabbitMqOpcoes>(configuration.GetSection(RabbitMqOpcoes.Secao));
        services.AddSingleton<IRabbitMqFabricaConexoes, RabbitMqFabricaConexoes>();

        return services;
    }
}
