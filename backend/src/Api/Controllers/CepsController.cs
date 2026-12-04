using Aniversarios.Application.Enderecos;
using Microsoft.AspNetCore.Mvc;

namespace Aniversarios.Api.Controllers;

/// <summary>
/// Proxy para o ViaCEP com cache. Número/complemento não fazem parte da resposta:
/// sempre preenchidos pelo usuário.
/// </summary>
[ApiController]
[Route("api/v1/ceps")]
[Produces("application/json")]
public class CepsController(IConsultaCepServico consulta) : ControllerBase
{
    [HttpGet("{cep}")]
    [ProducesResponseType(typeof(DadosCep), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status502BadGateway)]
    public async Task<IActionResult> Consultar(string cep, CancellationToken cancellationToken)
        => Ok(await consulta.ConsultarAsync(cep, cancellationToken));
}
