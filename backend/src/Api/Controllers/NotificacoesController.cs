using Aniversarios.Application.Aniversarios;
using Aniversarios.Application.Comum;
using Microsoft.AspNetCore.Mvc;

namespace Aniversarios.Api.Controllers;

/// <summary>Histórico paginado com filtros por status e data UTC de envio.</summary>
[ApiController]
[Route("api/v1/notificacoes")]
[Produces("application/json")]
public class NotificacoesController(ListarNotificacoes listar) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType(typeof(PaginacaoResponse<NotificacaoResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Listar(
        [FromQuery] int pagina = 1,
        [FromQuery] int tamanhoPagina = ListarNotificacoes.TamanhoPaginaPadrao,
        [FromQuery] string? status = null,
        [FromQuery] DateOnly? dataInicio = null,
        [FromQuery] DateOnly? dataFim = null,
        CancellationToken cancellationToken = default)
        => Ok(await listar.ExecutarAsync(pagina, tamanhoPagina, status, dataInicio, dataFim, cancellationToken));
}
