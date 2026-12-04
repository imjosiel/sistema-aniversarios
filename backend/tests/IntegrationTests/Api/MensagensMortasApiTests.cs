using System.Net;
using System.Text.Json;
using Aniversarios.Domain.Entidades;
using Aniversarios.IntegrationTests.Infraestrutura;
using Microsoft.AspNetCore.Mvc.Testing;
using Xunit;

namespace Aniversarios.IntegrationTests.Api;

/// <summary>GET /api/v1/mensagens-mortas — histórico paginado das mensagens que foram para a DLQ.</summary>
[Collection("postgres")]
public class MensagensMortasApiTests : IDisposable
{
    private readonly PostgresFixture _fixture;
    private readonly WebApplicationFactory<Program> _fabrica;
    private readonly HttpClient _cliente;

    public MensagensMortasApiTests(PostgresFixture fixture)
    {
        _fixture = fixture;
        AutenticacaoTeste.SemearAdministradorAsync(fixture).GetAwaiter().GetResult();
        _fabrica = AutenticacaoTeste.Fabrica(fixture.ConnectionString);
        _cliente = _fabrica.CreateClient();
        _cliente.DefaultRequestHeaders.Authorization =
            new("Bearer", AutenticacaoTeste.TokenAsync(_fabrica).GetAwaiter().GetResult());
    }

    [Fact]
    public async Task Listagem_RetornaRegistroComPayloadTruncado()
    {
        var correlacao = Guid.NewGuid().ToString("N");
        var payloadLongo = new string('x', 600);
        await using (var contexto = _fixture.CriarContexto())
        {
            contexto.MensagensMortas.Add(new MensagemMorta(
                payloadLongo, MensagemMorta.MotivoSchemaInvalido, correlacao, "msg-1", DateTime.UtcNow));
            await contexto.SaveChangesAsync();
        }

        var resposta = await _cliente.GetAsync("/api/v1/mensagens-mortas?tamanhoPagina=100");
        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);

        var dados = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync()).RootElement;
        var minha = dados.GetProperty("itens").EnumerateArray()
            .FirstOrDefault(i => i.GetProperty("correlacaoId").GetString() == correlacao);
        Assert.NotEqual(default(JsonElement), minha);
        Assert.Equal("schema_invalido", minha.GetProperty("motivo").GetString());
        Assert.Equal("msg-1", minha.GetProperty("idMensagem").GetString());
        Assert.Equal(500, minha.GetProperty("payloadTruncado").GetString()!.Length);
    }

    [Fact]
    public async Task Listagem_SemToken_401()
    {
        var cliente = _fabrica.CreateClient();

        var resposta = await cliente.GetAsync("/api/v1/mensagens-mortas");

        Assert.Equal(HttpStatusCode.Unauthorized, resposta.StatusCode);
    }

    public void Dispose() => _fabrica.Dispose();
}
