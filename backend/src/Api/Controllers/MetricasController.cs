using Aniversarios.Application.Aniversarios;
using Microsoft.AspNetCore.Mvc;

namespace Aniversarios.Api.Controllers;

/// <summary>
/// GET /api/v1/metricas — indicadores operacionais (OPERATIONS.md §4), somente
/// para administradores autenticados. Nenhum dado pessoal é exposto.
/// </summary>
[ApiController]
[Route("api/v1/metricas")]
[Produces("application/json")]
public class MetricasController(ObterMetricas metricas) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType(typeof(MetricasResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status502BadGateway)]
    public async Task<IActionResult> Obter(CancellationToken cancellationToken)
        => Ok(await metricas.ExecutarAsync(cancellationToken));
}
