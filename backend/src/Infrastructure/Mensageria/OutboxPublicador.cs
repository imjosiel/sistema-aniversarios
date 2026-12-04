using System.Text;
using System.Text.Json;
using Aniversarios.Application.Aniversarios;
using Aniversarios.Application.Comum;
using Aniversarios.Application.Persistencia;
using Aniversarios.Domain.Comum;
using Aniversarios.Domain.Entidades;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using RabbitMQ.Client;

namespace Aniversarios.Infrastructure.Mensageria;

/// <summary>
/// Publica mensagens pendentes da Outbox no RabbitMQ (ADR-003).
///
/// - CLAIM com transação CURTA: SELECT ... FOR UPDATE SKIP LOCKED + lease em
///   proxima_tentativa_em_utc — dois publishers nunca reivindicam a mesma linha e
///   NENHUM lock de banco é mantido durante a chamada de rede (MESSAGING §9).
/// - Publisher confirms habilitados: publica só "gruda" se o broker confirmar;
///   MarcarPublicado ocorre SOMENTE após a confirmação.
/// - Falha: backoff exponencial com jitter em proxima_tentativa (janela de crash
///   após confirmação → republicação → consumer idempotente absorve, ADR-004).
/// - RESCAN: notificações Pendente com lease expirado e sem mensagem pendente
///   recebem nova mensagem Outbox (recupera crash do consumer entre claim e envio).
/// </summary>
public sealed class OutboxPublicador(
    IRabbitMqFabricaConexoes fabrica,
    IAniversariosDbContext db,
    IOptions<RabbitMqOpcoes> rabbit,
    IOptions<OutboxOpcoes> outbox,
    IOptions<RotinaOpcoes> rotina,
    TimeProvider clock,
    ILogger<OutboxPublicador> logger) : IOutboxPublicador
{
    public async Task<int> PublicarPendentesAsync(CancellationToken cancellationToken)
    {
        var publicadas = await RecuperarLeasesExpiradosAsync(cancellationToken);

        await using var conexao = await fabrica.CriarConexaoAsync(cancellationToken);
        // Publisher confirms (MESSAGING §2): o canal só "entrega" a chamada quando o broker confirma.
        await using var canal = await conexao.CreateChannelAsync(
            new CreateChannelOptions(publisherConfirmationsEnabled: true, publisherConfirmationTrackingEnabled: true),
            cancellationToken);
        await TopologiaRabbit.DeclararAsync(canal, rabbit.Value, cancellationToken);

        var ids = await ReivindicarLoteAsync(cancellationToken);
        foreach (var id in ids)
        {
            var mensagem = await db.Outbox.FirstOrDefaultAsync(m => m.Id == id, cancellationToken);
            if (mensagem is null || mensagem.PublicadoEmUtc is not null)
                continue;

            try
            {
                var propriedades = new BasicProperties
                {
                    DeliveryMode = DeliveryModes.Persistent, // mensagens persistentes (§4)
                    ContentType = "application/json",
                    MessageId = mensagem.Id.ToString(),
                    Type = mensagem.TipoEvento,
                    Timestamp = new AmqpTimestamp(new DateTimeOffset(mensagem.OcorridoEmUtc).ToUnixTimeSeconds()),
                };

                await canal.BasicPublishAsync(
                    rabbit.Value.Exchange,
                    rabbit.Value.RoutingKey,
                    mandatory: false,
                    propriedades,
                    Encoding.UTF8.GetBytes(mensagem.Payload),
                    cancellationToken);

                mensagem.MarcarPublicado(RelogioLocal.AgoraUtc(clock));
                await db.SaveChangesAsync(cancellationToken);
                publicadas++;
            }
            catch (Exception ex)
            {
                var atraso = CalcularBackoff(mensagem.Tentativas);
                mensagem.RegistrarFalhaPublicacao(Sanitizar(ex), RelogioLocal.AgoraUtc(clock).Add(atraso));
                await db.SaveChangesAsync(cancellationToken);
                logger.LogWarning(ex, "Falha ao publicar outbox {Id}; nova tentativa em {Atraso}s",
                    mensagem.Id, atraso.TotalSeconds);
            }
        }

        return publicadas;
    }

    /// <summary>
    /// Retenção da Outbox: delete em lote SÓ de publicadas mais antigas que
    /// RetencaoDias. Pendentes (PublicadoEmUtc == null) nunca entram no filtro —
    /// a intenção de publicar nunca é apagada por idade.
    /// </summary>
    public async Task<int> LimparPublicadasAntigasAsync(CancellationToken cancellationToken)
    {
        var retencaoDias = Math.Max(outbox.Value.RetencaoDias, 0);
        var limite = RelogioLocal.AgoraUtc(clock).AddDays(-retencaoDias);

        var removidas = await db.Outbox
            .Where(m => m.PublicadoEmUtc != null && m.PublicadoEmUtc < limite)
            .ExecuteDeleteAsync(cancellationToken);

        if (removidas > 0)
            logger.LogInformation(
                "Outbox: {Removidas} mensagem(ns) publicada(s) há mais de {Dias} dia(s) removida(s)",
                removidas, retencaoDias);

        return removidas;
    }

    /// <summary>
    /// Transação curta de claim: seleciona pendentes com SKIP LOCKED e marca
    /// proxima_tentativa = agora + lease. Commit libera os locks ANTES de publicar.
    /// </summary>
    private async Task<List<Guid>> ReivindicarLoteAsync(CancellationToken cancellationToken)
    {
        var agoraUtc = RelogioLocal.AgoraUtc(clock);

        await using var transacao = await db.Database.BeginTransactionAsync(cancellationToken);

        var ids = await db.Outbox
            .FromSqlInterpolated($"""
                SELECT * FROM outbox
                WHERE publicado_em_utc IS NULL
                  AND (proxima_tentativa_em_utc IS NULL OR proxima_tentativa_em_utc <= {agoraUtc})
                ORDER BY ocorrido_em_utc
                LIMIT {outbox.Value.TamanhoLote}
                FOR UPDATE SKIP LOCKED
                """)
            .Select(m => m.Id)
            .ToListAsync(cancellationToken);

        if (ids.Count > 0)
        {
            await db.Outbox
                .Where(m => ids.Contains(m.Id) && m.PublicadoEmUtc == null)
                .ExecuteUpdateAsync(s => s.SetProperty(m => m.ProximaTentativaEmUtc, agoraUtc.AddMinutes(outbox.Value.LeaseMinutos)), cancellationToken);
        }

        await transacao.CommitAsync(cancellationToken);
        return ids;
    }

    /// <summary>
    /// Consumer caiu APÓS o claim (lease) e antes do envio? A mensagem dele sumiu
    /// (ACK perdido = redelivery, ou NACK) mas a notificação ficou Pendente com
    /// lease. Aqui devolvemos a intenção para a fila: nova Outbox (com novo
    /// idMensagem) se não houver mensagem pendente para a notificação.
    /// </summary>
    private async Task<int> RecuperarLeasesExpiradosAsync(CancellationToken cancellationToken)
    {
        var agoraUtc = RelogioLocal.AgoraUtc(clock);

        var recuperaveis = await db.NotificacoesAniversario
            .AsNoTracking()
            .Where(n => n.Status == StatusNotificacao.Pendente
                        && n.ProcessandoAteUtc != null
                        && n.ProcessandoAteUtc < agoraUtc
                        && !db.Outbox.Any(o => o.AggregateId == n.Id && o.PublicadoEmUtc == null))
            .Select(n => new { n.Id, n.UsuarioId, n.Ano })
            .Take(outbox.Value.TamanhoLote)
            .ToListAsync(cancellationToken);

        foreach (var notificacao in recuperaveis)
        {
            var evento = new EventoNotificacaoAniversario(
                Guid.NewGuid(), notificacao.Id, notificacao.UsuarioId, notificacao.Ano,
                DataReferencia: string.Empty, // data original não é crítica para reenvio
                RelogioLocal.AgoraUtc(clock), EventoNotificacaoAniversario.VersaoAtual);

            db.Outbox.Add(new MensagemOutbox(
                EventoNotificacaoAniversario.TipoEvento,
                notificacao.Id,
                JsonSerializer.Serialize(evento),
                RelogioLocal.AgoraUtc(clock)));
            logger.LogInformation("Rescan: notificação {Id} com lease expirado reenfileirada", notificacao.Id);
        }

        if (recuperaveis.Count > 0)
            await db.SaveChangesAsync(cancellationToken);

        return recuperaveis.Count;
    }

    private TimeSpan CalcularBackoff(int tentativas)
    {
        var baseSegundos = rotina.Value.RetryBaseSegundos;
        var expoente = Math.Min(tentativas, 10);
        var segundos = Math.Min(baseSegundos * Math.Pow(2, expoente), 3600);
        var jitter = Random.Shared.NextDouble() * 0.2 * segundos; // ±20%
        return TimeSpan.FromSeconds(segundos + jitter);
    }

    private static string Sanitizar(Exception excecao) =>
        excecao.Message.Length > 500 ? excecao.Message[..500] : excecao.Message;
}

/// <summary>Abstração para testes e para o loop do Worker.</summary>
public interface IOutboxPublicador
{
    /// <summary>Publica pendentes; retorna quantas mensagens foram publicadas.</summary>
    Task<int> PublicarPendentesAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Remove em lote as mensagens JÁ PUBLICADAS há mais de RetencaoDias.
    /// NUNCA remove pendentes (PublicadoEmUtc == null), mesmo que antigas.
    /// Retorna quantas mensagens foram removidas.
    /// </summary>
    Task<int> LimparPublicadasAntigasAsync(CancellationToken cancellationToken);
}
