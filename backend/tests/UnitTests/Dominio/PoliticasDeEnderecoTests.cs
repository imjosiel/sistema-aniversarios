using Aniversarios.Domain.Comum;
using Aniversarios.Domain.Enderecos;
using Aniversarios.Domain.Entidades;
using Xunit;

namespace Aniversarios.UnitTests.Dominio;

/// <summary>
/// TDD Fase 2 — RN-03/RN-04/RN-13 e decisões aprovadas:
/// - primeiro endereço torna-se principal automaticamente;
/// - novo endereço entra como NÃO principal;
/// - remover o único endereço → 422;
/// - remover o principal promove o mais antigo (menor Id) na mesma operação;
/// - troca de principal desmarca o anterior.
/// </summary>
public class PoliticasDeEnderecoTests
{
    private static readonly DateTime Agora = new(2026, 12, 3, 12, 0, 0, DateTimeKind.Utc);

    private static Usuario CriarUsuario() =>
        new("Maria", "Silva", "maria@example.com", Genero.Feminino, new(1990, 2, 28), Agora);

    private static Endereco CriarEndereco(Usuario u, string cep, bool principal = false) =>
        new(u.Id, cep, "Rua X", "100", null, "Centro", "São Paulo", "SP", principal, Agora);

    [Fact]
    public void Criar_SemNenhumPrincipal_PromoveOPrimeiro()
    {
        var usuario = CriarUsuario();
        var e1 = CriarEndereco(usuario, "11111111");
        var e2 = CriarEndereco(usuario, "22222222");

        PoliticasDeEndereco.GarantirPrincipalAoCriar([e1, e2], Agora);

        Assert.True(e1.Principal);
        Assert.False(e2.Principal);
    }

    [Fact]
    public void Criar_ComDoisPrincipais_EhErroDeValidacao()
    {
        var e1 = CriarEndereco(CriarUsuario(), "11111111", principal: true);
        var e2 = CriarEndereco(CriarUsuario(), "22222222", principal: true);

        var ex = Assert.Throws<ErroValidacaoException>(
            () => PoliticasDeEndereco.GarantirPrincipalAoCriar([e1, e2], Agora));
        Assert.Contains("enderecos", ex.Erros.Keys);
    }

    [Fact]
    public void Remover_UnicoEndereco_ViolaRegraNegocio()
    {
        var usuario = CriarUsuario();
        var unico = CriarEndereco(usuario, "11111111", principal: true);
        usuario.Enderecos.Add(unico);

        Assert.Throws<RegraNegocioException>(
            () => PoliticasDeEndereco.AoRemover(usuario, unico, Agora));
    }

    [Fact]
    public void Remover_Principal_PromoveOMaisAntigoRestante()
    {
        var usuario = CriarUsuario();
        var antigo = CriarEndereco(usuario, "11111111", principal: true);
        var novo = CriarEndereco(usuario, "22222222");
        usuario.Enderecos.Add(antigo);
        usuario.Enderecos.Add(novo);
        // Id simulado: menor Id = mais antigo (identity do banco). antigo=1, novo=2.
        SetId(antigo, 1);
        SetId(novo, 2);

        PoliticasDeEndereco.AoRemover(usuario, antigo, Agora);

        // O endereço removido será apagado pelo caso de uso; o estado relevante
        // é a promoção do mais antigo restante.
        Assert.True(novo.Principal);
    }

    [Fact]
    public void Remover_NaoPrincipal_MantemOPrincipalAtual()
    {
        var usuario = CriarUsuario();
        var principal = CriarEndereco(usuario, "11111111", principal: true);
        var secundario = CriarEndereco(usuario, "22222222");
        usuario.Enderecos.Add(principal);
        usuario.Enderecos.Add(secundario);

        PoliticasDeEndereco.AoRemover(usuario, secundario, Agora);

        Assert.True(principal.Principal);
        Assert.False(secundario.Principal);
    }

    [Fact]
    public void TrocaDePrincipal_AnteriorDeixaDeSer()
    {
        var usuario = CriarUsuario();
        var atual = CriarEndereco(usuario, "11111111", principal: true);
        var alvo = CriarEndereco(usuario, "22222222");
        usuario.Enderecos.Add(atual);
        usuario.Enderecos.Add(alvo);
        SetId(atual, 1);
        SetId(alvo, 2);

        PoliticasDeEndereco.TrocarPrincipal(usuario, alvo, Agora);

        Assert.True(alvo.Principal);
        Assert.False(atual.Principal);
    }

    private static void SetId(Endereco endereco, long id)
    {
        typeof(Endereco).GetProperty(nameof(Endereco.Id))!
            .SetValue(endereco, id);
    }
}
