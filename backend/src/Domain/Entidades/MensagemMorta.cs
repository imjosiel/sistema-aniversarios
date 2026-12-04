namespace Aniversarios.Domain.Entidades;

/// <summary>
/// Mensagem que foi para a DLQ sem deixar rastro no banco (schema inválido ou
/// erro inesperado no consumer). Registrada ANTES do NACK para a morte da
/// mensagem ser observável (métricas + listagem) — nada some sem rastro.
/// O payload é truncado na gravação (RegistrarMensagemMorta) para não guardar
/// lixo gigante; motivo e correlação permitem investigar a origem.
/// </summary>
public class MensagemMorta
{
    /// <summary>Motivo: JSON/schema incompatível com o contrato do evento.</summary>
    public const string MotivoSchemaInvalido = "schema_invalido";

    /// <summary>Motivo: exceção inesperada durante o processamento no consumer.</summary>
    public const string MotivoErroInesperado = "erro_inesperado";

    public long Id { get; private set; }

    /// <summary>Texto do JSON recebido (truncado — ver RegistrarMensagemMorta).</summary>
    public string Payload { get; private set; } = null!;

    /// <summary>Motivo do descarte ("schema_invalido" / "erro_inesperado").</summary>
    public string Motivo { get; private set; } = null!;

    /// <summary>CorrelationId do BasicProperties, quando presente.</summary>
    public string? CorrelacaoId { get; private set; }

    /// <summary>MessageId do BasicProperties, quando presente.</summary>
    public string? IdMensagem { get; private set; }

    public DateTime RecebidoEmUtc { get; private set; }

    private MensagemMorta() { } // EF Core

    public MensagemMorta(string payload, string motivo, string? correlacaoId, string? idMensagem, DateTime recebidoEmUtc)
    {
        Payload = payload;
        Motivo = motivo;
        CorrelacaoId = correlacaoId;
        IdMensagem = idMensagem;
        RecebidoEmUtc = recebidoEmUtc;
    }
}
