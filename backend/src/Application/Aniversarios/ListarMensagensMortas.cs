using Aniversarios.Application.Comum;
using Aniversarios.Application.Persistencia;
using Microsoft.EntityFrameworkCore;

namespace Aniversarios.Application.Aniversarios;

/// <summary>Mensagem morta exposta na API (payload truncado — pode conter dados da mensagem original).</summary>
public sealed record MensagemMortaResponse(
    long Id,
    string Motivo,
    string? CorrelacaoId,
    string? IdMensagem,
    DateTime RecebidoEmUtc,
    string PayloadTruncado);

/// <summary>
/// GET /api/v1/mensagens-mortas — histórico paginado das mensagens que foram
/// para a DLQ, mais recentes primeiro. Sem PII além do necessário: o payload
/// é exposto truncado.
/// </summary>
public sealed class ListarMensagensMortas(IAniversariosDbContext db)
{
    public const int TamanhoPaginaPadrao = 20;
    public const int TamanhoMaximoPagina = 100;

    /// <summary>Limite do payload exposto na listagem (o armazenado pode ter até 4000 caracteres).</summary>
    public const int TamanhoMaximoPayloadNaResposta = 500;

    public async Task<PaginacaoResponse<MensagemMortaResponse>> ExecutarAsync(
        int pagina, int tamanhoPagina, CancellationToken cancellationToken)
    {
        if (pagina < 1) pagina = 1;
        if (tamanhoPagina < 1) tamanhoPagina = TamanhoPaginaPadrao;
        if (tamanhoPagina > TamanhoMaximoPagina) tamanhoPagina = TamanhoMaximoPagina;

        var consulta = db.MensagensMortas.AsNoTracking();

        var total = await consulta.CountAsync(cancellationToken);
        var itens = await consulta
            .OrderByDescending(m => m.RecebidoEmUtc)
            .ThenByDescending(m => m.Id)
            .Skip((pagina - 1) * tamanhoPagina)
            .Take(tamanhoPagina)
            .Select(m => new MensagemMortaResponse(
                m.Id, m.Motivo, m.CorrelacaoId, m.IdMensagem, m.RecebidoEmUtc,
                m.Payload.Length > TamanhoMaximoPayloadNaResposta
                    ? m.Payload.Substring(0, TamanhoMaximoPayloadNaResposta)
                    : m.Payload))
            .ToListAsync(cancellationToken);

        return new PaginacaoResponse<MensagemMortaResponse>(
            itens, pagina, tamanhoPagina, total,
            (int)Math.Ceiling(total / (double)tamanhoPagina));
    }
}
