using Aniversarios.Domain.Comum;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace Aniversarios.Api.Middleware;

/// <summary>
/// Contrato de erros único da API (API_CONTRACT.md §1, desafio §3.4):
/// Problema em formato Problem Details (RFC 9457), mensagens em português,
/// erros de validação por campo, NUNCA stack trace/SQL/detalhes internos (500 genérico).
/// </summary>
public sealed class TratadorGlobalExcecoes(ILogger<TratadorGlobalExcecoes> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        var (status, titulo, errosPorCampo) = exception switch
        {
            ErroValidacaoException v => (StatusCodes.Status400BadRequest,
                "Dados de entrada inválidos.", (IReadOnlyDictionary<string, string[]>?)v.Erros),
            NaoEncontradoException => (StatusCodes.Status404NotFound,
                "Recurso não encontrado.", null),
            ConflitoException => (StatusCodes.Status409Conflict,
                "Conflito com o estado atual do recurso.", null),
            RegraNegocioException => (StatusCodes.Status422UnprocessableEntity,
                "Regra de negócio violada.", null),
            ServicoIndisponivelException => (StatusCodes.Status502BadGateway,
                "Serviço externo indisponível.", null),
            _ => (StatusCodes.Status500InternalServerError,
                "Erro interno inesperado.", null)
        };

        if (status == StatusCodes.Status500InternalServerError)
        {
            // Detalhes apenas no log (desafio §3.4), nunca na resposta.
            logger.LogError(exception, "Erro não tratado em {Metodo} {Caminho}",
                httpContext.Request.Method, httpContext.Request.Path);
        }

        httpContext.Response.StatusCode = status;

        var problema = new ProblemDetails
        {
            Status = status,
            Title = titulo,
            // Motivo legível para o frontend exibir em toast/feedback (404/409/422).
            Detail = exception switch
            {
                NaoEncontradoException n => n.Message,
                ConflitoException c => c.Message,
                RegraNegocioException r => r.Message,
                _ => null,
            },
            Instance = httpContext.Request.Path,
        };
        problema.Extensions["traceId"] = httpContext.TraceIdentifier;
        if (errosPorCampo is { Count: > 0 })
        {
            problema.Extensions["errors"] = errosPorCampo;
        }

        await httpContext.Response.WriteAsJsonAsync(problema, cancellationToken);
        return true;
    }
}
