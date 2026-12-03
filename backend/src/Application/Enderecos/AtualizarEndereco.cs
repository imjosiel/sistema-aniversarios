using Aniversarios.Application.Comum;
using Aniversarios.Application.Persistencia;
using Aniversarios.Domain.Comum;
using Aniversarios.Domain.Enderecos;
using Microsoft.EntityFrameworkCore;

namespace Aniversarios.Application.Enderecos;

/// <summary>
/// PUT /api/v1/usuarios/{usuarioId}/enderecos/{enderecoId} — atualiza dados do
/// endereço. O vínculo (endereço PERTENCE ao usuário da rota) é validado na query
/// (anti-IDOR, SECURITY.md §2). O campo principal NÃO muda aqui (só PATCH /principal).
/// </summary>
public sealed class AtualizarEndereco(IAniversariosDbContext db, TimeProvider clock)
{
    public async Task<EnderecoResponse> ExecutarAsync(long usuarioId, long enderecoId, EnderecoRequest requisicao, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(requisicao);

        var endereco = await db.Enderecos
            .FirstOrDefaultAsync(e => e.Id == enderecoId && e.UsuarioId == usuarioId, cancellationToken)
            ?? throw new NaoEncontradoException("Endereço não encontrado para este usuário.");

        ValidadorEndereco.Validar(requisicao.Cep, requisicao.Logradouro, requisicao.Numero,
            requisicao.Complemento, requisicao.Bairro, requisicao.Cidade, requisicao.Uf);

        endereco.Atualizar(
            ValidadorEndereco.NormalizarCep(requisicao.Cep),
            requisicao.Logradouro,
            requisicao.Numero,
            requisicao.Complemento,
            requisicao.Bairro,
            requisicao.Cidade,
            requisicao.Uf,
            RelogioLocal.AgoraUtc(clock));

        await db.SaveChangesAsync(cancellationToken);
        return EnderecoMapeamento.ParaResponse(endereco);
    }
}
