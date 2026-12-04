using System.Net;
using System.Text.Json;
using Aniversarios.Application.Aniversarios;
using Aniversarios.Domain.Comum;
using Aniversarios.Domain.Entidades;
using Aniversarios.IntegrationTests.Infraestrutura;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Xunit;

namespace Aniversarios.IntegrationTests.Api;

/// <summary>
/// GET /api/v1/metricas (OPERATIONS.md §4): indicadores operacionais sem expor
/// dados pessoais — contagens do banco/Outbox + profundidade das filas.
/// Rabbit é stubado aqui; a profundidade REAL é coberta pelo teste de E2E.
/// </summary>
[Collection("postgres")]
public class MetricasApiTests : IDisposable
{
    private readonly PostgresFixture _fixture;
    private readonly WebApplicationFactory<Program> _fabrica;
    private readonly HttpClient _cliente;

    public MetricasApiTests(PostgresFixture fixture)
    {
        _fixture = fixture;
        AutenticacaoTeste.SemearAdministradorAsync(fixture).GetAwaiter().GetResult();
        _fabrica = AutenticacaoTeste.Fabrica(fixture.ConnectionString, b =>
            b.ConfigureServices(s =>
            {
                s.RemoveAll<IMetricasMensageria>();
                s.AddSingleton<IMetricasMensageria>(new MensageriaFake());
            }));
        _cliente = _fabrica.CreateClient();
        _cliente.DefaultRequestHeaders.Authorization =
            new("Bearer", AutenticacaoTeste.TokenAsync(_fabrica).GetAwaiter().GetResult());
    }

    private sealed class MensageriaFake : IMetricasMensageria
    {
        public Task<ProfundidadesFilas> ObterProfundidadesAsync(CancellationToken cancellationToken)
            => Task.FromResult(new ProfundidadesFilas(7, 2));
    }

    [Fact]
    public async Task Metricas_RetornaContagensDoBancoEProfundidadeDasFilas()
    {
        await using (var contexto = _fixture.CriarContexto())
        {
            var usuario = new Usuario("Metrica", "Teste", $"metrica-{Guid.NewGuid():N}@example.com",
                Genero.Outro, new(1990, 2, 28), DateTime.UtcNow);
            contexto.Usuarios.Add(usuario);
            await contexto.SaveChangesAsync();

            contexto.Outbox.Add(new MensagemOutbox(
                "EventoTeste", 1, "{}", DateTime.UtcNow.AddMinutes(-12)));
            contexto.MensagensMortas.Add(new MensagemMorta(
                "{ \"invalido\": true }", MensagemMorta.MotivoSchemaInvalido, null, null, DateTime.UtcNow));
            await contexto.SaveChangesAsync();
        }

        var resposta = await _cliente.GetAsync("/api/v1/metricas");
        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);

        var corpo = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync()).RootElement;
        Assert.True(corpo.GetProperty("notificacoesPendentes").GetInt32() >= 0);
        Assert.True(corpo.GetProperty("notificacoesEnviadas").GetInt32() >= 0);
        Assert.True(corpo.GetProperty("notificacoesFalhas").GetInt32() >= 0);
        Assert.True(corpo.GetProperty("outboxPendentes").GetInt32() >= 1);
        var idade = corpo.GetProperty("idadeOutboxMaisAntigaSegundos").GetDouble();
        Assert.True(idade >= 700, $"idade={idade}");
        Assert.Equal(7, corpo.GetProperty("filaEnvio").GetInt32());
        Assert.Equal(2, corpo.GetProperty("filaDlq").GetInt32());
        Assert.True(corpo.GetProperty("mensagensMortas").GetInt32() >= 1);
    }

    [Fact]
    public async Task Metricas_SemToken_401()
    {
        var cliente = _fabrica.CreateClient();

        var resposta = await cliente.GetAsync("/api/v1/metricas");

        Assert.Equal(HttpStatusCode.Unauthorized, resposta.StatusCode);
    }

    public void Dispose() => _fabrica.Dispose();
}
