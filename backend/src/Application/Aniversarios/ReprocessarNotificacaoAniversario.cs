using System.Text.Json;
using Aniversarios.Application.Comum;
using Aniversarios.Application.Persistencia;
using Aniversarios.Domain.Comum;
using Aniversarios.Domain.Entidades;
using Microsoft.EntityFrameworkCore;

namespace Aniversarios.Application.Aniversarios;

/// <summary>Resultado do reprocessamento (202 do endpoint). Novo MessageId é gerado.</summary>
public sealed record ReprocessarResponse(long NotificacaoId, Guid MensagemId, DateTime ReprocessadoEmUtc);

/// <summary>
/// Política operacional da DLQ: uma notificação <c>Falha</c> volta a <c>Pendente</c>
/// e recebe um NOVO evento na Outbox na MESMA transação (ADR-003) — o mesmo fluxo
/// da rotina, sem dual write. A mensagem morta original PERMANECE na DLQ como
/// evidência; idempotência do consumer evita e-mail duplicado (ADR-004).
///
/// Claim atômico (<c>ExecuteUpdate</c> condicional + lease já elegível) impede duas
/// reinserções concorrentes sem lock de banco durante rede.
/// </summary>
public sealed class ReprocessarNotificacaoAniversario(IAniversariosDbContext db, TimeProvider clock)
{
    public async Task<ReprocessarResponse> ExecutarAsync(
        long notificacaoId, long? administradorId, CancellationToken cancellationToken,
        string? correlacaoId = null)
    {
        if (!await db.NotificacoesAniversario.AnyAsync(n => n.Id == notificacaoId, cancellationToken))
            throw new NaoEncontradoException("Notificação não encontrada.");

        var agoraUtc = RelogioLocal.AgoraUtc(clock);

        await using var transacao = await db.Database.BeginTransactionAsync(cancellationToken);

        // UPDATE condicional: só Falha e sem lease ativo vence. ProcessandoAteUtc=agora
        // é um claim já vencido para o consumer (ele aceita lease < agoraUtc).
        var reclamou = await db.NotificacoesAniversario
            .Where(n => n.Id == notificacaoId
                        && n.Status == StatusNotificacao.Falha
                        && (n.ProcessandoAteUtc == null || n.ProcessandoAteUtc < agoraUtc))
            .ExecuteUpdateAsync(s => s
                .SetProperty(n => n.Status, StatusNotificacao.Pendente)
                .SetProperty(n => n.Tentativas, 0)
                .SetProperty(n => n.Erro, (string?)null)
                .SetProperty(n => n.DataEnvioUtc, (DateTime?)null)
                .SetProperty(n => n.ProcessandoAteUtc, agoraUtc)
                .SetProperty(n => n.ReprocessadoEmUtc, agoraUtc)
                .SetProperty(n => n.ReprocessadoPor, administradorId),
                cancellationToken);

        if (reclamou == 0)
            throw new RegraNegocioException(
                "A notificação não está disponível para reprocessamento. Somente falhas podem ser reprocessadas.");

        var notificacao = await db.NotificacoesAniversario
            .AsNoTracking()
            .FirstAsync(n => n.Id == notificacaoId, cancellationToken);

        // A data de referência do reprocessamento é o dia local atual (o original não
        // fica persistido na notificação; o evento carrega apenas o mínimo necessário).
        var hojeLocal = RelogioLocal.DataLocalDeHoje(clock);
        var evento = new EventoNotificacaoAniversario(
            Guid.NewGuid(),
            notificacao.Id,
            notificacao.UsuarioId,
            notificacao.Ano,
            hojeLocal.ToString("yyyy-MM-dd"),
            agoraUtc,
            EventoNotificacaoAniversario.VersaoAtual,
            correlacaoId);

        var mensagem = new MensagemOutbox(
            EventoNotificacaoAniversario.TipoEvento,
            notificacao.Id,
            JsonSerializer.Serialize(evento),
            agoraUtc);

        db.Outbox.Add(mensagem);
        await db.SaveChangesAsync(cancellationToken);
        await transacao.CommitAsync(cancellationToken);

        return new(notificacao.Id, mensagem.Id, agoraUtc);
    }
}
