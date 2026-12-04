using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using Aniversarios.IntegrationTests.Infraestrutura;
using Microsoft.IdentityModel.Tokens;
using Xunit;

namespace Aniversarios.IntegrationTests.Api;

/// <summary>
/// JWT (diferencial §9.2): login emite token válido; credenciais erradas dão 401
/// GENÉRICO (sem revelar qual campo); rotas protegidas sem token/adulterado/expirado
/// dão 401 ProblemDetails; login tem rate limit próprio.
/// </summary>
[Collection("postgres")]
public class AuthApiTests(PostgresFixture fixture)
{
    [Fact]
    public async Task Login_Valido_RetornaTokenComExpiracao()
    {
        await AutenticacaoTeste.SemearAdministradorAsync(fixture);
        await using var fabrica = AutenticacaoTeste.Fabrica(fixture.ConnectionString);

        var resposta = await fabrica.CreateClient().PostAsJsonAsync("/api/v1/auth/login",
            new { email = AutenticacaoTeste.Email, senha = AutenticacaoTeste.Senha });

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        var corpo = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync()).RootElement;
        Assert.False(string.IsNullOrWhiteSpace(corpo.GetProperty("token").GetString()));
        var expiraEmUtc = corpo.GetProperty("expiraEmUtc").GetDateTime();
        Assert.True(expiraEmUtc > DateTime.UtcNow.AddMinutes(55)); // configurado para 60 min
    }

    [Fact]
    public async Task Login_SenhaErrada_401Generico()
    {
        await AutenticacaoTeste.SemearAdministradorAsync(fixture);
        await using var fabrica = AutenticacaoTeste.Fabrica(fixture.ConnectionString);

        var resposta = await fabrica.CreateClient().PostAsJsonAsync("/api/v1/auth/login",
            new { email = AutenticacaoTeste.Email, senha = "senha-errada" });

        await Problema401Genérico(resposta);
    }

    [Fact]
    public async Task Login_EmailDesconhecido_401Generico()
    {
        await AutenticacaoTeste.SemearAdministradorAsync(fixture);
        await using var fabrica = AutenticacaoTeste.Fabrica(fixture.ConnectionString);

        var resposta = await fabrica.CreateClient().PostAsJsonAsync("/api/v1/auth/login",
            new { email = $"inexistente-{Guid.NewGuid():N}@example.com", senha = "qualquer" });

        await Problema401Genérico(resposta);
    }

    [Fact]
    public async Task Login_CamposObrigatoriosAusentes_400PorCampo()
    {
        await AutenticacaoTeste.SemearAdministradorAsync(fixture);
        await using var fabrica = AutenticacaoTeste.Fabrica(fixture.ConnectionString);

        var resposta = await fabrica.CreateClient().PostAsJsonAsync("/api/v1/auth/login", new { email = "", senha = "" });

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
        var problema = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync()).RootElement;
        Assert.True(problema.GetProperty("errors").TryGetProperty("email", out _));
        Assert.True(problema.GetProperty("errors").TryGetProperty("senha", out _));
    }

    [Fact]
    public async Task RotaProtegida_SemToken_401ProblemDetails()
    {
        await AutenticacaoTeste.SemearAdministradorAsync(fixture);
        await using var fabrica = AutenticacaoTeste.Fabrica(fixture.ConnectionString);

        var resposta = await fabrica.CreateClient().GetAsync("/api/v1/usuarios");

        await Problema401Genérico(resposta);
    }

    [Fact]
    public async Task RotaProtegida_TokenValido_200()
    {
        await AutenticacaoTeste.SemearAdministradorAsync(fixture);
        await using var fabrica = AutenticacaoTeste.Fabrica(fixture.ConnectionString);
        var cliente = fabrica.CreateClient();
        cliente.DefaultRequestHeaders.Authorization = new("Bearer", await AutenticacaoTeste.TokenAsync(fabrica));

        var resposta = await cliente.GetAsync("/api/v1/usuarios");

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
    }

    [Fact]
    public async Task RotaProtegida_TokenAdulterado_401()
    {
        await AutenticacaoTeste.SemearAdministradorAsync(fixture);
        await using var fabrica = AutenticacaoTeste.Fabrica(fixture.ConnectionString);
        var cliente = fabrica.CreateClient();
        var token = await AutenticacaoTeste.TokenAsync(fabrica);
        cliente.DefaultRequestHeaders.Authorization = new("Bearer", token[..^4] + "xxxx");

        var resposta = await cliente.GetAsync("/api/v1/usuarios");

        Assert.Equal(HttpStatusCode.Unauthorized, resposta.StatusCode);
    }

    [Fact]
    public async Task RotaProtegida_TokenExpirado_401()
    {
        await AutenticacaoTeste.SemearAdministradorAsync(fixture);
        await using var fabrica = AutenticacaoTeste.Fabrica(fixture.ConnectionString);
        var cliente = fabrica.CreateClient();
        cliente.DefaultRequestHeaders.Authorization = new("Bearer", TokenExpirado());

        var resposta = await cliente.GetAsync("/api/v1/usuarios");

        Assert.Equal(HttpStatusCode.Unauthorized, resposta.StatusCode);
    }

    [Fact]
    public async Task Login_ExcedeLimite_429ProblemDetails()
    {
        await AutenticacaoTeste.SemearAdministradorAsync(fixture);
        await using var fabrica = AutenticacaoTeste.Fabrica(fixture.ConnectionString, b => b
            .UseSetting("RateLimit:LoginPermitLimit", "1")
            .UseSetting("RateLimit:LoginJanelaSegundos", "60"));
        var cliente = fabrica.CreateClient();
        var corpo = new { email = AutenticacaoTeste.Email, senha = "errada" };

        var primeira = await cliente.PostAsJsonAsync("/api/v1/auth/login", corpo);
        var segunda = await cliente.PostAsJsonAsync("/api/v1/auth/login", corpo);

        Assert.Equal(HttpStatusCode.Unauthorized, primeira.StatusCode);
        Assert.Equal((HttpStatusCode)429, segunda.StatusCode);
        var problema = JsonDocument.Parse(await segunda.Content.ReadAsStringAsync()).RootElement;
        Assert.Equal(429, problema.GetProperty("status").GetInt32());
    }

    private static async Task Problema401Genérico(HttpResponseMessage resposta)
    {
        Assert.Equal(HttpStatusCode.Unauthorized, resposta.StatusCode);
        var problema = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync()).RootElement;
        Assert.Equal(401, problema.GetProperty("status").GetInt32());
        Assert.Equal("Credenciais inválidas.", problema.GetProperty("title").GetString());
    }

    private static string TokenExpirado()
    {
        var chave = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(AutenticacaoTeste.Segredo));
        var token = new JwtSecurityToken(
            issuer: AutenticacaoTeste.Issuer,
            audience: AutenticacaoTeste.Audience,
            claims: [new Claim("sub", "1")],
            notBefore: DateTime.UtcNow.AddMinutes(-10),
            expires: DateTime.UtcNow.AddMinutes(-5),
            signingCredentials: new SigningCredentials(chave, SecurityAlgorithms.HmacSha256));
        return new JwtSecurityTokenHandler().WriteToken(token);
    }
}
