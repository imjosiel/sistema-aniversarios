using Aniversarios.Application.Aniversarios;
using Microsoft.AspNetCore.Mvc;

namespace Aniversarios.Api.Controllers;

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
