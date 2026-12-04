using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Aniversarios.IntegrationTests.Infraestrutura;
using Xunit;

namespace Aniversarios.IntegrationTests.Api;

/// <summary>
/// Contratos HTTP ponta a ponta (API_CONTRACT.md): status codes, ProblemDetails em
/// português, erros por campo e paginação — com a API real (WebApplicationFactory)
/// contra o PostgreSQL real da fixture.
/// *Nota:* a fixture é compartilhada pela collection, então asserts de contagem
/// absoluta usam prefixo de e-mail único por execução.
/// </summary>
[Collection("postgres")]
public class UsuariosApiTests : IDisposable
{
    private readonly Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactory<Program> _fabrica;
    private readonly HttpClient _cliente;

    public UsuariosApiTests(PostgresFixture fixture)
    {
        AutenticacaoTeste.SemearAdministradorAsync(fixture).GetAwaiter().GetResult();
        _fabrica = AutenticacaoTeste.Fabrica(fixture.ConnectionString);
        _cliente = _fabrica.CreateClient();
        _cliente.DefaultRequestHeaders.Authorization =
            new("Bearer", AutenticacaoTeste.TokenAsync(_fabrica).GetAwaiter().GetResult());
    }

    private static string EmailUnico(string prefixo) => $"{prefixo}-{Guid.NewGuid():N}@example.com";

    private static HttpContent Corpo(string email, int quantidadeEnderecos = 1) =>
        JsonContent.Create(new
        {
            nome = "Maria",
            sobrenome = "Silva",
            email,
            genero = "Feminino",
            dataNascimento = "1990-02-28",
            enderecos = Enumerable.Range(0, quantidadeEnderecos).Select(i => new
            {
                cep = $"0100{i:D2}00",
                logradouro = $"Rua {i}",
                numero = "100",
                complemento = (string?)null,
                bairro = "Centro",
                cidade = "São Paulo",
                uf = "SP",
                principal = i == 0,
            }),
        });

    private async Task<JsonElement> CriarUsuario(string email, int quantidadeEnderecos = 1)
    {
        var resposta = await _cliente.PostAsync("/api/v1/usuarios", Corpo(email, quantidadeEnderecos));
        Assert.Equal(HttpStatusCode.Created, resposta.StatusCode);
        return JsonDocument.Parse(await resposta.Content.ReadAsStringAsync()).RootElement;
    }

    [Fact]
    public async Task Post_CriaUsuario_201_E_EmailDuplicado_409ProblemDetails()
    {
        var email = EmailUnico("cria");

        var criado = await CriarUsuario(email);
        Assert.True(criado.GetProperty("id").GetInt64() > 0);
        // CEP gravado SEM máscara (RN-14).
        Assert.Equal("01000000", criado.GetProperty("enderecos")[0].GetProperty("cep").GetString());

        var respostaConflito = await _cliente.PostAsync("/api/v1/usuarios", Corpo(email.ToUpperInvariant()));
        Assert.Equal(HttpStatusCode.Conflict, respostaConflito.StatusCode);

        var problema = JsonDocument.Parse(await respostaConflito.Content.ReadAsStringAsync()).RootElement;
        Assert.Equal(409, problema.GetProperty("status").GetInt32());
        Assert.Equal("Conflito com o estado atual do recurso.", problema.GetProperty("title").GetString());
        Assert.False(string.IsNullOrWhiteSpace(problema.GetProperty("traceId").GetString()));
    }

    [Fact]
    public async Task Post_SemEndereco_Retorna400ComErroPorCampo()
    {
        var corpo = JsonContent.Create(new
        {
            nome = "Maria",
            sobrenome = "Silva",
            email = EmailUnico("sem-endereco"),
            genero = "Feminino",
            dataNascimento = "1990-02-28",
            enderecos = Array.Empty<object>(),
        });

        var resposta = await _cliente.PostAsync("/api/v1/usuarios", corpo);

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
        var problema = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync()).RootElement;
        Assert.True(problema.TryGetProperty("errors", out var erros));
        Assert.True(erros.TryGetProperty("enderecos", out _));
    }

    [Fact]
    public async Task Post_DataNascimentoMenorDe16Anos_Retorna400()
    {
        // RN-11: 16 anos menos 1 dia a partir de hoje (relógio real da API).
        var nascimento = DateOnly.FromDateTime(DateTime.Today).AddYears(-16).AddDays(1);

        var resposta = await _cliente.PostAsync("/api/v1/usuarios", JsonContent.Create(new
        {
            nome = "Jovem",
            sobrenome = "Demais",
            email = EmailUnico("menor16"),
            genero = "Masculino",
            dataNascimento = nascimento.ToString("yyyy-MM-dd"),
            enderecos = new[] { new { cep = "01000000", logradouro = "Rua", numero = "1", complemento = (string?)null, bairro = "B", cidade = "C", uf = "SP", principal = true } },
        }));

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
        var problema = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync()).RootElement;
        Assert.True(problema.GetProperty("errors").TryGetProperty("dataNascimento", out _));
    }

    [Fact]
    public async Task Delete_UnicoEndereco_Retorna422()
    {
        var criado = await CriarUsuario(EmailUnico("422"), quantidadeEnderecos: 1);
        var usuarioId = criado.GetProperty("id").GetInt64();
        var enderecoId = criado.GetProperty("enderecos")[0].GetProperty("id").GetInt64();

        var resposta = await _cliente.DeleteAsync($"/api/v1/usuarios/{usuarioId}/enderecos/{enderecoId}");

        Assert.Equal(HttpStatusCode.UnprocessableEntity, resposta.StatusCode);
        var problema = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync()).RootElement;
        Assert.Equal("Regra de negócio violada.", problema.GetProperty("title").GetString());
    }

    [Fact]
    public async Task Patch_Principal_TrocaAtômicaVisívelNaLeitura()
    {
        var criado = await CriarUsuario(EmailUnico("patch"), quantidadeEnderecos: 2);
        var usuarioId = criado.GetProperty("id").GetInt64();
        var novoPrincipal = criado.GetProperty("enderecos")[1].GetProperty("id").GetInt64();

        var resposta = await _cliente.PatchAsync($"/api/v1/usuarios/{usuarioId}/enderecos/{novoPrincipal}/principal", null);
        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);

        var detalhe = JsonDocument.Parse(
            await (await _cliente.GetAsync($"/api/v1/usuarios/{usuarioId}")).Content.ReadAsStringAsync()).RootElement;
        var principais = detalhe.GetProperty("enderecos").EnumerateArray()
            .Where(e => e.GetProperty("principal").GetBoolean())
            .ToList();

        var principalUnico = Assert.Single(principais);
        Assert.Equal(novoPrincipal, principalUnico.GetProperty("id").GetInt64());
    }

    [Fact]
    public async Task Get_Paginacao_FiltroPorEmailDeterministico()
    {
        var prefixo = $"paginado-{Guid.NewGuid():N}";
        for (var i = 0; i < 25; i++)
        {
            var resposta = await _cliente.PostAsync("/api/v1/usuarios", Corpo($"{prefixo}-{i:D2}@example.com"));
            Assert.Equal(HttpStatusCode.Created, resposta.StatusCode);
        }

        var pagina = await _cliente.GetAsync($"/api/v1/usuarios?email={prefixo}&tamanhoPagina=10");
        Assert.Equal(HttpStatusCode.OK, pagina.StatusCode);
        var dados = JsonDocument.Parse(await pagina.Content.ReadAsStringAsync()).RootElement;
        Assert.Equal(25, dados.GetProperty("totalDeItens").GetInt32());
        Assert.Equal(3, dados.GetProperty("totalDePaginas").GetInt32());
        Assert.Equal(10, dados.GetProperty("itens").GetArrayLength());

        var pagina2 = await _cliente.GetAsync($"/api/v1/usuarios?email={prefixo}&pagina=2&tamanhoPagina=10");
        var dados2 = JsonDocument.Parse(await pagina2.Content.ReadAsStringAsync()).RootElement;
        Assert.Equal(10, dados2.GetProperty("itens").GetArrayLength());
    }

    [Fact]
    public async Task Get_UsuarioInexistente_Retorna404()
    {
        var resposta = await _cliente.GetAsync("/api/v1/usuarios/999999999");

        Assert.Equal(HttpStatusCode.NotFound, resposta.StatusCode);
        var problema = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync()).RootElement;
        Assert.Equal(404, problema.GetProperty("status").GetInt32());
    }

    public void Dispose() => _fabrica.Dispose();
}
