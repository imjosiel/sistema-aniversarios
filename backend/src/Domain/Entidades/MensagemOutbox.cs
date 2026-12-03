namespace Aniversarios.Domain.Entidades;

/// <summary>
/// Mensagem pendente de publicação no RabbitMQ (ADR-003 — Transactional Outbox).
/// Nascida na MESMA transação que cria a notificação; publicada por processo próprio
/// com publisher confirms; duplicidade de publicação é aceitável porque o consumidor
/// é idempotente (ADR-004).
/// </summary>
public class MensagemOutbox
{
    public Guid Id { get; private set; }

    /// <summary>Identificador lógico do evento (ex.: "NotificacaoAniversarioCriada").</summary>
    public string TipoEvento { get; private set; } = null!;

    /// <summary>Id da entidade de origem (a notificação).</summary>
    public long AggregateId { get; private set; }

    /// <summary>Payload JSON (contrato em MESSAGING_AND_RELIABILITY.md §3 — dados mínimos, sem PII extra).</summary>
    public string Payload { get; private set; } = null!;

    public DateTime OcorridoEmUtc { get; private set; }
    public DateTime? PublicadoEmUtc { get; private set; }
    public int Tentativas { get; private set; }
    public DateTime? ProximaTentativaEmUtc { get; private set; }
    public string? UltimoErro { get; private set; }

    private MensagemOutbox() { } // EF Core

    public MensagemOutbox(string tipoEvento, long aggregateId, string payload, DateTime ocorridoEmUtc)
    {
        Id = Guid.NewGuid();
        TipoEvento = tipoEvento;
        AggregateId = aggregateId;
        Payload = payload;
        OcorridoEmUtc = ocorridoEmUtc;
    }

    /// <summary>Marca como publicada SOMENTE após confirmação do broker (publisher confirms).</summary>
    public void MarcarPublicado(DateTime quandoUtc)
    {
        PublicadoEmUtc = quandoUtc;
        UltimoErro = null;
    }

    /// <summary>Agenda a próxima tentativa com backoff; mantém o evento pendente (nunca perde a intenção).</summary>
    public void RegistrarFalhaPublicacao(string erro, DateTime proximaTentativaEmUtc)
    {
        Tentativas++;
        UltimoErro = erro;
        ProximaTentativaEmUtc = proximaTentativaEmUtc;
    }
}
