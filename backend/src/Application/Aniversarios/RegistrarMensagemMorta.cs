using Aniversarios.Application.Comum;
using Aniversarios.Application.Persistencia;
using Aniversarios.Domain.Entidades;

namespace Aniversarios.Application.Aniversarios;

/// <summary>
/// Registra uma mensagem que foi para a DLQ sem deixar rastro no banco
/// (schema inválido ou erro inesperado no consumer). O payload é truncado
/// para não guardar lixo gigante; motivo e correlação permitem investigar.
/// Chamado pelo consumer ANTES do NACK; se a persistência falhar, o chamador
/// apenas loga e segue com o NACK (nunca derruba o consumer).
/// </summary>
public sealed class RegistrarMensagemMorta(IAniversariosDbContext db, TimeProvider clock)
{
    /// <summary>Tamanho máximo do payload persistido (o restante é descartado).</summary>
    public const int TamanhoMaximoPayload = 4000;

    public async Task<long> ExecutarAsync(
        string payload, string motivo, string? correlacaoId, string? idMensagem,
        CancellationToken cancellationToken)
    {
        var registro = new MensagemMorta(
            Truncar(payload), motivo, correlacaoId, idMensagem, RelogioLocal.AgoraUtc(clock));
        db.MensagensMortas.Add(registro);
        await db.SaveChangesAsync(cancellationToken);
        return registro.Id;
    }

    private static string Truncar(string payload) =>
        payload.Length > TamanhoMaximoPayload ? payload[..TamanhoMaximoPayload] : payload;
}
