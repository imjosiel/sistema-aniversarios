using Aniversarios.Application.Persistencia;
using Aniversarios.Domain.Comum;
using Microsoft.EntityFrameworkCore;

namespace Aniversarios.Application.Auth;

/// <summary>Abstração de hash/verificação de senha (BCrypt na Infrastructure).</summary>
public interface IVerificadorSenha
{
    string GerarHash(string senha);
    bool Verificar(string senha, string hash);
}

/// <summary>Emissão do token de acesso (JWT implementado na Api).</summary>
public interface IGeradorTokenAcesso
{
    TokenAcesso Gerar(long administradorId, string email);
}

/// <summary>Token emitido; expiração em UTC para o cliente exibir/adicionar header.</summary>
public sealed record TokenAcesso(string Valor, DateTime ExpiraEmUtc);

public sealed record LoginRequest(string Email, string Senha);

public sealed record LoginResponse(string Token, DateTime ExpiraEmUtc);

/// <summary>
/// POST /api/v1/auth/login (diferencial JWT §9.2). Falha de credenciais lança
/// AutenticacaoException → 401 GENÉRICO, sem revelar qual campo está errado
/// (anti-enumeração). Campos ausentes → 400 por campo.
/// </summary>
public sealed class AutenticarAdministrador(
    IAniversariosDbContext db,
    IVerificadorSenha verificadorSenha,
    IGeradorTokenAcesso geradorToken)
{
    public async Task<LoginResponse> ExecutarAsync(LoginRequest requisicao, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(requisicao);

        var erros = new Dictionary<string, string[]>();
        if (string.IsNullOrWhiteSpace(requisicao.Email))
            erros["email"] = ["Informe o e-mail."];
        if (string.IsNullOrWhiteSpace(requisicao.Senha))
            erros["senha"] = ["Informe a senha."];
        if (erros.Count > 0)
            throw new ErroValidacaoException(erros);

        var emailNormalizado = requisicao.Email.Trim().ToUpperInvariant();
        var administrador = await db.Administradores
            .AsNoTracking()
            .SingleOrDefaultAsync(a => a.EmailNormalizado == emailNormalizado, cancellationToken);

        if (administrador is null || !verificadorSenha.Verificar(requisicao.Senha, administrador.SenhaHash))
            throw new AutenticacaoException();

        var token = geradorToken.Gerar(administrador.Id, administrador.Email);
        return new(token.Valor, token.ExpiraEmUtc);
    }
}
