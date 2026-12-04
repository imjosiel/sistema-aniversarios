using System.Net;
using System.Text.Json;
using Aniversarios.Domain.Comum;
using Aniversarios.Domain.Entidades;
using Aniversarios.IntegrationTests.Infraestrutura;
using Xunit;

namespace Aniversarios.IntegrationTests.Api;

/// <summary>GET /api/v1/notificacoes — histórico com filtros por status e data de envio (§5).</summary>
[Collection("postgres")]
public class NotificacoesApiTests : IDisposable
{
    private readonly PostgresFixture _fixture;
    private readonly Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactory<Program> _fabrica;
    private readonly HttpClient _cliente;

    public NotificacoesApiTests(PostgresFixture fixture)
    {
        _fixture = fixture;
        _fabrica = AutenticacaoTeste.Fabrica(fixture.ConnectionString);
        _cliente = _fabrica.CreateClient();
        _cliente.DefaultRequestHeaders.Authorization =
            new("Bearer", AutenticacaoTeste.TokenAsync(_fabrica).GetAwaiter().GetResult());
    }

    [Fact]
    public async Task Historico_ListaComFiltroDeStatus()
    {
        var email = $"notif-{Guid.NewGuid():N}@example.com";
        long usuarioId;
        await using (var contexto = _fixture.CriarContexto())
        {
            var usuario = new Usuario("Maria", "Silva", email, Genero.Feminino, new(1990, 2, 28), DateTime.UtcNow);
            contexto.Usuarios.Add(usuario);
            await contexto.SaveChangesAsync();
            usuarioId = usuario.Id;

            contexto.NotificacoesAniversario.Add(new NotificacaoAniversario(usuarioId, 2026));
            await contexto.SaveChangesAsync();
        }

        var resposta = await _cliente.GetAsync("/api/v1/notificacoes?status=Pendente&tamanhoPagina=100");
        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);

        var dados = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync()).RootElement;
        var minha = dados.GetProperty("itens").EnumerateArray()
            .FirstOrDefault(i => i.GetProperty("usuarioId").GetInt64() == usuarioId);
        Assert.NotEqual(default(JsonElement), minha);
        Assert.Equal("Pendente", minha.GetProperty("status").GetString());
        Assert.Contains("Maria Silva", minha.GetProperty("nomeUsuario").GetString());
    }

    [Fact]
    public async Task StatusInvalido_Retorna400()
    {
        var resposta = await _cliente.GetAsync("/api/v1/notificacoes?status=Inexistente");

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
        var problema = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync()).RootElement;
        Assert.True(problema.GetProperty("errors").TryGetProperty("status", out _));
    }

    public void Dispose() => _fabrica.Dispose();
}
