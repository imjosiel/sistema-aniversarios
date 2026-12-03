using Aniversarios.Application.Enderecos;
using Microsoft.AspNetCore.Mvc;

namespace Aniversarios.Api.Controllers;

/// <summary>
/// GET /api/v1/ceps/{cep} — proxy para o ViaCEP com cache (diferencial do desafio).
/// Contrato: 200 encontrado · 400 formato · 404 inexistente · 502 indisponível.
/// Número/complemento não fazem parte da resposta: sempre preenchidos pelo usuário.
/// </summary>
[ApiController]
[Route("api/v1/ceps")]
[Produces("application/json")]
public class CepsController(IConsultaCepServico consulta) : ControllerBase
{
    [HttpGet("{cep}")]
    public async Task<IActionResult> Consultar(string cep, CancellationToken cancellationToken)
        => Ok(await consulta.ConsultarAsync(cep, cancellationToken));
}
