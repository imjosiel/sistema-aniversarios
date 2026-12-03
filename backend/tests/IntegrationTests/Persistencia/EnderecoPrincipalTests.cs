using Aniversarios.Application.Enderecos;
using Aniversarios.Application.Usuarios;
using Aniversarios.Domain.Comum;
using Aniversarios.Domain.Entidades;
using Aniversarios.IntegrationTests.Infraestrutura;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Aniversarios.IntegrationTests.Persistencia;

/// <summary>
/// RN-03/RN-04/RN-13/RN-15 contra o banco REAL: índice parcial único, troca atômica
/// do principal e cascata na exclusão do usuário.
/// </summary>
[Collection("postgres")]
public class EnderecoPrincipalTests(PostgresFixture fixture) : IDisposable
{
    private readonly ServiceProvider _provedor = fixture.CriarProvedor();

    private async Task<(long UsuarioId, List<long> EnderecosIds)> CriarUsuarioComEnderecos(int quantidade, string email)
    {
        var criar = _provedor.GetRequiredService<CriarUsuario>();
        var resposta = await criar.ExecutarAsync(
            new UsuarioCriarRequest("Maria", "Silva", email, "Feminino", new(1990, 2, 28),
                Enumerable.Range(0, quantidade)
                    .Select(i => new EnderecoRequest(
                        $"0100{i:D2}00", $"Rua {i}", "100", null, "Centro", "São Paulo", "SP",
                        Principal: i == 0))
                    .ToList()),
            CancellationToken.None);

        return (resposta.Id, resposta.Enderecos.Select(e => e.Id).ToList());
    }

    [Fact]
    public async Task DoisEnderecosPrincipais_DiretoNoBanco_ViolamIndiceParcial()
    {
        await using var contexto = fixture.CriarContexto();
        var usuario = new Usuario("Maria", "Silva", "dois.principais@example.com", Genero.Feminino, new(1990, 2, 28), DateTime.UtcNow);
        contexto.Usuarios.Add(usuario);
        await contexto.SaveChangesAsync();

        contexto.Enderecos.Add(new Endereco(usuario.Id, "11111111", "Rua A", "1", null, "Centro", "São Paulo", "SP", principal: true, DateTime.UtcNow));
        contexto.Enderecos.Add(new Endereco(usuario.Id, "22222222", "Rua B", "2", null, "Centro", "São Paulo", "SP", principal: true, DateTime.UtcNow));

        // O índice parcial único é a ÚLTIMA linha de defesa (RN-03/RN-04).
        await Assert.ThrowsAsync<DbUpdateException>(() => contexto.SaveChangesAsync());
    }

    [Fact]
    public async Task TrocaDePrincipal_UsandoCasoDeUso_PersisteExatamenteUmPrincipal()
    {
        var (usuarioId, enderecosIds) = await CriarUsuarioComEnderecos(2, "troca.principal@example.com");
        var alvo = enderecosIds[1];

        var trocar = _provedor.GetRequiredService<DefinirEnderecoPrincipal>();
        var resposta = await trocar.ExecutarAsync(usuarioId, alvo, CancellationToken.None);

        Assert.True(resposta.Principal);

        await using var contexto = fixture.CriarContexto();
        var principais = await contexto.Enderecos.Where(e => e.UsuarioId == usuarioId && e.Principal).ToListAsync();
        var total = await contexto.Enderecos.CountAsync(e => e.UsuarioId == usuarioId);

        Assert.Equal(2, total);
        var principalUnico = Assert.Single(principais);
        Assert.Equal(alvo, principalUnico.Id);
    }

    [Fact]
    public async Task ExcluirUsuario_RemoveEnderecosEMotificacoesEmCascata()
    {
        var (usuarioId, _) = await CriarUsuarioComEnderecos(2, "cascade@example.com");

        await using var contexto = fixture.CriarContexto();
        contexto.NotificacoesAniversario.Add(new NotificacaoAniversario(usuarioId, 2026));
        await contexto.SaveChangesAsync();

        var excluir = _provedor.GetRequiredService<ExcluirUsuario>();
        await excluir.ExecutarAsync(usuarioId, CancellationToken.None);

        await using var verificacao = fixture.CriarContexto();
        Assert.Equal(0, await verificacao.Enderecos.CountAsync(e => e.UsuarioId == usuarioId));
        Assert.Equal(0, await verificacao.NotificacoesAniversario.CountAsync(n => n.UsuarioId == usuarioId));
        Assert.Null(await verificacao.Usuarios.FirstOrDefaultAsync(u => u.Id == usuarioId));
    }

    public void Dispose() => _provedor.Dispose();
}
