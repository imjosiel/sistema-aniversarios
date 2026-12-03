using Aniversarios.Domain.Comum;
using Aniversarios.Domain.Usuarios;
using Xunit;

namespace Aniversarios.UnitTests.Dominio;

/// <summary>
/// TDD Fase 2 — RN-11, RN-12 e limites do enunciado (§3.1).
/// Contrato de erros: ErroValidacaoException com chaves = nomes dos campos da API (camelCase, PT).
/// </summary>
public class ValidadorUsuarioTests
{
    private static readonly DateOnly Hoje = new(2026, 12, 3);
    private static readonly DateOnly DezesseisAnosAtras = Hoje.AddYears(-16);

    private static ErroValidacaoException Agir(string nome, string sobrenome, string email, Genero genero, DateOnly nascimento) =>
        Assert.Throws<ErroValidacaoException>(() =>
            ValidadorUsuario.Validar(nome, sobrenome, email, genero, nascimento, Hoje));

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    public void Nome_Vazio_EhInvalido(string? nome)
    {
        var ex = Agir(nome!, "Silva", "a@b.com", Genero.Feminino, DezesseisAnosAtras);
        Assert.Contains("nome", ex.Erros.Keys);
    }

    [Fact]
    public void Nome_Com101Caracteres_EhInvalido()
    {
        var ex = Agir(new string('a', 101), "Silva", "a@b.com", Genero.Feminino, DezesseisAnosAtras);
        Assert.Contains("nome", ex.Erros.Keys);
    }

    [Theory]
    [InlineData("")]
    [InlineData(null)]
    public void Sobrenome_Vazio_EhInvalido(string? sobrenome)
    {
        var ex = Agir("Maria", sobrenome!, "a@b.com", Genero.Feminino, DezesseisAnosAtras);
        Assert.Contains("sobrenome", ex.Erros.Keys);
    }

    [Theory]
    [InlineData("sem-arroba")]
    [InlineData("@sem-usuario.com")]
    [InlineData("a@sem-dominio")]
    public void Email_MalFormatado_EhInvalido(string email)
    {
        var ex = Agir("Maria", "Silva", email, Genero.Feminino, DezesseisAnosAtras);
        Assert.Contains("email", ex.Erros.Keys);
    }

    [Fact]
    public void DataNascimento_Futura_EhInvalida()
    {
        var ex = Agir("Maria", "Silva", "a@b.com", Genero.Feminino, Hoje.AddDays(1));
        Assert.Contains("dataNascimento", ex.Erros.Keys);
    }

    [Fact]
    public void Idade_De16AnosExatos_Hoje_EhValida()
    {
        // Limítrofe: nasceu exatamente hoje há 16 anos → 16 anos completos → válido.
        var ex = Record.Exception(() =>
            ValidadorUsuario.Validar("Maria", "Silva", "a@b.com", Genero.Feminino, DezesseisAnosAtras, Hoje));
        Assert.Null(ex);
    }

    [Fact]
    public void Idade_De16MenosUmDia_EhInvalida()
    {
        var ex = Agir("Maria", "Silva", "a@b.com", Genero.Feminino, DezesseisAnosAtras.AddDays(1));
        Assert.Contains("dataNascimento", ex.Erros.Keys);
    }

    [Fact]
    public void Genero_ValorForaDaEnum_EhInvalido()
    {
        var ex = Agir("Maria", "Silva", "a@b.com", (Genero)99, DezesseisAnosAtras);
        Assert.Contains("genero", ex.Erros.Keys);
    }

    [Fact]
    public void UsuarioValido_NaoLanca()
    {
        var ex = Record.Exception(() =>
            ValidadorUsuario.Validar("Maria", "Silva", "maria@example.com", Genero.PrefiroNaoInformar, new(1990, 2, 28), Hoje));
        Assert.Null(ex);
    }
}
