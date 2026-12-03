namespace Aniversarios.Application.Enderecos;

/// <summary>
/// Dados de endereço para preenchimento automático — contrato do
/// GET /api/v1/ceps/{cep} (API_CONTRACT.md §3). Número e complemento NUNCA vêm
/// daqui: o usuário sempre os preenche (desafio §3.2).
/// Campos podem vir vazios (CEPs rurais) — o frontend trata como "preencher manualmente".
/// </summary>
public sealed record DadosCep(
    string Cep,
    string Logradouro,
    string Complemento,
    string Bairro,
    string Cidade,
    string Uf);

/// <summary>
/// Abstração da consulta de CEP (ADR-007/ADR-012). Implementação: proxy ViaCEP com
/// cache em memória (Infrastructure). Exceções de contrato:
/// ErroValidacaoException (formato) · NaoEncontradoException (CEP inexistente) ·
/// ServicoIndisponivelException (falha/timeout/JSON inválido → 502).
/// </summary>
public interface IConsultaCepServico
{
    Task<DadosCep> ConsultarAsync(string cep, CancellationToken cancellationToken);
}
