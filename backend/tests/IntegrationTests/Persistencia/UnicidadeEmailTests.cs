using Aniversarios.Application;
using Aniversarios.Application.Enderecos;
using Aniversarios.Application.Usuarios;
using Aniversarios.Domain.Comum;
using Aniversarios.Domain.Entidades;
using Aniversarios.Infrastructure;
using Aniversarios.Infrastructure.Persistencia;
using Aniversarios.IntegrationTests.Infraestrutura;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Aniversarios.IntegrationTests.Persistencia;

/// <summary>
/// RN-01 contra o banco REAL: a unicidade de e-mail é case-insensitive e vive na
/// constraint, não apenas no código do caso de uso.
/// </summary>
[Collection("postgres")]
public class UnicidadeEmailTests(PostgresFixture fixture)
{
    private static Usuario CriarUsuario(string email) =>
        new("Maria", "Silva", email, Genero.Feminino, new(1990, 2, 28), DateTime.UtcNow);

    [Fact]
    public async Task DoisUsuarios_ComMesmoEmailEmCaixasDiferentes_ViolamConstraint()
    {
        await using var contexto = fixture.CriarContexto();
        contexto.Usuarios.Add(CriarUsuario("maria@example.com"));
        await contexto.SaveChangesAsync();

        contexto.Usuarios.Add(CriarUsuario("MARIA@EXAMPLE.COM")); // mesmo e-mail, caixa diferente

        await Assert.ThrowsAsync<DbUpdateException>(() => contexto.SaveChangesAsync());
    }

    [Fact]
    public async Task CriacaoConcorrente_ComMesmoEmail_UmSucessoEUmConflito()
    {
        var configuracao = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:Postgres"] = fixture.ConnectionString,
            })
            .Build();

        var provedor = new ServiceCollection()
            .AddAplicacao()
            .AddInfrastructure(configuracao)
            .BuildServiceProvider();

        async Task<long?> TentarCriar(string email)
        {
            using var escopo = provedor.CreateScope();
            try
            {
                var resposta = await escopo.ServiceProvider.GetRequiredService<CriarUsuario>()
                    .ExecutarAsync(
                        new UsuarioCriarRequest("Maria", "Silva", email, "Feminino", new(1990, 2, 28),
                            [new EnderecoRequest("01001-000", "Praça da Sé", "100", null, "Sé", "São Paulo", "SP", true)]),
                        CancellationToken.None);
                return resposta.Id;
            }
            catch (ConflitoException)
            {
                return null; // perdeu a corrida da unique → 409
            }
        }

        // Dois casos de uso independentes (escopos próprios) correndo em paralelo:
        // exatamente UM deve ganhar; o outro cai na unique do banco → 409.
        var tarefa1 = TentarCriar("corrida@example.com");
        var tarefa2 = TentarCriar("CORRIDA@example.com");
        await Task.WhenAll(tarefa1, tarefa2);

        var resultados = new long?[] { await tarefa1, await tarefa2 };
        Assert.Contains(resultados, r => r is not null);
        Assert.Contains(resultados, r => r is null);
    }
}
