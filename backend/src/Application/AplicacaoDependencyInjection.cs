using Aniversarios.Application.Aniversarios;
using Aniversarios.Application.Auth;
using Aniversarios.Application.Comum;
using Aniversarios.Application.Enderecos;
using Aniversarios.Application.Usuarios;
using Microsoft.Extensions.DependencyInjection;

namespace Aniversarios.Application;

/// <summary>
/// Registro dos casos de uso e do relógio injetável. Registro EXPLÍCITO (sem
/// assembly scanning) para o grafo de dependência ser visível e defensável.
/// </summary>
public static class AplicacaoDependencyInjection
{
    public static IServiceCollection AddAplicacao(this IServiceCollection services)
    {
        services.AddSingleton(TimeProvider.System);

        services.AddScoped<CriarUsuario>();
        services.AddScoped<ListarUsuarios>();
        services.AddScoped<ObterUsuario>();
        services.AddScoped<AtualizarUsuario>();
        services.AddScoped<ExcluirUsuario>();
        services.AddScoped<ExecutarRotinaAniversarios>();
        services.AddScoped<ObterMetricas>();
        services.AddScoped<RegistrarMensagemMorta>();
        services.AddScoped<ListarMensagensMortas>();
        services.AddScoped<ReprocessarNotificacaoAniversario>();
        services.AddScoped<ListarNotificacoes>();
        services.AddScoped<ProcessarNotificacaoPendente>();

        services.AddScoped<AdicionarEndereco>();
        services.AddScoped<AtualizarEndereco>();
        services.AddScoped<DefinirEnderecoPrincipal>();
        services.AddScoped<RemoverEndereco>();

        // Auth (diferencial JWT §9.2): o caso de uso fica na Application; BCrypt e
        // emissão JWT são implementações registradas em Infrastructure/Api.
        services.AddScoped<AutenticarAdministrador>();

        return services;
    }
}
