using Aniversarios.Application.Comum;
using Aniversarios.Application.Persistencia;
using Aniversarios.Domain.Comum;
using Aniversarios.Domain.Enderecos;
using Aniversarios.Domain.Entidades;
using Microsoft.EntityFrameworkCore;

namespace Aniversarios.Application.Enderecos;

/// <summary>
/// POST /api/v1/usuarios/{usuarioId}/enderecos — adiciona endereço a um usuário
/// existente (404 se o usuário não existe). CONTRATO: novo endereço entra como
/// NÃO principal; o principal atual permanece (invariante RN-03 preservada).
/// </summary>
public sealed class AdicionarEndereco(IAniversariosDbContext db, TimeProvider clock)
{
    public async Task<EnderecoResponse> ExecutarAsync(long usuarioId, EnderecoRequest requisicao, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(requisicao);

        var existeUsuario = await db.Usuarios.AnyAsync(u => u.Id == usuarioId, cancellationToken);
        if (!existeUsuario)
            throw new NaoEncontradoException("Usuário não encontrado.");

        ValidadorEndereco.Validar(requisicao.Cep, requisicao.Logradouro, requisicao.Numero,
            requisicao.Complemento, requisicao.Bairro, requisicao.Cidade, requisicao.Uf);

        var endereco = new Endereco(
            usuarioId,
            ValidadorEndereco.NormalizarCep(requisicao.Cep),
            requisicao.Logradouro,
            requisicao.Numero,
            requisicao.Complemento,
            requisicao.Bairro,
            requisicao.Cidade,
            requisicao.Uf,
            principal: false,
            RelogioLocal.AgoraUtc(clock));

        db.Enderecos.Add(endereco);
        await db.SaveChangesAsync(cancellationToken);

        return EnderecoMapeamento.ParaResponse(endereco);
    }
}
