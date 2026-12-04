namespace Aniversarios.Domain.Entidades;

/// <summary>
/// Conta de acesso à API (diferencial JWT §9.2). NÃO é o usuário do domínio de
/// aniversários — credenciais são separadas (email_normalizado único no banco).
/// A senha é armazenada apenas como HASH (BCrypt na infraestrutura).
/// </summary>
public class Administrador
{
    public long Id { get; private set; }
    public string Email { get; private set; } = null!;

    /// <summary>E-mail normalizado (trim + maiúsculas) — chave de unicidade.</summary>
    public string EmailNormalizado { get; private set; } = null!;

    /// <summary>Hash BCrypt; a senha em claro NUNCA é persistida nem logada.</summary>
    public string SenhaHash { get; private set; } = null!;

    public DateTime DataCriacaoUtc { get; private set; }
    public DateTime DataAtualizacaoUtc { get; private set; }

    private Administrador() { } // EF Core

    public Administrador(string email, string senhaHash, DateTime agoraUtc)
    {
        Email = email.Trim();
        EmailNormalizado = Email.ToUpperInvariant();
        SenhaHash = senhaHash;
        DataCriacaoUtc = agoraUtc;
        DataAtualizacaoUtc = agoraUtc;
    }

    public void AtualizarSenha(string senhaHash, DateTime agoraUtc)
    {
        SenhaHash = senhaHash;
        DataAtualizacaoUtc = agoraUtc;
    }
}
