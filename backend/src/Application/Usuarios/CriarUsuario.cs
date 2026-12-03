using Aniversarios.Application.Comum;
using Aniversarios.Application.Enderecos;
using Aniversarios.Application.Persistencia;
using Aniversarios.Domain.Comum;
using Aniversarios.Domain.Enderecos;
using Aniversarios.Domain.Entidades;
using Aniversarios.Domain.Usuarios;
using Microsoft.EntityFrameworkCore;

namespace Aniversarios.Application.Usuarios;

/// <summary>
/// POST /api/v1/usuarios — cria usuário COM ao menos um endereço (RN-03).
/// Fluxo (ARCHITECTURE.md §3.1): valida → checa e-mail (RN-01) → constrói agregado
/// com política do principal → persiste em UMA transação → 201.
/// Concorrência: a unique do banco é a última defesa; DbUpdateException vira 409
/// (janela entre o AnyAsync e o SaveChanges em duas execuções simultâneas).
/// </summary>
public sealed class CriarUsuario(IAniversariosDbContext db, TimeProvider clock)
{
    public async Task<UsuarioResponse> ExecutarAsync(UsuarioCriarRequest requisicao, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(requisicao);

        var genero = ConversorDeGenero.Converter(requisicao.Genero);
        ValidadorUsuario.Validar(requisicao.Nome, requisicao.Sobrenome, requisicao.Email,
            genero, requisicao.DataNascimento, RelogioLocal.DataLocalDeHoje(clock));

        var agoraUtc = RelogioLocal.AgoraUtc(clock);

        if (requisicao.Enderecos is null || requisicao.Enderecos.Count == 0)
            throw new ErroValidacaoException(new Dictionary<string, string[]>
            {
                ["enderecos"] = ["Informe ao menos um endereço."],
            });

        var usuario = new Usuario(requisicao.Nome, requisicao.Sobrenome, requisicao.Email,
            genero, requisicao.DataNascimento, agoraUtc);

        for (var i = 0; i < requisicao.Enderecos.Count; i++)
        {
            var requisicaoEndereco = requisicao.Enderecos[i];
            ValidarEnderecoReindexado(requisicaoEndereco, i);

            usuario.Enderecos.Add(new Endereco(
                usuarioId: 0, // EF preenche a FK ao inserir o agregado
                cep: ValidadorEndereco.NormalizarCep(requisicaoEndereco.Cep),
                logradouro: requisicaoEndereco.Logradouro,
                numero: requisicaoEndereco.Numero,
                complemento: requisicaoEndereco.Complemento,
                bairro: requisicaoEndereco.Bairro,
                cidade: requisicaoEndereco.Cidade,
                uf: requisicaoEndereco.Uf,
                principal: requisicaoEndereco.Principal,
                agoraUtc: agoraUtc));
        }

        PoliticasDeEndereco.GarantirPrincipalAoCriar([.. usuario.Enderecos], agoraUtc);

        var emailNormalizado = requisicao.Email.Trim().ToUpperInvariant();
        if (await db.Usuarios.AnyAsync(u => u.EmailNormalizado == emailNormalizado, cancellationToken))
            throw new ConflitoException("E-mail já cadastrado.");

        db.Usuarios.Add(usuario);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            // Perda da corrida na unique (case-insensitive) do e-mail.
            throw new ConflitoException("E-mail já cadastrado.");
        }

        return UsuarioMapeamento.ParaResponse(usuario);
    }

    /// <summary>Re-chaveia erros do endereço como "enderecos[i].campo" (contrato com o frontend).</summary>
    private static void ValidarEnderecoReindexado(EnderecoRequest endereco, int indice)
    {
        try
        {
            ValidadorEndereco.Validar(endereco.Cep, endereco.Logradouro, endereco.Numero,
                endereco.Complemento, endereco.Bairro, endereco.Cidade, endereco.Uf);
        }
        catch (ErroValidacaoException ex)
        {
            var remapeado = ex.Erros.ToDictionary(
                kv => $"enderecos[{indice}].{kv.Key}",
                kv => kv.Value);
            throw new ErroValidacaoException(remapeado);
        }
    }
}
