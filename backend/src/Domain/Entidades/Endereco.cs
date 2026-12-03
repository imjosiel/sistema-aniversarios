namespace Aniversarios.Domain.Entidades;

/// <summary>
/// Endereço conforme DATA_MODEL.md §2 (tabela enderecos).
/// Invariantes garantidas no banco (não só aqui): FK em cascata, índice parcial único
/// em (usuario_id) WHERE principal, CHECKs de cep/numero/uf. As regras "todo usuário
/// tem ≥1 endereço" (RN-03) e "não remover o único" (RN-13) são dos casos de uso.
/// </summary>
public class Endereco
{
    public long Id { get; private set; }
    public long UsuarioId { get; private set; }

    /// <summary>8 dígitos, gravado SEM máscara (RN-14); normalização ocorre no caso de uso.</summary>
    public string Cep { get; private set; } = null!;

    public string Logradouro { get; private set; } = null!;

    /// <summary>Obrigatório e somente dígitos (ADR-010).</summary>
    public string Numero { get; private set; } = null!;

    public string? Complemento { get; private set; }
    public string Bairro { get; private set; } = null!;
    public string Cidade { get; private set; } = null!;

    /// <summary>Sigla válida de UF (2 letras) — lista validada pelo caso de uso.</summary>
    public string Uf { get; private set; } = null!;

    /// <summary>Exatamente um principal por usuário (RN-03); troca atômica via caso de uso (RN-04).</summary>
    public bool Principal { get; private set; }

    public DateTime DataCadastroUtc { get; private set; }
    public DateTime DataAtualizacaoUtc { get; private set; }

    public Usuario? Usuario { get; private set; }

    private Endereco() { } // EF Core

    public Endereco(long usuarioId, string cep, string logradouro, string numero,
        string? complemento, string bairro, string cidade, string uf, bool principal, DateTime agoraUtc)
    {
        UsuarioId = usuarioId;
        Cep = cep.Trim();
        Logradouro = logradouro.Trim();
        Numero = numero.Trim();
        Complemento = string.IsNullOrWhiteSpace(complemento) ? null : complemento.Trim();
        Bairro = bairro.Trim();
        Cidade = cidade.Trim();
        Uf = uf.Trim().ToUpperInvariant();
        Principal = principal;
        DataCadastroUtc = agoraUtc;
        DataAtualizacaoUtc = agoraUtc;
    }

    public void DefinirComoPrincipal(DateTime agoraUtc)
    {
        Principal = true;
        DataAtualizacaoUtc = agoraUtc;
    }

    public void RemoverMarcacaoPrincipal(DateTime agoraUtc)
    {
        Principal = false;
        DataAtualizacaoUtc = agoraUtc;
    }

    /// <summary>Atualiza dados do endereço; principal NÃO é alterado aqui (só via PATCH /principal).</summary>
    public void Atualizar(string cep, string logradouro, string numero, string? complemento,
        string bairro, string cidade, string uf, DateTime agoraUtc)
    {
        Cep = cep.Trim();
        Logradouro = logradouro.Trim();
        Numero = numero.Trim();
        Complemento = string.IsNullOrWhiteSpace(complemento) ? null : complemento.Trim();
        Bairro = bairro.Trim();
        Cidade = cidade.Trim();
        Uf = uf.Trim().ToUpperInvariant();
        DataAtualizacaoUtc = agoraUtc;
    }
}
