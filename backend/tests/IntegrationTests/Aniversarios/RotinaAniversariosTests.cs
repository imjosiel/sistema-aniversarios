using Aniversarios.Application.Aniversarios;
using Aniversarios.Application.Comum;
using Aniversarios.Domain.Comum;
using Aniversarios.Domain.Entidades;
using Aniversarios.IntegrationTests.Infraestrutura;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Aniversarios.IntegrationTests.Aniversarios;

/// <summary>
/// Desafio §7 (rotina): "teste que comprove a idempotência: duas execuções no mesmo
/// dia geram um único envio por aniversariante" — contra PostgreSQL REAL, incluindo
/// a corrida de duas execuções paralelas e a regra RN-06 (29/02 → 28/02).
/// </summary>
[Collection("postgres")]
public class RotinaAniversariosTests(PostgresFixture fixture) : IDisposable
{
    private readonly ServiceProvider _provedor = fixture.CriarProvedor();

    private static readonly DateOnly HojeLocal = RelogioLocal.DataLocalDeHoje(TimeProvider.System);

    private async Task<long> SemearAsync(string email, DateOnly nascimento)
    {
        await using var contexto = fixture.CriarContexto();
        var usuario = new Usuario("Maria", "Silva", email, Genero.Feminino, nascimento, DateTime.UtcNow);
        contexto.Usuarios.Add(usuario);
        await contexto.SaveChangesAsync();
        return usuario.Id;
    }

    [Fact]
    public async Task DuasExecucoesNoMesmoDia_GeramUmaUnicaNotificacaoEOutbox()
    {
        var usuarioId = await SemearAsync(EmailUnico("duplo"), NascimentoAniversariante());
        var rotina = _provedor.GetRequiredService<ExecutarRotinaAniversarios>();

        var primeira = await rotina.ExecutarAsync(null, CancellationToken.None);
        var segunda = await rotina.ExecutarAsync(null, CancellationToken.None);

        Assert.Equal(1, primeira.NovasNotificacoes);
        Assert.Equal(0, segunda.NovasNotificacoes);

        await using var contexto = fixture.CriarContexto();
        Assert.Equal(1, await contexto.NotificacoesAniversario.CountAsync(n => n.UsuarioId == usuarioId));
        var notificacao = await contexto.NotificacoesAniversario
            .AsNoTracking()
            .SingleAsync(n => n.UsuarioId == usuarioId);
        Assert.Equal(1, await contexto.Outbox.CountAsync(o => o.AggregateId == notificacao.Id));
    }

    [Fact]
    public async Task ExecucoesConcorrentes_GeramUmaUnicaNotificacaoPorUsuario()
    {
        var usuarioId = await SemearAsync(EmailUnico("corrida-rotina"), NascimentoAniversariante());

        // Dois provedores independentes (duas "instâncias" da rotina) em paralelo:
        // a unique (usuario_id, ano) decide; o perdedor trata como "já processado".
        var provedor2 = fixture.CriarProvedor();
        using var _ = provedor2;

        var rotina1 = _provedor.GetRequiredService<ExecutarRotinaAniversarios>();
        var rotina2 = provedor2.GetRequiredService<ExecutarRotinaAniversarios>();

        await Task.WhenAll(rotina1.ExecutarAsync(null, CancellationToken.None),
                           rotina2.ExecutarAsync(null, CancellationToken.None));

        await using var contexto = fixture.CriarContexto();
        var notificacoes = await contexto.NotificacoesAniversario.Where(n => n.UsuarioId == usuarioId).ToListAsync();
        var unica = Assert.Single(notificacoes);
        Assert.Equal(HojeLocal.Year, unica.Ano);
        Assert.Equal(StatusNotificacao.Pendente, unica.Status);
    }

    [Fact]
    public async Task NascidoEm29Fev_ÉNotificadoEm28FevDeAnoNaoBissexto()
    {
        var nascimento = new DateOnly(2000, 2, 29);
        var usuarioId = await SemearAsync(EmailUnico("bissexto"), nascimento);
        var rotina = _provedor.GetRequiredService<ExecutarRotinaAniversarios>();

        // 2027 não é bissexto: nada em 27/02; parabéns em 28/02; nada em 01/03.
        var dia27 = await rotina.ExecutarAsync(new(2027, 2, 27), CancellationToken.None);
        var dia28 = await rotina.ExecutarAsync(new(2027, 2, 28), CancellationToken.None);
        var dia1Marco = await rotina.ExecutarAsync(new(2027, 3, 1), CancellationToken.None);

        Assert.Equal(0, dia27.NovasNotificacoes);
        Assert.Equal(1, dia28.NovasNotificacoes);
        Assert.Equal(0, dia1Marco.NovasNotificacoes);

        await using var contexto = fixture.CriarContexto();
        var notificacao = await contexto.NotificacoesAniversario
            .AsNoTracking()
            .SingleAsync(n => n.UsuarioId == usuarioId);
        Assert.Equal(2027, notificacao.Ano); // ano da NOTIFICAÇÃO, não do nascimento
    }

    [Fact]
    public async Task UsuarioSemAniversarioHoje_NaoGeraNotificacao()
    {
        // Banco compartilhado entre testes: a afirmação é sobre ESTE usuário
        // (não sobre o total global de aniversariantes do dia).
        var usuarioId = await SemearAsync(EmailUnico("fora-da-data"), HojeLocal.AddYears(-30).AddDays(1));
        var rotina = _provedor.GetRequiredService<ExecutarRotinaAniversarios>();

        await rotina.ExecutarAsync(null, CancellationToken.None);

        await using var contexto = fixture.CriarContexto();
        Assert.Equal(0, await contexto.NotificacoesAniversario.CountAsync(n => n.UsuarioId == usuarioId));
    }

    private static string EmailUnico(string prefixo) => $"{prefixo}-{Guid.NewGuid():N}@exemplo.local";

    /// <summary>Nasceu exatamente 30 anos atrás hoje → faz aniversário HOJE com 30 anos (≥16).</summary>
    private static DateOnly NascimentoAniversariante() => HojeLocal.AddYears(-30);

    public void Dispose() => _provedor.Dispose();
}
