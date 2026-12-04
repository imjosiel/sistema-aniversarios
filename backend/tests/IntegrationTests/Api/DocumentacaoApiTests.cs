using System.Net;
using System.Text.Json;
using Aniversarios.IntegrationTests.Infraestrutura;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Hosting;
using Xunit;

namespace Aniversarios.IntegrationTests.Api;

/// <summary>Contrato OpenAPI: todas as operações, códigos relevantes e exemplos.</summary>
[Collection("postgres")]
public class DocumentacaoApiTests(PostgresFixture fixture)
{
    [Fact]
    public async Task OpenApi_ContemOperacoesCodigosEExemplos()
    {
        await using var fabrica = new WebApplicationFactory<Program>()
            .WithWebHostBuilder(b => b
                .UseEnvironment("Development")
                .UseSetting("ConnectionStrings:Postgres", fixture.ConnectionString));
        var cliente = fabrica.CreateClient();

        var resposta = await cliente.GetAsync("/openapi/v1.json");
        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);

        var documento = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync()).RootElement;
        var paths = documento.GetProperty("paths");
        var operacoes = paths.EnumerateObject().Sum(p => p.Value.EnumerateObject().Count());
        Assert.Equal(12, operacoes);

        var criarUsuario = paths.GetProperty("/api/v1/usuarios").GetProperty("post");
        var respostasCriar = criarUsuario.GetProperty("responses");
        Assert.True(respostasCriar.TryGetProperty("201", out _));
        Assert.True(respostasCriar.TryGetProperty("400", out _));
        Assert.True(respostasCriar.TryGetProperty("409", out _));
        Assert.True(respostasCriar.TryGetProperty("500", out _));
        Assert.Equal("Maria", criarUsuario.GetProperty("requestBody")
            .GetProperty("content").GetProperty("application/json")
            .GetProperty("example").GetProperty("nome").GetString());

        var rotina = paths.GetProperty("/api/v1/rotinas/aniversariantes/execucoes").GetProperty("post");
        Assert.True(rotina.GetProperty("responses").TryGetProperty("202", out _));
        Assert.True(rotina.GetProperty("responses").TryGetProperty("429", out _));

        var cep = paths.GetProperty("/api/v1/ceps/{cep}").GetProperty("get");
        Assert.True(cep.GetProperty("responses").TryGetProperty("502", out _));

        var scalar = await cliente.GetAsync("/scalar");
        Assert.Equal(HttpStatusCode.OK, scalar.StatusCode);
    }
}
