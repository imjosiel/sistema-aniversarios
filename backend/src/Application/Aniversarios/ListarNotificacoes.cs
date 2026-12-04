using Aniversarios.Application.Comum;
using Aniversarios.Application.Persistencia;
using Aniversarios.Domain.Comum;
using Microsoft.EntityFrameworkCore;

namespace Aniversarios.Application.Aniversarios;

/// <summary>Histórico de notificações para a tela do frontend (API_CONTRACT §5).</summary>
public sealed record NotificacaoResponse(
    long Id,
    long UsuarioId,
    string NomeUsuario,
    string EmailUsuario,
    int Ano,
    string Status,
    int Tentativas,
    DateTime? DataEnvioUtc,
    string? Erro);

/// <summary>
/// GET /api/v1/notificacoes — paginação + filtros por STATUS e por DATA DE ENVIO
/// (intervalo). Ordenação estável (mais recentes primeiro por Id).
/// </summary>
public sealed class ListarNotificacoes(IAniversariosDbContext db)
{
    public const int TamanhoPaginaPadrao = 20;
    public const int TamanhoMaximoPagina = 100;

    public async Task<PaginacaoResponse<NotificacaoResponse>> ExecutarAsync(
        int pagina, int tamanhoPagina, string? status, DateOnly? dataInicio, DateOnly? dataFim,
        CancellationToken cancellationToken)
    {
        if (pagina < 1) pagina = 1;
        if (tamanhoPagina < 1) tamanhoPagina = TamanhoPaginaPadrao;
        if (tamanhoPagina > TamanhoMaximoPagina) tamanhoPagina = TamanhoMaximoPagina;

        StatusNotificacao? filtroStatus = null;
        if (!string.IsNullOrWhiteSpace(status))
        {
            if (!Enum.TryParse<StatusNotificacao>(status, ignoreCase: true, out var s) || !Enum.IsDefined(s))
                throw new ErroValidacaoException(new Dictionary<string, string[]>
                {
                    ["status"] = ["Status inválido. Use Pendente, Enviado ou Falha."],
                });
            filtroStatus = s;
        }

        var consulta = db.NotificacoesAniversario.AsNoTracking();

        if (filtroStatus is { } valorStatus)
            consulta = consulta.Where(n => n.Status == valorStatus);

        // Filtro "por data" = dia UTC do envio (coluna data_envio_utc).
        if (dataInicio is { } inicio)
        {
            var limite = inicio.ToDateTime(new TimeOnly(0, 0), DateTimeKind.Utc);
            consulta = consulta.Where(n => n.DataEnvioUtc != null && n.DataEnvioUtc >= limite);
        }

        if (dataFim is { } fim)
        {
            var limite = fim.ToDateTime(new TimeOnly(0, 0), DateTimeKind.Utc).AddDays(1);
            consulta = consulta.Where(n => n.DataEnvioUtc != null && n.DataEnvioUtc < limite);
        }

        var total = await consulta.CountAsync(cancellationToken);
        var itens = await consulta
            .OrderByDescending(n => n.Id)
            .Skip((pagina - 1) * tamanhoPagina)
            .Take(tamanhoPagina)
            .Select(n => new NotificacaoResponse(
                n.Id, n.UsuarioId, n.Usuario!.NomeCompleto, n.Usuario.Email,
                n.Ano, n.Status.ToString(), n.Tentativas, n.DataEnvioUtc, n.Erro))
            .ToListAsync(cancellationToken);

        return new PaginacaoResponse<NotificacaoResponse>(
            itens, pagina, tamanhoPagina, total,
            (int)Math.Ceiling(total / (double)tamanhoPagina));
    }
}
