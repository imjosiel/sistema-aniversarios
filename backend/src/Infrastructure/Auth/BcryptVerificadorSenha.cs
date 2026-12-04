using Aniversarios.Application.Auth;

namespace Aniversarios.Infrastructure.Auth;

/// <summary>
/// Hash de senha com BCrypt (BCrypt.Net-Next). O hash embute o salt; custo padrão
/// (work factor 11) é aceitável para login administrativo com rate limit.
/// </summary>
public sealed class BcryptVerificadorSenha : IVerificadorSenha
{
    public string GerarHash(string senha) => BCrypt.Net.BCrypt.HashPassword(senha);

    public bool Verificar(string senha, string hash) => BCrypt.Net.BCrypt.Verify(senha, hash);
}
