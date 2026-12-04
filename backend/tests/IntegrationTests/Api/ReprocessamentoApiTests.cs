using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Aniversarios.Domain.Comum;
using Aniversarios.Domain.Entidades;
using Aniversarios.IntegrationTests.Infraestrutura;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Mvc.Testing;
using Xunit;

namespace Aniversarios.IntegrationTests.Api;

/// <summary>
/// POST /api/v1/notificacoes/{id}/reprocessar (política de DLQ revisada):
/// Falha → 202 + Outbox na mesma transação; demais estados → 422; ausente → 404.
/// </summary>
[Collection("postgres")]
public class ReprocessamentoApiTests : IDisposable
{
    private readonly PostgresFixture _fixture;
    private readonly WebApplicationFactory<Program> _fabrica;
    private readonly HttpClient _cliente;

    public ReprocessamentoApiTests(PostgresFixture fixture)
    {
        _fixture = fixture;
        AutenticacaoTeste.SemearAdministradorAsync(fixture).GetAwaiter().GetResult();
        _fabrica = AutenticacaoTeste.Fabrica(fixture.ConnectionString);
        _cliente = _fabrica.CreateClient();
        _cliente.DefaultRequestHeaders.Authorization =
            new("Bearer", AutenticacaoTeste.TokenAsync(_fabrica).GetAwaiter().GetResult());
    }

    [Fact]
    public async Task Reprocessar_Falha_202ComOutboxPendenteEAuditoria()
    {
        var (usuarioId, notificacaoId) = await SemearAsync(StatusNotificacao.Falha);
        var adminId = await AdministradorIdAsync();

        var resposta = await _cliente.PostAsync($"/api/v1/notificacoes/{notificacaoId}/reprocessar", null);

        Assert.Equal(HttpStatusCode.Accepted, resposta.StatusCode);
        var corpo = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync()).RootElement;
        Assert.Equal(notificacaoId, corpo.GetProperty("notificacaoId").GetInt64());
        Assert.False(string.IsNullOrWhiteSpace(corpo.GetProperty("mensagemId").GetString()));

        await using var contexto = _fixture.CriarContexto();
        var notificacao = await contexto.NotificacoesAniversario.SingleAsync(n => n.Id == notificacaoId);
        Assert.Equal(StatusNotificacao.Pendente, notificacao.Status);
        Assert.Equal(0, notificacao.Tentativas);
        Assert.Null(notificacao.Erro);
        Assert.Equal(adminId, notificacao.ReprocessadoPor);
        Assert.NotNull(notificacao.ReprocessadoEmUtc);
        Assert.Equal(1, notificacao.Reprocessamentos);
        Assert.Equal(1, await contexto.Outbox.CountAsync(o =>
            o.AggregateId == notificacaoId && o.PublicadoEmUtc == null));
    }

    [Fact]
    public async Task Reprocessar_TresVezes_Ok_QuartaRecusada422ComLimiteEsgotado()
    {
        var (_, notificacaoId) = await SemearAsync(StatusNotificacao.Falha);

        // 1º, 2º e 3º reprocessamentos: cada um cria um novo evento, zera as
        // tentativas e incrementa o contador (que NÃO é zerado junto).
        for (var esperado = 1; esperado <= 3; esperado++)
        {
            var resposta = await _cliente.PostAsync($"/api/v1/notificacoes/{notificacaoId}/reprocessar", null);
            Assert.Equal(HttpStatusCode.Accepted, resposta.StatusCode);

            await using var contexto = _fixture.CriarContexto();
            var notificacao = await contexto.NotificacoesAniversario.SingleAsync(n => n.Id == notificacaoId);
            Assert.Equal(StatusNotificacao.Pendente, notificacao.Status);
            Assert.Equal(0, notificacao.Tentativas);
            Assert.Equal(esperado, notificacao.Reprocessamentos);
            Assert.Equal(esperado, await contexto.Outbox.CountAsync(o =>
                o.AggregateId == notificacaoId && o.PublicadoEmUtc == null));

            // Simula o consumer falhando de novo (Falha + lease liberado),
            // para o próximo reprocessamento ter o que reprocessar.
            if (esperado < 3)
                await FalharNovamenteAsync(notificacaoId);
        }

        // 4º reprocessamento: limite esgotado → 422 com mensagem em português.
        await FalharNovamenteAsync(notificacaoId);
        var recusada = await _cliente.PostAsync($"/api/v1/notificacoes/{notificacaoId}/reprocessar", null);

        Assert.Equal(HttpStatusCode.UnprocessableEntity, recusada.StatusCode);
        var problema = JsonDocument.Parse(await recusada.Content.ReadAsStringAsync()).RootElement;
        Assert.Equal("Regra de negócio violada.", problema.GetProperty("title").GetString());
        var detalhe = problema.GetProperty("detail").GetString();
        Assert.Contains("3 vezes", detalhe);
        Assert.Contains("esgotado", detalhe);

        // A recusa não cria evento nem mexe no contador.
        await using var contextoFinal = _fixture.CriarContexto();
        var final = await contextoFinal.NotificacoesAniversario.SingleAsync(n => n.Id == notificacaoId);
        Assert.Equal(StatusNotificacao.Falha, final.Status);
        Assert.Equal(3, final.Reprocessamentos);
        Assert.Equal(3, await contextoFinal.Outbox.CountAsync(o =>
            o.AggregateId == notificacaoId && o.PublicadoEmUtc == null));
    }

    [Fact]
    public async Task Reprocessar_StatusDiferenteDeFalha_422()
    {
        var (_, notificacaoId) = await SemearAsync(StatusNotificacao.Enviado);

        var resposta = await _cliente.PostAsync($"/api/v1/notificacoes/{notificacaoId}/reprocessar", null);

        Assert.Equal(HttpStatusCode.UnprocessableEntity, resposta.StatusCode);
        var problema = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync()).RootElement;
        Assert.Equal("Regra de negócio violada.", problema.GetProperty("title").GetString());
    }

    [Fact]
    public async Task Reprocessar_Inexistente_404()
    {
        var resposta = await _cliente.PostAsync("/api/v1/notificacoes/999999999/reprocessar", null);

        Assert.Equal(HttpStatusCode.NotFound, resposta.StatusCode);
    }

    [Fact]
    public async Task Reprocessar_DuasChamadasConcorrentes_UmUnicoEventoNaOutbox()
    {
        var (_, notificacaoId) = await SemearAsync(StatusNotificacao.Falha);
        var url = $"/api/v1/notificacoes/{notificacaoId}/reprocessar";

        var respostas = await Task.WhenAll(
            _cliente.PostAsync(url, null),
            _cliente.PostAsync(url, null));

        Assert.Single(respostas, r => r.StatusCode == HttpStatusCode.Accepted);
        Assert.Single(respostas, r => r.StatusCode == HttpStatusCode.UnprocessableEntity);
        await using var contexto = _fixture.CriarContexto();
        Assert.Equal(1, await contexto.Outbox.CountAsync(o =>
            o.AggregateId == notificacaoId && o.PublicadoEmUtc == null));
    }

    private async Task<(long UsuarioId, long NotificacaoId)> SemearAsync(StatusNotificacao status)
    {
        await using var contexto = _fixture.CriarContexto();
        var usuario = new Usuario("Reprocesso", "Teste", $"reproc-{Guid.NewGuid():N}@example.com",
            Genero.Outro, new(1990, 2, 28), DateTime.UtcNow);
        contexto.Usuarios.Add(usuario);
        await contexto.SaveChangesAsync();

        var notificacao = new NotificacaoAniversario(usuario.Id, 2026);
        if (status == StatusNotificacao.Falha)
            notificacao.RegistrarFalha("Falha SMTP simulada.", DateTime.UtcNow);
        else
            notificacao.RegistrarEnvio(DateTime.UtcNow);
        contexto.NotificacoesAniversario.Add(notificacao);
        await contexto.SaveChangesAsync();
        return (usuario.Id, notificacao.Id);
    }

    /// <summary>
    /// Simula o consumer falhando de novo após um reprocessamento: volta a Falha
    /// com o lease liberado, como no caminho Esgotada do consumer.
    /// </summary>
    private async Task FalharNovamenteAsync(long notificacaoId)
    {
        await using var contexto = _fixture.CriarContexto();
        var notificacao = await contexto.NotificacoesAniversario.SingleAsync(n => n.Id == notificacaoId);
        notificacao.RegistrarFalha("Falha SMTP simulada novamente.", DateTime.UtcNow);
        notificacao.LiberarProcessamento();
        await contexto.SaveChangesAsync();
    }

    private async Task<long> AdministradorIdAsync()
    {
        await using var contexto = _fixture.CriarContexto();
        return await contexto.Administradores
            .Where(a => a.EmailNormalizado == AutenticacaoTeste.Email.ToUpperInvariant())
            .Select(a => a.Id)
            .SingleAsync();
    }

    public void Dispose() => _fabrica.Dispose();
}
