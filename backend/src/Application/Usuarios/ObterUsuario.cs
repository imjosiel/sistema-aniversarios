using Aniversarios.Application.Persistencia;
using Aniversarios.Domain.Comum;
using Microsoft.EntityFrameworkCore;

namespace Aniversarios.Application.Usuarios;

/// <summary>GET /api/v1/usuarios/{id} — usuário com endereços; 404 quando ausente.</summary>
public sealed class ObterUsuario(IAniversariosDbContext db)
{
    public async Task<UsuarioResponse> ExecutarAsync(long id, CancellationToken cancellationToken)
    {
        var usuario = await db.Usuarios
            .AsNoTracking()
            .Include(u => u.Enderecos)
            .FirstOrDefaultAsync(u => u.Id == id, cancellationToken)
            ?? throw new NaoEncontradoException("Usuário não encontrado.");

        return UsuarioMapeamento.ParaResponse(usuario);
    }
}
