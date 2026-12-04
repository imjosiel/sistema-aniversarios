using Aniversarios.Application.Aniversarios;
using Microsoft.AspNetCore.Mvc;

namespace Aniversarios.Api.Controllers;

/// <summary>
/// GET /api/v1/notificacoes — histórico com filtros por status e data de envio (§5).
/// </summary>
[ApiController]
[Route("api/v1/notificacoes")]
[Produces("application/json")]
public class NotificacoesController(ListarNotificacoes listar) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Listar(
        [FromQuery] int pagina = 1,
        [FromQuery] int tamanhoPagina = ListarNotificacoes.TamanhoPaginaPadrao,
        [FromQuery] string? status = null,
        [FromQuery] DateOnly? dataInicio = null,
        [FromQuery] DateOnly? dataFim = null,
        CancellationToken cancellationToken = default)
        => Ok(await listar.ExecutarAsync(pagina, tamanhoPagina, status, dataInicio, dataFim, cancellationToken));
}

/// <summary>
/// POST /api/v1/rotinas/aniversariantes/execucoes — disparo sob demanda para o
/// avaliador testar sem esperar o horário agendado (desafio §3.2). Passa pelo
/// MESMO caso de uso da execução agendada, inclusive pela fila.
/// 202 Accepted com contagens; NÃO aguarda o envio dos e-mails.
/// </summary>
[ApiController]
[Route("api/v1/rotinas/aniversariantes")]
[Produces("application/json")]
public class RotinasController(ExecutarRotinaAniversarios rotina) : ControllerBase
{
    [HttpPost("execucoes")]
    public async Task<IActionResult> Executar([FromBody] ExecutarRotinaRequest? requisicao, CancellationToken cancellationToken)
    {
        var resposta = await rotina.ExecutarAsync(requisicao?.DataReferencia, cancellationToken);
        return Accepted(resposta);
    }
}

/// <summary>Body opcional; sem body = data de hoje em America/Sao_Paulo (RN-05).</summary>
public sealed record ExecutarRotinaRequest(DateOnly? DataReferencia);
