using Aniversarios.Application.Enderecos;
using Aniversarios.Application.Persistencia;
using Aniversarios.Infrastructure.Enderecos;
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

        // Casos de uso (Application) recebem a ABSTRAÇÃO, mesma instância do DbContext.
        services.AddScoped<IAniversariosDbContext>(sp => sp.GetRequiredService<AniversariosDbContext>());

        services.Configure<RabbitMqOpcoes>(configuration.GetSection(RabbitMqOpcoes.Secao));
        services.AddSingleton<IRabbitMqFabricaConexoes, RabbitMqFabricaConexoes>();

        // ViaCEP: cliente tipado com BaseUrl FIXA e timeout configurados; proxy com
        // cache exposto como IConsultaCepServico (ADR-012).
        services.AddMemoryCache(); // exigido pelo cache do proxy de CEP
        var viaCepOpcoes = configuration.GetSection(ViaCepOpcoes.Secao).Get<ViaCepOpcoes>() ?? new ViaCepOpcoes();
        services.AddSingleton(viaCepOpcoes);
        services.AddHttpClient<ViaCepCliente>(cliente =>
        {
            cliente.BaseAddress = new Uri(viaCepOpcoes.BaseUrl);
            cliente.Timeout = TimeSpan.FromSeconds(viaCepOpcoes.TimeoutSegundos);
        });
        services.AddScoped<IConsultaCepServico, ViaCepConsultaServico>();

        return services;
    }
}
