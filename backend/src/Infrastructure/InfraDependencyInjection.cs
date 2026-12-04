using Aniversarios.Application.Aniversarios;
using Aniversarios.Application.Auth;
using Aniversarios.Application.Email;
using Aniversarios.Application.Enderecos;
using Aniversarios.Application.Persistencia;
using Aniversarios.Infrastructure.Auth;
using Aniversarios.Infrastructure.Email;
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
        services.Configure<OutboxOpcoes>(configuration.GetSection(OutboxOpcoes.Secao));
        services.Configure<ConsumidorOpcoes>(configuration.GetSection(ConsumidorOpcoes.Secao));
        services.Configure<RotinaOpcoes>(configuration.GetSection(RotinaOpcoes.Secao));
        services.Configure<EmailOpcoes>(configuration.GetSection(EmailOpcoes.Secao));
        services.Configure<SmtpOpcoes>(configuration.GetSection(SmtpOpcoes.Secao));
        services.AddSingleton<IRabbitMqFabricaConexoes, RabbitMqFabricaConexoes>();

        // Hash de senha (diferencial JWT §9.2): BCrypt atrás da abstração da Application.
        services.AddSingleton<IVerificadorSenha, BcryptVerificadorSenha>();

        // Métricas operacionais (OPERATIONS §4): profundidade das filas via Rabbit real.
        services.AddScoped<IMetricasMensageria, MetricasMensageria>();

        // Fase 4: e-mail (MailKit), processador idempotente e publisher da Outbox.
        services.AddSingleton<IEmailRemetente, SmtpEmailRemetente>();
        services.AddScoped<ProcessarNotificacaoPendente>();
        services.AddScoped<IOutboxPublicador, OutboxPublicador>();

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
