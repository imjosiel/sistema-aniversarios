using System.Net;
using System.Text;
using Aniversarios.Infrastructure.Enderecos;
using Aniversarios.IntegrationTests.Infraestrutura;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Xunit;

namespace Aniversarios.IntegrationTests.Api;

/// <summary>
/// Contrato HTTP do GET /api/v1/ceps/{cep} com o ViaCEP STUBADO (nunca rede real):
/// 200 encontrado · 400 formato inválido (sem tocar o HTTP) · 404 inexistente ·
/// 502 indisponível (RN-10: frontend permite preenchimento manual).
/// A troca do ViaCepCliente pelo stub também PROVA que o desenho permite testar
/// sem serviço externo (ADR-007).
/// </summary>
[Collection("postgres")]
public class CepsApiTests(PostgresFixture fixture) : IDisposable
{
    private sealed class HandlerStub(Func<HttpResponseMessage> responder) : HttpMessageHandler
    {
        public int Chamadas { get; private set; }
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Chamadas++;
            return Task.FromResult(responder());
        }
    }

    private static HttpResponseMessage RespostaJson(HttpStatusCode status, string json) =>
        new(status) { Content = new StringContent(json, Encoding.UTF8, "application/json") };

    /// <summary>Fabrica a API com ViaCepCliente substituído por stub (Dispose obriga no chamador).</summary>
    private static (Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactory<Program> Fabrica, HandlerStub Handler) CriarFabrica(
        PostgresFixture fixtureLocal, Func<HttpResponseMessage> responder)
    {
        var handler = new HandlerStub(responder);
        var fabrica = AutenticacaoTeste.Fabrica(fixtureLocal.ConnectionString, b =>
            b.ConfigureServices(s =>
            {
                s.RemoveAll<ViaCepCliente>();
                s.AddSingleton(new ViaCepCliente(new HttpClient(handler)
                {
                    BaseAddress = new Uri("https://viacep.teste.local/"),
                }));
            }));
        return (fabrica, handler);
    }

    private static async Task<HttpClient> ClienteAutenticadoAsync(
        Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactory<Program> fabrica)
    {
        var cliente = fabrica.CreateClient();
        cliente.DefaultRequestHeaders.Authorization = new("Bearer", await AutenticacaoTeste.TokenAsync(fabrica));
        return cliente;
    }

    [Fact]
    public async Task CepEncontrado_Retorna200ComDadosMapeados()
    {
        var (fabrica, handler) = CriarFabrica(fixture, () => RespostaJson(HttpStatusCode.OK,
            """{"cep":"01001-000","logradouro":"Praça da Sé","complemento":"lado ímpar","bairro":"Sé","localidade":"São Paulo","uf":"SP","erro":false}"""));
        using var _ = fabrica;

        var resposta = await (await ClienteAutenticadoAsync(fabrica)).GetAsync("/api/v1/ceps/01001-000");

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        var corpo = await resposta.Content.ReadAsStringAsync();
        Assert.Contains("\"cep\":\"01001000\"", corpo); // sem máscara
        Assert.Contains("\"cidade\":\"São Paulo\"", corpo); // localidade → cidade
        Assert.Equal(1, handler.Chamadas);
    }

    [Fact]
    public async Task CepInexistente_Retorna404ProblemDetails()
    {
        var (fabrica, _) = CriarFabrica(fixture, () => RespostaJson(HttpStatusCode.OK, """{"erro":true}"""));
        using var _ = fabrica;

        var resposta = await (await ClienteAutenticadoAsync(fabrica)).GetAsync("/api/v1/ceps/99999999");

        Assert.Equal(HttpStatusCode.NotFound, resposta.StatusCode);
        var corpo = await resposta.Content.ReadAsStringAsync();
        Assert.Contains("\"status\":404", corpo);
        Assert.Contains("Recurso não encontrado", corpo);
    }

    [Fact]
    public async Task ViaCepIndisponivel_Retorna502()
    {
        var (fabrica, _) = CriarFabrica(fixture, () => RespostaJson(HttpStatusCode.InternalServerError, "boom"));
        using var _ = fabrica;

        var resposta = await (await ClienteAutenticadoAsync(fabrica)).GetAsync("/api/v1/ceps/01001000");

        Assert.Equal(HttpStatusCode.BadGateway, resposta.StatusCode);
        var corpo = await resposta.Content.ReadAsStringAsync();
        Assert.Contains("Serviço externo indisponível", corpo);
    }

    [Fact]
    public async Task CepFormatoInvalido_Retorna400SemChamarViaCep()
    {
        var (fabrica, handler) = CriarFabrica(fixture, () => RespostaJson(HttpStatusCode.OK, """{"erro":false}"""));
        using var _ = fabrica;

        var resposta = await (await ClienteAutenticadoAsync(fabrica)).GetAsync("/api/v1/ceps/0100100");

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
        var corpo = await resposta.Content.ReadAsStringAsync();
        Assert.Contains("\"cep\"", corpo); // erro por campo
        Assert.Equal(0, handler.Chamadas); // validação acontece ANTES do serviço externo
    }

    public void Dispose() => GC.SuppressFinalize(this);
}
