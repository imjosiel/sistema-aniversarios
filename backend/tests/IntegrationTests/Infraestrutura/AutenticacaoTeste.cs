using System.Net.Http.Json;
using System.Text.Json;
using Aniversarios.Domain.Entidades;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Aniversarios.IntegrationTests.Infraestrutura;

/// <summary>
/// Credenciais e configuração JWT dos testes. O admin é semeado UMA vez no banco
/// compartilhado da collection; a fábrica expõe as chaves Jwt:* exigidas pela API.
/// </summary>
public static class AutenticacaoTeste
{
    public const string Email = "admin.testes@example.com";
    public const string Senha = "SenhaForte#123";
    public const string Segredo = "chave-de-teste-com-no-minimo-32-caracteres!!";
    public const string Issuer = "aniversarios.testes";
    public const string Audience = "aniversarios.testes";

    public static async Task SemearAdministradorAsync(PostgresFixture fixture)
    {
        await using var contexto = fixture.CriarContexto();
        var normalizado = Email.ToUpperInvariant();
        if (await contexto.Administradores.AnyAsync(a => a.EmailNormalizado == normalizado))
            return;

        contexto.Administradores.Add(new Administrador(
            Email, BCrypt.Net.BCrypt.HashPassword(Senha), DateTime.UtcNow));
        await contexto.SaveChangesAsync();
    }

    /// <summary>Fabrica a API já configurada com JWT de teste (Dispose fica no chamador).</summary>
    public static WebApplicationFactory<Program> Fabrica(
        string connectionString, Action<IWebHostBuilder>? configurar = null)
        => new WebApplicationFactory<Program>().WithWebHostBuilder(b =>
        {
            b.UseSetting("ConnectionStrings:Postgres", connectionString);
            b.UseSetting("Jwt:Secret", Segredo);
            b.UseSetting("Jwt:Issuer", Issuer);
            b.UseSetting("Jwt:Audience", Audience);
            b.UseSetting("Jwt:ExpiracaoMinutos", "60");
            configurar?.Invoke(b);
        });

    public static async Task<string> TokenAsync(WebApplicationFactory<Program> fabrica)
    {
        var cliente = fabrica.CreateClient();
        var resposta = await cliente.PostAsJsonAsync("/api/v1/auth/login", new { email = Email, senha = Senha });
        resposta.EnsureSuccessStatusCode();
        var corpo = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync()).RootElement;
        return corpo.GetProperty("token").GetString()!;
    }
}
