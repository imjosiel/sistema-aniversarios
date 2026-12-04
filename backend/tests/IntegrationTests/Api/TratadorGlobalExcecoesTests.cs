using System.Text.Json;
using Aniversarios.Api.Middleware;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace Aniversarios.IntegrationTests.Api;

public class TratadorGlobalExcecoesTests
{
    [Fact]
    public async Task PayloadMaiorQueOLimite_Mantem413ProblemDetailsSemDetalheInterno()
    {
        var contexto = new DefaultHttpContext();
        contexto.Response.Body = new MemoryStream();
        var tratador = new TratadorGlobalExcecoes(NullLogger<TratadorGlobalExcecoes>.Instance);
        var excecao = new BadHttpRequestException("Request body too large.", StatusCodes.Status413PayloadTooLarge);

        var tratado = await tratador.TryHandleAsync(contexto, excecao, CancellationToken.None);

        Assert.True(tratado);
        Assert.Equal(StatusCodes.Status413PayloadTooLarge, contexto.Response.StatusCode);
        Assert.Equal("application/problem+json; charset=utf-8", contexto.Response.ContentType);
        contexto.Response.Body.Position = 0;
        var problema = await JsonDocument.ParseAsync(contexto.Response.Body);
        Assert.Equal("Payload maior que o permitido.", problema.RootElement.GetProperty("title").GetString());
        Assert.False(problema.RootElement.TryGetProperty("detail", out var detalhe)
            && !string.IsNullOrWhiteSpace(detalhe.GetString()));
    }
}
