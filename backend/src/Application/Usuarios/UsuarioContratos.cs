using Aniversarios.Application.Enderecos;
using Aniversarios.Domain.Entidades;

namespace Aniversarios.Application.Usuarios;

/// <summary>
/// Contratos HTTP de usuários (API_CONTRACT.md §1). DTOs explícitos — entidades
/// de domínio NUNCA vazam para a API (AGENTS.md §3; SECURITY.md §2 anti-mass-assignment).
/// </summary>
public sealed record UsuarioCriarRequest(
    string Nome,
    string Sobrenome,
    string Email,
    string Genero,
    DateOnly DataNascimento,
    IReadOnlyList<EnderecoRequest> Enderecos);

public sealed record UsuarioAtualizarRequest(
    string Nome,
    string Sobrenome,
    string Email,
    string Genero,
    DateOnly DataNascimento);

public sealed record UsuarioResumoResponse(
    long Id,
    string Nome,
    string Sobrenome,
    string Email,
    string Genero,
    DateOnly DataNascimento,
    DateTime DataCadastroUtc,
    DateTime DataAtualizacaoUtc);

public sealed record UsuarioResponse(
    long Id,
    string Nome,
    string Sobrenome,
    string Email,
    string Genero,
    DateOnly DataNascimento,
    DateTime DataCadastroUtc,
    DateTime DataAtualizacaoUtc,
    IReadOnlyList<EnderecoResponse> Enderecos);

public static class UsuarioMapeamento
{
    public static UsuarioResumoResponse ParaResumo(Usuario u) => new(
        u.Id, u.Nome, u.Sobrenome, u.Email, u.Genero.ToString(),
        u.DataNascimento, u.DataCadastroUtc, u.DataAtualizacaoUtc);

    public static UsuarioResponse ParaResponse(Usuario u) => new(
        u.Id, u.Nome, u.Sobrenome, u.Email, u.Genero.ToString(),
        u.DataNascimento, u.DataCadastroUtc, u.DataAtualizacaoUtc,
        [.. u.Enderecos.Select(Enderecos.EnderecoMapeamento.ParaResponse)
                        .OrderByDescending(e => e.Principal)
                        .ThenBy(e => e.Id)]);
}
