using Aniversarios.Application.Persistencia;
using Aniversarios.Domain.Entidades;
using Microsoft.EntityFrameworkCore;

namespace Aniversarios.Application.Aniversarios;

/// <summary>
/// Seleção dos aniversariantes do dia DIRETO NO BANCO (desafio §5.1) — nunca
/// carregar todos os usuários em memória. Inclui a regra RN-06 (nascidos em 29/02
/// em ano não bissexto casam com 28/02) como condição OR na própria consulta.
/// </summary>
public static class BuscarAniversariantes
{
    public static Task<List<Usuario>> ConsultarAsync(IAniversariosDbContext db, DateOnly dataReferencia, CancellationToken cancellationToken)
    {
        var anoNaoBissexto = !DateTime.IsLeapYear(dataReferencia.Year);

        return db.Usuarios
            .AsNoTracking()
            .Where(u =>
                (u.DataNascimento.Month == dataReferencia.Month && u.DataNascimento.Day == dataReferencia.Day)
                || (anoNaoBissexto
                    && u.DataNascimento.Month == 2 && u.DataNascimento.Day == 29
                    && dataReferencia.Month == 2 && dataReferencia.Day == 28))
            .OrderBy(u => u.Id)
            .ToListAsync(cancellationToken);
    }
}
