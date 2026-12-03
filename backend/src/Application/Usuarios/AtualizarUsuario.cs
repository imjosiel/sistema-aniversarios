using Aniversarios.Application.Comum;
using Aniversarios.Application.Persistencia;
using Aniversarios.Domain.Comum;
using Aniversarios.Domain.Usuarios;
using Microsoft.EntityFrameworkCore;

namespace Aniversarios.Application.Usuarios;

/// <summary>
/// PUT /api/v1/usuarios/{id} — atualiza APENAS dados pessoais (ADR-010);
/// endereços têm endpoints próprios. E-mail duplicado de OUTRO usuário → 409 (RN-01).
/// </summary>
public sealed class AtualizarUsuario(IAniversariosDbContext db, TimeProvider clock)
{
    public async Task<UsuarioResumoResponse> ExecutarAsync(long id, UsuarioAtualizarRequest requisicao, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(requisicao);

        var usuario = await db.Usuarios
            .FirstOrDefaultAsync(u => u.Id == id, cancellationToken)
            ?? throw new NaoEncontradoException("Usuário não encontrado.");

        var genero = ConversorDeGenero.Converter(requisicao.Genero);
        ValidadorUsuario.Validar(requisicao.Nome, requisicao.Sobrenome, requisicao.Email,
            genero, requisicao.DataNascimento, RelogioLocal.DataLocalDeHoje(clock));

        var emailNormalizado = requisicao.Email.Trim().ToUpperInvariant();
        if (await db.Usuarios.AnyAsync(u => u.EmailNormalizado == emailNormalizado && u.Id != id, cancellationToken))
            throw new ConflitoException("E-mail já cadastrado.");

        usuario.AtualizarDadosPessoais(requisicao.Nome, requisicao.Sobrenome, requisicao.Email,
            genero, requisicao.DataNascimento, RelogioLocal.AgoraUtc(clock));

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            throw new ConflitoException("E-mail já cadastrado.");
        }

        return UsuarioMapeamento.ParaResumo(usuario);
    }
}
