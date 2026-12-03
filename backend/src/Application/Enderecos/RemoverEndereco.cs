using Aniversarios.Application.Comum;
using Aniversarios.Application.Persistencia;
using Aniversarios.Domain.Comum;
using Aniversarios.Domain.Enderecos;
using Microsoft.EntityFrameworkCore;

namespace Aniversarios.Application.Enderecos;

/// <summary>
/// DELETE /api/v1/usuarios/{usuarioId}/enderecos/{enderecoId} — RN-13: remover o
/// ÚNICO endereço é proibido (422). Remover o PRINCIPAL promove o mais antigo
/// restante na MESMA transação (decisão aprovada).
/// </summary>
public sealed class RemoverEndereco(IAniversariosDbContext db, TimeProvider clock)
{
    public async Task ExecutarAsync(long usuarioId, long enderecoId, CancellationToken cancellationToken)
    {
        var usuario = await db.Usuarios
            .Include(u => u.Enderecos)
            .FirstOrDefaultAsync(u => u.Id == usuarioId, cancellationToken)
            ?? throw new NaoEncontradoException("Usuário não encontrado.");

        var endereco = usuario.Enderecos.FirstOrDefault(e => e.Id == enderecoId)
            ?? throw new NaoEncontradoException("Endereço não encontrado para este usuário.");

        PoliticasDeEndereco.AoRemover(usuario, endereco, RelogioLocal.AgoraUtc(clock));

        db.Enderecos.Remove(endereco);
        await db.SaveChangesAsync(cancellationToken);
    }
}
