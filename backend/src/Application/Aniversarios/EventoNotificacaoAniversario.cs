using System.Text.Json.Serialization;

namespace Aniversarios.Application.Aniversarios;

/// <summary>
/// Contrato da mensagem publicada no RabbitMQ (MESSAGING_AND_RELIABILITY.md §3,
/// campos em português por ADR-010). Dados MÍNIMOS: o consumer busca o restante
/// pelo idNotificacao/idUsuario. Sem PII além do necessário.
/// </summary>
public sealed record EventoNotificacaoAniversario(
    [property: JsonPropertyName("idMensagem")] Guid IdMensagem,
    [property: JsonPropertyName("idNotificacao")] long IdNotificacao,
    [property: JsonPropertyName("idUsuario")] long IdUsuario,
    [property: JsonPropertyName("ano")] int Ano,
    [property: JsonPropertyName("dataReferencia")] string DataReferencia,
    [property: JsonPropertyName("ocorridoEmUtc")] DateTime OcorridoEmUtc,
    [property: JsonPropertyName("versaoSchema")] int VersaoSchema,
    // Opcional por compatibilidade: mensagens v1 antigas (sem correlação) continuam válidas.
    [property: JsonPropertyName("correlacaoId")] string? CorrelacaoId = null)
{
    public const int VersaoAtual = 1;
    public const string TipoEvento = "NotificacaoAniversarioCriada";
}
