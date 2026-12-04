using Aniversarios.Application.Aniversarios;
using Aniversarios.Application.Comum;
using Microsoft.AspNetCore.Mvc;

namespace Aniversarios.Api.Controllers;

/// <summary>
/// GET /api/v1/mensagens-mortas — histórico paginado das mensagens descartadas
/// pelo consumer (schema inválido ou erro inesperado), para administradores
/// autenticados. Autenticação pela política fallback (JWT obrigatório por padrão).
/// Sem PII além do necessário: o payload é exposto truncado.
/// </summary>
[ApiController]
[Route("api/v1/mensagens-mortas")]
[Produces("application/json")]
public class MensagensMortasController(ListarMensagensMortas listar) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType(typeof(PaginacaoResponse<MensagemMortaResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Listar(
        [FromQuery] int pagina = 1,
        [FromQuery] int tamanhoPagina = ListarMensagensMortas.TamanhoPaginaPadrao,
        CancellationToken cancellationToken = default)
        => Ok(await listar.ExecutarAsync(pagina, tamanhoPagina, cancellationToken));
}
