using System.Net;
using System.Text;
using Aniversarios.Domain.Comum;
using Aniversarios.Infrastructure.Enderecos;
using Microsoft.Extensions.Caching.Memory;
using Xunit;

namespace Aniversarios.UnitTests.Enderecos;

/// <summary>
/// TDD Fase 3 — serviço de consulta ViaCEP (cache + mapeamento de falhas, RN-10).
/// Testa a pilha completa MENOS a rede: ViaCepCliente real + HttpMessageHandler stub.
/// </summary>
public class ViaCepConsultaServicoTests
{
    private sealed class HandlerStub(Func<HttpRequestMessage, HttpResponseMessage> responder) : HttpMessageHandler
    {
        public int Chamadas { get; private set; }
        public string? UltimoCaminho { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Chamadas++;
            UltimoCaminho = request.RequestUri?.AbsolutePath;
            return Task.FromResult(responder(request));
        }
    }

    private static HttpResponseMessage RespostaJson(HttpStatusCode status, string json) =>
        new(status) { Content = new StringContent(json, Encoding.UTF8, "application/json") };

    private static readonly string JsonSucesso =
        """{"cep":"01001-000","logradouro":"Praça da Sé","complemento":"lado ímpar","bairro":"Sé","localidade":"São Paulo","uf":"SP","ibge":"3550308","erro":false}""";

    private static ViaCepConsultaServico CriarServico(Func<HttpRequestMessage, HttpResponseMessage> responder, out HandlerStub handler)
    {
        handler = new HandlerStub(responder);
        var cliente = new ViaCepCliente(new HttpClient(handler)
        {
            BaseAddress = new Uri("https://viacep.teste.local/"), // GetAsync usa caminho relativo
        });
        return new ViaCepConsultaServico(new MemoryCache(new MemoryCacheOptions()), cliente, new ViaCepOpcoes());
    }

    [Fact]
    public async Task Sucesso_MapeiaLocalidadeParaCidade()
    {
        var servico = CriarServico(_ => RespostaJson(HttpStatusCode.OK, JsonSucesso), out _);

        var dados = await servico.ConsultarAsync("01001000", CancellationToken.None);

        Assert.Equal("01001000", dados.Cep);
        Assert.Equal("Praça da Sé", dados.Logradouro);
        Assert.Equal("Sé", dados.Bairro);
        Assert.Equal("São Paulo", dados.Cidade);
        Assert.Equal("SP", dados.Uf);
    }

    [Fact]
    public async Task CepComMascara_EhNormalizadoAntesDeChamar()
    {
        var servico = CriarServico(_ => RespostaJson(HttpStatusCode.OK, JsonSucesso), out var handler);

        await servico.ConsultarAsync("01001-000", CancellationToken.None);

        Assert.Contains("01001000", handler.UltimoCaminho);
    }

    [Fact]
    public async Task CepComMenosDe8Digitos_ErroValidacaoSemChamarHttp()
    {
        var servico = CriarServico(_ => throw new InvalidOperationException("não deveria chamar HTTP"), out var handler);

        var ex = await Assert.ThrowsAsync<ErroValidacaoException>(
            () => servico.ConsultarAsync("0100100", CancellationToken.None));

        Assert.Contains("cep", ex.Erros.Keys);
        Assert.Equal(0, handler.Chamadas);
    }

    [Fact]
    public async Task CorpoComErroTrue_RetornaNaoEncontrado()
    {
        var servico = CriarServico(_ => RespostaJson(HttpStatusCode.OK,
            """{"erro":true}"""), out _);

        var ex = await Assert.ThrowsAsync<NaoEncontradoException>(
            () => servico.ConsultarAsync("99999999", CancellationToken.None));

        Assert.Equal("CEP não encontrado.", ex.Message);
    }

    [Fact]
    public async Task ErroTrueComoString_TambemEhNaoEncontrado()
    {
        // ViaCEP historicamente retornou "erro":"true" (string) em alguns períodos.
        var servico = CriarServico(_ => RespostaJson(HttpStatusCode.OK,
            """{"erro":"true"}"""), out _);

        await Assert.ThrowsAsync<NaoEncontradoException>(
            () => servico.ConsultarAsync("99999999", CancellationToken.None));
    }

    [Fact]
    public async Task Http404_RetornaNaoEncontrado()
    {
        var servico = CriarServico(_ => RespostaJson(HttpStatusCode.NotFound, "{}"), out _);

        await Assert.ThrowsAsync<NaoEncontradoException>(
            () => servico.ConsultarAsync("99999999", CancellationToken.None));
    }

    [Fact]
    public async Task Http500_ViraServicoIndisponivel()
    {
        var servico = CriarServico(_ => RespostaJson(HttpStatusCode.InternalServerError, "boom"), out _);

        await Assert.ThrowsAsync<ServicoIndisponivelException>(
            () => servico.ConsultarAsync("01001000", CancellationToken.None));
    }

    [Fact]
    public async Task Timeout_ViraServicoIndisponivel()
    {
        var servico = CriarServico(_ => throw new TaskCanceledException(), out _);

        var ex = await Assert.ThrowsAsync<ServicoIndisponivelException>(
            () => servico.ConsultarAsync("01001000", CancellationToken.None));

        Assert.Contains("tempo", ex.Message.ToLowerInvariant());
    }

    [Fact]
    public async Task JsonInvalido_ViraServicoIndisponivel()
    {
        var servico = CriarServico(_ => RespostaJson(HttpStatusCode.OK, "<html>erro</html>"), out _);

        await Assert.ThrowsAsync<ServicoIndisponivelException>(
            () => servico.ConsultarAsync("01001000", CancellationToken.None));
    }

    [Fact]
    public async Task Cache_SegundaConsultaDoMesmoCep_NaoRebateNoHttp()
    {
        var servico = CriarServico(_ => RespostaJson(HttpStatusCode.OK, JsonSucesso), out var handler);

        await servico.ConsultarAsync("01001000", CancellationToken.None);
        await servico.ConsultarAsync("01001000", CancellationToken.None);

        Assert.Equal(1, handler.Chamadas);
    }

    [Fact]
    public async Task CepNaoEncontrado_NaoEntraNoCache()
    {
        // Decisão: só SUCESSO é cacheado — reconsulta pode recuperar; o frontend
        // evita repetição com cache local + debounce (desafio §4.3).
        var servico = CriarServico(_ => RespostaJson(HttpStatusCode.OK, """{"erro":true}"""), out var handler);

        await Assert.ThrowsAsync<NaoEncontradoException>(() => servico.ConsultarAsync("99999999", CancellationToken.None));
        await Assert.ThrowsAsync<NaoEncontradoException>(() => servico.ConsultarAsync("99999999", CancellationToken.None));

        Assert.Equal(2, handler.Chamadas);
    }
}
