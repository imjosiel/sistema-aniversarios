using Aniversarios.Api.Middleware;
using Aniversarios.Application.Aniversarios;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace Aniversarios.Api.Controllers;

/// <summary>
/// Disparo sob demanda pelo MESMO caso de uso da execução agendada, inclusive pela
/// fila. Retorna 202 sem aguardar o envio dos e-mails.
/// </summary>
[ApiController]
[Route("api/v1/rotinas/aniversariantes")]
[Produces("application/json")]
public class RotinasController(ExecutarRotinaAniversarios rotina) : ControllerBase
{
    [HttpPost("execucoes")]
    [EnableRateLimiting("rotina-manual")]
    [ProducesResponseType(typeof(RotinaExecutadaResponse), StatusCodes.Status202Accepted)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status413PayloadTooLarge)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status429TooManyRequests)]
    public async Task<IActionResult> Executar([FromBody] ExecutarRotinaRequest? requisicao, CancellationToken cancellationToken)
    {
        var resposta = await rotina.ExecutarAsync(
            requisicao?.DataReferencia, cancellationToken, HttpContext.ObterCorrelacaoId());
        return Accepted(resposta);
    }
}

/// <summary>Body opcional; sem body = data de hoje em America/Sao_Paulo (RN-05).</summary>
public sealed record ExecutarRotinaRequest(DateOnly? DataReferencia);
