using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Aniversarios.Application.Comum;
using Aniversarios.Domain.Comum;
using Aniversarios.Domain.Entidades;
using Aniversarios.IntegrationTests.Infraestrutura;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Aniversarios.IntegrationTests.Api;

/// <summary>
/// IDENTIFICADOR DE CORRELAÇÃO ponta a ponta (OPERATIONS §4): o header recebido
/// pela API é devolvido na resposta e propagado no payload da Outbox/RabbitMQ.
/// </summary>
[Collection("postgres")]
public class CorrelacaoApiTests(PostgresFixture fixture) : IDisposable
{
    private readonly Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactory<Program> _fabrica =
        AutenticacaoTeste.Fabrica(fixture.ConnectionString);

    [Fact]
    public async Task Rotina_ComHeader_CorrelacaoApareceNaRespostaENoEvento()
    {
        await AutenticacaoTeste.SemearAdministradorAsync(fixture);
        var usuarioId = await SemearAniversarianteAsync();
        var cliente =ClienteAutenticado();
        cliente.DefaultRequestHeaders.Add("X-Correlation-Id", "correlacao-teste-123");

        var resposta = await cliente.PostAsJsonAsync("/api/v1/rotinas/aniversariantes/execucoes", new { });

        Assert.Equal(HttpStatusCode.Accepted, resposta.StatusCode);
        Assert.Equal("correlacao-teste-123", resposta.Headers.GetValues("X-Correlation-Id").Single());

        await using var contexto = fixture.CriarContexto();
        var notificacaoId = await contexto.NotificacoesAniversario
            .Where(n => n.UsuarioId == usuarioId)
            .Select(n => n.Id)
            .SingleAsync();
        var payload = await contexto.Outbox
            .Where(o => o.AggregateId == notificacaoId)
            .Select(o => o.Payload)
            .SingleAsync();
        var evento = JsonDocument.Parse(payload).RootElement;
        Assert.Equal(usuarioId, evento.GetProperty("idUsuario").GetInt64());
        Assert.Equal("correlacao-teste-123", evento.GetProperty("correlacaoId").GetString());
    }

    [Fact]
    public async Task Rotina_SemHeader_API_GeraCorrelacao()
    {
        await AutenticacaoTeste.SemearAdministradorAsync(fixture);
        await SemearAniversarianteAsync();
        var cliente = ClienteAutenticado();

        var resposta = await cliente.PostAsJsonAsync("/api/v1/rotinas/aniversariantes/execucoes", new { });

        var correlacao = resposta.Headers.GetValues("X-Correlation-Id").Single();
        Assert.True(Guid.TryParse(correlacao, out _), $"correlação gerada: {correlacao}");
    }

    private HttpClient ClienteAutenticado()
    {
        var cliente = _fabrica.CreateClient();
        cliente.DefaultRequestHeaders.Authorization =
            new("Bearer", AutenticacaoTeste.TokenAsync(_fabrica).GetAwaiter().GetResult());
        return cliente;
    }

    private async Task<long> SemearAniversarianteAsync()
    {
        await using var contexto = fixture.CriarContexto();
        var hoje = RelogioLocal.DataLocalDeHoje(TimeProvider.System);
        var usuario = new Usuario("Correlacao", "Teste", $"corr-{Guid.NewGuid():N}@example.com",
            Genero.Outro, hoje.AddYears(-30), DateTime.UtcNow);
        contexto.Usuarios.Add(usuario);
        await contexto.SaveChangesAsync();
        return usuario.Id;
    }

    public void Dispose() => _fabrica.Dispose();
}
