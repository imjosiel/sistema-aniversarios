using Aniversarios.Domain.Comum;

namespace Aniversarios.Domain.Entidades;

/// <summary>
/// Usuário conforme DATA_MODEL.md §1 (tabela usuarios).
/// Id é long gerado pelo banco (ADR-010). Invariantes críticas ficam em constraints
/// do PostgreSQL (índice único em email_normalizado), não apenas no código.
/// Validações de formato/idade entram nos casos de uso (Fase 2, TDD).
/// </summary>
public class Usuario
{
    public long Id { get; private set; }
    public string Nome { get; private set; } = null!;
    public string Sobrenome { get; private set; } = null!;

    /// <summary>E-mail como informado (após trim).</summary>
    public string Email { get; private set; } = null!;

    /// <summary>E-mail normalizado (trim + maiúsculas) — chave de unicidade case-insensitive (RN-01).</summary>
    public string EmailNormalizado { get; private set; } = null!;

    public Genero Genero { get; private set; }

    /// <summary>Data de nascimento local (sem fuso). Validações: não futura, idade mínima 16 (RN-11).</summary>
    public DateOnly DataNascimento { get; private set; }

    public DateTime DataCadastroUtc { get; private set; }
    public DateTime DataAtualizacaoUtc { get; private set; }

    public ICollection<Endereco> Enderecos { get; private set; } = new List<Endereco>();

    private Usuario() { } // EF Core

    public Usuario(string nome, string sobrenome, string email, Genero genero, DateOnly dataNascimento, DateTime agoraUtc)
    {
        Nome = nome.Trim();
        Sobrenome = sobrenome.Trim();
        Email = email.Trim();
        EmailNormalizado = Email.ToUpperInvariant();
        Genero = genero;
        DataNascimento = dataNascimento;
        DataCadastroUtc = agoraUtc;
        DataAtualizacaoUtc = agoraUtc;
    }

    /// <summary>Atualiza apenas dados pessoais (PUT /usuarios — endereços têm endpoints próprios).</summary>
    public void AtualizarDadosPessoais(string nome, string sobrenome, string email, Genero genero, DateOnly dataNascimento, DateTime agoraUtc)
    {
        Nome = nome.Trim();
        Sobrenome = sobrenome.Trim();
        Email = email.Trim();
        EmailNormalizado = Email.ToUpperInvariant();
        Genero = genero;
        DataNascimento = dataNascimento;
        DataAtualizacaoUtc = agoraUtc;
    }

    public string NomeCompleto => $"{Nome} {Sobrenome}".Trim();
}
