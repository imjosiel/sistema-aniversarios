namespace Aniversarios.Api.Middleware;

/// <summary>
/// Correlation ID Ponta a ponta (OPERATIONS.md §4): reaproveita o header do cliente,
/// ou gera um GUID. Fica em HttpContext.Items e é devolvido em X-Correlation-Id e
/// no ProblemDetails, permitindo ligar a requisição HTTP à mensagem RabbitMQ/consumer.
/// </summary>
public sealed class CorrelacaoMiddleware(RequestDelegate proximo)
{
    public const string Cabecalho = "X-Correlation-Id";

    public async Task InvokeAsync(HttpContext contexto)
    {
        var recebido = contexto.Request.Headers[Cabecalho].ToString().Trim();
        // Qualquer valor opaco é válido; limita o tamanho e aceita GUIDs ou IDs de teste.
        var correlacao = recebido.Length is > 0 and <= 128 ? recebido : Guid.NewGuid().ToString();

        contexto.Items[CorrelacaoHttp.Chave] = correlacao;
        contexto.Response.OnStarting(() =>
        {
            contexto.Response.Headers[Cabecalho] = correlacao;
            return Task.CompletedTask;
        });

        await proximo(contexto);
    }
}

public static class CorrelacaoHttp
{
    public const string Chave = "correlacaoId";

    public static string? ObterCorrelacaoId(this HttpContext contexto) =>
        contexto.Items.TryGetValue(Chave, out var valor) ? valor as string : null;
}
