using Aniversarios.Infrastructure.Auth;
using Aniversarios.Infrastructure.Persistencia;
using Aniversarios.IntegrationTests.Infraestrutura;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Aniversarios.IntegrationTests.Persistencia;

/// <summary>
/// Compose em banco vazio: migrations e seed rodam na subida. O seed precisa ser
/// repetível em reinícios e duas réplicas não podem criar usuários duplicados.
/// </summary>
[Collection("postgres")]
public class InicializadorBancoDadosTests(PostgresFixture fixture)
{
    private const string EmailSeed = "aniversariante.seed@example.com";
    private static readonly DateOnly DataReferencia = new(2030, 5, 10);

    [Fact]
    public async Task Inicializacao_Repetida_AtualizaAniversarioSemDuplicarSeed()
    {
        await InicializarAsync(DataReferencia);
        await InicializarAsync(DataReferencia.AddDays(1));

        await using var contexto = fixture.CriarContexto();
        var usuarios = await contexto.Usuarios
            .Include(u => u.Enderecos)
            .Where(u => u.EmailNormalizado == EmailSeed.ToUpperInvariant())
            .ToListAsync();

        var usuario = Assert.Single(usuarios);
        Assert.Equal(new DateOnly(2000, 5, 11), usuario.DataNascimento);
        var endereco = Assert.Single(usuario.Enderecos);
        Assert.True(endereco.Principal);
        Assert.Equal("01001000", endereco.Cep);
    }

    [Fact]
    public async Task InicializacoesConcorrentes_GeramUmUnicoUsuarioSeed()
    {
        await Task.WhenAll(InicializarAsync(DataReferencia), InicializarAsync(DataReferencia));

        await using var contexto = fixture.CriarContexto();
        Assert.Equal(1, await contexto.Usuarios.CountAsync(
            u => u.EmailNormalizado == EmailSeed.ToUpperInvariant()));
    }

    private async Task InicializarAsync(DateOnly dataReferencia)
    {
        await using var contexto = fixture.CriarContexto();
        await InicializadorBancoDados.InicializarAsync(
            contexto,
            fixture.ConnectionString,
            semearDadosDemonstracao: true,
            dataReferencia,
            logger: null,
            adminEmail: null,
            adminSenha: null,
            new BcryptVerificadorSenha(),
            CancellationToken.None);
    }
}
