using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Aniversarios.Application.Enderecos;
using Aniversarios.Domain.Comum;
using Aniversarios.Domain.Entidades;
using Aniversarios.IntegrationTests.Infraestrutura;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Xunit;

namespace Aniversarios.IntegrationTests.Api;

[Collection("postgres")]
public class SegurancaApiTests(PostgresFixture fixture)
{
    [Fact]
    public async Task DisparoManual_ExcedeLimite_Retorna429ProblemDetails()
    {
        await using var fabrica = AutenticacaoTeste.Fabrica(fixture.ConnectionString, b => b
            .UseSetting("RateLimit:RotinaPermitLimit", "1")
            .UseSetting("RateLimit:RotinaJanelaSegundos", "60"));
        var cliente = fabrica.CreateClient();
        cliente.DefaultRequestHeaders.Authorization = new("Bearer", await AutenticacaoTeste.TokenAsync(fabrica));
        var body = new { dataReferencia = new DateOnly(2030, 1, 1) };

        var primeira = await cliente.PostAsJsonAsync("/api/v1/rotinas/aniversariantes/execucoes", body);
        var segunda = await cliente.PostAsJsonAsync("/api/v1/rotinas/aniversariantes/execucoes", body);

        Assert.Equal(HttpStatusCode.Accepted, primeira.StatusCode);
        Assert.Equal((HttpStatusCode)429, segunda.StatusCode);
        var problema = JsonDocument.Parse(await segunda.Content.ReadAsStringAsync()).RootElement;
        Assert.Equal(429, problema.GetProperty("status").GetInt32());
        Assert.False(string.IsNullOrWhiteSpace(problema.GetProperty("title").GetString()));
    }

    [Fact]
    public async Task EnderecoDeOutroUsuario_NaoPodeSerAlterado()
    {
        long usuarioDonoId, enderecoId, outroUsuarioId;
        await using (var contexto = fixture.CriarContexto())
        {
            var dono = new Usuario("Dona", "Teste", $"dona-{Guid.NewGuid():N}@example.com",
                Genero.Feminino, new(1990, 1, 1), DateTime.UtcNow);
            var outro = new Usuario("Outro", "Teste", $"outro-{Guid.NewGuid():N}@example.com",
                Genero.Outro, new(1990, 1, 1), DateTime.UtcNow);
            contexto.Usuarios.AddRange(dono, outro);
            await contexto.SaveChangesAsync();

            var endereco = new Endereco(dono.Id, "01001000", "Praça da Sé", "100", null,
                "Sé", "São Paulo", "SP", true, DateTime.UtcNow);
            contexto.Enderecos.Add(endereco);
            await contexto.SaveChangesAsync();
            (usuarioDonoId, enderecoId, outroUsuarioId) = (dono.Id, endereco.Id, outro.Id);
        }

        await using var fabrica = AutenticacaoTeste.Fabrica(fixture.ConnectionString);
        var requisicao = new EnderecoRequest("01001000", "Valor Alterado", "200", null,
            "Sé", "São Paulo", "SP", true);
        var cliente = fabrica.CreateClient();
        cliente.DefaultRequestHeaders.Authorization = new("Bearer", await AutenticacaoTeste.TokenAsync(fabrica));
        var resposta = await cliente.PutAsJsonAsync(
            $"/api/v1/usuarios/{outroUsuarioId}/enderecos/{enderecoId}", requisicao);

        Assert.Equal(HttpStatusCode.NotFound, resposta.StatusCode);
        await using var leitura = fixture.CriarContexto();
        var preservado = await leitura.Enderecos.FindAsync(enderecoId);
        Assert.Equal("Praça da Sé", preservado!.Logradouro);
        Assert.Equal(usuarioDonoId, preservado.UsuarioId);
    }
}
