using Aniversarios.Application.Persistencia;
using Aniversarios.Application.Comum;
using Aniversarios.Domain.Comum;
using Microsoft.EntityFrameworkCore;

namespace Aniversarios.Application.Aniversarios;

/// <summary>Profundidade das filas de envio e DLQ (implementação RabbitMQ na Infrastructure).</summary>
public interface IMetricasMensageria
{
    Task<ProfundidadesFilas> ObterProfundidadesAsync(CancellationToken cancellationToken);
}

public sealed record ProfundidadesFilas(long Envio, long Dlq);

/// <summary>
/// Indicadores operacionais de OPERATIONS.md §4 — sem PII: contagens de notificação,
/// Outbox pendente/idade e profundidade das filas. O endpoint não altera estado.
/// </summary>
public sealed record MetricasResponse(
    DateTime GeradoEmUtc,
    long NotificacoesPendentes,
    long NotificacoesEnviadas,
    long NotificacoesFalhas,
    long NotificacoesAnoAtual,
    long TentativasTotais,
    long OutboxPendentes,
    double? IdadeOutboxMaisAntigaSegundos,
    long FilaEnvio,
    long FilaDlq,
    long MensagensMortas);

public sealed class ObterMetricas(
    IAniversariosDbContext db,
    IMetricasMensageria mensageria,
    TimeProvider clock)
{
    public async Task<MetricasResponse> ExecutarAsync(CancellationToken cancellationToken)
    {
        var geradoEmUtc = RelogioLocal.AgoraUtc(clock);
        var anoAtual = RelogioLocal.DataLocalDeHoje(clock).Year;

        var pendentes = await db.NotificacoesAniversario.LongCountAsync(
            n => n.Status == StatusNotificacao.Pendente, cancellationToken);
        var enviadas = await db.NotificacoesAniversario.LongCountAsync(
            n => n.Status == StatusNotificacao.Enviado, cancellationToken);
        var falhas = await db.NotificacoesAniversario.LongCountAsync(
            n => n.Status == StatusNotificacao.Falha, cancellationToken);
        var tentativas = await db.NotificacoesAniversario.SumAsync(n => (long)n.Tentativas, cancellationToken);
        var anoAtualTotal = await db.NotificacoesAniversario.LongCountAsync(n => n.Ano == anoAtual, cancellationToken);

        var outboxPendentes = db.Outbox.Where(o => o.PublicadoEmUtc == null);
        var outboxTotal = await outboxPendentes.LongCountAsync(cancellationToken);
        var maisAntiga = await outboxPendentes
            .OrderBy(o => o.OcorridoEmUtc)
            .Select(o => (DateTime?)o.OcorridoEmUtc)
            .FirstOrDefaultAsync(cancellationToken);

        var filas = await mensageria.ObterProfundidadesAsync(cancellationToken);
        var mensagensMortas = await db.MensagensMortas.LongCountAsync(cancellationToken);

        return new(
            geradoEmUtc,
            pendentes, enviadas, falhas, anoAtualTotal, tentativas,
            outboxTotal,
            maisAntiga is { } antiga ? Math.Max(0, (geradoEmUtc - antiga).TotalSeconds) : null,
            filas.Envio, filas.Dlq, mensagensMortas);
    }
}
