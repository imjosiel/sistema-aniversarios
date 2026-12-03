using Aniversarios.Domain.Entidades;

namespace Aniversarios.Application.Enderecos;

/// <summary>
/// Contratos HTTP de endereços (API_CONTRACT.md §2). O principal NÃO vem no
/// AtualizarEnderecoRequest: troca de principal só via PATCH /principal (atômica).
/// </summary>
public sealed record EnderecoRequest(
    string Cep,
    string Logradouro,
    string Numero,
    string? Complemento,
    string Bairro,
    string Cidade,
    string Uf,
    bool Principal);

public sealed record EnderecoResponse(
    long Id,
    string Cep,
    string Logradouro,
    string Numero,
    string? Complemento,
    string Bairro,
    string Cidade,
    string Uf,
    bool Principal,
    DateTime DataCadastroUtc,
    DateTime DataAtualizacaoUtc);

public static class EnderecoMapeamento
{
    public static EnderecoResponse ParaResponse(Endereco e) => new(
        e.Id, e.Cep, e.Logradouro, e.Numero, e.Complemento,
        e.Bairro, e.Cidade, e.Uf, e.Principal,
        e.DataCadastroUtc, e.DataAtualizacaoUtc);
}
