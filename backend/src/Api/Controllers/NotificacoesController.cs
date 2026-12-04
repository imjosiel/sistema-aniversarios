using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Aniversarios.Api.Middleware;
using Aniversarios.Application.Aniversarios;
using Aniversarios.Application.Comum;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Mvc;

namespace Aniversarios.Api.Controllers;

/// <summary>
/// Histórico paginado e reprocessamento operacional da DLQ (decisão ADR-019).
/// Administrador autenticado é registrado na auditoria da notificação.
/// </summary>
[ApiController]
[Route("api/v1/notificacoes")]
[Produces("application/json")]
public class NotificacoesController(
    ListarNotificacoes listar,
    ReprocessarNotificacaoAniversario reprocessar) : ControllerBase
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

    /// <summary>Reenfileira uma Falha da DLQ como NOVO evento (Outbox na mesma transação).</summary>
    [HttpPost("{id:long}/reprocessar")]
    [ProducesResponseType(typeof(ReprocessarResponse), StatusCodes.Status202Accepted)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Reprocessar(long id, CancellationToken cancellationToken)
    {
        // MapInboundClaims=false: claims JWT preservam os nomes curtos ("sub").
        long? administradorId = long.TryParse(User.FindFirstValue(JwtRegisteredClaimNames.Sub), out var valor)
            ? valor
            : null;

        return Accepted(await reprocessar.ExecutarAsync(
            id, administradorId, cancellationToken, HttpContext.ObterCorrelacaoId()));
    }
}
