using Aniversarios.Application.Comum;
using Aniversarios.Application.Persistencia;
using Aniversarios.Domain.Comum;
using Microsoft.EntityFrameworkCore;

namespace Aniversarios.Application.Usuarios;

/// <summary>
/// GET /api/v1/usuarios — paginação pelo servidor com filtros por nome, e-mail,
/// gênero e mês de aniversário (enunciado §3.2). Ordenação estável por Id.
/// *Decisões:* pageSize com clamp em 100 (SECURITY.md §8 — limitar paginação) em vez
/// de 400; busca por nome usa ILIKE (case-insensitive no PostgreSQL).
/// </summary>
public sealed class ListarUsuarios(IAniversariosDbContext db)
{
    public const int TamanhoPaginaPadrao = 20;
    public const int TamanhoMaximoPagina = 100;

    public async Task<PaginacaoResponse<UsuarioResumoResponse>> ExecutarAsync(
        int pagina, int tamanhoPagina, string? nome, string? email, string? genero,
        int? mesAniversario, CancellationToken cancellationToken)
    {
        if (pagina < 1) pagina = 1;
        if (tamanhoPagina < 1) tamanhoPagina = TamanhoPaginaPadrao;
        if (tamanhoPagina > TamanhoMaximoPagina) tamanhoPagina = TamanhoMaximoPagina;

        Genero? filtroGenero = null;
        if (!string.IsNullOrWhiteSpace(genero))
        {
            filtroGenero = ConversorDeGenero.Converter(genero);
        }

        if (mesAniversario is < 1 or > 12)
            throw new ErroValidacaoException(new Dictionary<string, string[]>
            {
                ["mesAniversario"] = ["O mês deve estar entre 1 e 12."],
            });

        var consulta = db.Usuarios.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(nome))
        {
            // ToUpper + Contains = busca case-insensitive traduzível por qualquer provider
            // (evita depender de EF.Functions.ILike, que é extensão do Npgsql).
            var termo = nome.Trim().ToUpperInvariant();
            consulta = consulta.Where(u => u.Nome.ToUpper().Contains(termo) || u.Sobrenome.ToUpper().Contains(termo));
        }

        if (!string.IsNullOrWhiteSpace(email))
        {
            var termoEmail = email.Trim().ToUpperInvariant();
            consulta = consulta.Where(u => u.Email.ToUpper().Contains(termoEmail));
        }

        if (filtroGenero is { } valorGenero)
        {
            consulta = consulta.Where(u => u.Genero == valorGenero);
        }

        if (mesAniversario is { } mes)
        {
            consulta = consulta.Where(u => u.DataNascimento.Month == mes);
        }

        var total = await consulta.CountAsync(cancellationToken);
        var itens = await consulta
            .OrderBy(u => u.Id)
            .Skip((pagina - 1) * tamanhoPagina)
            .Take(tamanhoPagina)
            .Select(u => new UsuarioResumoResponse(
                u.Id, u.Nome, u.Sobrenome, u.Email, u.Genero.ToString(),
                u.DataNascimento, u.DataCadastroUtc, u.DataAtualizacaoUtc))
            .ToListAsync(cancellationToken);

        return new PaginacaoResponse<UsuarioResumoResponse>(
            itens, pagina, tamanhoPagina, total,
            (int)Math.Ceiling(total / (double)tamanhoPagina));
    }
}
