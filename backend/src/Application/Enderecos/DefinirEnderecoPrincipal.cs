using Aniversarios.Application.Comum;
using Aniversarios.Application.Persistencia;
using Aniversarios.Domain.Comum;
using Aniversarios.Domain.Enderecos;
using Microsoft.EntityFrameworkCore;

namespace Aniversarios.Application.Enderecos;

/// <summary>
/// PATCH /api/v1/usuarios/{usuarioId}/enderecos/{enderecoId}/principal — troca ATÔMICA
/// (RN-04): desmarca o anterior e marca o alvo num ÚNICO SaveChanges (uma transação).
/// Idempotente: alvo já principal → 200 sem alteração.
/// </summary>
public sealed class DefinirEnderecoPrincipal(IAniversariosDbContext db, TimeProvider clock)
{
    public async Task<EnderecoResponse> ExecutarAsync(long usuarioId, long enderecoId, CancellationToken cancellationToken)
    {
        var usuario = await db.Usuarios
            .Include(u => u.Enderecos)
            .FirstOrDefaultAsync(u => u.Id == usuarioId, cancellationToken)
            ?? throw new NaoEncontradoException("Usuário não encontrado.");

        var alvo = usuario.Enderecos.FirstOrDefault(e => e.Id == enderecoId)
            ?? throw new NaoEncontradoException("Endereço não encontrado para este usuário.");

        if (!alvo.Principal)
        {
            PoliticasDeEndereco.TrocarPrincipal(usuario, alvo, RelogioLocal.AgoraUtc(clock));
            await db.SaveChangesAsync(cancellationToken);
        }

        return EnderecoMapeamento.ParaResponse(alvo);
    }
}
