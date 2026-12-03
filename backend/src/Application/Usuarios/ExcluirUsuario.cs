using Aniversarios.Application.Persistencia;
using Aniversarios.Domain.Comum;
using Microsoft.EntityFrameworkCore;

namespace Aniversarios.Application.Usuarios;

/// <summary>
/// DELETE /api/v1/usuarios/{id} — remove o usuário; endereços e notificações caem
/// por CASCADE no banco (RN-15, decisão aprovada). 204 no sucesso.
/// </summary>
public sealed class ExcluirUsuario(IAniversariosDbContext db)
{
    public async Task ExecutarAsync(long id, CancellationToken cancellationToken)
    {
        var usuario = await db.Usuarios
            .FirstOrDefaultAsync(u => u.Id == id, cancellationToken)
            ?? throw new NaoEncontradoException("Usuário não encontrado.");

        db.Usuarios.Remove(usuario);
        await db.SaveChangesAsync(cancellationToken);
    }
}
